using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;

namespace MazePuzzle
{
    // キーボード打鍵音やマウスクリック音をゲーム全体で再生する常駐コンポーネント
    public sealed class InputAudio : MonoBehaviour
    {
        [Header("Keyboard SE")]
        public AudioResource keyboardNormal;
        public AudioResource keyboardSpace;
        public AudioResource keyboardEnter;
        public AudioResource keyboardBackspace;

        [Header("Mouse SE")]
        public AudioResource mousePress;
        public AudioResource mouseRelease;

        [Header("Voices")]
        public AudioSource[] voices;

        private static InputAudio instance;
        private int nextVoice;
        private bool leftPressedInside;
        private bool rightPressedInside;

        // Unity固有: 再生開始ごとに静的参照をリセットする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        // Unity固有: シーン読み込み後に Resources/InputAudio プレハブを自動生成して常駐させる
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance) return;
            var prefab = Resources.Load<InputAudio>("InputAudio");
            if (!prefab) return;
            instance = Instantiate(prefab);
            instance.name = "InputAudio";
            DontDestroyOnLoad(instance.gameObject);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) leftPressedInside = rightPressedInside = false;
        }

        private void Update()
        {
            if (!Application.isFocused) return;
            HandleMouse();
            HandleKeyboard();
        }

        // 画面内でのマウス押下・離上を検知してクリック音を鳴らす
        private void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pos = mouse.position.ReadValue();
            bool inside = pos.x >= 0f && pos.y >= 0f && pos.x <= Screen.width && pos.y <= Screen.height;

            if (inside && mouse.leftButton.wasPressedThisFrame)
            {
                leftPressedInside = true;
                Play(mousePress);
            }
            if (leftPressedInside && mouse.leftButton.wasReleasedThisFrame)
            {
                leftPressedInside = false;
                Play(mouseRelease);
            }

            if (inside && mouse.rightButton.wasPressedThisFrame)
            {
                rightPressedInside = true;
                Play(mousePress);
            }
            if (rightPressedInside && mouse.rightButton.wasReleasedThisFrame)
            {
                rightPressedInside = false;
                Play(mouseRelease);
            }
        }

        // 修飾キー以外のキー押下を検知し、キーの種類に応じた打鍵音を鳴らす
        private void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.anyKey.wasPressedThisFrame) return;

            var keys = kb.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (key == null || !key.wasPressedThisFrame) continue;
                switch (key.keyCode)
                {
                    case Key.None:
                    case Key.LeftShift:
                    case Key.RightShift:
                    case Key.LeftCtrl:
                    case Key.RightCtrl:
                    case Key.LeftAlt:
                    case Key.RightAlt:
                    case Key.LeftMeta:
                    case Key.RightMeta:
                    case Key.CapsLock:
                    case Key.NumLock:
                    case Key.ScrollLock:
                    case Key.PrintScreen:
                    case Key.Pause:
                    case Key.ContextMenu:
                        continue;
                    case Key.Enter:
                    case Key.NumpadEnter:
                        Play(keyboardEnter);
                        break;
                    case Key.Backspace:
                        Play(keyboardBackspace);
                        break;
                    case Key.Space:
                        Play(keyboardSpace);
                        break;
                    default:
                        Play(keyboardNormal);
                        break;
                }
            }
        }

        // 複数の AudioSource を順番に使い回し、連打しても音が途切れにくく再生する
        private void Play(AudioResource resource)
        {
            if (!resource || voices == null || voices.Length == 0) return;
            var src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            if (!src) return;
            src.resource = resource;
            src.Play();
        }
    }
}
