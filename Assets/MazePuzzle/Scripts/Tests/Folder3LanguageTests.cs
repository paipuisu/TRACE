using MazePuzzle;
using NUnit.Framework;

public sealed class Folder3LanguageTests
{
    [Test]
    public void FloorWriteReadEraseAndResetPerAttempt()
    {
        // 通過したマスへ黄色・緑・消去を書き込み、再訪時に読み取れることを確認する
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(1, 0));
        maze.AddPassage(new Cell(0, 0), new Cell(0, 1));
        maze.AddPassage(new Cell(0, 0), new Cell(1, 0));
        maze.SetFloor(new Cell(0, 1), FloorMark.Green);

        const string source = @"
if floor == none {
    floor = yellow
    goStraight
} else if floor == green {
    floor = none
    turnLeft
    turnLeft
    goStraight
} else if floor == yellow {
    floor = green
    turnLeft
    goStraight
}";

        var program = PuzzleCompiler.Compile(source);
        Assert.That(program.LineScore, Is.EqualTo(12));

        var first = new RouteAttempt(maze, program, 64);
        while (first.Result == Outcome.Running) first.Advance();

        Assert.That(first.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(first.Trail, Is.EqualTo(new[]
        {
            new Cell(0, 0), new Cell(0, 1), new Cell(0, 0), new Cell(1, 0)
        }));
        Assert.That(first.Machine.GetFloor(new Cell(0, 0)), Is.EqualTo(FloorMark.Green));
        Assert.That(first.Machine.GetFloor(new Cell(0, 1)), Is.EqualTo(FloorMark.None));

        // 元の盤面データは変更されず、別実行では初期状態に戻る
        Assert.That(maze.GetFloor(new Cell(0, 0)), Is.EqualTo(FloorMark.None));
        Assert.That(maze.GetFloor(new Cell(0, 1)), Is.EqualTo(FloorMark.Green));

        var second = new RouteAttempt(maze, program, 64);
        Assert.That(second.Machine.GetFloor(new Cell(0, 0)), Is.EqualTo(FloorMark.None));
        Assert.That(second.Machine.GetFloor(new Cell(0, 1)), Is.EqualTo(FloorMark.Green));
        while (second.Result == Outcome.Running) second.Advance();
        Assert.That(second.Result, Is.EqualTo(Outcome.Passed));
    }

    [Test]
    public void FloorMarkingCountsAsOneStepAndPreservesVariables()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(0, 2));
        maze.AddPassage(new Cell(0, 0), new Cell(0, 2));

        const string source = @"
floor = yellow
if floor == yellow {
    goStraight
}";

        var program = PuzzleCompiler.Compile(source);
        Assert.That(program.LineScore, Is.EqualTo(3));

        var attempt = new RouteAttempt(maze, program, 16);
        while (attempt.Result == Outcome.Running) attempt.Advance();

        Assert.That(attempt.Result, Is.EqualTo(Outcome.Passed));
        // 1歩目: SetFloor(1)+Floor(1)+Forward(1)=3, 2歩目: SetFloor(1)+Floor(1)+Forward(1)=3 -> 合計6実行
        Assert.That(attempt.Machine.Count, Is.EqualTo(6));
        Assert.That(attempt.Machine.GetFloor(new Cell(0, 0)), Is.EqualTo(FloorMark.Yellow));
        Assert.That(attempt.Machine.GetFloor(new Cell(0, 1)), Is.EqualTo(FloorMark.Yellow));
        Assert.That(attempt.Machine.GetFloor(new Cell(0, 2)), Is.EqualTo(FloorMark.None));
    }

    [Test]
    public void FloorMarkingWorksAlongsideIntegerVariables()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(1, 0));
        maze.AddPassage(new Cell(0, 0), new Cell(1, 0));

        const string source = @"
if mode == 0 {
    floor = yellow
    mode = 1
} else if floor == yellow {
    turnRight
    goStraight
}";

        var program = PuzzleCompiler.Compile(source);
        Assert.That(program.LineScore, Is.EqualTo(6));

        var attempt = new RouteAttempt(maze, program, 16);
        while (attempt.Result == Outcome.Running) attempt.Advance();

        Assert.That(attempt.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(attempt.Machine.GetVariable("mode"), Is.EqualTo(1));
        Assert.That(attempt.Machine.GetFloor(new Cell(0, 0)), Is.EqualTo(FloorMark.Yellow));
    }

    [TestCase("floor =")]
    [TestCase("floor = yellow turnRight")]
    [TestCase("while front == wall { turnLeft }")]
    public void UnsupportedOrMalformedFloorStatementsReportSyntaxError(string source)
    {
        var ex = Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile("// comment\n" + source), source);
        Assert.That(ex.Line, Is.EqualTo(2), source);
    }
}
