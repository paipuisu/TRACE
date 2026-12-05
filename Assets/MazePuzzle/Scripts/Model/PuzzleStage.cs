using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MazePuzzle
{
    // ステージ内の1テストケース定義（公開／未公開フラグと迷路プレハブ）
    [Serializable]
    public sealed class MazeCase
    {
        public string label;
        public bool isPublic;
        public MazeLayout layout;
        public Maze Build() => layout.Build();
    }

    // 1ステージ分の設定データ（ScriptableObject として Assets/MazePuzzle/Stages/ 配下に保存）
    [CreateAssetMenu(menuName = "Maze Puzzle/Stage")]
    public sealed class PuzzleStage : ScriptableObject
    {
        public string stageId;
        public string title;
        [TextArea] public string initialCode, referenceCode;
        public string hint;
        public int limit = 256, benchmark, targetLines;
        public MazeCase[] cases;
    }

    // パズル画面の動作モード（編集中・お手本再生・実行中・一時停止・失敗・クリア）
    public enum Mode { Edit, Demo, DemoEnd, Run, Paused, Failed, Cleared }

    // 1ステージのプレイ状態（入力コード・現在のケース・検証結果）を保持するセッション
    public sealed class StageSession
    {
        private readonly PuzzleProgram reference;
        private readonly Maze[] boards;
        private readonly IReadOnlyList<Cell>[] routes;
        private readonly bool[] observed;
        private PuzzleProgram submission;
        public MazeCase[] Cases { get; }
        public PuzzleStage Stage { get; }
        public string Source { get; set; }
        public int CaseIndex { get; private set; }
        public int Passed { get; private set; }
        public Mode Mode { get; private set; }
        public RouteAttempt Attempt { get; private set; }
        public bool ShowingReference { get; private set; }
        public SyntaxError Error { get; private set; }
        public bool FastForward { get; set; }
        public int Score => submission?.LineScore ?? 0;
        public Maze Board => boards[CaseIndex];
        public IReadOnlyList<Cell> ReferenceRoute(int index) => routes[index];
        public int TargetMoves => Mathf.Max(0, routes[CaseIndex].Count - 1);
        public int CurrentMoves => Attempt != null ? Mathf.Max(0, Attempt.Trail.Count - 1) : 0;
        public int ActiveLine => Error?.Line ?? (Attempt != null ? Attempt.Last.Line : 0);

        // ステージの全ケースを構築し、お手本コードの正解経路を事前に計算しておく
        public StageSession(PuzzleStage stage)
        {
            Stage = stage;
            Source = stage.initialCode ?? "";
            // 公開ケースが常に前半に並ぶよう並び替える（LINQ: OrderByDescending）
            Cases = stage.cases.OrderByDescending(c => c.isPublic).ToArray();
            reference = PuzzleCompiler.Compile(stage.referenceCode);
            // 各ケースから盤面と正解経路をまとめて生成する（LINQ: Select で各要素を変換）
            boards = Cases.Select(c => c.Build()).ToArray();
            routes = boards.Select(board => RouteAttempt.Reference(board, reference, stage.limit)).ToArray();
            observed = new bool[Cases.Length];
        }

        // 指定した公開ケースを表示する（初回または replay 指定時はお手本デモを再生）
        public void ViewPublic(int index, bool replay = false)
        {
            if (index < 0 || index >= Cases.Length || !Cases[index].isPublic) return;
            CaseIndex = index;
            Passed = 0;
            Error = null;
            bool play = replay || !observed[index];
            ShowingReference = play;
            observed[index] = true;
            Attempt = play ? new RouteAttempt(Board, reference, Stage.limit) : null;
            Mode = play ? Mode.Demo : Mode.Edit;
        }

        // 入力コードをコンパイルし、CASE 1 から順に検証を開始する
        public void Run()
        {
            ShowingReference = false;
            CaseIndex = 0;
            Passed = 0;
            Attempt = null;
            Error = null;
            try { submission = PuzzleCompiler.Compile(Source); }
            catch (SyntaxError error) { Error = error; Mode = Mode.Failed; return; }
            StartCase();
        }

        // 実行開始または一時停止からの再開（実行中は早送りフラグのみ切替）
        public void StartOrResume(bool fastForward)
        {
            FastForward = fastForward;
            if (Mode == Mode.Paused) { Mode = Mode.Run; return; }
            if (Mode == Mode.Run) return;
            Run();
        }

        // 実行中であれば一時停止する
        public void Pause()
        {
            if (Mode == Mode.Run) Mode = Mode.Paused;
        }

        private void StartCase()
        {
            Attempt = new RouteAttempt(Board, submission, Stage.limit, routes[CaseIndex]);
            Mode = Mode.Run;
        }

        // 実行を停止して編集モードへ戻る（resetView が true なら盤面表示もリセット）
        public void Stop(bool resetView = false)
        {
            Mode = Mode.Edit;
            Error = null;
            if (!resetView) return;
            Passed = 0;
            if (!Cases[CaseIndex].isPublic) CaseIndex = 0;
            ShowingReference = true;
            Attempt = null;
        }

        // デモまたは検証を1ステップ進め、ケース通過・失敗・全クリを判定する
        public void Advance()
        {
            if (Mode != Mode.Demo && Mode != Mode.Run) return;
            if (Mode == Mode.Run && Attempt.Result == Outcome.Passed) { CaseIndex++; StartCase(); return; }
            Attempt.Advance();
            if (Attempt.Result == Outcome.Running) return;
            if (Mode == Mode.Demo) Mode = Mode.DemoEnd;
            else if (Attempt.Result != Outcome.Passed) Mode = Mode.Failed;
            else if (++Passed == Cases.Length) Mode = Mode.Cleared;
        }
    }
}
