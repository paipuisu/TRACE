using System;
using System.Collections.Generic;

namespace MazePuzzle
{
    // 1命令を実行した結果の種類
    public enum StepKind { Tested, Turned, Moved, Wall, Limit, Assigned }

    // 1命令実行後のスナップショット（行番号・位置・向き・結果）
    public readonly struct Step
    {
        public readonly int Line;
        public readonly Cell Position;
        public readonly Heading Facing;
        public readonly StepKind Kind;
        internal Step(int line, Cell position, Heading facing, StepKind kind)
        {
            Line = line;
            Position = position;
            Facing = facing;
            Kind = kind;
        }
    }

    // コンパイル済みプログラムを迷路上で1命令ずつ実行する仮想マシン
    public sealed class Machine
    {
        private readonly Maze maze;
        private readonly PuzzleProgram program;
        private readonly int limit;
        // ケース開始時に全スロット 0 で初期化される整数変数領域
        private readonly int[] variables;
        // 実行中に書き換えられた床マーカーのみを保持する領域（ケース開始ごとに初期化）
        private Dictionary<Cell, FloorMark> runtimeFloorMarks;
        private int pc;
        public int Count { get; private set; }
        public Cell Position { get; private set; }
        public Heading Facing { get; private set; }

        public Machine(Maze maze, PuzzleProgram program, int limit)
        {
            this.maze = maze;
            this.program = program;
            this.limit = limit;
            variables = program.VariableCount > 0 ? new int[program.VariableCount] : Array.Empty<int>();
            Position = maze.Start;
            Facing = maze.Facing;
        }

        // 指定した変数名の現在値を取得する（未定義なら 0）
        public int GetVariable(string name) =>
            program.VariableSlots.TryGetValue(name, out int slot) ? variables[slot] : 0;

        // 指定マスの現在の床マーカーを取得する（実行中の書き換えがあればそちらを優先）
        public FloorMark GetFloor(Cell cell) =>
            runtimeFloorMarks != null && runtimeFloorMarks.TryGetValue(cell, out FloorMark mark)
                ? mark
                : maze.GetFloor(cell);

        // 現在の向きから相対方向（左=-1, 前=0, 右=+1）を求める
        private Heading Relative(int turns) => (Heading)(((int)Facing + turns + 4) % 4);

        private int Eval(bool isVar, int value) => isVar ? variables[value] : value;

        private static bool EvaluateCompare(CompareOp op, int left, int right) => op switch
        {
            CompareOp.Eq => left == right,
            CompareOp.Ne => left != right,
            CompareOp.Lt => left < right,
            CompareOp.Le => left <= right,
            CompareOp.Gt => left > right,
            CompareOp.Ge => left >= right,
            _ => false
        };

        // 次の1命令を実行して結果を返す（末尾まで行くと先頭へループする）
        public Step Advance()
        {
            Instruction command;
            while (true)
            {
                if (pc == program.Code.Count) pc = 0;
                command = program.Code[pc];
                if (command.Op != Op.Jump) break;
                pc = command.Target;
            }
            if (Count >= limit) return new Step(command.Line, Position, Facing, StepKind.Limit);
            Count++;
            pc++;
            StepKind kind;
            switch (command.Op)
            {
                case Op.Test:
                    bool wall = !maze.Open(Position, Relative(command.Offset));
                    pc = wall == command.Equal ? command.TrueTarget : command.Target;
                    kind = StepKind.Tested;
                    break;
                case Op.Floor:
                    bool sameFloor = GetFloor(Position) == command.FloorMark;
                    pc = sameFloor == command.Equal ? command.TrueTarget : command.Target;
                    kind = StepKind.Tested;
                    break;
                case Op.SetFloor:
                    if (runtimeFloorMarks == null) runtimeFloorMarks = new Dictionary<Cell, FloorMark>();
                    runtimeFloorMarks[Position] = command.FloorMark;
                    kind = StepKind.Assigned;
                    break;
                case Op.Compare:
                    int left = Eval(command.LeftIsVar, command.LeftValue);
                    int right = Eval(command.RightIsVar, command.RightValue);
                    pc = EvaluateCompare(command.Compare, left, right) ? command.TrueTarget : command.Target;
                    kind = StepKind.Tested;
                    break;
                case Op.Set:
                    int result = Eval(command.LeftIsVar, command.LeftValue);
                    if (command.ArithOp != 0)
                        result = unchecked(result + command.ArithOp * Eval(command.RightIsVar, command.RightValue));
                    variables[command.Target] = result;
                    kind = StepKind.Assigned;
                    break;
                case Op.Forward:
                    kind = StepKind.Wall;
                    if (maze.Open(Position, Facing))
                    {
                        Position = Position.Neighbor(Facing);
                        kind = StepKind.Moved;
                    }
                    break;
                default:
                    Facing = Relative(command.Op == Op.Right ? 1 : -1);
                    kind = StepKind.Turned;
                    break;
            }
            return new Step(command.Line, Position, Facing, kind);
        }
    }

    // 1ケースの検証結果（実行中・通過・経路不一致・壁衝突・上限到達）
    public enum Outcome { Running, Passed, WrongRoute, Wall, Limit }

    // 1つの迷路ケースに対する実行軌跡と合否判定を管理するクラス
    public sealed class RouteAttempt
    {
        private readonly Maze maze;
        private readonly IReadOnlyList<Cell> target;
        private readonly List<Cell> trail;
        public Machine Machine { get; }
        public IReadOnlyList<Cell> Trail => trail;
        public Outcome Result { get; private set; }
        public Step Last { get; private set; }

        // target が null のときはお手本再生（ゴール到達で終了）、指定時は全マスの完全一致を検証する
        public RouteAttempt(Maze maze, PuzzleProgram program, int limit, IReadOnlyList<Cell> target = null)
        {
            this.maze = maze;
            this.target = target;
            Machine = new Machine(maze, program, limit);
            trail = new List<Cell> { maze.Start };
        }

        // 1ステップ進めて、移動時の軌跡記録と合否判定を行う
        public void Advance()
        {
            if (Result != Outcome.Running) return;
            Last = Machine.Advance();
            if (Last.Kind == StepKind.Wall) Result = Outcome.Wall;
            if (Last.Kind == StepKind.Limit) Result = Outcome.Limit;
            if (Last.Kind != StepKind.Moved) return;

            int index = trail.Count;
            trail.Add(Last.Position);
            if (target == null)
            {
                if (Last.Position.Equals(maze.Goal)) Result = Outcome.Passed;
            }
            else if (index >= target.Count || !Last.Position.Equals(target[index])) Result = Outcome.WrongRoute;
            else if (trail.Count == target.Count) Result = Outcome.Passed;
        }

        // お手本コードを最後まで実行し、正解となる移動経路（マス列）を算出する
        public static IReadOnlyList<Cell> Reference(Maze maze, PuzzleProgram program, int limit)
        {
            var replay = new RouteAttempt(maze, program, limit);
            while (replay.Result == Outcome.Running) replay.Advance();
            if (replay.Result != Outcome.Passed)
                throw new InvalidOperationException($"お手本の {replay.Last.Line} 行目で停止: {replay.Result}");
            return replay.Trail;
        }
    }
}
