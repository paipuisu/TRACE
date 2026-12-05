using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MazePuzzle
{
    public sealed class CodeInputField : TMP_InputField
    {
        internal event Action RunRequested;
        private readonly CodeEditHistory history = new CodeEditHistory();
        private readonly Event keyboardEvent = new Event();
        private char pendingCharacter;
        private int lastPopEnterFrame = -10;
        private int lastSubmitEnterFrame = -10;
        private int lastImeComposingFrame = -10;
        private float lastSubmitEnterTime = -1f;
        private bool suppressNextPopEnter;

        private EditSnapshot Snapshot() => new EditSnapshot(text, selectionStringAnchorPosition, selectionStringFocusPosition);

        public override void OnPointerDown(PointerEventData eventData)
        {
            history.BreakGroup();
            base.OnPointerDown(eventData);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            history.BreakGroup();
            pendingCharacter = '\0';
            suppressNextPopEnter = false;
            base.OnDeselect(eventData);
        }

        // InputSystem の Submit（Enter）が先行しても複数行エディタのフォーカスを解除せず改行を保証する
        public override void OnSubmit(BaseEventData eventData)
        {
            eventData?.Use();
            if (readOnly || !interactable) return;
            if (!isFocused)
            {
                ActivateInputField();
                return;
            }
            if (Time.frameCount - lastImeComposingFrame <= 1) return;
            if (Time.frameCount - lastPopEnterFrame <= 1) return;

            var kb = Keyboard.current;
            bool alt = kb != null && kb.altKey.isPressed;
            if (alt) return;

            bool ctrlOrCmd = kb != null && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed);
            if (ctrlOrCmd)
            {
                MarkSubmitHandled();
                history.BreakGroup();
                RunRequested?.Invoke();
                return;
            }

            if (ApplyNewline(Snapshot())) MarkSubmitHandled();
        }

        public override void OnUpdateSelected(BaseEventData eventData)
        {
            var module = EventSystem.current ? EventSystem.current.currentInputModule : null;
            bool imeComposing = !string.IsNullOrEmpty(module?.input?.compositionString);
            if (imeComposing) lastImeComposingFrame = Time.frameCount;
            if (!isFocused || readOnly || imeComposing)
            {
                base.OnUpdateSelected(eventData);
                return;
            }

            while (Event.PopEvent(keyboardEvent))
            {
                if (keyboardEvent.rawType == EventType.KeyUp)
                {
                    pendingCharacter = '\0';
                    continue;
                }
                if (keyboardEvent.rawType == EventType.KeyDown)
                {
                    ProcessEvent(keyboardEvent);
                    eventData.Use();
                    if (!isFocused || readOnly) break;
                }
                else if ((keyboardEvent.rawType == EventType.ValidateCommand || keyboardEvent.rawType == EventType.ExecuteCommand)
                    && keyboardEvent.commandName == "SelectAll")
                {
                    history.BreakGroup();
                    SelectAll();
                    UpdateLabel();
                    eventData.Use();
                }
            }
        }

        public new void ProcessEvent(Event key)
        {
            if (readOnly || !interactable || !isFocused) return;
            bool shortcut = (key.control || key.command) && !key.alt;
            var before = Snapshot();
            bool enter = key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter;
            char character = key.character == '\r' || key.character == 3 ? '\n' : key.character;
            bool toggleComment = shortcut && !key.shift &&
                (key.keyCode == KeyCode.Slash || key.keyCode == KeyCode.KeypadDivide || character == '/');
            // Some platforms deliver the key and its printable character as separate events.
            if (pendingCharacter != '\0' && key.keyCode == KeyCode.None && character == pendingCharacter)
            {
                pendingCharacter = '\0';
                return;
            }
            pendingCharacter = '\0';
            if ((enter || key.keyCode == KeyCode.Tab) && character == '\0')
                pendingCharacter = enter ? '\n' : '\t';
            else if (toggleComment && key.keyCode != KeyCode.None)
                pendingCharacter = '/';

            if (enter || character == '\n')
            {
                if (suppressNextPopEnter &&
                    (Time.frameCount - lastSubmitEnterFrame <= 2 || Time.unscaledTime - lastSubmitEnterTime < 0.08f))
                {
                    suppressNextPopEnter = false;
                    return;
                }
                suppressNextPopEnter = false;
                lastPopEnterFrame = Time.frameCount;
            }
            else
            {
                suppressNextPopEnter = false;
            }

            if (shortcut && (key.keyCode == KeyCode.Z || key.keyCode == KeyCode.Y))
            {
                EditSnapshot restored;
                bool changed = key.keyCode == KeyCode.Y || key.shift
                    ? history.Redo(before, out restored)
                    : history.Undo(before, out restored);
                if (changed) Apply(restored);
                return;
            }
            if (shortcut && enter)
            {
                history.BreakGroup();
                RunRequested?.Invoke();
                return;
            }

            EditSnapshot after;
            var group = EditGroup.Atomic;
            if (toggleComment)
            {
                history.BreakGroup();
                after = before.ToggleLineComments();
            }
            else if (!shortcut && !key.alt && (key.keyCode == KeyCode.Tab || character == '\t'))
                after = before.Indent(key.shift);
            else if (!shortcut && !key.alt && (enter || character == '\n'))
                after = before.Newline();
            else if (character == '}' && !shortcut)
                after = before.CloseBrace();
            else if (!shortcut && key.keyCode == KeyCode.Backspace && (after = before.BackspaceIndent()).Text != before.Text)
                group = EditGroup.Backspace;
            else
            {
                if (!shortcut && key.keyCode == KeyCode.Backspace) group = EditGroup.Backspace;
                else if (!shortcut && !char.IsControl(character)) group = EditGroup.Typing;
                var result = KeyPressed(key);
                UpdateLabel();
                textComponent.ForceMeshUpdate();
                if (result == EditState.Finish)
                {
                    if (!wasCanceled) SendOnSubmit();
                    DeactivateInputField();
                }
                after = Snapshot();
                if (after.Text != before.Text)
                    history.Record(before, after, group, Time.unscaledTime);
                else if (after.Anchor != before.Anchor || after.Focus != before.Focus || shortcut)
                    history.BreakGroup();
                return;
            }

            RecordChange(before, after, group);
        }

        private void MarkSubmitHandled()
        {
            suppressNextPopEnter = true;
            lastSubmitEnterFrame = Time.frameCount;
            lastSubmitEnterTime = Time.unscaledTime;
        }

        private bool ApplyNewline(EditSnapshot before) => RecordChange(before, before.Newline(), EditGroup.Atomic);

        private bool RecordChange(EditSnapshot before, EditSnapshot after, EditGroup group)
        {
            if (after.Text == before.Text && after.Anchor == before.Anchor && after.Focus == before.Focus)
                return false;
            Apply(after);
            history.Record(before, after, group, Time.unscaledTime);
            return true;
        }

        protected override void Append(string input)
        {
            // Paste as one edit so saving and rendering only observe the finished text.
            if (readOnly || string.IsNullOrEmpty(input)) return;
            var state = Snapshot();
            int start = Math.Min(state.Anchor, state.Focus);
            int end = Math.Max(state.Anchor, state.Focus);
            string insertion = PuzzleView.NormalizeNewlines(input).Replace("\0", "");
            if (characterLimit > 0)
            {
                int room = Math.Max(0, characterLimit - state.Text.Length + end - start);
                if (insertion.Length > room) insertion = insertion.Substring(0, room);
            }
            if (insertion.Length == 0) return;
            string result = state.Text.Remove(start, end - start).Insert(start, insertion);
            int caret = start + insertion.Length;
            Apply(new EditSnapshot(result, caret, caret));
        }

        private void Apply(EditSnapshot state)
        {
            SetTextWithoutNotify(state.Text);
            selectionStringAnchorPosition = state.Anchor;
            selectionStringFocusPosition = state.Focus;
            UpdateLabel();
            // Keep TMP's display-index carets in sync before another key in this same frame.
            textComponent.ForceMeshUpdate();
            onValueChanged.Invoke(text);
        }
    }
}
