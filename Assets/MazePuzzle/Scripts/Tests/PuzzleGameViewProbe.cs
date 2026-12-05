using TMPro;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class PuzzleGameViewProbe
{
    private static T View<T>() where T : Component => Object.FindFirstObjectByType<T>();

    private static IEnumerator Wait(Func<bool> done, string message, float timeout = 25f)
    {
        float until = Time.realtimeSinceStartup + timeout;
        while (!done() && Time.realtimeSinceStartup < until) yield return null;
        Assert.That(done(), Is.True, message);
        yield return null;
    }

    private static IEnumerator Scene(string name) =>
        Wait(() => !SceneTransitionController.IsLoading && SceneManager.GetActiveScene().name == name,
            $"Scene {name} (actual: {SceneManager.GetActiveScene().name})");

    private static IEnumerator Click(Selectable control)
    {
        Assert.That(control, Is.Not.Null);
        Assert.That(control.isActiveAndEnabled && control.interactable, Is.True, control.name);
        var system = EventSystem.current;
        var rect = (RectTransform)control.transform;
        var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        var pointer = new PointerEventData(system) { position = point, button = PointerEventData.InputButton.Left };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        system.RaycastAll(pointer, hits);
        Assert.That(hits.Count, Is.GreaterThan(0), control.name + " raycast");
        var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        Assert.That(target, Is.EqualTo(control.gameObject), control.name + " hit target");
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        yield return null;
        yield return null;
    }

    private static void AssertToolbarButton(Button button, bool interactable)
    {
        Assert.That(button.interactable, Is.EqualTo(interactable), button.name);
        var icon = button.transform.Find("Icon")?.GetComponent<Graphic>();
        float alpha = icon ? icon.color.a * icon.canvasRenderer.GetAlpha() : button.targetGraphic.canvasRenderer.GetAlpha();
        Assert.That(alpha, Is.EqualTo(interactable ? 1f : 0.4f).Within(0.001f), button.name);
    }

    private static IEnumerator Capture(string name)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();

        // Render any secondary board cameras first so RawImage textures are up-to-date.
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (cam.targetTexture != null) cam.Render();
        }

        var camera = Camera.main;
        Assert.That(camera, Is.Not.Null);
        int width = Screen.width, height = Screen.height;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var originalTarget = camera.targetTexture;
        var originalActive = RenderTexture.active;
        var image = new Texture2D(width, height, TextureFormat.RGBA32, false);

        // URP renders an Overlay canvas to the display. Include it in the off-screen capture.
        void DrawOverlay(ScriptableRenderContext context, Camera renderedCamera)
        {
            if (renderedCamera != camera) return;
            using (var commands = new CommandBuffer())
            {
                commands.SetRenderTarget(target);
                context.ExecuteCommandBuffer(commands);
            }
            context.DrawUIOverlay(camera);
            context.Submit();
        }

        RenderPipelineManager.endCameraRendering += DrawOverlay;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            var pixels = image.GetPixels32();
            Assert.That(pixels.Any(pixel => !pixel.Equals(pixels[0])), Is.True,
                $"画面 {name} が単色です。UI の描画を確認してください。");
            File.WriteAllBytes(Path.GetFullPath($"Library/FigmaVerify-{name}.png"), image.EncodeToPNG());
        }
        finally
        {
            RenderPipelineManager.endCameraRendering -= DrawOverlay;
            camera.targetTexture = originalTarget;
            RenderTexture.active = originalActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
        yield return null;
    }

    private static IEnumerator SetCode(PuzzleView v, string text)
    {
        v.source.ActivateInputField();
        v.source.text = text;
        yield return null;
        Assert.That(v.Session.Source, Is.EqualTo(text));
    }

    [UnityTest]
    public IEnumerator AllSevenFigmaScreensPlayFlow()
    {
        GameFlow.ResetForTest(false);
        if (!Application.isPlaying)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        }
        yield return new EnterPlayMode();
        yield return Exercise();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator EditorLineNumbersFollowRenderedCode()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckEditorLineLayout();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckEditorLineLayout()
    {
        GameFlow.ResetForTest(false);
        SceneManager.LoadScene("Puzzle");
        yield return null;
        yield return Wait(() => View<PuzzleView>()?.Session != null, "puzzle editor ready");

        var puzzle = View<PuzzleView>();
        var scroll = puzzle.codeEditorRect.GetComponent<ScrollRect>();
        var body = puzzle.source.textComponent;
        var footer = (RectTransform)puzzle.editorStatusRoot.transform;
        float editingHeight = scroll.viewport.rect.height;
        Assert.That(footer.gameObject.activeSelf, Is.False);
        Assert.That(scroll.verticalScrollbar.size, Is.EqualTo(1f).Within(0.001f));
        string longProgram = string.Join("\n", Enumerable.Repeat("goStraight", 50));
        puzzle.source.text = longProgram;
        yield return null;
        Assert.That(body.text.TrimEnd('\u200B'), Is.EqualTo(longProgram));

        float firstOffset = 0f;
        foreach (var (number, scrollPosition) in new[] { (1, 1f), (25, 0.5f), (50, 0f) })
        {
            scroll.verticalNormalizedPosition = scrollPosition;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var label = LineNumber(puzzle, number);
            var line = number - 1;
            float offset = RenderedGlyphTop(puzzle, label) - RenderedGlyphTop(puzzle, body, line);
            if (number == 1) firstOffset = offset;
            TestContext.WriteLine($"Line {number:00}: glyph offset {offset:F3}, drift {offset - firstOffset:F3}");
            Assert.That(offset, Is.EqualTo(firstOffset).Within(1f), $"Line {number}");
        }

        puzzle.source.ActivateInputField();
        yield return null;
        puzzle.source.MoveTextStart(false);
        yield return null;
        puzzle.source.MoveTextEnd(false);
        yield return null;
        Canvas.ForceUpdateCanvases();
        AssertLastRowVisible(puzzle, 50);
        EventSystem.current.SetSelectedGameObject(null);

        puzzle.source.text = longProgram.Substring(0, longProgram.LastIndexOf('\n') + 1) + "unknownCommand";
        puzzle.Session.Run();
        puzzle.Refresh();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Assert.That(footer.gameObject.activeSelf, Is.True);
        Assert.That(editingHeight - scroll.viewport.rect.height, Is.EqualTo(footer.rect.height).Within(0.01f));
        Assert.That(puzzle.Session.ActiveLine, Is.EqualTo(50));
        scroll.verticalScrollbar.value = 0f;
        yield return null;
        Canvas.ForceUpdateCanvases();
        AssertLastRowVisible(puzzle, 50);
        Assert.That(puzzle.errorLineNumber.canvasRenderer.cull, Is.False);

        puzzle.Session.Stop(resetView: true);
        puzzle.Refresh();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Assert.That(footer.gameObject.activeSelf, Is.False);
        Assert.That(scroll.viewport.rect.height, Is.EqualTo(editingHeight).Within(0.01f));
        scroll.verticalNormalizedPosition = 0f;
        yield return null;
        Canvas.ForceUpdateCanvases();
        AssertLastRowVisible(puzzle, 50);

        string wrapped = new string('x', 120);
        string mixedNewlines = $"goStraight\r\n\r\n{wrapped}\rgoStraight\n";
        string normalized = $"goStraight\n\n{wrapped}\ngoStraight\n";
        puzzle.source.text = mixedNewlines;
        scroll.verticalNormalizedPosition = 1f;
        yield return null;
        Canvas.ForceUpdateCanvases();

        Assert.That(puzzle.Session.Source, Is.EqualTo(normalized));
        Assert.That(body.text.TrimEnd('\u200B'), Is.EqualTo(normalized));
        var info = body.textInfo;
        int followingLineStart = normalized.LastIndexOf("goStraight", StringComparison.Ordinal);
        int followingLine = Array.FindIndex(info.lineInfo, 0, info.lineCount,
            line => info.characterInfo[line.firstCharacterIndex].index == followingLineStart);
        Assert.That(followingLine, Is.GreaterThan(3), "The long third source line should wrap");
        Assert.That(LineNumber(puzzle, 2).text, Is.EqualTo("02"), "Empty line");
        Assert.That(LineNumber(puzzle, 5).text, Is.EqualTo("05"), "Trailing newline");
        Assert.That(puzzle.editorContent.GetComponentsInChildren<TMP_Text>()
            .Count(label => label.rectTransform.parent == puzzle.editorContent && label.fontSize == 20), Is.EqualTo(5));
        float followingOffset = RenderedGlyphTop(puzzle, LineNumber(puzzle, 4)) -
            RenderedGlyphTop(puzzle, body, followingLine);
        Assert.That(followingOffset, Is.EqualTo(firstOffset).Within(1f), "Line after a wrap");

        puzzle.Session.Run();
        puzzle.Refresh();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Assert.That(puzzle.Session.ActiveLine, Is.EqualTo(3));
        Assert.That(puzzle.lineHighlightBar.gameObject.activeInHierarchy, Is.True);
        Assert.That(puzzle.errorLineNumber.text, Is.EqualTo("03"));
        Assert.That(puzzle.errorLineCode.textInfo.lineCount, Is.EqualTo(followingLine - 2));
        Assert.That(RenderedGlyphTop(puzzle, puzzle.errorLineCode),
            Is.EqualTo(RenderedGlyphTop(puzzle, body, 2)).Within(1f));
        Assert.That(RenderedGlyphTop(puzzle, puzzle.errorLineNumber),
            Is.EqualTo(RenderedGlyphTop(puzzle, LineNumber(puzzle, 3))).Within(1f));

    }

    private static TMP_Text LineNumber(PuzzleView puzzle, int number) =>
        puzzle.editorContent.GetComponentsInChildren<TMP_Text>().Single(label =>
            label.rectTransform.parent == puzzle.editorContent && label.text == $"{number:00}");

    private static void AssertLastRowVisible(PuzzleView puzzle, int number)
    {
        var body = puzzle.source.textComponent;
        var view = puzzle.codeEditorRect;
        float codeTop = RenderedGlyphTop(puzzle, body, number - 1);
        float viewY = view.InverseTransformPoint(puzzle.editorContent.TransformPoint(Vector3.up * codeTop)).y;
        Assert.That(viewY, Is.InRange(view.rect.yMin + body.fontSize, view.rect.yMax));
        Assert.That(LineNumber(puzzle, number).canvasRenderer.cull, Is.False);
    }

    private static float RenderedGlyphTop(PuzzleView puzzle, TMP_Text text, int row = 0)
    {
        Assert.That(text.canvasRenderer.cull, Is.False, text.name);
        var info = text.textInfo;
        float glyphTop = info.characterInfo.Take(info.characterCount)
            .Where(character => character.isVisible && character.lineNumber == row)
            .Max(character => character.topLeft.y);
        return puzzle.editorContent.InverseTransformPoint(text.rectTransform.TransformPoint(Vector3.up * glyphTop)).y;
    }

    [UnityTest]
    public IEnumerator MailSelectionIsRestoredWithoutReadingOtherMails()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckMailSelection();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckMailSelection()
    {
        GameFlow.ResetForTest(false);
        GameFlow.RecordStageClear("straight");
        GameFlow.Desktop();
        yield return Scene("Desktop");
        yield return Click(View<DesktopView>().mailShortcut);
        yield return Scene("Mail");

        var mail = View<MailView>();
        AssertMailSelection(mail, "mail-02", "TRACE_SPEC_Rev2.0.pdf");
        Assert.That(GameFlow.IsMailRead("mail-01"), Is.False);
        Assert.That(GameFlow.IsMailRead("mail-02"), Is.True);

        var firstMail = mail.inboxListRoot.Find("Mail_mail-01").GetComponent<Toggle>();
        yield return Click(firstMail);
        yield return Click(firstMail);
        AssertMailSelection(mail, "mail-01", "TRACE_SPEC_Rev1.0.pdf");
        Assert.That(GameFlow.IsMailRead("mail-01"), Is.True);
        Assert.That(GameFlow.IsMailRead("mail-02"), Is.True);

        yield return Click(mail.exitButton);
        yield return Scene("Desktop");
        GameFlow.RecordStageClear("right-turn");
        yield return Click(View<DesktopView>().mailShortcut);
        yield return Scene("Mail");

        mail = View<MailView>();
        Assert.That(mail.inboxCountText.text, Is.EqualTo("2件"));
        AssertMailSelection(mail, "mail-01", "TRACE_SPEC_Rev1.0.pdf");
        Assert.That(GameFlow.IsMailRead("mail-01"), Is.True);
        Assert.That(GameFlow.IsMailRead("mail-02"), Is.True);
        Assert.That(GameFlow.UnreadMailCount, Is.Zero);

        yield return Click(mail.inboxListRoot.Find("Mail_mail-02").GetComponent<Toggle>());
        AssertMailSelection(mail, "mail-02", "TRACE_SPEC_Rev2.0.pdf");
        Assert.That(GameFlow.UnreadMailCount, Is.Zero);
    }

    private static void AssertMailSelection(MailView mail, string id, string attachment)
    {
        Assert.That(GameFlow.SelectedMailId, Is.EqualTo(id));
        Assert.That(mail.attachmentFilenameText.text, Is.EqualTo(attachment));
        var group = mail.inboxListRoot.GetComponent<ToggleGroup>();
        Assert.That(group.ActiveToggles().Single().name, Is.EqualTo($"Mail_{id}"));
        foreach (var row in mail.inboxListRoot.GetComponentsInChildren<Toggle>())
            Assert.That(row.graphic.canvasRenderer.GetAlpha(), Is.EqualTo(row.isOn ? 1f : 0f));
    }

    private static IEnumerator Exercise()
    {
        GameFlow.ResetForTest(false);

        // 1. Merged Title -> Windows-style upward slide reveal -> Login
        GameFlow.Title();
        yield return Scene("Title");
        var title = View<TitleView>();
        Assert.That(title.ReadyForInput, Is.False);
        yield return Capture("01_Title");

        yield return Wait(() => title.IsSliding, "title slide start");
        yield return new WaitForSecondsRealtime(0.15f);
        yield return Capture("01b_Title_MidSlide");

        yield return Wait(() => title.ReadyForInput, "login revealed and ready");
        Assert.That(title.titleOverlay.gameObject.activeSelf, Is.False);
        yield return Capture("02_Login_Empty");
        title.PressKey();
        title.PressKey();
        title.PressKey();
        yield return null;
        yield return Capture("03_Login_3Dots");
        title.PressKey();
        yield return null;
        Assert.That(title.welcomePanel.activeSelf, Is.True);
        yield return Capture("03b_Login_Welcome");

        // 2. Desktop (with 1 unread mail)
        yield return Scene("Desktop");
        var desktop = View<DesktopView>();
        Assert.That(desktop.mailUnreadBadge.activeSelf, Is.True);
        yield return Capture("04_Desktop");

        // 3. Open TRACE -> StageSelect
        yield return Click(desktop.traceShortcut);
        yield return Scene("StageSelect");
        var select = View<StageSelectView>();
        Assert.That(select.StageButtons.Count, Is.EqualTo(select.catalog.GetFolderStages(0).Length));
        Assert.That(select.StageButtons[0].interactable, Is.True);
        Assert.That(select.StageButtons[1].interactable, Is.False);
        yield return Capture("05_StageSelect");

        // 4. Open Stage 01 -> Puzzle (initial demo -> fast-forward clear -> Result)
        yield return Click(select.StageButtons[0]);
        yield return Scene("Puzzle");
        var puzzle = View<PuzzleView>();
        yield return Wait(() => puzzle.Session.Mode == Mode.DemoEnd, "stage 01 initial demo");
        yield return Click(puzzle.fastForwardButton);
        yield return Scene("Result");
        var result = View<ResultView>();
        Assert.That(result.playerLineCount.text, Is.EqualTo("01"));
        Assert.That(result.baselineStatusText.text, Is.EqualTo("達成"));
        Assert.That(result.targetLineCount.text, Is.EqualTo("--"));
        Assert.That(result.targetStatusText.text, Is.Empty);
        yield return Capture("06_Result01");

        // Return to StageSelect (Stage 01 cleared, Stage 02 unlocked)
        yield return Click(result.listButton);
        yield return Scene("StageSelect");
        select = View<StageSelectView>();
        Assert.That(select.StageButtons[1].interactable, Is.True);
        yield return Capture("07_StageSelect_Stage02Unlocked");

        // 5. Open Stage 02 -> observe, hint, run, pause, fail (wrong route), clear
        yield return Click(select.StageButtons[1]);
        yield return Scene("Puzzle");
        puzzle = View<PuzzleView>();
        yield return Wait(() => puzzle.Session.Mode == Mode.DemoEnd, "stage 02 demo");
        AssertToolbarButton(puzzle.runButton, true);
        AssertToolbarButton(puzzle.fastForwardButton, true);
        AssertToolbarButton(puzzle.pauseButton, false);
        AssertToolbarButton(puzzle.stopButton, false);
        AssertToolbarButton(puzzle.backButton, true);
        yield return Capture("08_Puzzle_Observe");

        // Hint toggle
        var hintToggle = puzzle.hintBlockRoot.GetComponentInChildren<Toggle>();
        var hintBody = puzzle.hintBlockRoot.transform.Find("HintBodyExpanded").gameObject;
        Assert.That(hintToggle.isOn, Is.False);
        Assert.That(hintBody.activeInHierarchy, Is.False);
        yield return Click(hintToggle);
        Assert.That(hintBody.activeInHierarchy, Is.True);
        yield return Capture("09_Puzzle_HintExpanded");
        yield return Click(hintToggle);
        Assert.That(hintBody.activeInHierarchy, Is.False);
        yield return Click(hintToggle);

        // Run & Pause mid-execution
        yield return SetCode(puzzle, "if front == wall {\n    turnRight\n}\ngoStraight");
        yield return Click(puzzle.runButton);
        yield return Wait(() => puzzle.Session.Attempt != null && puzzle.Session.Attempt.Trail.Count >= 2, "mid run");
        AssertToolbarButton(puzzle.pauseButton, true);
        AssertToolbarButton(puzzle.stopButton, true);
        Assert.That(hintBody.activeInHierarchy, Is.False);
        yield return Capture("10_Puzzle_Running");
        yield return Click(puzzle.pauseButton);
        Assert.That(puzzle.Session.Mode, Is.EqualTo(Mode.Paused));
        AssertToolbarButton(puzzle.pauseButton, false);
        AssertToolbarButton(puzzle.stopButton, true);
        yield return Capture("11_Puzzle_Paused");

        // Resume fast-forward -> WrongRoute fail on Public 2
        yield return Click(puzzle.fastForwardButton);
        yield return Wait(() => puzzle.Session.Mode == Mode.Failed, "wrong route fail");
        Assert.That(puzzle.Session.Attempt.Result, Is.EqualTo(Outcome.WrongRoute));
        Assert.That(hintToggle.isOn, Is.True);
        Assert.That(hintBody.activeInHierarchy, Is.True);
        yield return Click(hintToggle);
        yield return Capture("12_Puzzle_Fail");

        // Fix code and clear Stage 02 (Rev.2.0 is already available).
        string solution = "if right != wall {\n    turnRight\n}\ngoStraight";
        yield return SetCode(puzzle, solution);
        yield return Click(puzzle.fastForwardButton);
        yield return Scene("Result");
        result = View<ResultView>();
        Assert.That(result.playerLineCount.text, Is.EqualTo("03"));
        Assert.That(result.baselineLineCount.text, Is.EqualTo("03"));
        Assert.That(result.baselineStatusText.text, Is.EqualTo("達成"));
        Assert.That(result.targetLineCount.text, Is.EqualTo("--"));
        Assert.That(result.targetStatusText.text, Is.Empty);
        yield return Capture("13_Result02");

        // 6. Switch to Mail via Taskbar -> both released specification revisions.
        yield return Click(View<TaskbarView>().mailButton);
        yield return Scene("Mail");
        var mail = View<MailView>();
        Assert.That(mail.inboxCountText.text, Is.EqualTo("2件 / 1未読"));
        Assert.That(mail.attachmentFilenameText.text, Is.EqualTo("TRACE_SPEC_Rev2.0.pdf"));
        Assert.That(File.Exists(MailAttachmentLauncher.ResolvePath("TRACE_SPEC_Rev2.0.pdf")), Is.True);
        yield return Capture("14_Mail");

        // 7. Exit Mail -> Desktop
        yield return Click(mail.exitButton);
        yield return Scene("Desktop");
    }
}
