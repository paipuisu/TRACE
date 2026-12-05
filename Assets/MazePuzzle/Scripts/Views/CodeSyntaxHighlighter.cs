using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace MazePuzzle
{
    // コードエディタの構文ハイライト（コメント・if/else・対応括弧）の状態管理と頂点色反映を行うヘルパー
    internal sealed class CodeSyntaxHighlighter
    {
        private static readonly Regex SourceSyntax = new Regex(EditSnapshot.LineCommentMarker + @"[^\r\n]*|\b(?:if|else)\b");

        private string braceSource;
        private int braceCaret = -1;
        private (int first, int second) matchingBraces = (-1, -1);
        private bool showSyntaxColors;

        // 無効化時にキャッシュを初期化し、必要であれば頂点色の再描画を要求する
        internal bool Reset()
        {
            bool needsRedraw = showSyntaxColors || matchingBraces.first >= 0;
            showSyntaxColors = false;
            braceSource = null;
            braceCaret = -1;
            matchingBraces = (-1, -1);
            return needsRedraw;
        }

        // キャレット位置や編集状態の変化に応じて対応括弧を再計算し、再描画が必要なら true を返す
        internal bool UpdateState(TMP_InputField source, bool colorSyntax)
        {
            string text = source.text;
            int anchor = source.selectionStringAnchorPosition;
            int focus = source.selectionStringFocusPosition;
            // TMP は入力文字列にキャレット用のゼロ幅スペースを一つ加える。IME 変換中は文字位置がずれる。
            bool pendingComposition = source.textComponent.text.Length != text.Length + 1;
            bool canHighlight = colorSyntax && source.isFocused && source.interactable && !source.readOnly &&
                anchor == focus && !pendingComposition;
            int caret = canHighlight ? Mathf.Clamp(focus, 0, text.Length) : -1;
            if (text == braceSource && caret == braceCaret && colorSyntax == showSyntaxColors) return false;

            var pair = (first: -1, second: -1);
            if (caret >= 0)
            {
                var snapshot = new EditSnapshot(text, caret, caret);
                int first = snapshot.Focus - 1;
                int second = snapshot.MatchingBrace(first);
                if (second < 0)
                {
                    first = snapshot.Focus;
                    second = snapshot.MatchingBrace(first);
                }
                if (second >= 0 && snapshot.Text.Length == text.Length)
                    pair = (Mathf.Min(first, second), Mathf.Max(first, second));
            }

            bool redraw = pair != matchingBraces || colorSyntax != showSyntaxColors ||
                (pair.first >= 0 && text != braceSource);
            braceSource = text;
            braceCaret = caret;
            matchingBraces = pair;
            showSyntaxColors = colorSyntax;
            return redraw;
        }

        // ソースの文字位置を使い、折り返しやキャレット位置に影響しない頂点色を設定する
        internal void ApplyVertexColors(TMP_TextInfo info, TMP_InputField source, bool colorSyntax,
            Color matchingBraceColor, Color conditionKeywordColor, Color commentColor)
        {
            string text = source.text;
            string displayedText = source.textComponent.text;
            if (displayedText.Length != text.Length + 1 || !displayedText.StartsWith(text, StringComparison.Ordinal))
                return;

            bool showPair = colorSyntax && matchingBraces.first >= 0 && text == braceSource && source.isFocused &&
                source.selectionStringAnchorPosition == braceCaret && source.selectionStringFocusPosition == braceCaret;
            Match syntax = SourceSyntax.Match(text);
            if (!showPair && !syntax.Success) return;

            for (int index = 0; index < info.characterCount; index++)
            {
                var glyph = info.characterInfo[index];
                if (!glyph.isVisible) continue;
                while (syntax.Success && glyph.index >= syntax.Index + syntax.Length)
                    syntax = syntax.NextMatch();

                bool isBrace = showPair && (glyph.index == matchingBraces.first || glyph.index == matchingBraces.second);
                bool isSyntax = syntax.Success && glyph.index >= syntax.Index;
                bool isComment = isSyntax && text[syntax.Index] == '/';
                if (!isComment && !isBrace && !(colorSyntax && isSyntax)) continue;

                Color32 color = isComment ? commentColor : isBrace ? matchingBraceColor : conditionKeywordColor;
                var colors = info.meshInfo[glyph.materialReferenceIndex].colors32;
                for (int vertex = glyph.vertexIndex; vertex < glyph.vertexIndex + 4; vertex++)
                {
                    var vertexColor = color;
                    vertexColor.a = (byte)Mathf.Min(color.a, colors[vertex].a);
                    colors[vertex] = vertexColor;
                }
            }
        }
    }
}
