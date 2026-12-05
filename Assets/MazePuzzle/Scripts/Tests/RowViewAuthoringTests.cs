using TMPro;
using System;
using System.Collections;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class RowViewAuthoringTests
{
    [Test]
    public void MailRowSetsItsLabelsAfterChildRename()
    {
        WithRenamedRow<MailView, MailRowView>("Mail", view => view.mailRowTemplate, row =>
        {
            row.SetContent("Sender from test", "Subject from test", "09:27", true);
            Assert.That(row.toggle.gameObject, Is.SameAs(row.gameObject));
            Assert.That(LabelValues(row), Is.EquivalentTo(new[] { "Sender from test", "Subject from test", "09:27" }));
        });
    }

    [Test]
    public void StageRowKeepsItsSizeColorAndDecorationAfterChildRename()
    {
        WithRenamedRow<StageSelectView, StageRowView>("StageSelect", view => view.stageRowTemplate, row =>
        {
            row.SetContent(7, "Renamed stage", true, Color.cyan, FontStyles.Underline);
            Assert.That(row.button.gameObject, Is.SameAs(row.gameObject));
            Assert.That(LabelValues(row), Is.EquivalentTo(new[] { "07", "Renamed stage" }));
            Assert.That(((RectTransform)row.transform).rect.size, Is.EqualTo(new Vector2(784f, 39f)));
            var title = row.GetComponentsInChildren<TMP_Text>(true).Single(label => label.text == "Renamed stage");
            Assert.That(title.fontStyle, Is.EqualTo(FontStyles.Underline));
            Assert.That(title.color, Is.EqualTo(Color.cyan));

            row.SetContent(7, "Renamed stage", false, Color.gray, FontStyles.Strikethrough);
            Assert.That(((RectTransform)row.transform).rect.size, Is.EqualTo(new Vector2(784f, 30f)));
            Assert.That(title.fontStyle, Is.EqualTo(FontStyles.Strikethrough));
            Assert.That(row.GetComponentsInChildren<TMP_Text>(true).All(label => label.color == Color.gray), Is.True);
        });
    }

    [UnityTest]
    public IEnumerator StageNumbersAlignWithRenderedTitlesAcrossRowsAndCanvasScales()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckRenderedStageNumbers();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckRenderedStageNumbers()
    {
        GameFlow.ResetForTest(false);
        SceneManager.LoadScene("StageSelect");
        yield return null;
        yield return null;
        var view = Object.FindFirstObjectByType<StageSelectView>();
        Assert.That(view, Is.Not.Null);
        var rows = view.stageListRoot.GetComponentsInChildren<StageRowView>().ToList();
        Assert.That(rows.Count, Is.EqualTo(view.catalog.GetFolderStages(0).Length));

        string[] titles = { "方向転換 A2", "TRACE gj", "右折と分岐" };
        for (int i = rows.Count; i < 12; i++)
        {
            var row = Object.Instantiate(view.stageRowTemplate, view.stageListRoot);
            row.SetContent(i + 1, titles[i % titles.Length], i % 2 == 0, Color.white, FontStyles.Underline);
            rows.Add(row);
        }
        yield return null;
        Canvas.ForceUpdateCanvases();
        AssertRenderedStageAlignment(rows.ToArray());

        var canvas = view.GetComponentInParent<Canvas>();
        canvas.GetComponent<CanvasScaler>().enabled = false;
        canvas.scaleFactor = 0.83f;
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();
        AssertRenderedStageAlignment(rows.ToArray());
    }

    private static void AssertRenderedStageAlignment(StageRowView[] rows)
    {
        var offsets = new float[rows.Length];
        for (int index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            var labels = row.GetComponentsInChildren<TMP_Text>();
            var number = labels.Single(label => label.text == $"{index + 1:00}");
            var title = labels.Single(label => label != number);
            offsets[index] = RenderedCenterInRow(number, row.transform) - RenderedCenterInRow(title, row.transform);
            TestContext.WriteLine($"Stage {number.text}: center offset {offsets[index]:F3}");
            Assert.That(number.rectTransform.anchoredPosition.x, Is.EqualTo(18f));
        }

        float maximumOffset = offsets.Max(offset => Mathf.Abs(offset));
        float drift = offsets[offsets.Length - 1] - offsets[0];
        TestContext.WriteLine($"Maximum center offset {maximumOffset:F3}, first-to-last drift {drift:F3}");
        Assert.That(maximumOffset, Is.LessThan(0.05f), "Row center offset in Canvas reference units");
        Assert.That(Mathf.Abs(drift), Is.LessThan(0.05f), "First-to-last drift in Canvas reference units");
    }

    private static float RenderedCenterInRow(TMP_Text text, Transform row)
    {
        var info = text.textInfo;
        float top = float.NegativeInfinity;
        float bottom = float.PositiveInfinity;
        for (int i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];
            if (!character.isVisible) continue;

            // Only the glyph quad participates in alignment. TMP appends the line decoration separately.
            var vertices = info.meshInfo[character.materialReferenceIndex].vertices;
            bottom = Mathf.Min(bottom, vertices[character.vertexIndex].y);
            top = Mathf.Max(top, vertices[character.vertexIndex + 1].y);
        }
        Assert.That(float.IsInfinity(top), Is.False, text.text);
        return row.InverseTransformPoint(text.rectTransform.TransformPoint(Vector3.up * ((top + bottom) * 0.5f))).y;
    }

    [Test]
    public void ResultRowKeepsItsStatusAndSetsItsCaseTypeAfterChildRename()
    {
        WithRenamedRow<ResultView, ResultRowView>("Result", view => view.resultRowTemplate, row =>
        {
            row.SetCase(4, true);
            Assert.That(LabelValues(row), Is.EquivalentTo(new[] { "04", "公開", "PASS" }));
            row.SetCase(5, false);
            Assert.That(LabelValues(row), Is.EquivalentTo(new[] { "05", "未公開", "PASS" }));
        });
    }

    [Test]
    public void CaseButtonSetsItsNumberAndColorsAfterChildRename()
    {
        WithRenamedRow<PuzzleView, CaseButtonView>("Puzzle", view => view.caseButtonTemplate, row =>
        {
            row.SetNumber(8);
            row.SetColors(Color.red, Color.blue, Color.green);
            Assert.That(row.button.gameObject, Is.SameAs(row.gameObject));
            Assert.That(row.button.targetGraphic.color, Is.EqualTo(Color.red));
            Assert.That(row.GetComponentsInChildren<Image>(true).Single(image => image != row.button.targetGraphic).color,
                Is.EqualTo(Color.blue));
            var label = row.GetComponentInChildren<TMP_Text>(true);
            Assert.That(label.text, Is.EqualTo("8"));
            Assert.That(label.color, Is.EqualTo(Color.green));
        });
    }

    private static string[] LabelValues(Component row) =>
        row.GetComponentsInChildren<TMP_Text>(true).Select(label => label.text).ToArray();

    private static void WithRenamedRow<TView, TRow>(string sceneName, Func<TView, TRow> templateOf, Action<TRow> check)
        where TView : Component where TRow : Component
    {
        var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/{sceneName}.unity");
        try
        {
            var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TView>(true)).Single();
            var template = templateOf(view);
            Assert.That(template, Is.Not.Null);
            var row = Object.Instantiate(template, template.transform.parent);
            foreach (var child in row.GetComponentsInChildren<Transform>(true))
                child.name = "Renamed by author";
            check(row);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
