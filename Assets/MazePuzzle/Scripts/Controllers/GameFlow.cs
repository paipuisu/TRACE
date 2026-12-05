using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazePuzzle
{
    // ゲーム全体の進行状態・シーン遷移・セーブ管理を統括する静的クラス
    public static class GameFlow
    {
        private static readonly Dictionary<string, StageSession> Sessions = new Dictionary<string, StageSession>();
        private static readonly Dictionary<int, int> LoadedAnswerCounts = new Dictionary<int, int>();
        private static StageSession lastTraceSession;
        private static GameProgress savedProgress = new GameProgress();
        private static GameProgress developerProgress;
        private static GameProgress Progress => developerProgress ?? savedProgress;
        private static GameSaveStore saveStore;
        private static MailCatalog inbox;
        private static readonly HashSet<string> NotifiedMails = new HashSet<string>();
        private static readonly HashSet<string> DeveloperNotifiedMails = new HashSet<string>();

        // 新着メールが届いたときに通知先（TaskbarView など）へ伝えるイベント
        internal static event Action<MailEntry> MailArrived;
        // Desktop 表示中にタスクバーの検証アーカイブが押されたときへ伝えるイベント
        internal static event Action ArchiveOpenRequested;
        private static bool pendingOpenArchive;
        public static StageSession Current { get; private set; }
        public static string LastTraceScene { get; private set; } = "StageSelect";
        public static int SelectedFolderIndex { get; set; }
        public static string SelectedMailId => Progress.SelectedMailId;
        public static bool DeveloperMode { get; private set; }
        public static int LoadedAnswerCount(int folderIndex) =>
            LoadedAnswerCounts.TryGetValue(folderIndex, out int count) ? count : 0;

        // Unity固有: Domain Reload 無効時でも再生開始ごとに静的変数を初期化する
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlay()
        {
            Reset();
            MailArrived = null;
            ArchiveOpenRequested = null;
        }

        private static void Reset()
        {
            ResetSessions();
            savedProgress = new GameProgress();
            saveStore = null;
            NotifiedMails.Clear();
            DeveloperMode = false;
        }

        private static void ResetSessions()
        {
            Sessions.Clear();
            lastTraceSession = null;
            pendingOpenArchive = false;
            developerProgress = null;
            DeveloperNotifiedMails.Clear();
            Current = null;
            LastTraceScene = "StageSelect";
            SelectedFolderIndex = 0;
            LoadedAnswerCounts.Clear();
        }

        // Unity固有: 最初のシーンが読み込まれる前にセーブ読込と監視コンポーネントの常駐を行う
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeForPlay()
        {
            LoadProgress(GameSaveStore.DefaultPath);
            GameFlowLifecycle.Install();
        }

        // セーブデータを読み込み、すでに解放済みのメールは通知済みとして登録する
        private static void LoadProgress(string path)
        {
            saveStore = new GameSaveStore(savedProgress, path);
            if (saveStore.TryLoad() && Inbox)
                foreach (var mail in AvailableMails())
                    NotifiedMails.Add(mail.Id);
        }

        // 自動テスト用に進行状態を初期化する（保存テスト時は専用パスが必須）
        public static void ResetForTest(bool enablePersistence = false, string savePath = null)
        {
            if (enablePersistence && string.IsNullOrEmpty(savePath))
                throw new ArgumentException("テストで保存するには専用のファイルパスが必要です。", nameof(savePath));
            Reset();
            if (enablePersistence) LoadProgress(savePath);
        }

        internal static void SavePendingIfDue() => saveStore?.FlushIfDue();
        internal static void FlushPendingSave() => saveStore?.Flush();

        // Unity固有: Resources フォルダから MailCatalog アセットを初回アクセス時に読み込む
        public static MailCatalog Inbox => inbox ? inbox : (inbox = Resources.Load<MailCatalog>("MailCatalog"));
        public static int ClearedStageCount => Progress.ClearedStageCount;
        public static bool IsStageCleared(string stageId) => Progress.IsStageCleared(stageId);
        public static bool IsMailRead(string mailId) => Progress.IsMailRead(mailId);
        public static int UnreadMailCount => Inbox.CountUnread(ClearedStageCount, IsMailRead);
        public static IReadOnlyList<MailEntry> AvailableMails() => Inbox.GetAvailableMails(ClearedStageCount);

        // 未通知かつ未読の新着メールがあれば、一番新しい1件をイベント通知する
        internal static void PublishMailArrivals()
        {
            var listeners = MailArrived;
            if (listeners == null || !Inbox) return;
            MailEntry newest = null;
            var notified = DeveloperMode ? DeveloperNotifiedMails : NotifiedMails;
            foreach (var mail in AvailableMails())
            {
                if (notified.Add(mail.Id) && !IsMailRead(mail.Id) && newest == null)
                    newest = mail;
            }
            if (newest != null) listeners(newest);
        }

        // ステージクリアを記録して即座に保存する
        public static void RecordStageClear(string stageId)
        {
            if (Progress.MarkStageCleared(stageId) && !DeveloperMode) saveStore?.SaveNow();
        }

        // メールを既読にして即座に保存する
        public static void MarkMailRead(string mailId)
        {
            if (Progress.MarkMailRead(mailId) && !DeveloperMode) saveStore?.SaveNow();
        }

        internal static void SelectMailForOpening(string mailId) => Progress.SelectMail(mailId);

        internal static void ReadMail(string mailId)
        {
            Progress.SelectMail(mailId);
            MarkMailRead(mailId);
        }

        // コード編集内容をセッションに反映し、遅延保存を予約する
        public static void UpdateSource(StageSession session, string source)
        {
            session.Source = source ?? "";
            if (Progress.UpdateSource(session.Stage.stageId, session.Source) && !DeveloperMode)
                saveStore?.ScheduleSourceSave();
        }

        // 実行中のパズルを止めてから別シーンへ遷移する共通処理
        private static bool Go(string scene, Action onAccepted = null, bool resetPuzzle = false) =>
            SceneTransitionController.TryLoad(scene, () =>
            {
                if (Current != null && (resetPuzzle || Current.Mode is Mode.Run or Mode.Paused or Mode.Demo))
                    Current.Stop(resetView: true);
                onAccepted?.Invoke();
            });

        // 各画面への遷移メソッド群
        public static void Title() => SceneTransitionController.TryLoad("Title");
        internal static void EnterDesktopFromTitle(bool developerLogin, float welcomeSeconds, Action showWelcome) =>
            SceneTransitionController.TryLoad("Desktop", () =>
            {
                if (DeveloperMode != developerLogin)
                {
                    ResetSessions();
                    if (developerLogin)
                    {
                        var snapshot = savedProgress.Snapshot();
                        developerProgress = new GameProgress();
                        developerProgress.Restore(snapshot.Cleared, snapshot.ReadMails, snapshot.Sources);
                        developerProgress.SelectMail(savedProgress.SelectedMailId);
                        DeveloperNotifiedMails.UnionWith(NotifiedMails);
                    }
                }
                DeveloperMode = developerLogin;
                showWelcome?.Invoke();
            }, welcomeSeconds);

        internal static int LoadArchiveAnswers(StageCatalog catalog, int folderIndex)
        {
            if (!DeveloperMode || !catalog || folderIndex < 0 || folderIndex >= catalog.FolderCount) return 0;
            int count = 0;
            foreach (var stage in catalog.GetFolderStages(folderIndex))
            {
                if (!stage || string.IsNullOrWhiteSpace(stage.referenceCode)) continue;
                count++;
                Progress.UpdateSource(stage.stageId, stage.referenceCode);
                if (!Sessions.TryGetValue(stage.stageId, out var session)) continue;
                session.Stop(resetView: true);
                session.Source = stage.referenceCode;
            }
            LoadedAnswerCounts[folderIndex] = count;
            return count;
        }

        public static void Desktop() => Go("Desktop");

        // タスクバーの検証アーカイブ押下時：Desktop 表示中なら即座に開き、他画面なら Desktop へ遷移して開く
        public static void OpenArchive()
        {
            if (!DeveloperMode) return;
            if (ArchiveOpenRequested != null)
            {
                ArchiveOpenRequested.Invoke();
                return;
            }
            Go("Desktop", () => pendingOpenArchive = true);
        }

        internal static bool ConsumePendingArchiveOpen()
        {
            if (!pendingOpenArchive) return false;
            pendingOpenArchive = false;
            return DeveloperMode;
        }

        public static void Mail() => Go("Mail");
        internal static bool Mail(string requestedMailId) => Go("Mail", () =>
        {
            if (!string.IsNullOrEmpty(requestedMailId)) SelectMailForOpening(requestedMailId);
        });

        public static void Select() => Select(resetPuzzle: false);
        internal static void SelectFromPuzzle() => Select(resetPuzzle: true);

        private static void Select(bool resetPuzzle) =>
            Go("StageSelect", () => LastTraceScene = "StageSelect", resetPuzzle);

        // 別アプリのセッションへ切り替えるときだけ現在実行中のセッションを安全に停止して遷移する
        private static void SwitchToSession(string scene, StageSession target) =>
            SceneTransitionController.TryLoad(scene, () =>
            {
                if (Current != null && Current != target && Current.Mode is Mode.Run or Mode.Paused or Mode.Demo)
                    Current.Stop(resetView: true);
                Current = target;
            });

        // TRACE アイコン押下時に、直前に開いていた TRACE 本編画面・セッションへ復帰する
        public static void OpenTrace()
        {
            if (LastTraceScene == "Puzzle" && lastTraceSession != null)
                SwitchToSession("Puzzle", lastTraceSession);
            else if (LastTraceScene == "Result" && lastTraceSession?.Mode == Mode.Cleared)
                SwitchToSession("Result", lastTraceSession);
            else Select();
        }

        // 解放済みのステージを開き、該当フォルダ番号を覚えて Puzzle シーンへ遷移する
        public static void Open(StageCatalog catalog, int index)
        {
            if (!catalog || index < 0 || index >= catalog.stages.Length ||
                (!DeveloperMode && !catalog.Unlocked(index, IsStageCleared))) return;
            SceneTransitionController.TryLoad("Puzzle", () =>
            {
                SelectedFolderIndex = catalog.FolderOfStage(catalog.stages[index]);
                Begin(catalog.stages[index]);
                LastTraceScene = "Puzzle";
            });
        }

        // 指定ステージのセッションを開始（未作成なら保存済みコードを復元して生成）
        internal static void Begin(PuzzleStage stage)
        {
            if (!Sessions.TryGetValue(stage.stageId, out var session))
            {
                session = new StageSession(stage);
                if (Progress.TryGetSource(stage.stageId, out var saved)) session.Source = saved;
                Sessions.Add(stage.stageId, session);
            }
            lastTraceSession = session;
            Current = session;
            Current.ViewPublic(0);
        }

        // クリア演出中に画面を離れても、成績とアプリの復帰先を保持する。
        internal static void RecordCompletion()
        {
            if (Current?.Mode != Mode.Cleared) return;
            RecordStageClear(Current.Stage.stageId);
            LastTraceScene = "Result";
        }

        // 未保存データを書き出してからゲームを終了する
        public static void QuitGame()
        {
            FlushPendingSave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
