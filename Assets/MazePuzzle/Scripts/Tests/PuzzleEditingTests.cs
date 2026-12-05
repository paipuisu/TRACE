using TMPro;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class PuzzleEditingTests
{
    [Serializable]
    private sealed class SavedSource
    {
        public string stageId = "";
        public string source = "";
    }

    [Serializable]
    private sealed class SaveContents
    {
        public string[] cleared = Array.Empty<string>();
        public string[] readMails = Array.Empty<string>();
        public SavedSource[] sources = Array.Empty<SavedSource>();
    }

    [UnityTest]
    public IEnumerator OrdinaryTypingRefreshesOnlyTheEditorUntilTheModeChanges()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckEditingRefresh();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckEditingRefresh()
    {
        GameFlow.ResetForTest();
        yield return OpenPuzzle();

        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        puzzle.Session.Stop(resetView: true);
        puzzle.Refresh();
        var caseFill = puzzle.caseBarRoot.Find("CASE 01/Fill").GetComponent<Image>();
        var path = puzzle.board.GetComponentsInChildren<LineRenderer>().Single(line => line.positionCount > 1);
        Color caseFillBeforeTyping = caseFill.color;
        Color pathColorBeforeTyping = path.startColor;
        caseFill.color = Color.magenta;
        path.startColor = Color.magenta;

        const string invalidSource = "goStraight\nunknownCommand";
        puzzle.source.text = invalidSource;
        Assert.That(puzzle.Session.Source, Is.EqualTo(invalidSource));
        yield return WaitFor(() => puzzle.editorContent.GetComponentsInChildren<TMP_Text>().Any(label =>
            label.rectTransform.parent == puzzle.editorContent && label.text == "02"), "the second line number");
        Assert.That(caseFill.color, Is.EqualTo(Color.magenta));
        Assert.That(path.startColor, Is.EqualTo(Color.magenta));

        puzzle.runButton.onClick.Invoke();
        Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Failed));
        Assert.That(puzzle.editorStatusRoot.activeSelf, Is.True);
        Assert.That(puzzle.testStatusRoot.activeSelf, Is.True);
        caseFill.color = Color.magenta;
        path.startColor = Color.magenta;

        puzzle.source.text = "goStraight";
        Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Edit));
        Assert.That(puzzle.Session.Error, Is.Null);
        Assert.That(puzzle.editorStatusRoot.activeSelf, Is.False);
        Assert.That(puzzle.testStatusRoot.activeSelf, Is.False);
        Assert.That(caseFill.color, Is.EqualTo(caseFillBeforeTyping));
        Assert.That(path.startColor, Is.EqualTo(pathColorBeforeTyping));
    }

    [UnityTest]
    public IEnumerator KeyboardEditsUpdateTheSessionAndSaveBeforeRunning()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckKeyboardEdits();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckKeyboardEdits()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "save.json");
        try
        {
            GameFlow.ResetForTest(true, path);
            yield return OpenPuzzle();
            var puzzle = Object.FindFirstObjectByType<PuzzleView>();
            puzzle.Session.Stop(resetView: true);
            puzzle.Refresh();

            var field = puzzle.source;
            const string opening = "unknownCommand {";
            field.text = opening + "}";
            field.ActivateInputField();
            yield return WaitFor(() => field.isFocused, "the code editor to take focus");
            field.stringPosition = opening.Length;

            var body = field.textComponent;
            Color32 braceColor = DesignTokens.SkyBlue;
            yield return WaitFor(() => GlyphColor(body, opening.Length - 1)?.Equals(braceColor) == true &&
                GlyphColor(body, opening.Length)?.Equals(braceColor) == true, "the matching braces to be highlighted");
            Assert.That(GlyphColor(body, 0), Is.Not.EqualTo(braceColor));
            Assert.That(field.text, Is.EqualTo(opening + "}"));

            Press(field, KeyCode.Return);
            Press(field, KeyCode.None, '\n');
            const string indented = opening + "\n    \n}";
            Assert.That(field.text, Is.EqualTo(indented));
            Assert.That(field.stringPosition, Is.EqualTo(opening.Length + 5));
            Press(field, KeyCode.Tab);
            Press(field, KeyCode.None, '\t');
            Assert.That(field.text, Is.EqualTo(opening + "\n        \n}"));
            Press(field, KeyCode.Tab, modifiers: EventModifiers.Shift);
            Assert.That(field.text, Is.EqualTo(indented));

            Press(field, KeyCode.G, 'g');
            Press(field, KeyCode.O, 'o');
            const string edited = opening + "\n    go\n}";
            Assert.That(puzzle.Session.Source, Is.EqualTo(edited));
            Press(field, KeyCode.Z, modifiers: EventModifiers.Control);
            Assert.That(field.text, Is.EqualTo(indented));
            Assert.That(puzzle.Session.Source, Is.EqualTo(indented));
            Assert.That(field.stringPosition, Is.EqualTo(opening.Length + 5));
            Press(field, KeyCode.Y, modifiers: EventModifiers.Control);
            Assert.That(field.text, Is.EqualTo(edited));
            Assert.That(puzzle.Session.Source, Is.EqualTo(edited));
            Assert.That(field.stringPosition, Is.EqualTo(opening.Length + 7));
            yield return WaitFor(() => GlyphColor(body, opening.Length - 1)?.Equals(braceColor) == false &&
                GlyphColor(body, edited.Length - 1)?.Equals(braceColor) == false, "the brace highlight to follow the caret");

            Press(field, KeyCode.Return, modifiers: EventModifiers.Control);
            Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Failed));
            Assert.That(field.isFocused, Is.False);
            Assert.That(field.text, Is.EqualTo(edited));
            Assert.That(ReadSource(path), Is.EqualTo(edited));
        }
        finally
        {
            GameFlow.ResetForTest();
            Directory.Delete(folder, recursive: true);
        }
    }

    [UnityTest]
    public IEnumerator SubmitEventInsertsNewlineOnceWithoutLosingEditorFocus()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckSubmitNewline();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckSubmitNewline()
    {
        GameFlow.ResetForTest();
        yield return OpenPuzzle();

        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        var field = puzzle.source;
        field.text = "goStraight";
        field.ActivateInputField();
        yield return WaitFor(() => field.isFocused, "the code editor to take focus");
        field.stringPosition = field.text.Length;

        // 1. PopEvent に Enter が届かず Submit だけが先に来た場合でも、フォーカス維持＋1回だけ改行する
        var submitData = new BaseEventData(EventSystem.current);
        ExecuteEvents.Execute(field.gameObject, submitData, ExecuteEvents.submitHandler);
        Assert.That(submitData.used, Is.True);
        Assert.That(field.isFocused, Is.True);
        Assert.That(field.text, Is.EqualTo("goStraight\n"));

        // 直後に遅れて届いた同じ Enter の PopEvent では二重改行しない
        yield return null;
        Press(field, KeyCode.Return);
        Press(field, KeyCode.None, '\n');
        Assert.That(field.text, Is.EqualTo("goStraight\n"));

        // 2. PopEvent 側で先に Enter 処理した直後の Submit でも二重改行せずフォーカス維持
        yield return null;
        yield return null;
        Press(field, KeyCode.G, 'g');
        Press(field, KeyCode.Return);
        Press(field, KeyCode.None, '\n');
        Assert.That(field.text, Is.EqualTo("goStraight\ng\n"));
        ExecuteEvents.Execute(field.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        Assert.That(field.isFocused, Is.True);
        Assert.That(field.text, Is.EqualTo("goStraight\ng\n"));
    }

    [UnityTest]
    public IEnumerator CommentShortcutUpdatesSelectedLinesAndRestoresTheSelectionOnUndo()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckCommentShortcut();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckCommentShortcut()
    {
        GameFlow.ResetForTest();
        yield return OpenPuzzle();

        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        var field = puzzle.source;
        const string original = "    turnRight\n    // 右折\ngoStraight";
        const string commented = "    // turnRight\n    // // 右折\ngoStraight";
        field.text = original;
        field.ActivateInputField();
        yield return WaitFor(() => field.isFocused, "the code editor to take focus");

        int anchor = original.LastIndexOf('\n') + 1;
        const int focus = 4;
        field.selectionStringAnchorPosition = anchor;
        field.selectionStringFocusPosition = focus;
        Press(field, KeyCode.Slash, modifiers: EventModifiers.Control);
        Press(field, KeyCode.None, '/', EventModifiers.Control);
        Assert.That(field.text, Is.EqualTo(commented));
        Assert.That(puzzle.Session.Source, Is.EqualTo(commented));

        Press(field, KeyCode.Z, modifiers: EventModifiers.Control);
        Assert.That(field.text, Is.EqualTo(original));
        Assert.That(puzzle.Session.Source, Is.EqualTo(original));
        Assert.That(field.selectionStringAnchorPosition, Is.EqualTo(anchor));
        Assert.That(field.selectionStringFocusPosition, Is.EqualTo(focus));

        Press(field, KeyCode.Y, modifiers: EventModifiers.Control);
        Assert.That(field.text, Is.EqualTo(commented));
        Press(field, KeyCode.Slash, '/', EventModifiers.Control);
        Assert.That(field.text, Is.EqualTo(original));
        Assert.That(puzzle.Session.Source, Is.EqualTo(original));
    }

    [UnityTest]
    public IEnumerator JapaneseCommentsKeepCodeFontAndSourceLinesThroughExecution()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckJapaneseComments();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckJapaneseComments()
    {
        GameFlow.ResetForTest();
        yield return OpenPuzzle();

        var puzzle = Object.FindFirstObjectByType<PuzzleView>();
        puzzle.Session.Stop(resetView: true);
        puzzle.Refresh();
        var field = puzzle.source;
        var body = field.textComponent;
        Assert.That(body.font.faceInfo.familyName, Is.EqualTo("CozetteVector"));
        Assert.That(body.fontSize, Is.EqualTo(24f));
        const string failedRow = "goStraight // 右折";
        const string text = "// 右折 if { }\nturnRight\n// 閉じる }\n" + failedRow;
        field.text = text;
        field.ActivateInputField();
        yield return WaitFor(() => field.isFocused, "the code editor to take focus");
        field.stringPosition = text.IndexOf('{') + 1;

        Color32 commentColor = DesignTokens.StageGray;
        yield return WaitFor(() => GlyphColor(body, 0)?.Equals(commentColor) == true &&
            GlyphColor(body, text.IndexOf('{'))?.Equals(commentColor) == true &&
            GlyphColor(body, text.IndexOf('}'))?.Equals(commentColor) == true &&
            GlyphColor(body, text.LastIndexOf('右'))?.Equals(commentColor) == true,
            "both comment styles to use gray and ignore braces");
        int commandIndex = text.IndexOf("turnRight", StringComparison.Ordinal);
        Assert.That(GlyphColor(body, commandIndex), Is.Not.Null.And.Not.EqualTo(commentColor));
        AssertGlyph(body, commandIndex, 't', "CozetteVector", 24f);
        AssertGlyph(body, text.IndexOf('右'), '右', "DotGothic16", 20f);
        AssertGlyph(body, text.IndexOf('折'), '折', "DotGothic16", 20f);

        var lines = body.textInfo.lineInfo;
        Assert.That(body.textInfo.lineCount, Is.EqualTo(4));
        float lineHeight = lines[0].baseline - lines[1].baseline;
        Assert.That(lineHeight, Is.Positive);
        var labels = puzzle.editorContent.GetComponentsInChildren<TMP_Text>()
            .Where(label => label.rectTransform.parent == puzzle.editorContent &&
                label != puzzle.errorLineNumber && label.text is "01" or "02" or "03" or "04")
            .OrderBy(label => label.text).ToArray();
        Assert.That(labels.Length, Is.EqualTo(4));
        for (int index = 1; index < labels.Length; index++)
        {
            Assert.That(lines[index - 1].baseline - lines[index].baseline, Is.EqualTo(lineHeight).Within(0.1f));
            Assert.That(labels[index - 1].rectTransform.anchoredPosition.y -
                labels[index].rectTransform.anchoredPosition.y, Is.EqualTo(lineHeight).Within(0.1f));
        }

        Press(field, KeyCode.Return, modifiers: EventModifiers.Control);
        Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Run));
        Assert.That(puzzle.Session.Score, Is.EqualTo(2));
        yield return WaitFor(() => puzzle.Session.ActiveLine == 2, "the first command on source line two");
        Assert.That(puzzle.Session.Attempt.Machine.Count, Is.EqualTo(1));
        Assert.That(GlyphColor(body, 0), Is.EqualTo(commentColor));
        yield return WaitFor(() => puzzle.Session.Mode == Mode.Failed, "the wall collision on source line four");
        Assert.That(puzzle.Session.Attempt.Result, Is.EqualTo(Outcome.Wall));
        Assert.That(puzzle.Session.Attempt.Machine.Count, Is.EqualTo(2));
        Assert.That(puzzle.Session.Source, Is.EqualTo(text));
        Assert.That(puzzle.errorLineNumber.text, Is.EqualTo("04"));
        Assert.That(puzzle.errorLineCode.text, Is.EqualTo(failedRow));
        Assert.That(puzzle.errorLineCode.font, Is.SameAs(body.font));
        Assert.That(puzzle.errorLineCode.fontSize, Is.EqualTo(body.fontSize));
        puzzle.errorLineCode.ForceMeshUpdate();
        AssertGlyph(puzzle.errorLineCode, 0, 'g', "CozetteVector", 24f);
        AssertGlyph(puzzle.errorLineCode, failedRow.IndexOf('右'), '右', "DotGothic16", 20f);
        AssertGlyph(puzzle.errorLineCode, failedRow.IndexOf('折'), '折', "DotGothic16", 20f);
    }

    private static void AssertGlyph(TMP_Text text, int sourceIndex, char expected, string family, float size)
    {
        var glyph = text.textInfo.characterInfo.Take(text.textInfo.characterCount)
            .Single(character => character.index == sourceIndex);
        Assert.That(glyph.isVisible, Is.True);
        Assert.That(glyph.character, Is.EqualTo(expected));
        Assert.That(glyph.fontAsset.faceInfo.familyName, Is.EqualTo(family));
        Assert.That(glyph.scale * glyph.fontAsset.faceInfo.pointSize, Is.EqualTo(size).Within(0.1f));
    }

    private static void Press(CodeInputField field, KeyCode code, char character = '\0',
        EventModifiers modifiers = EventModifiers.None) => field.ProcessEvent(new Event
        {
            type = EventType.KeyDown,
            keyCode = code,
            character = character,
            modifiers = modifiers
        });

    private static Color32? GlyphColor(TMP_Text text, int sourceIndex)
    {
        var info = text.textInfo;
        for (int i = 0; i < info.characterCount; i++)
        {
            var glyph = info.characterInfo[i];
            if (glyph.index == sourceIndex && glyph.isVisible)
                return info.meshInfo[glyph.materialReferenceIndex].colors32[glyph.vertexIndex];
        }
        return null;
    }

    [UnityTest]
    public IEnumerator LatestSourceSavesAfterIdleOrWhenLeavingTheEditor()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckSourceSaves();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckSourceSaves()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "save.json");
        const string legacyContents = "{\"cleared\":[\"old-stage\"],\"readMails\":[\"mail-01\"]," +
            "\"sources\":[{\"stageId\":\"straight\",\"source\":\"turnLeft\"}]}";
        try
        {
            File.WriteAllText(path, legacyContents);
            GameFlow.ResetForTest(true, path);
            yield return OpenPuzzle();
            var puzzle = Object.FindFirstObjectByType<PuzzleView>();
            Assert.That(puzzle.source.text, Is.EqualTo("turnLeft"));
            Assert.That(GameFlow.ClearedStageCount, Is.EqualTo(1));
            Assert.That(GameFlow.IsStageCleared("old-stage"), Is.True);
            Assert.That(GameFlow.IsMailRead("mail-01"), Is.True);
            Assert.That(GameFlow.IsMailRead("mail-02"), Is.False);

            puzzle.source.text = "turnRight";
            const string latestSource = "goStraight\nturnRight";
            puzzle.source.text = latestSource;
            Assert.That(puzzle.Session.Source, Is.EqualTo(latestSource));
            Assert.That(File.ReadAllText(path), Is.EqualTo(legacyContents));
            yield return WaitFor(() => ReadSource(path) == latestSource, "the latest text to save after typing stops");

            puzzle.source.ActivateInputField();
            yield return WaitFor(() => puzzle.source.isFocused, "the editor to take focus");
            puzzle.source.text = "turnRight";
            Assert.That(ReadSource(path), Is.EqualTo(latestSource));
            EventSystem.current.SetSelectedGameObject(null);
            Assert.That(ReadSource(path), Is.EqualTo("turnRight"));

            Directory.CreateDirectory(path + ".tmp");
            puzzle.source.text = "goStraight";
            LogAssert.Expect(LogType.Warning, new Regex("^セーブデータの保存に失敗しました:"));
            GameFlow.MarkMailRead("mail-02");
            Assert.That(ReadSource(path), Is.EqualTo("turnRight"));
            Directory.Delete(path + ".tmp");

            GameFlow.Select();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "StageSelect", "the stage list");
            var saved = ReadSave(path);
            Assert.That(saved.sources.Single(entry => entry.stageId == "straight").source, Is.EqualTo("goStraight"));
            Assert.That(saved.cleared, Is.EquivalentTo(new[] { "old-stage" }));
            Assert.That(saved.readMails, Is.EquivalentTo(new[] { "mail-01", "mail-02" }));
        }
        finally
        {
            GameFlow.ResetForTest();
            Directory.Delete(folder, recursive: true);
        }
    }

    private static SaveContents ReadSave(string path) => JsonUtility.FromJson<SaveContents>(File.ReadAllText(path));

    private static string ReadSource(string path) => ReadSave(path).sources.Single(entry => entry.stageId == "straight").source;

    private static IEnumerator OpenPuzzle()
    {
        SceneManager.LoadScene("Puzzle");
        yield return null;
        yield return WaitFor(() => Object.FindFirstObjectByType<PuzzleView>()?.Session != null, "the puzzle to start");
    }

    private static IEnumerator WaitFor(Func<bool> condition, string description)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 10.0;
        while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(condition(), Is.True, description);
    }
}
