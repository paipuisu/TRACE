using System;
using System.Collections.Generic;
using System.Text;

namespace MazePuzzle
{
    public readonly struct EditSnapshot
    {
        internal const string LineCommentMarker = "//";
        private const string LineCommentPrefix = LineCommentMarker + " ";
        private const int IndentSize = 4;
        private readonly string text;

        public string Text => text ?? string.Empty;
        public int Anchor { get; }
        public int Focus { get; }
        private int Start => Math.Min(Anchor, Focus);
        private int End => Math.Max(Anchor, Focus);

        public EditSnapshot(string text, int anchor, int focus)
        {
            text = text ?? string.Empty;
            anchor = Math.Max(0, Math.Min(anchor, text.Length));
            focus = Math.Max(0, Math.Min(focus, text.Length));
            if (text.IndexOf('\r') >= 0)
            {
                anchor = NormalizedPosition(text, anchor);
                focus = NormalizedPosition(text, focus);
                text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            }

            this.text = text;
            Anchor = anchor;
            Focus = focus;
        }

        public EditSnapshot Indent(bool backward)
        {
            if (Start == End && !backward)
            {
                int column = Column(LineStart(Start), Start);
                return Replace(Start, End, new string(' ', IndentSize - column % IndentSize));
            }

            var result = new StringBuilder(Text.Length);
            int lower = Start;
            int upper = End;
            int firstLine = LineStart(Start);
            int lastLine = LineStart(Start == End ? End : End - 1);
            int cursor = 0;
            for (int line = firstLine; line >= 0 && line <= lastLine; line = NextLine(line))
            {
                result.Append(Text, cursor, line - cursor);
                int removed = backward ? IndentPrefixLength(line) : 0;
                int added = backward ? 0 : IndentSize;
                result.Append(' ', added);
                cursor = line + removed;
                lower += PositionDelta(Start, line, removed, added, Start == End);
                upper += PositionDelta(End, line, removed, added, true);
            }
            result.Append(Text, cursor, Text.Length - cursor);

            return Anchor <= Focus
                ? new EditSnapshot(result.ToString(), lower, upper)
                : new EditSnapshot(result.ToString(), upper, lower);
        }

        public EditSnapshot Newline()
        {
            int line = LineStart(Start);
            int indentationEnd = Math.Min(Start, WhitespaceEnd(line));
            string indentation = Text.Substring(line, indentationEnd - line);
            int lineEnd = LineEnd(line);
            int commentStart = LineCommentStart(line, lineEnd);
            int before = Start;
            if (commentStart >= 0 && commentStart < Start)
            {
                if (Start < lineEnd) return Replace(Start, End, "\n" + indentation);
                before = commentStart;
            }
            while (before > line && IsIndentWhitespace(Text[before - 1])) before--;
            if (before == line || Text[before - 1] != '{')
                return Replace(Start, End, "\n" + indentation);

            string innerLine = "\n" + indentation + new string(' ', IndentSize);
            int after = WhitespaceEnd(End);
            if (after < Text.Length && Text[after] == '}' && !IsInLineComment(after))
                return Replace(Start, after, innerLine + "\n" + indentation, Start + innerLine.Length);

            return Replace(Start, End, innerLine);
        }

        public EditSnapshot ToggleLineComments()
        {
            int firstLine = LineStart(Start);
            int lastLine = LineStart(Start == End ? End : End - 1);
            var positions = new List<int>();
            bool uncomment = true;
            for (int line = firstLine; line >= 0 && line <= lastLine; line = NextLine(line))
            {
                int content = line;
                while (content < Text.Length && Text[content] != '\n' && char.IsWhiteSpace(Text[content])) content++;
                if (content == Text.Length || Text[content] == '\n') continue;

                positions.Add(content);
                uncomment &= HasLineCommentMarker(content);
            }
            if (positions.Count == 0) return this;

            // Adding a prefix to every selected line preserves existing comments when toggled back.
            var result = new StringBuilder(Text.Length);
            int lower = Start;
            int upper = End;
            int cursor = 0;
            foreach (int position in positions)
            {
                result.Append(Text, cursor, position - cursor);
                int removed = 0;
                int added = 0;
                if (uncomment)
                {
                    removed = LineCommentMarker.Length;
                    if (position + removed < Text.Length && Text[position + removed] == ' ') removed++;
                }
                else
                {
                    result.Append(LineCommentPrefix);
                    added = LineCommentPrefix.Length;
                }
                cursor = position + removed;
                lower += PositionDelta(Start, position, removed, added, Start == End);
                upper += PositionDelta(End, position, removed, added, true);
            }
            result.Append(Text, cursor, Text.Length - cursor);
            string updatedText = result.ToString();
            return Anchor <= Focus
                ? new EditSnapshot(updatedText, lower, upper)
                : new EditSnapshot(updatedText, upper, lower);
        }

        public EditSnapshot CloseBrace()
        {
            int line = LineStart(Start);
            if (Start > WhitespaceEnd(line)) return Replace(Start, End, "}");

            int opener = FindPartner(Start - 1, -1, '}', '{');
            if (opener < 0) return Replace(Start, End, "}");

            int openerLine = LineStart(opener);
            int indentationEnd = WhitespaceEnd(openerLine);
            return Replace(line, End, Text.Substring(openerLine, indentationEnd - openerLine) + "}");
        }

        public EditSnapshot BackspaceIndent()
        {
            int line = LineStart(Start);
            if (Start != End || Start == line || Start > WhitespaceEnd(line)) return this;

            int currentColumn = Column(line, Start);
            int targetColumn = (currentColumn - 1) / IndentSize * IndentSize;
            int column = 0;
            int target = line;
            while (column < targetColumn)
            {
                column = AdvanceColumn(Text[target], column);
                target++;
            }
            return Replace(target, Start, string.Empty);
        }

        public int MatchingBrace(int index)
        {
            if (index < 0 || index >= Text.Length || IsInLineComment(index)) return -1;

            switch (Text[index])
            {
                case '{': return FindPartner(index + 1, 1, '{', '}');
                case '}': return FindPartner(index - 1, -1, '}', '{');
                case '(': return FindPartner(index + 1, 1, '(', ')');
                case ')': return FindPartner(index - 1, -1, ')', '(');
                default: return -1;
            }
        }

        private static int NormalizedPosition(string original, int position)
        {
            int normalized = position;
            for (int i = 1; i < position; i++)
                if (original[i - 1] == '\r' && original[i] == '\n') normalized--;
            return normalized;
        }

        private int FindPartner(int start, int step, char nested, char partner)
        {
            int depth = 0;
            int line = -1;
            int lineEnd = -1;
            int commentStart = -1;
            for (int i = start; i >= 0 && i < Text.Length; i += step)
            {
                if (Text[i] != nested && Text[i] != partner) continue;
                if (i < line || i >= lineEnd)
                {
                    line = LineStart(i);
                    lineEnd = LineEnd(line);
                    commentStart = LineCommentStart(line, lineEnd);
                }
                if (commentStart >= 0 && i >= commentStart) continue;
                if (Text[i] == nested) depth++;
                else if (Text[i] == partner && depth-- == 0) return i;
            }
            return -1;
        }

        private bool HasLineCommentMarker(int position) =>
            position + LineCommentMarker.Length <= Text.Length &&
            string.CompareOrdinal(Text, position, LineCommentMarker, 0, LineCommentMarker.Length) == 0;

        private bool IsInLineComment(int position)
        {
            int line = LineStart(position);
            int commentStart = LineCommentStart(line, LineEnd(line));
            return commentStart >= 0 && position >= commentStart;
        }

        private int LineCommentStart(int line, int end) =>
            Text.IndexOf(LineCommentMarker, line, end - line, StringComparison.Ordinal);

        private EditSnapshot Replace(int start, int end, string value, int? caret = null)
        {
            int position = caret ?? (start + value.Length);
            return new EditSnapshot(Text.Remove(start, end - start).Insert(start, value), position, position);
        }

        private int LineStart(int position) => position == 0 ? 0 : Text.LastIndexOf('\n', position - 1) + 1;

        private int LineEnd(int line)
        {
            int newline = Text.IndexOf('\n', line);
            return newline < 0 ? Text.Length : newline;
        }

        private int NextLine(int line)
        {
            int end = LineEnd(line);
            return end < Text.Length ? end + 1 : -1;
        }

        private int WhitespaceEnd(int position)
        {
            while (position < Text.Length && IsIndentWhitespace(Text[position])) position++;
            return position;
        }

        private int IndentPrefixLength(int line)
        {
            int column = 0;
            int end = line;
            while (end < Text.Length && column < IndentSize && IsIndentWhitespace(Text[end]))
            {
                column = AdvanceColumn(Text[end], column);
                end++;
            }
            return end - line;
        }

        private int Column(int line, int position)
        {
            int column = 0;
            for (int i = line; i < position; i++) column = AdvanceColumn(Text[i], column);
            return column;
        }

        private static int AdvanceColumn(char character, int column) =>
            character == '\t' ? column + IndentSize - column % IndentSize : column + 1;

        private static bool IsIndentWhitespace(char character) => character == ' ' || character == '\t';

        private static int PositionDelta(int position, int line, int removed, int added, bool moveAtStart)
        {
            if (position < line || (position == line && !moveAtStart)) return 0;
            return added - Math.Min(position - line, removed);
        }
    }

