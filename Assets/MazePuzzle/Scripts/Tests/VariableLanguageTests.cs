using MazePuzzle;
using NUnit.Framework;

public sealed class VariableLanguageTests
{
    [Test]
    public void CommentsPreserveSourceLinesAndConsumeNoInstructions()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(0, 1));
        maze.AddPassage(maze.Start, maze.Goal);
        var program = PuzzleCompiler.Compile("// 日本語 ; {\r\n  // if 難しい }\rgoStraight// 直進 ; turnRight");
        Assert.That(program.LineScore, Is.EqualTo(1));
        var attempt = new RouteAttempt(maze, program, 1);
        attempt.Advance();
        Assert.That(attempt.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(attempt.Last.Line, Is.EqualTo(3));
        Assert.That(attempt.Machine.Count, Is.EqualTo(1));
        Assert.That(Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile("// 右折\n; // 左折")).Message,
            Is.EqualTo("命令を入力してください"));
        Assert.That(Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile("// 説明\ngoStraight\n/")).Line, Is.EqualTo(3));
    }

    [Test]
    public void AlternatingRightLeftAtWallsFollowsFlagAcrossTJunctions()
    {
        // 正面が壁のT字路を2回通る迷路（1回目は右折、2回目は左折）
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(2, 4));
        maze.AddPassage(new Cell(0, 0), new Cell(0, 2)); // 最初の直進（(0,2) が正面壁のT字）
        maze.AddPassage(new Cell(-1, 2), new Cell(2, 2)); // (0,2) の左右どちらも空き、(2,2) も正面壁のT字
        maze.AddPassage(new Cell(2, 1), new Cell(2, 4)); // (2,2) の左(北)と右(南)どちらも空き

        const string verbose = @"
if front == wall {
    if flag == 0 {
        turnRight
        flag = 1
    } else {
        turnLeft
        flag = 0
    }
}
goStraight";

        const string compact = @"
if front == wall {
    if flag == 0 { turnRight } else { turnLeft }
    flag = 1 - flag
}
goStraight";

        var progVerbose = PuzzleCompiler.Compile(verbose);
        var progCompact = PuzzleCompiler.Compile(compact);
        Assert.That(progVerbose.LineScore, Is.EqualTo(7));
        Assert.That(progCompact.LineScore, Is.EqualTo(6));

        var expected = new[]
        {
            new Cell(0, 0), new Cell(0, 1), new Cell(0, 2),
            new Cell(1, 2), new Cell(2, 2),
            new Cell(2, 3), new Cell(2, 4)
        };

        Assert.That(RouteAttempt.Reference(maze, progVerbose, 256), Is.EqualTo(expected));
        Assert.That(RouteAttempt.Reference(maze, progCompact, 256), Is.EqualTo(expected));
    }

    [Test]
    public void CounterAndComparisonOperatorsWorkAndResetPerRun()
    {
        // 2歩進んだら右折する迷路（開けた2x3空間ではなく十字交差のある直線＋右折）
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(2, 2));
        maze.AddPassage(new Cell(0, 0), new Cell(0, 3));
        maze.AddPassage(new Cell(0, 2), new Cell(2, 2));

        const string source = @"
if steps == 2 {
    turnRight
    steps += 1
} else if steps < 2 {
    steps = steps + 1
    goStraight
} else {
    goStraight
}";

        var program = PuzzleCompiler.Compile(source);
        Assert.That(program.LineScore, Is.EqualTo(7));

        var first = new RouteAttempt(maze, program, 256);
        while (first.Result == Outcome.Running) first.Advance();
        Assert.That(first.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(first.Machine.GetVariable("steps"), Is.EqualTo(3));
        Assert.That(first.Trail, Is.EqualTo(new[]
        {
            new Cell(0, 0), new Cell(0, 1), new Cell(0, 2), new Cell(1, 2), new Cell(2, 2)
        }));

        // 別ケース（新規 Machine）では全変数が 0 から始まる
        var second = new RouteAttempt(maze, program, 256);
        Assert.That(second.Machine.GetVariable("steps"), Is.Zero);
        while (second.Result == Outcome.Running) second.Advance();
        Assert.That(second.Result, Is.EqualTo(Outcome.Passed));
    }

    [Test]
    public void ArithmeticCopyNegativeAndAllComparisonOperatorsWork()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(0, 1));
        maze.AddPassage(new Cell(0, 0), new Cell(0, 1));

        const string source = @"
