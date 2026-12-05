using MazePuzzle;
using NUnit.Framework;

public sealed class CodeEditsTests
{
    [Test]
    public void NormalizesLineEndingsAndMapsDirectionalSelection()
    {
        AssertSnapshot(new EditSnapshot("a\r\nb\rc", 7, 3), "a\nb\nc", 5, 2);
        AssertSnapshot(new EditSnapshot("a\r\n", 2, -3), "a\n", 2, 0);
    }

    [Test]
    public void TabMovesToNextStopAndOutdentRemovesOneLevel()
    {
        AssertSnapshot(new EditSnapshot("  move", 2, 2).Indent(false), "    move", 4, 4);
        AssertSnapshot(new EditSnapshot("\t  move", 3, 3).Indent(true), "  move", 2, 2);
        AssertSnapshot(new EditSnapshot(" move", 1, 1).Indent(true), "move", 0, 0);
    }

    [Test]
    public void IndentPreservesReversedSelectionAndExcludesLineAtEnd()
    {
        var original = new EditSnapshot("move\nturn\nstop", 10, 0);
        EditSnapshot indented = original.Indent(false);
        AssertSnapshot(indented, "    move\n    turn\nstop", 18, 0);
        AssertSnapshot(indented.Indent(true), original.Text, original.Anchor, original.Focus);
        AssertSnapshot(new EditSnapshot("move\n", 5, 5).Indent(true), "move\n", 5, 5);
    }

    [Test]
    public void LineCommentsRoundTripMixedReversedSelectionAndSkipBlankLines()
    {
        const string text = "  goStraight\n\t// turnRight\n \t \nturnLeft";
        const string commentedText = "  // goStraight\n\t// // turnRight\n \t \nturnLeft";
        var original = new EditSnapshot(text, text.IndexOf("turnLeft"), 2);
        EditSnapshot commented = original.ToggleLineComments();
        AssertSnapshot(commented, commentedText, commentedText.IndexOf("turnLeft"), 2);
        AssertSnapshot(commented.ToggleLineComments(), text, original.Anchor, original.Focus);
    }

    [Test]
    public void LineCommentsToggleAtTheCaretAndRemoveOnePrefixFromEachSelectedLine()
    {
        var original = new EditSnapshot("\tgoStraight", 1, 1);
        EditSnapshot commented = original.ToggleLineComments();
        AssertSnapshot(commented, "\t// goStraight", 4, 4);
        AssertSnapshot(commented.ToggleLineComments(), original.Text, original.Anchor, original.Focus);

        const string allComments = "  //goStraight\n\t//  turnRight";
        const string uncommented = "  goStraight\n\t turnRight";
        AssertSnapshot(new EditSnapshot(allComments, 0, allComments.Length).ToggleLineComments(),
            uncommented, 0, uncommented.Length);
        AssertSnapshot(new EditSnapshot("\t \n", 1, 1).ToggleLineComments(), "\t \n", 1, 1);
    }

    [Test]
    public void EnterCopiesIndentationAndSplitsAnEmptyBlock()
    {
        AssertSnapshot(new EditSnapshot("    move", 8, 8).Newline(), "    move\n    ", 13, 13);
        AssertSnapshot(new EditSnapshot("    loop {", 10, 10).Newline(), "    loop {\n        ", 19, 19);
        AssertSnapshot(new EditSnapshot("    loop {  }", 10, 10).Newline(), "    loop {\n        \n    }", 19, 19);
    }

    [Test]
    public void CloseBraceAlignsToInnermostUnclosedOpener()
    {
        const string nested = "loop {\n    if {\n        ";
        AssertSnapshot(new EditSnapshot(nested, nested.Length, nested.Length).CloseBrace(),
            "loop {\n    if {\n    }", 21, 21);
        const string inline = "loop { move";
        AssertSnapshot(new EditSnapshot(inline, inline.Length, inline.Length).CloseBrace(),
            "loop { move}", 12, 12);
    }

    [Test]
    public void SmartNewlineAndCloseBraceIgnoreCommentBraces()
    {
        const string comment = "    // {";
        AssertSnapshot(new EditSnapshot(comment, comment.Length, comment.Length).Newline(),
            comment + "\n    ", comment.Length + 5, comment.Length + 5);

        const string opening = "loop {\n    // } {\n";
        const string indented = opening + "        ";
        AssertSnapshot(new EditSnapshot(indented, indented.Length, indented.Length).CloseBrace(),
            opening + "}", opening.Length + 1, opening.Length + 1);
    }

    [Test]
    public void SmartNewlineUsesTheOpenerBeforeAnInlineCommentOnlyAtTheLineEnd()
    {
        const string opening = "    if (wallAhead) { // 説明";
        AssertSnapshot(new EditSnapshot(opening, opening.Length, opening.Length).Newline(),
            opening + "\n        ", opening.Length + 9, opening.Length + 9);

        int inside = opening.Length - 1;
        AssertSnapshot(new EditSnapshot(opening, inside, inside).Newline(),
            "    if (wallAhead) { // 説\n    明", inside + 5, inside + 5);
    }