    public enum EditGroup { Atomic, Typing, Backspace }

    public sealed class CodeEditHistory
    {
        private const float GroupInterval = 0.75f;
        private readonly Stack<Entry> undo = new Stack<Entry>();
        private readonly Stack<Entry> redo = new Stack<Entry>();
        private EditGroup previousGroup;
        private float previousTime;

        public void Record(EditSnapshot before, EditSnapshot after, EditGroup group, float time)
        {
            if (before.Text == after.Text) return;

            bool continuous = undo.Count > 0 && SameTextAndSelection(undo.Peek().After, before);
            if (group != EditGroup.Atomic && group == previousGroup && continuous &&
                before.Anchor == before.Focus && after.Anchor == after.Focus &&
                time >= previousTime && time - previousTime <= GroupInterval)
                before = undo.Pop().Before;

            undo.Push(new Entry(before, after));
            redo.Clear();
            previousGroup = group;
            previousTime = time;
        }

        public bool Undo(EditSnapshot current, out EditSnapshot result)
        {
            BreakGroup();
            result = current;
            if (undo.Count == 0 || undo.Peek().After.Text != current.Text) return false;

            Entry entry = undo.Pop();
            redo.Push(entry);
            result = entry.Before;
            return true;
        }

        public bool Redo(EditSnapshot current, out EditSnapshot result)
        {
            BreakGroup();
            result = current;
            if (redo.Count == 0 || redo.Peek().Before.Text != current.Text) return false;

            Entry entry = redo.Pop();
            undo.Push(entry);
            result = entry.After;
            return true;
        }

        public void BreakGroup() => previousGroup = EditGroup.Atomic;

        private static bool SameTextAndSelection(EditSnapshot left, EditSnapshot right) =>
            left.Anchor == right.Anchor && left.Focus == right.Focus && left.Text == right.Text;

        private readonly struct Entry
        {
            public readonly EditSnapshot Before;
            public readonly EditSnapshot After;

            public Entry(EditSnapshot before, EditSnapshot after)
            {
                Before = before;
                After = after;
            }
        }
    }
}
