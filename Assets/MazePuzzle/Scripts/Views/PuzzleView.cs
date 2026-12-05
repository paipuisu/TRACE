using TMPro;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // パズル画面全体の UI（ケースバー・実行ツールバー・ヒント・行番号付きコードエディタ）を更新するビュー
    public sealed class PuzzleView : MonoBehaviour
    {
        public BoardViewport board;

        [Header("Case Bar")]
        public Transform caseBarRoot;
        public CaseButtonView caseButtonTemplate;
        public GameObject caseDivider;
        public TMP_Text stageLabel;

        [Header("Status & Hint")]
        public GameObject testStatusRoot, hintBlockRoot;
        public TMP_Text executionStateText, caseProgressText, hintBodyText;
        public Toggle hintToggle;
        public Image hintIndicator;
        public Sprite hintCollapsedSprite, hintExpandedSprite;

        [Header("Toolbar")]
        public Button runButton, fastForwardButton, pauseButton, stopButton, backButton;
        public Image runIcon, fastForwardIcon, pauseIcon, stopIcon;
        public GameObject runActiveBg, fastForwardActiveBg;

        [Header("Code Editor")]
        public RectTransform codeEditorRect, editorContent;
        public TMP_Text lineNumbersText;
        public Image lineHighlightBar;
        public TMP_Text errorLineNumber, errorLineCode;
        public CodeInputField source;
        public GameObject editorStatusRoot;
        public TMP_Text editorSourceLineText, editorRunModeText;
        public TMP_FontAsset monoFont, jpFont;
        [SerializeField] private Color matchingBraceColor = DesignTokens.SkyBlue;
        [SerializeField] private Color conditionKeywordColor = DesignTokens.Dim;
        [SerializeField] private Color commentColor = DesignTokens.StageGray;

        [Header("Audio")]
        public AudioSource errorAudio;
        public AudioSource testPassAudio;

        public StageSession Session { get; private set; }

        private readonly List<CaseButtonView> caseSlots = new List<CaseButtonView>();
        private readonly List<TMP_Text> lineNumberLabels = new List<TMP_Text>();
        private readonly List<(float offset, float wrappedHeight)> editorLines = new List<(float, float)>();
        private string layoutSource;
        private float layoutWidth;
        private string[] editorRows;
        private Vector2 lineNumberOrigin, highlightOrigin;
        private float highlightHeight;
        private ScrollRect editorScroll;
        private string scrolledSource;
        private int scrolledCaret = -1;
        private readonly CodeSyntaxHighlighter syntaxHighlighter = new CodeSyntaxHighlighter();
        private Mode lastMode;
        private const float LineHeight = 34f;

        private void OnEnable()
        {
            if (source && source.textComponent) source.textComponent.OnPreRenderText += ColorSourceText;
        }

        private void OnDisable()
        {
            if (!source || !source.textComponent) return;
            source.textComponent.OnPreRenderText -= ColorSourceText;
            if (syntaxHighlighter.Reset()) RedrawSourceText();
        }

        // ステージ情報・ヒント・エディタ基準位置・ケースボタンを初期化する
        internal void Initialize(StageSession session, int stageNumber, Action<int> selectCase)
        {
            Session = session;

            var stage = Session.Stage;
            stageLabel.text = $"{stageNumber:00} / {stage.title}";
            hintBodyText.text = stage.hint;
            if (hintToggle)
            {
                hintToggle.onValueChanged.AddListener(UpdateHintIndicator);
                UpdateHintIndicator(hintToggle.isOn);
            }

            editorScroll = codeEditorRect.GetComponent<ScrollRect>();
            lineNumberOrigin = lineNumbersText.rectTransform.anchoredPosition;
            highlightOrigin = lineHighlightBar.rectTransform.anchoredPosition;
            highlightHeight = lineHighlightBar.rectTransform.rect.height;
            lineNumberLabels.Add(lineNumbersText);
            source.SetTextWithoutNotify(NormalizeNewlines(Session.Source));

            BuildCaseButtons(selectCase);
            lastMode = Session.Mode;
            Refresh();
        }

        // テストケース分の番号ボタンを生成し、公開／非公開の境目に区切り線を配置する
        private void BuildCaseButtons(Action<int> selectCase)
        {
            // LINQ: 公開ケース（isPublic == true）の件数を数える
            int publicCount = Session.Cases.Count(c => c.isPublic);
            for (int i = 0; i < Session.Cases.Length; i++)
            {
                int index = i;
                var row = Instantiate(caseButtonTemplate, caseBarRoot);
                row.gameObject.SetActive(true);
                row.name = $"CASE {i + 1:00}";
                row.SetNumber(i + 1);
                row.button.onClick.AddListener(() => selectCase(index));
                caseSlots.Add(row);
            }
            bool hasHidden = publicCount > 0 && publicCount < Session.Cases.Length;
            caseDivider.SetActive(hasHidden);
            if (hasHidden)
            {
                // CaseTemplate の配置順に左右されないよう末尾へ移してから最後の公開ケース直後へ差し込む
                caseDivider.transform.SetAsLastSibling();
                caseDivider.transform.SetSiblingIndex(caseSlots[publicCount - 1].transform.GetSiblingIndex() + 1);
            }
            caseButtonTemplate.gameObject.SetActive(false);
        }

        // OS ごとの改行コード（CRLF / CR）を LF（\n）へ統一する
        internal static string NormalizeNewlines(string text) =>
            (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');

        internal void PlayTestPass()
        {
            if (testPassAudio) testPassAudio.Play();
        }

        // 毎フレーム末尾に改行正規化・括弧強調・行番号の配置・カーソル追従スクロールを更新する
        private void LateUpdate()
        {
            if (Session == null) return;
            NormalizeInputNewlines();
            UpdateEditorColors();
            if (UpdateEditorLines())
            {
                bool failed = Session.Mode == Mode.Failed;
                bool showActiveLine = failed || Session.Mode == Mode.Run || Session.Mode == Mode.Paused || Session.Mode == Mode.Cleared;
                RefreshEditorHighlight(showActiveLine ? Session.ActiveLine : 0, failed);
            }
            UpdateEditorScroll();
        }

        // ペーストなどで紛れ込んだ \r を除去し、選択カーソル位置もずれないよう補正する
        private void NormalizeInputNewlines()
        {
            string value = source.text;
            if (value.IndexOf('\r') < 0) return;
            // ペーストの全文字が入力欄へ反映された後に CRLF を正規化する
            int anchor = Mathf.Clamp(source.selectionStringAnchorPosition, 0, value.Length);
            int focus = Mathf.Clamp(source.selectionStringFocusPosition, 0, value.Length);
            source.SetTextWithoutNotify(NormalizeNewlines(value));
            source.selectionStringAnchorPosition = NormalizeNewlines(value.Substring(0, anchor)).Length;
            source.selectionStringFocusPosition = NormalizeNewlines(value.Substring(0, focus)).Length;
        }

        // セッション状態に合わせてケースバー・ツールバー・ステータス・エディタ・迷路盤面を一括更新する
        public void Refresh()
        {
            var s = Session;
            bool running = s.Mode == Mode.Run;
            bool paused = s.Mode == Mode.Paused;
            bool failed = s.Mode == Mode.Failed;
            bool cleared = s.Mode == Mode.Cleared;
            bool locked = running || paused || cleared;
            bool enteredFailed = lastMode != Mode.Failed && failed;
            lastMode = s.Mode;
            if (enteredFailed && errorAudio) errorAudio.Play();

            RefreshCaseBar(s, locked, failed);
            SetToolbarButton(runButton, runIcon, !cleared);
            SetToolbarButton(fastForwardButton, fastForwardIcon, !cleared);
            SetToolbarButton(pauseButton, pauseIcon, running);
            SetToolbarButton(stopButton, stopIcon, running || paused);
            if (runActiveBg) runActiveBg.SetActive(running && !s.FastForward);
            if (fastForwardActiveBg) fastForwardActiveBg.SetActive(running && s.FastForward);
            RefreshStatusAndHint(s, running, paused, failed, cleared);
            RefreshEditor(s, locked, failed);
            board.Display(s);
        }

        // ツールバーボタンの操作可否とアイコンの不透明度を切り替える
        private static void SetToolbarButton(Button button, Image icon, bool interactable)
        {
            button.interactable = interactable;
            if (!icon) return;
            var color = icon.color;
            color.a = interactable ? 1f : 0.4f;
            icon.color = color;
        }

        // ヒント開閉トグルに合わせて三角形アイコンのスプライトとサイズを切り替える
        private void UpdateHintIndicator(bool expanded)
        {
            if (!hintIndicator) return;
            var sprite = expanded ? hintExpandedSprite : hintCollapsedSprite;
            if (sprite) hintIndicator.sprite = sprite;
            hintIndicator.rectTransform.sizeDelta = expanded ? new Vector2(12f, 10f) : new Vector2(10f, 12f);
        }

        // 各ケースボタンの色（失敗＝赤、通過＝緑、選択中＝白反転、公開／非公開）を更新する
        private void RefreshCaseBar(StageSession s, bool locked, bool failed)
        {
            bool showPassed = locked || failed;
            for (int i = 0; i < caseSlots.Count; i++)
            {
                var row = caseSlots[i];
                bool isPublic = s.Cases[i].isPublic;
                row.button.interactable = !locked && isPublic;

                var (bCol, fCol, tCol) =
                    failed && s.Error == null && i == s.CaseIndex ? (DesignTokens.Line, DesignTokens.ErrorBg, DesignTokens.Red) :
                    showPassed && i < s.Passed ? (DesignTokens.PassGreen, DesignTokens.Bg, DesignTokens.Ink) :
                    i == s.CaseIndex && !(failed && s.Error != null) ? (DesignTokens.Ink, DesignTokens.Ink, DesignTokens.Black) :
                    isPublic ? (DesignTokens.Ink, DesignTokens.Bg, DesignTokens.Ink) :
                    (DesignTokens.Line, DesignTokens.Bg, DesignTokens.Muted);

                row.SetColors(bCol, fCol, tCol);
            }
        }

        // 実行ステータス表示とヒント欄の表示・非表示を切り替える
        private void RefreshStatusAndHint(StageSession s, bool running, bool paused, bool failed, bool cleared)
        {
            bool showStatus = running || paused || failed || cleared;
            testStatusRoot.SetActive(showStatus);
            if (showStatus)
            {
                executionStateText.color = failed ? DesignTokens.Red : cleared ? DesignTokens.PassGreen : DesignTokens.Ink;
                executionStateText.text = failed ? FormatFailure(s) : cleared ? "検証完了" : paused ? "一時停止中" : "実行中";
                caseProgressText.font = failed ? monoFont : jpFont;
                caseProgressText.fontSize = failed ? 24 : 20;
                caseProgressText.text = failed
                    ? $"CASE {s.CaseIndex + 1:00} / {s.Cases.Length:00}  ·  {s.Passed} / {s.Cases.Length} PASS"
                    : $"CASE {s.CaseIndex + 1:00} / {s.Cases.Length:00}  ·  {s.CurrentMoves} / {s.TargetMoves} 手";
            }
            hintBlockRoot.SetActive(!running && !paused && !cleared);
        }

        private static string FormatFailure(StageSession s) =>
            s.Error != null ? $"構文エラー（{s.Error.Message}）" :
            s.Attempt?.Result switch
            {
                Outcome.WrongRoute => $"{s.CurrentMoves}手目で経路不一致",
                Outcome.Wall => $"{s.CurrentMoves}手目で壁に衝突",
                Outcome.Limit => $"実行上限（{s.Stage.limit}）に到達",
                _ => "検証失敗"
            };

        // コードエディタ下部の実行行表示・編集ロック・ハイライトを更新する
        private void RefreshEditor(StageSession s, bool locked, bool failed)
        {
            bool showFooter = locked || failed;
            editorStatusRoot.SetActive(showFooter);

            if (showFooter)
            {
                int line = Mathf.Max(1, s.ActiveLine);
                editorSourceLineText.color = failed ? DesignTokens.Red : DesignTokens.Dim;
                editorSourceLineText.text = failed ? $"停止：{line}行目" : $"実行：{line}行目";
                editorRunModeText.text = failed ? "" : s.FastForward ? "早送り実行" : "通常実行";
            }

            source.interactable = !locked;
            UpdateEditorColors();
            UpdateEditorLines();
            RefreshEditorHighlight(locked || failed ? s.ActiveLine : 0, failed);
        }

        private bool CanColorSource() => Session != null &&
            Session.Mode is not (Mode.Run or Mode.Paused or Mode.Cleared or Mode.Failed);

        private void UpdateEditorColors()
        {
            if (syntaxHighlighter.UpdateState(source, CanColorSource()))
                RedrawSourceText();
        }

        private void RedrawSourceText()
        {
            var body = source.textComponent;
            body.havePropertiesChanged = true;
            body.SetVerticesDirty();
        }

        // ソースの文字位置を使い、折り返しやキャレット位置に影響しない頂点色を設定する。
        private void ColorSourceText(TMP_TextInfo info)
        {
            if (Session == null) return;
            syntaxHighlighter.ApplyVertexColors(info, source, CanColorSource(),
                matchingBraceColor, conditionKeywordColor, commentColor);
        }

        // TextMeshPro の折り返し結果（textInfo）から各ソース行の Y 位置と高さを計算し、行番号とスクロール領域を同期する
        private bool UpdateEditorLines()
        {
            var body = source.textComponent;
            float width = body.rectTransform.rect.width;
            string text = NormalizeNewlines(source.text);
            if (text == layoutSource && Mathf.Approximately(width, layoutWidth)) return false;

            layoutSource = text;
            layoutWidth = width;
            editorRows = text.Split('\n');
            // Unity固有: テキスト変更直後に最新メッシュと行情報（textInfo）を強制再計算させる
            source.ForceLabelUpdate();
            body.ForceMeshUpdate();

            var info = body.textInfo;
            float firstBaseline = info.lineInfo[0].baseline;
            float nextBaseline = firstBaseline;
            int visualIndex = 0;
            int sourceEnd = 0;
            editorLines.Clear();
            foreach (string row in editorRows)
            {
                sourceEnd += row.Length + 1;
                float baseline = nextBaseline;
                float lastBaseline = baseline;
                if (visualIndex < info.lineCount)
                {
                    baseline = info.lineInfo[visualIndex].baseline;
                    // 折り返された続きの見た目行は、元のソース行の行番号とハイライトを共有する
                    while (visualIndex + 1 < info.lineCount &&
                           info.characterInfo[info.lineInfo[visualIndex + 1].firstCharacterIndex].index < sourceEnd)
                        visualIndex++;
                    lastBaseline = info.lineInfo[visualIndex++].baseline;
                    nextBaseline = lastBaseline - LineHeight;
                }
                else
                {
                    nextBaseline -= LineHeight;
                }
                editorLines.Add((baseline - firstBaseline, baseline - lastBaseline));
            }

            float textHeight = firstBaseline - nextBaseline;
            editorContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight + 40f);
            // 外側の ScrollRect が複数行入力欄全体をクリッピングする
            float minInputHeight = Mathf.Max(codeEditorRect.rect.height, 560f);
            ((RectTransform)source.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(textHeight + 120f, minInputHeight));
            errorLineCode.lineSpacing = body.lineSpacing;
            errorLineCode.textWrappingMode = body.textWrappingMode;
            errorLineCode.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            UpdateLineNumberLabels();
            return true;
        }

        // 各ソース行の位置に合わせて行番号ラベルを必要数だけ複製・配置する
        private void UpdateLineNumberLabels()
        {
            // 各ラベルは Inspector 設定の見た目を継承し、本文の行位置に合わせて配置する
            while (lineNumberLabels.Count < editorLines.Count)
                lineNumberLabels.Add(Instantiate(lineNumbersText, editorContent));
            for (int index = 0; index < lineNumberLabels.Count; index++)
            {
                var label = lineNumberLabels[index];
                bool visible = index < editorLines.Count;
                label.gameObject.SetActive(visible);
                if (!visible) continue;
                label.text = $"{index + 1:00}";
                var rect = label.rectTransform;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, highlightHeight);
                rect.anchoredPosition = lineNumberOrigin + Vector2.up * editorLines[index].offset;
            }
        }

        // 入力中のキャレット（カーソル）が画面外へ出たときに自動でスクロール追従させる
        private void UpdateEditorScroll()
        {
            if (!editorScroll || layoutSource == null) return;
            int caret = Mathf.Clamp(source.selectionStringFocusPosition, 0, layoutSource.Length);
            if (!source.isFocused)
            {
                scrolledSource = layoutSource;
                scrolledCaret = caret;
                return;
            }
            if (layoutSource == scrolledSource && caret == scrolledCaret) return;

            scrolledSource = layoutSource;
            scrolledCaret = caret;
            ScrollCaretIntoView(caret);
        }

        private void ScrollCaretIntoView(int caret)
        {
            if (editorLines.Count == 0) return;
            float viewHeight = codeEditorRect.rect.height;
            if (viewHeight <= 0f) return;

            float inputTop = -((RectTransform)source.transform).anchoredPosition.y;
            float caretTop = inputTop + GetCaretLineTop(caret);
            float caretBottom = caretTop + LineHeight;

            float maxScroll = Mathf.Max(0f, editorContent.rect.height - viewHeight);
            float scrollY = Mathf.Clamp(editorContent.anchoredPosition.y, 0f, maxScroll);

            const float topMargin = 20f;
            const float bottomMargin = 15f;

            if (caretTop - topMargin < scrollY)
                scrollY = caretTop - topMargin;
            else if (caretBottom + bottomMargin > scrollY + viewHeight)
                scrollY = caretBottom + bottomMargin - viewHeight;

            scrollY = Mathf.Clamp(scrollY, 0f, maxScroll);
            if (Mathf.Approximately(scrollY, editorContent.anchoredPosition.y)) return;

            var pos = editorContent.anchoredPosition;
            editorContent.anchoredPosition = new Vector2(pos.x, scrollY);
            editorScroll.StopMovement();
        }

        // キャレット文字位置から、先頭行基準の縦オフセットを求める
        private float GetCaretLineTop(int caret)
        {
            var info = source.textComponent.textInfo;
            if (info.lineCount == 0) return 0f;

            int index = 0;
            for (int line = 1; line < info.lineCount; line++)
            {
                if (info.characterInfo[info.lineInfo[line].firstCharacterIndex].index > caret) break;
                index = line;
            }
            return info.lineInfo[0].baseline - info.lineInfo[index].baseline;
        }

        // 実行中またはエラー停止したソース行にハイライト帯を重ねて表示する
        private void RefreshEditorHighlight(int highlight, bool failed)
        {
            bool showHighlight = highlight >= 1 && highlight <= editorLines.Count;
            lineHighlightBar.gameObject.SetActive(showHighlight);
            if (!showHighlight) return;

            lineHighlightBar.color = failed ? DesignTokens.ErrorBg : DesignTokens.ActiveLine;
            lineHighlightBar.transform.SetSiblingIndex(failed ? editorContent.childCount - 1 : 0);
            var row = editorLines[highlight - 1];
            var rect = lineHighlightBar.rectTransform;
            rect.anchoredPosition = highlightOrigin + Vector2.up * row.offset;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, highlightHeight + row.wrappedHeight);
            errorLineNumber.gameObject.SetActive(failed);
            errorLineCode.gameObject.SetActive(failed);
            if (failed)
            {
                errorLineNumber.text = $"{highlight:00}";
                errorLineCode.text = editorRows[highlight - 1];
            }
        }
    }
}
