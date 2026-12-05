using System;
using System.Collections;
using UnityEngine;

namespace MazePuzzle
{
    // パズル画面の入力処理と、ロボットのステップ進行タイマーを制御するコントローラ
    public sealed class PuzzleController : MonoBehaviour
    {
        [SerializeField] private PuzzleView view;
        [SerializeField] private StageCatalog catalog;
        [SerializeField] private float clearDelaySeconds = 1.5f;

        public StageSession Session { get; private set; }
        private float nextTick;

        // セッションを初期化し、エディタや各ボタンのイベントを結びつける
        private void Start()
        {
            // Puzzle シーンを直接再生したときのフォールバックとして最初のステージを開く
            if (GameFlow.Current == null && catalog.stages.Length > 0) GameFlow.Begin(catalog.stages[0]);
            Session = GameFlow.Current;
            int stageNumber = Array.IndexOf(catalog.stages, Session.Stage) + 1;
            view.Initialize(Session, stageNumber, SelectCase);

            view.source.onValueChanged.AddListener(OnSourceChanged);
            view.source.RunRequested += RunFromEditor;
            view.source.onEndEdit.AddListener(_ => GameFlow.FlushPendingSave());
            view.backButton.onClick.AddListener(GameFlow.SelectFromPuzzle);
            view.runButton.onClick.AddListener(() => StartRun(false));
            view.fastForwardButton.onClick.AddListener(() => StartRun(true));
            view.pauseButton.onClick.AddListener(Pause);
            view.stopButton.onClick.AddListener(Stop);
            Schedule(0.35f);
        }

        // 公開テストケースのボタン押下時に表示ケースを切り替え、デモ再生を再開する
        private void SelectCase(int index)
        {
            if (!Session.Cases[index].isPublic || Session.Mode is Mode.Run or Mode.Paused) return;
            Session.ViewPublic(index, true);
            Schedule(0.35f);
            view.Refresh();
        }

        // コード変更を保存対象に反映し、失敗表示中なら編集状態へ戻す
        private void OnSourceChanged(string value)
        {
            GameFlow.UpdateSource(Session, PuzzleView.NormalizeNewlines(value));
            if (Session.Mode == Mode.Failed) Stop();
        }

        private void RunFromEditor()
        {
            if (!view.runButton.interactable) return;
            view.runButton.Select();
            StartRun(false);
        }

        // 通常実行または早送り実行を開始・再開する
        private void StartRun(bool fastForward)
        {
            bool wasPaused = Session.Mode == Mode.Paused;
            bool wasRunning = Session.Mode == Mode.Run;
            Session.StartOrResume(fastForward);
            if (!wasRunning) Schedule(fastForward ? 0.02f : (wasPaused ? 0.08f : 0.22f));
            view.Refresh();
        }

        private void Pause()
        {
            Session.Pause();
            view.Refresh();
        }

        private void Stop()
        {
            Session.Stop(resetView: true);
            view.Refresh();
        }

        // 次の1ステップを進める時刻を予約する（Time.unscaledTime で実時間基準）
        private void Schedule(float seconds) => nextTick = Time.unscaledTime + seconds;

        // 毎フレーム経過時間を確認し、実行中またはデモ中ならロボットを1ステップ進める
        private void Update()
        {
            if (Session == null) return;
            if (Session.Mode == Mode.Failed && view.source.isFocused) Stop();
            if ((Session.Mode != Mode.Run && Session.Mode != Mode.Demo) || Time.unscaledTime < nextTick) return;

            int passedBefore = Session.Passed;
            bool fastRun = Session.Mode == Mode.Run && Session.FastForward;
            Session.Advance();
            // 早送り実行中は画面に変化の出ない判定・代入ステップをまとめて進め、移動・旋回や終了判定で描画する
            if (fastRun)
            {
                const int maxBatchInvisibleSteps = 16;
                for (int i = 0; i < maxBatchInvisibleSteps
                    && Session.Mode == Mode.Run
                    && Session.Attempt?.Result == Outcome.Running
                    && Session.Attempt.Last.Kind is StepKind.Tested or StepKind.Assigned; i++)
                {
                    Session.Advance();
                }
            }

            if (Session.Passed > passedBefore && !Session.FastForward) view.PlayTestPass();
            if (Session.Mode == Mode.Cleared)
            {
                GameFlow.RecordCompletion();
                view.Refresh();
                // Unity固有: StartCoroutine で待機を伴うクリア演出後の遷移を開始する
                StartCoroutine(FinishAfterDelay());
                return;
            }

            float delay;
            if (fastRun)
            {
                delay = Session.Attempt?.Result == Outcome.Passed ? 0.15f : 0.025f;
            }
            else
            {
                bool invisible = Session.Attempt?.Last.Kind is StepKind.Tested or StepKind.Assigned;
                delay = Session.Attempt?.Result == Outcome.Passed ? 0.65f
                    : invisible ? (Session.Mode == Mode.Demo ? 0.02f : 0.10f)
                    : 0.28f;
            }
            Schedule(delay);
            view.Refresh();
        }

        // Unity固有: コルーチンで指定秒数（実時間）待ってから Result シーンへ遷移する
        private IEnumerator FinishAfterDelay()
        {
            yield return new WaitForSecondsRealtime(clearDelaySeconds);
            if (Session.Mode == Mode.Cleared && GameFlow.Current == Session)
                SceneTransitionController.TryLoad("Result");
        }
    }
}
