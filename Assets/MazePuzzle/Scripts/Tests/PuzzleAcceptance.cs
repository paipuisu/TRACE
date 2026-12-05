using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;

public sealed class PuzzleAcceptance
{
    [Test]
    public void StageUnlockUsesTheSuppliedProgress()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog.Unlocked(0, _ => false), Is.True);
        Assert.That(catalog.Unlocked(1, _ => false), Is.False);
        Assert.That(catalog.Unlocked(1, id => id == catalog.stages[0].stageId), Is.True);
        Assert.That(catalog.Unlocked(catalog.stages.Length, _ => true), Is.False);
    }

    private static StageSession Stage(int number)
    {
        var stage = AssetDatabase.LoadAssetAtPath<PuzzleStage>($"Assets/MazePuzzle/Stages/Folder01/Stage{number:00}/Stage{number:00}.asset");
        Assert.That(stage, Is.Not.Null);
        return new StageSession(stage);
    }

    private static void FinishCase(StageSession session)
    {
        for (int i = 0; i <= session.Stage.limit && session.Attempt.Result == Outcome.Running; i++)
            session.Advance();
        Assert.That(session.Attempt.Result, Is.Not.EqualTo(Outcome.Running));
    }

    private static void CheckRoute(StageSession s, int index, Heading heading, int steps, params Cell[] expected)
    {
        Assert.That(s.CaseIndex, Is.EqualTo(index));
        Assert.That(s.Attempt.Machine.Facing, Is.EqualTo(heading));
        Assert.That(s.Attempt.Machine.Count, Is.Zero);
        Assert.That(s.ShowingReference, Is.False);
        FinishCase(s);
        Assert.That(s.Attempt.Trail, Is.EqualTo(expected));
        Assert.That(s.Attempt.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(s.Attempt.Machine.Count, Is.EqualTo(steps));
    }

    [Test]
    public void StraightLineRepeatsOnBothBoards()
    {
        var s = Stage(1);
        Assert.That(s.Source, Is.EqualTo("goStraight"));
        s.Run();
        CheckRoute(s, 0, Heading.North, 3, new Cell(0,0), new Cell(0,1), new Cell(0,2), new Cell(0,3));
        s.Advance();
        CheckRoute(s, 1, Heading.East, 4, new Cell(0,0), new Cell(1,0), new Cell(2,0), new Cell(3,0), new Cell(4,0));
        Assert.That(s.Mode, Is.EqualTo(Mode.Cleared));
        Assert.That(s.Score, Is.EqualTo(1));
    }

    [Test]
    public void RightFirstPassesEveryCase()
    {
        // Hidden (0,2) facing east and public 1 (0,0) facing north show front open, right closed.
        // Hidden (3,2) facing east and public 2 (0,1) facing north show both exits open.
        var s = Stage(2);
        s.Source = "if right != wall { turnRight }\ngoStraight";
        s.Run();
        CheckRoute(s, 0, Heading.North, 9, new Cell(0,0), new Cell(0,1), new Cell(0,2), new Cell(1,2), new Cell(2,2));
        s.Advance();
        CheckRoute(s, 1, Heading.North, 7, new Cell(0,0), new Cell(0,1), new Cell(1,1), new Cell(2,1));
        s.Advance();
        CheckRoute(s, 2, Heading.East, 11, new Cell(0,2), new Cell(1,2), new Cell(2,2), new Cell(3,2), new Cell(3,1), new Cell(3,0));
        Assert.That(s.Mode, Is.EqualTo(Mode.Cleared));
        Assert.That(s.Passed, Is.EqualTo(3));
        Assert.That(s.Score, Is.EqualTo(s.Stage.benchmark).And.EqualTo(3));
    }

    [Test]
    public void FrontFirstStopsOnFirstWrongEdgeEvenThoughBranchRejoinsGoal()
    {
        var s = Stage(2);
        s.Source = "if front == wall {\n    turnRight\n}\ngoStraight";
        s.Run();
        FinishCase(s);
        Assert.That(s.Passed, Is.EqualTo(1));
        s.Advance();
        FinishCase(s);
        Assert.That(s.CaseIndex, Is.EqualTo(1));
        Assert.That(s.Attempt.Result, Is.EqualTo(Outcome.WrongRoute));
        Assert.That(s.Attempt.Machine.Position, Is.EqualTo(new Cell(0,2)));
        Assert.That(s.Attempt.Trail.Skip(1), Is.EqualTo(new[] { new Cell(0,1), new Cell(0,2) }));
        Assert.That(s.Attempt.Last.Line, Is.EqualTo(4));
        s.Run();
        Assert.That(s.CaseIndex, Is.Zero);
        Assert.That(s.Passed, Is.Zero);
        Assert.That(s.Attempt.Machine.Count, Is.Zero);
    }

    [TestCase(3, "if right != wall {\n    turnRight\n}\ngoStraight", 0, Outcome.WrongRoute, 1, 1, 4)]
    [TestCase(4, "if front == wall {\n    turnRight\n}\ngoStraight", 0, Outcome.Wall, 2, 2, 4)]
    [TestCase(5, "goStraight\nturnRight\ngoStraight\nturnRight", 0, Outcome.WrongRoute, 1, 0, 1)]
    [TestCase(6, "if right != wall {\n    turnRight\n}\ngoStraight", 0, Outcome.WrongRoute, 2, 1, 4)]
    [TestCase(7, "if front == wall {\n    if right != wall {\n        turnRight\n    } else {\n        turnLeft\n    }\n}\ngoStraight", 0, Outcome.Wall, 2, 3, 8)]
    [TestCase(8, "if front != wall {\n    goStraight\n} else if right != wall {\n    turnRight\n    goStraight\n} else {\n    turnLeft\n}", 0, Outcome.WrongRoute, 2, 2, 2)]
    [TestCase(9, "if front == wall {\n    if right != wall {\n        turnRight\n    } else {\n        turnLeft\n    }\n}\ngoStraight", 0, Outcome.WrongRoute, 5, 1, 8)]
    [TestCase(10, "if right != wall {\n    count += 1\n    if count == 2 {\n        turnRight\n        count = 0\n    }\n} else if front == wall {\n    turnLeft\n}\ngoStraight", 0, Outcome.WrongRoute, 1, 2, 10)]
    public void MisconceptionStopsAtFirstAuthoredPublicFailure(int stage, string source,
        int failedCase, Outcome reason, int x, int y, int sourceLine)
    {
        var session = Stage(stage);
        session.Source = source;
        session.Run();
        for (int i = 0; i < failedCase; i++)
        {
            FinishCase(session);
            Assert.That(session.Attempt.Result, Is.EqualTo(Outcome.Passed));
            session.Advance();
        }
        FinishCase(session);
        Assert.That(session.CaseIndex, Is.EqualTo(failedCase));
        Assert.That(session.Attempt.Result, Is.EqualTo(reason));
        Assert.That(session.Attempt.Last.Position, Is.EqualTo(new Cell(x, y)));
        Assert.That(session.Attempt.Last.Line, Is.EqualTo(sourceLine));
    }

    [Test]
    public void FailureReasonsAndManualStopPreserveSource()
    {
        var s = Stage(2);
        s.Run();
        FinishCase(s);
        Assert.That(s.Attempt.Result, Is.EqualTo(Outcome.Wall));
        Assert.That(s.Attempt.Last.Position, Is.EqualTo(new Cell(0,2)));
        Assert.That(s.Attempt.Last.Facing, Is.EqualTo(Heading.North));
        Assert.That(s.Attempt.Last.Line, Is.EqualTo(1));
        Assert.That(s.Attempt.Trail.Count, Is.EqualTo(3));
        s.Source = "turnLeft";
        s.Run();
        FinishCase(s);
        Assert.That(s.Attempt.Result, Is.EqualTo(Outcome.Limit));
        Assert.That(s.Attempt.Machine.Count, Is.EqualTo(256));
        s.Source = "turnRight\nif front = wall {}";
        s.Run();
        Assert.That(s.Error.Line, Is.EqualTo(2));
        Assert.That(s.Attempt, Is.Null);
        s.Source = "goStraight";
        s.Run();
        s.Advance();
        s.Stop();
        s.Advance();
        Assert.That(s.Attempt.Machine.Count, Is.EqualTo(1));
        s.Run();
        Assert.That(s.Source, Is.EqualTo("goStraight"));
        Assert.That(s.Attempt.Machine.Count, Is.Zero);
        Assert.That(s.Attempt.Machine.Position, Is.EqualTo(new Cell(0,0)));
    }

    [Test]
    public void PublicDemosPlayOnceAndHiddenDemoIsInaccessible()
    {
        var s = Stage(2);
        s.ViewPublic(0);
        Assert.That(s.Mode, Is.EqualTo(Mode.Demo));
        FinishCase(s);
        Assert.That(s.Mode, Is.EqualTo(Mode.DemoEnd));
        s.ViewPublic(1);
        Assert.That(s.Mode, Is.EqualTo(Mode.Demo));
        s.ViewPublic(0);
        Assert.That(s.Mode, Is.EqualTo(Mode.Edit));
        s.ViewPublic(0, true);
        s.ViewPublic(2, true);
        Assert.That(s.CaseIndex, Is.Zero);
        Assert.That(s.Mode, Is.EqualTo(Mode.Demo));
    }

    [Test]
    public void HiddenCasesDistinguishMemorizedPublicLengths()
    {
        var straight = Stage(1);
        straight.Source = "goStraight;goStraight;goStraight;turnLeft";
        straight.Run();
        FinishCase(straight);
        Assert.That(straight.Passed, Is.EqualTo(1));
        straight.Advance();
        FinishCase(straight);
        Assert.That(straight.Attempt.Result, Is.EqualTo(Outcome.Wall));

        var turn = Stage(2);
        turn.Source = "goStraight\nif right == wall { goStraight }\nturnRight;goStraight;goStraight";
        turn.Run();
        FinishCase(turn);
        turn.Advance();
        FinishCase(turn);
        Assert.That(turn.Passed, Is.EqualTo(2));
        turn.Advance();
        FinishCase(turn);
        Assert.That(turn.Attempt.Last.Position, Is.EqualTo(new Cell(2,2)));
        Assert.That(turn.Attempt.Result, Is.EqualTo(Outcome.Wall));
    }

    [Test]
    public void NestedConditionsSemicolonsAndExactBudget()
    {
        var maze = new Maze(new Cell(0,0), Heading.North, new Cell(0,1));
        maze.AddPassage(maze.Start, maze.Goal);
        var program = PuzzleCompiler.Compile("if right != wall {turnRight}\nelse if left == wall {\nif front != wall {turnLeft;turnRight;goStraight}\n} else {turnRight}");
        Assert.That(program.LineScore, Is.EqualTo(8));
        var run = new RouteAttempt(maze, program, 6);
        for (int i = 0; i < 6; i++) run.Advance();
        Assert.That(run.Result, Is.EqualTo(Outcome.Passed));
        Assert.That(run.Last.Line, Is.EqualTo(3));
        Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile(" \n; "));
        Assert.Throws<SyntaxError>(() => PuzzleCompiler.Compile("turnLeft goStraight"));
    }
}