    [Test]
    public void SmartBackspaceFollowsIndentStopsAndLeavesOtherEditsToTheInputField()
    {
        AssertSnapshot(new EditSnapshot("      move", 6, 6).BackspaceIndent(), "    move", 4, 4);
        AssertSnapshot(new EditSnapshot("\t    move", 5, 5).BackspaceIndent(), "\tmove", 1, 1);
        AssertSnapshot(new EditSnapshot("    move", 4, 1).BackspaceIndent(), "    move", 4, 1);
        AssertSnapshot(new EditSnapshot("    move", 8, 8).BackspaceIndent(), "    move", 8, 8);
    }

    [Test]
    public void BraceMatchingFindsNestedPairsInBothDirections()
    {
        var snapshot = new EditSnapshot("{ (()) { } } }", 0, 0);
        Assert.That(snapshot.MatchingBrace(0), Is.EqualTo(11));
        Assert.That(snapshot.MatchingBrace(11), Is.EqualTo(0));
        Assert.That(snapshot.MatchingBrace(7), Is.EqualTo(9));
        Assert.That(snapshot.MatchingBrace(2), Is.EqualTo(5));
        Assert.That(snapshot.MatchingBrace(4), Is.EqualTo(3));
        Assert.That(snapshot.MatchingBrace(13), Is.EqualTo(-1));
        Assert.That(snapshot.MatchingBrace(-1), Is.EqualTo(-1));
    }

    [Test]
    public void BraceMatchingOmitsCurlyBracesAndParenthesesAfterCommentMarkers()
    {
        const string text = "{ // }\n    ( // ) {\n    )\n}";
        var snapshot = new EditSnapshot(text, 0, 0);
        Assert.That(snapshot.MatchingBrace(0), Is.EqualTo(text.Length - 1));
        Assert.That(snapshot.MatchingBrace(text.Length - 1), Is.EqualTo(0));
        Assert.That(snapshot.MatchingBrace(text.IndexOf('(')), Is.EqualTo(text.LastIndexOf(')')));
        Assert.That(snapshot.MatchingBrace(text.IndexOf('}')), Is.EqualTo(-1));
        Assert.That(snapshot.MatchingBrace(text.IndexOf(')')), Is.EqualTo(-1));
    }

    [Test]
    public void HistoryCoalescesAdjacentTypingAndBackspaceButKeepsAtomicEdits()
    {
        var history = new CodeEditHistory();
        var empty = new EditSnapshot("", 0, 0);
        var a = new EditSnapshot("a", 1, 1);
        var ab = new EditSnapshot("ab", 2, 2);
        var block = new EditSnapshot("ab\n", 3, 3);
        history.Record(empty, a, EditGroup.Typing, 0f);
        history.Record(a, ab, EditGroup.Typing, 0.2f);
        history.Record(ab, block, EditGroup.Atomic, 0.3f);
        history.Record(block, ab, EditGroup.Backspace, 0.4f);
        history.Record(ab, a, EditGroup.Backspace, 0.5f);

        Assert.That(history.Undo(a, out var current), Is.True);
        AssertSnapshot(current, block.Text, 3, 3);
        Assert.That(history.Undo(current, out current), Is.True);
        AssertSnapshot(current, ab.Text, 2, 2);
        Assert.That(history.Undo(current, out current), Is.True);
        AssertSnapshot(current, empty.Text, 0, 0);
        Assert.That(history.Redo(current, out current), Is.True);
        AssertSnapshot(current, ab.Text, 2, 2);
    }

    [Test]
    public void UndoRestoresSelectionAndNewEditsDiscardRedo()
    {
        var history = new CodeEditHistory();
        var selected = new EditSnapshot("ab", 2, 0);
        var replacement = new EditSnapshot("x", 1, 1);
        history.Record(selected, replacement, EditGroup.Atomic, 0f);
        Assert.That(history.Undo(new EditSnapshot("x", 0, 0), out var current), Is.True);
        AssertSnapshot(current, "ab", 2, 0);
        var newEdit = new EditSnapshot("xy", 2, 2);
        history.Record(current, newEdit, EditGroup.Atomic, 0.1f);
        Assert.That(history.Redo(newEdit, out current), Is.False);
        AssertSnapshot(current, "xy", 2, 2);
    }

    [Test]
    public void UndoGroupingStopsAtNavigationAndAfterIdle()
    {
        var history = new CodeEditHistory();
        var empty = new EditSnapshot("", 0, 0);
        var a = new EditSnapshot("a", 1, 1);
        var ab = new EditSnapshot("ab", 2, 2);
        var abc = new EditSnapshot("abc", 3, 3);
        history.Record(empty, a, EditGroup.Typing, 0f);
        history.BreakGroup();
        history.Record(a, ab, EditGroup.Typing, 0.1f);
        history.Record(ab, abc, EditGroup.Typing, 2f);

        Assert.That(history.Undo(abc, out var current), Is.True);
        AssertSnapshot(current, "ab", 2, 2);
        Assert.That(history.Undo(current, out current), Is.True);
        AssertSnapshot(current, "a", 1, 1);
    }

    private static void AssertSnapshot(EditSnapshot actual, string text, int anchor, int focus)
    {
        Assert.That(actual.Text, Is.EqualTo(text));
        Assert.That(actual.Anchor, Is.EqualTo(anchor));
        Assert.That(actual.Focus, Is.EqualTo(focus));
    }
}
