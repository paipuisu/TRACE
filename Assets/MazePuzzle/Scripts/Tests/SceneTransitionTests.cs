using System.Collections;
using MazePuzzle;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class SceneTransitionTests
{
    [UnityTest]
    public IEnumerator DeveloperArchiveLoadsOnlySelectedFolderAndKeepsNormalProgressSeparate()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Title.unity");
        yield return new EnterPlayMode();
        yield return CheckDeveloperArchive();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckDeveloperArchive()
    {
        GameFlow.ResetForTest();
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        const string ordinaryCode = "turnRight";
        GameFlow.UpdateSource(new StageSession(catalog.stages[0]), ordinaryCode);
        var title = Object.FindFirstObjectByType<TitleView>();
        yield return WaitForLogin(title);
        title.PressKey(Key.Digit2);
        title.PressKey(Key.Numpad5);
        title.PressKey(Key.Digit3);
        title.PressKey(Key.Backspace);
        Assert.That(title.EnteredCount, Is.EqualTo(2));
        title.PressKey(Key.Digit2);
        title.PressKey(Key.Numpad3);
        yield return WaitForScene("Desktop");
        Assert.That(GameFlow.DeveloperMode, Is.True);

        var desktop = Object.FindFirstObjectByType<DesktopView>();
        desktop.transform.Find("Launch_Archive").GetComponent<Button>().onClick.Invoke();
        var panel = desktop.transform.Find("ArchivePanel");
        Assert.That(panel.gameObject.activeInHierarchy, Is.True);
        const int archiveFolder = 2;
        var folder3Button = panel.Find("FolderNavigation/Folder3").GetComponent<Button>();
        var folder1Button = panel.Find("FolderNavigation/Folder1").GetComponent<Button>();
        var status = panel.Find("Files/Status").GetComponent<TMP_Text>();
        folder3Button.onClick.Invoke();
        panel.Find("Files/LoadAnswers").GetComponent<Button>().onClick.Invoke();
        Assert.That(GameFlow.LoadedAnswerCount(archiveFolder), Is.EqualTo(catalog.GetFolderStages(archiveFolder).Length));
        Assert.That(status.text, Does.StartWith(catalog.GetFolderName(archiveFolder)));
        folder1Button.onClick.Invoke();
        Assert.That(GameFlow.LoadedAnswerCount(0), Is.Zero);
        Assert.That(status.text, Is.Empty);
        var specsButton = panel.Find("FolderNavigation/FolderSpecs").GetComponent<Button>();
        specsButton.onClick.Invoke();
        Assert.That(panel.Find("FolderNavigation/FolderCount").GetComponent<TMP_Text>().text, Is.EqualTo("4件"));
        Assert.That(panel.Find("Files/Breadcrumb").GetComponent<TMP_Text>().text, Is.EqualTo("技術仕様書"));
        Assert.That(panel.Find("Files/ListCount").GetComponent<TMP_Text>().text, Is.EqualTo("6件"));
        Assert.That(panel.Find("Files/SpecFiles").gameObject.activeSelf, Is.True);
        Assert.That(panel.Find("Files/AnswerFile").gameObject.activeSelf, Is.False);
        Assert.That(panel.Find("Files/LoadAnswers").gameObject.activeSelf, Is.False);
        for (int rev = 1; rev <= 6; rev++)
        {
            Assert.That(panel.Find($"Files/SpecFiles/SpecFile{rev}/OpenPDF"), Is.Not.Null);
            Assert.That(System.IO.File.Exists(MailAttachmentLauncher.ResolvePath($"TRACE_SPEC_Rev{rev}.0.pdf")), Is.True);
        }
        folder3Button.onClick.Invoke();
        Assert.That(panel.Find("Files/SpecFiles").gameObject.activeSelf, Is.False);
        Assert.That(panel.Find("Files/AnswerFile").gameObject.activeSelf, Is.True);
        Assert.That(panel.Find("Files/ListCount").GetComponent<TMP_Text>().text, Is.EqualTo("1件"));
        Assert.That(status.text, Does.StartWith(catalog.GetFolderName(archiveFolder)));

        GameFlow.Open(catalog, catalog.GlobalStageIndex(archiveFolder, 0));
        yield return WaitForScene("Puzzle");
        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        Assert.That(puzzle.source.text, Is.EqualTo(GameFlow.Current.Stage.referenceCode));
        GameFlow.RecordStageClear(GameFlow.Current.Stage.stageId);
        Assert.That(GameFlow.ClearedStageCount, Is.EqualTo(1));
        puzzle.source.text = "turnLeft";

        GameFlow.Open(catalog, 0);
        yield return WaitForScene("Puzzle");
        Assert.That(GameFlow.Current.Source, Is.EqualTo(ordinaryCode));
        var puzzleTaskbar = Object.FindFirstObjectByType<TaskbarView>();
        Assert.That(puzzleTaskbar.archiveButton.gameObject.activeSelf, Is.True);
        Assert.That(puzzleTaskbar.archiveButton.transition, Is.EqualTo(Selectable.Transition.ColorTint));
        Assert.That(puzzleTaskbar.archiveButton.colors, Is.EqualTo(puzzleTaskbar.mailButton.colors));
        puzzleTaskbar.archiveButton.onClick.Invoke();
        yield return WaitForScene("Desktop");
        var reopenedDesktop = Object.FindFirstObjectByType<DesktopView>();
        Assert.That(reopenedDesktop.transform.Find("ArchivePanel").gameObject.activeInHierarchy, Is.True);
        var desktopTaskbar = Object.FindFirstObjectByType<TaskbarView>();
        Assert.That(desktopTaskbar.archiveButton.transform.Find("ActiveUnderline").gameObject.activeSelf, Is.True);
        Assert.That(desktopTaskbar.desktopButton.transform.Find("ActiveUnderline").gameObject.activeSelf, Is.False);

        GameFlow.Title();
        yield return WaitForScene("Title");
        title = Object.FindFirstObjectByType<TitleView>();
        yield return WaitForLogin(title);
        for (int i = 0; i < 4; i++) title.PressKey();
        yield return WaitForScene("Desktop");
        Assert.That(GameFlow.DeveloperMode, Is.False);
        Assert.That(GameFlow.LoadedAnswerCount(archiveFolder), Is.Zero);
        Assert.That(GameFlow.ClearedStageCount, Is.Zero);
        Assert.That(Object.FindFirstObjectByType<DesktopView>().transform.Find("Launch_Archive").gameObject.activeSelf, Is.False);
        Assert.That(Object.FindFirstObjectByType<TaskbarView>().archiveButton.gameObject.activeSelf, Is.False);
        GameFlow.Open(catalog, 0);
        yield return WaitForScene("Puzzle");
        Assert.That(GameFlow.Current.Source, Is.EqualTo(ordinaryCode));
        Assert.That(Object.FindFirstObjectByType<TaskbarView>().archiveButton.gameObject.activeSelf, Is.False);
    }

    private static IEnumerator WaitForLogin(TitleView title)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 8.0;
        while (!title.ReadyForInput && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(title.ReadyForInput, Is.True);
    }

    [UnityTest]
    public IEnumerator OpticalSensorFolderOpensAfterTheBasicUnitAndRunsFirstMode()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckOpticalSensorFolder();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckOpticalSensorFolder()
    {
        GameFlow.ResetForTest();
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog.FolderUnlocked(1, GameFlow.IsStageCleared), Is.False);
        foreach (var stage in catalog.GetFolderStages(0))
            GameFlow.RecordStageClear(stage.stageId);
        GameFlow.Select();
        yield return WaitForScene("StageSelect");
        var select = Object.FindFirstObjectByType<StageSelectView>();
        Assert.That(select.FolderRows[1].toggle.interactable, Is.True);
        select.FolderRows[1].toggle.isOn = true;
        Assert.That(select.StageButtons.Count, Is.EqualTo(catalog.GetFolderStages(1).Length));
        Assert.That(select.StageButtons[0].interactable, Is.True);
        Assert.That(select.StageButtons[1].interactable, Is.False);
        select.StageButtons[0].onClick.Invoke();
        yield return WaitForScene("Puzzle");
        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        var first = catalog.GetFolderStages(1)[0];
        Assert.That(puzzle.Session.Stage, Is.SameAs(first));
        puzzle.source.text = first.referenceCode;
        puzzle.fastForwardButton.onClick.Invoke();
        double deadline = Time.realtimeSinceStartupAsDouble + 60.0;
        while (puzzle.Session.Mode == Mode.Run && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Cleared));
        Assert.That(GameFlow.IsStageCleared(first.stageId), Is.True);
        GameFlow.Mail();
        yield return WaitForScene("Mail");
        GameFlow.OpenTrace();
        yield return WaitForScene("Result");
        Assert.That(GameFlow.Current.Stage, Is.SameAs(first));
    }

    [UnityTest]
    public IEnumerator CompetingNavigationLeavesTheAcceptedSceneAndSessionIntact()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckCompetingNavigation();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckCompetingNavigation()
    {
        GameFlow.ResetForTest();
        var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/MazePuzzle/Stages/Catalog.asset");
        Assert.That(catalog, Is.Not.Null);
        GameFlow.RecordStageClear(catalog.stages[0].stageId);

        var cursor = Object.FindFirstObjectByType<GameCursor>();
        if (cursor) cursor.enabled = false;

        int oldDesktop = SceneManager.GetActiveScene().handle;
        GameFlow.Desktop();
        Assert.That(SceneTransitionController.IsLoading, Is.True);
        yield return WaitForScene("Desktop");
        Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(oldDesktop));

        GameFlow.Open(catalog, 0);
        Assert.That(SceneTransitionController.IsLoading, Is.True);
        var acceptedSession = GameFlow.Current;
        Assert.That(acceptedSession.Stage, Is.SameAs(catalog.stages[0]));
        var initialMode = acceptedSession.Mode;

        GameFlow.Open(catalog, 1);
        GameFlow.Select();
        GameFlow.Mail();
        Assert.That(GameFlow.Current, Is.SameAs(acceptedSession));
        Assert.That(GameFlow.LastTraceScene, Is.EqualTo("Puzzle"));
        Assert.That(acceptedSession.Mode, Is.EqualTo(initialMode));
        yield return WaitForScene("Puzzle");
        Assert.That(Object.FindFirstObjectByType<PuzzleView>().Session, Is.SameAs(acceptedSession));

        acceptedSession.Run();
        Assert.That(acceptedSession.Mode, Is.EqualTo(Mode.Run));
        GameFlow.Title();
        GameFlow.Desktop();
        Assert.That(acceptedSession.Mode, Is.EqualTo(Mode.Run), "A refused Desktop request must not stop the run.");
        yield return WaitForScene("Title");

        GameFlow.OpenTrace();
        yield return WaitForScene("Puzzle");
        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        Assert.That(puzzle.Session, Is.SameAs(acceptedSession));
        acceptedSession.Source = "invalidInstruction";
        acceptedSession.Run();
        Assert.That(acceptedSession.Mode, Is.EqualTo(Mode.Failed));
        puzzle.backButton.onClick.Invoke();
        Assert.That(acceptedSession.Mode, Is.EqualTo(Mode.Edit), "An accepted Puzzle back request resets the session.");
        Assert.That(GameFlow.LastTraceScene, Is.EqualTo("StageSelect"));
        yield return WaitForScene("StageSelect");
    }

    private static IEnumerator WaitForScene(string name, double timeout = 10.0)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + timeout;
        while ((SceneTransitionController.IsLoading || SceneManager.GetActiveScene().name != name) &&
               Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(SceneTransitionController.IsLoading, Is.False, $"Loading {name}");
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
        yield return null;
    }
}