a = -2
a += 5
b = a
b -= 1
c = a - b
if a > b {
    if b >= 2 {
        if c <= 1 {
            if c != 0 {
                if c == 1 {
                    if b < a {
                        goStraight
                    }
                }
            }
        }
    }
}";

        var program = PuzzleCompiler.Compile(source);
        var attempt = new RouteAttempt(maze, program, 64);
        while (attempt.Result == Outcome.Running) attempt.Advance();

        Assert.That(attempt.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(attempt.Machine.GetVariable("a"), Is.EqualTo(3));
        Assert.That(attempt.Machine.GetVariable("b"), Is.EqualTo(2));
        Assert.That(attempt.Machine.GetVariable("c"), Is.EqualTo(1));
        // 5 assignments + 6 comparisons + 1 forward = 12 steps
        Assert.That(attempt.Machine.Count, Is.EqualTo(12));
    }

    [Test]
    public void VariableSyntaxErrorsAreReportedAtCorrectLine()
    {
        AssertSyntaxError("front = 1", 1);
        AssertSyntaxError("if = 1", 1);
        AssertSyntaxError("goStraight = 0", 1);
        AssertSyntaxError("flag = wall", 1);
        AssertSyntaxError("if flag == wall {}", 1);
        AssertSyntaxError("x = 1 + 2 + 3", 1);
        AssertSyntaxError("x += 1 + 2", 1);
        AssertSyntaxError("goStright", 1);
        AssertSyntaxError("x = 1\nif x = 1 { goStraight }", 2);
        AssertSyntaxError("if x < { goStraight }", 1);
    }

    [Test]
    public void FloorConditionsUseCurrentCellAndDefaultToNone()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(1, 1));
        var corner = new Cell(0, 1);
        maze.AddPassage(maze.Start, corner);
        maze.AddPassage(corner, maze.Goal);
        maze.SetFloor(corner, FloorMark.Yellow);
        var program = PuzzleCompiler.Compile(@"
if floor == none { goStraight }
else if floor == yellow && floor != green { turnRight; goStraight }");

        var attempt = new RouteAttempt(maze, program, 7);
        while (attempt.Result == Outcome.Running) attempt.Advance();

        Assert.That(attempt.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(attempt.Trail, Is.EqualTo(new[] { maze.Start, corner, maze.Goal }));
        Assert.That(attempt.Machine.Count, Is.EqualTo(7));
        Assert.That(program.LineScore, Is.EqualTo(6));
        maze.SetFloor(corner, FloorMark.None);
        Assert.That(maze.GetFloor(corner), Is.EqualTo(FloorMark.None));
    }

    [TestCase("front == wall || floor == green && flag == 1", "turnRight", 2)]
    [TestCase("(front == wall || floor == green) && flag == 1", "turnLeft", 3)]
    [TestCase("front != wall && floor == green || flag == 0", "turnRight", 3)]
    public void CompoundConditionsRespectPrecedenceAndShortCircuit(string condition, string turn, int count)
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(1, 0));
        maze.SetFloor(maze.Start, FloorMark.Green);
        var program = PuzzleCompiler.Compile($"if {condition} {{ turnRight }} else {{ turnLeft }}");
        var machine = new Machine(maze, program, count);

        for (int i = 1; i < count; i++) Assert.That(machine.Advance().Kind, Is.EqualTo(StepKind.Tested));
        Assert.That(machine.Advance().Kind, Is.EqualTo(StepKind.Turned));
        Assert.That(machine.Facing, Is.EqualTo(turn == "turnRight" ? Heading.East : Heading.West));
        Assert.That(machine.Advance().Kind, Is.EqualTo(StepKind.Limit));
        Assert.That(machine.Count, Is.EqualTo(count));
        Assert.That(program.LineScore, Is.EqualTo(5));
    }

    [Test]
    public void FloorWordsStillWorkAsIntegerVariables()
    {
        var maze = new Maze(new Cell(0, 0), Heading.North, new Cell(0, 1));
        maze.AddPassage(maze.Start, maze.Goal);
        var program = PuzzleCompiler.Compile("yellow = 1; floor = 1; green = floor; none = green; if floor == 1 && none == yellow { goStraight }");
        Assert.That(RouteAttempt.Reference(maze, program, 7), Is.EqualTo(new[] { maze.Start, maze.Goal }));
    }

    [TestCase("if floor == { goStraight }")]
    [TestCase("if floor < yellow { goStraight }")]
    [TestCase("if front == wall & floor == yellow { goStraight }")]
    [TestCase("if front == wall || { goStraight }")]
    [TestCase("if (front == wall || floor == yellow { goStraight }")]
    public void MalformedFloorAndCompoundConditionsReportSyntaxErrors(string source)
    {
        AssertSyntaxError("// comment\n" + source, 2);
    }

    private static void AssertSyntaxError(string source, int expectedLine)
    {
        var ex = Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile(source), $"エラーになるべきコード: {source}");
        Assert.That(ex.Line, Is.EqualTo(expectedLine), $"行番号が一致しません: {source} ({ex.Message})");
    }
}
