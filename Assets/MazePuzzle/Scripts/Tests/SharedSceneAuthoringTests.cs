using System.Collections;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class SharedSceneAuthoringTests
{
    [TestCase("Desktop", "Tab_Desktop", true)]
    [TestCase("StageSelect", "Tab_TRACE", false)]
    [TestCase("Puzzle", "Tab_TRACE", false)]
    [TestCase("Result", "Tab_TRACE", false)]
    [TestCase("Mail", "Tab_Mail", false)]
    public void TaskbarUsesSharedPrefabWithSceneOverrides(string sceneName, string activeTab, bool showQuit)
    {
        string path = $"Assets/Scenes/{sceneName}.unity";
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var taskbar = FindInScene<TaskbarView>(scene);
            Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(taskbar.gameObject),
                Is.EqualTo("Assets/MazePuzzle/Art/UI/Taskbar.prefab"));
            var rect = (RectTransform)taskbar.transform;
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -860f)));
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(1600f, 40f)));
            var active = new[] { taskbar.desktopButton, taskbar.traceButton, taskbar.mailButton, taskbar.archiveButton }
                .Where(tab => tab && tab.transform.Find("ActiveUnderline").gameObject.activeSelf).Single();
            Assert.That(taskbar.archiveButton, Is.Not.Null);
            Assert.That(active.name, Is.EqualTo(activeTab));
            Assert.That(taskbar.quitButton.gameObject.activeSelf, Is.EqualTo(showQuit));
            Assert.That(taskbar.unreadBadgeText.transform.parent.gameObject, Is.EqualTo(taskbar.unreadBadge));
            if (sceneName == "Mail") Assert.That(FindInScene<MailView>(scene).taskbar, Is.SameAs(taskbar));
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static T FindInScene<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

    [UnityTest]
    public IEnumerator AuthoredBoardLinesFollowThemesAndRouteOutcomes()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckBoardLines();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckBoardLines()
    {
        GameFlow.ResetForTest(false);
        SceneManager.LoadScene("Puzzle");
        yield return null;
        yield return null;
        var puzzle = FindInScene<PuzzleView>(SceneManager.GetActiveScene());
        var board = puzzle.board;
        puzzle.GetComponent<PuzzleController>().enabled = false;

        var reference = FindLine(board, "Reference Path", 0.032f, 3);
        var trail = FindLine(board, "Trail", 0.036f, 5);
        var mistake = FindLine(board, "Wrong Step", 0.056f, 6);
        Assert.That(reference.textureMode, Is.EqualTo(LineTextureMode.Tile));
        Assert.That(reference.textureScale, Is.EqualTo(new Vector2(6f, 1f)));

        var stage = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PuzzleStage>("Assets/MazePuzzle/Stages/Folder01/Stage02/Stage02.asset"));
        var alternate = Object.Instantiate(stage.cases[1].layout);
        var theme = Object.Instantiate(alternate.theme);
        var material = new Material(theme.dashedMaterial);
        try
        {
            theme.dashedMaterial = material;
            alternate.theme = theme;
            stage.cases[1] = new MazeCase { isPublic = true, layout = alternate };
            var session = new StageSession(stage);
            session.ViewPublic(0);
            FinishAttempt(session);
            board.Display(session);
            Assert.That(reference.sharedMaterial, Is.SameAs(stage.cases[0].layout.theme.dashedMaterial));
            Assert.That(reference.positionCount, Is.EqualTo(session.ReferenceRoute(0).Count));
            Assert.That(trail.positionCount, Is.Zero);

            session.ViewPublic(1);
            board.Display(session);
            Assert.That(reference.sharedMaterial, Is.SameAs(material));
            session.ViewPublic(0);
            board.Display(session);
            theme.dashedMaterial = null;
            session.ViewPublic(1);
            board.Display(session);
            Assert.That(reference.sharedMaterial, Is.SameAs(trail.sharedMaterial));

            session.Source = "if front == wall { turnRight }\ngoStraight";
            session.Run();
            FinishAttempt(session);
            session.Advance();
            FinishAttempt(session);
            Assert.That(session.Attempt.Result, Is.EqualTo(Outcome.WrongRoute));
            board.Display(session);
            Assert.That(trail.positionCount, Is.EqualTo(session.Attempt.Trail.Count - 1));
            Assert.That(mistake.positionCount, Is.EqualTo(2));
            Assert.That(mistake.GetPosition(0), Is.EqualTo(MazeLayout.Center(session.Attempt.Trail[session.Attempt.Trail.Count - 2])));
            Assert.That(mistake.GetPosition(1), Is.EqualTo(MazeLayout.Center(session.Attempt.Last.Position)));

            session.Source = "goStraight";
            session.Run();
            FinishAttempt(session);
            Assert.That(session.Attempt.Result, Is.EqualTo(Outcome.Wall));
            board.Display(session);
            Assert.That(mistake.positionCount, Is.Zero);
            var wall = board.preview.WallAt(session.Attempt.Last.Position, session.Attempt.Last.Facing, out var index);
            Assert.That(wall.GetColor(index), Is.EqualTo(board.preview.theme.error));

            session.Source = stage.referenceCode;
            session.Run();
            FinishAttempt(session);
            session.Advance();
            FinishAttempt(session);
            session.Advance();
            Assert.That(session.Cases[session.CaseIndex].isPublic, Is.False);
            board.Display(session);
            Assert.That(reference.positionCount, Is.Zero);
            Assert.That(mistake.positionCount, Is.Zero);
            Assert.That(board.GetComponentsInChildren<LineRenderer>(true).Length, Is.EqualTo(3));
        }
        finally
        {
            Object.Destroy(stage);
            Object.Destroy(alternate.gameObject);
            Object.Destroy(theme);
            Object.Destroy(material);
        }
    }

    private static LineRenderer FindLine(BoardViewport board, string name, float width, int sortingOrder)
    {
        var line = board.transform.Find(name).GetComponent<LineRenderer>();
        Assert.That(line.widthMultiplier, Is.EqualTo(width).Within(0.0001f));
        Assert.That(line.sortingOrder, Is.EqualTo(sortingOrder));
        Assert.That(line.numCapVertices, Is.EqualTo(2));
        Assert.That(line.numCornerVertices, Is.EqualTo(2));
        Assert.That(line.useWorldSpace, Is.False);
        return line;
    }

    private static void FinishAttempt(StageSession session)
    {
        for (int step = 0; step < session.Stage.limit && session.Attempt.Result == Outcome.Running; step++)
            session.Advance();
        Assert.That(session.Attempt.Result, Is.Not.EqualTo(Outcome.Running));
    }
}
