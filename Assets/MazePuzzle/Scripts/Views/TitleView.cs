using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MazePuzzle
{
    // タイトル表示→上スライド→4桁ログイン入力→ようこそ画面の一連の起動演出を制御するビュー
    public sealed class TitleView : MonoBehaviour
    {
        private const string DeveloperCode = "2523";
        private Key[] enteredKeys;
        public RectTransform titleOverlay;
        public GameObject loginPanel;
        public GameObject welcomePanel;
        public AudioSource startupAudio;
        public Image[] dots;
        public Sprite emptyDot;
        public Sprite filledDot;
        public float holdSeconds = 1.0f;
        public float slideSeconds = 0.35f;
        public float welcomeSeconds = 0.85f;

        public bool IsSliding { get; private set; }
        public bool ReadyForInput { get; private set; }
        public int EnteredCount { get; private set; }

        // Unity固有: Start() の戻り値を IEnumerator にすると、起動時にコルーチンとして自動実行される
        private IEnumerator Start()
        {
            enteredKeys = new Key[dots.Length];
            foreach (var dot in dots) dot.sprite = emptyDot;
            loginPanel.SetActive(true);
            welcomePanel.SetActive(false);

            // 1. タイトル表示
            yield return null;
            yield return new WaitForSecondsRealtime(holdSeconds);

            // 2. 起動音＋上スライド
            startupAudio.Play();
            yield return null;
            IsSliding = true;
            // Unity固有: レイアウト計算を即時確定させ、正確な高さ（rect.height）を取得する
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(900f, titleOverlay.rect.height);
            for (float elapsed = 0f; elapsed < slideSeconds; )
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                float t = Mathf.Clamp01(elapsed / slideSeconds);
                float eased = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                titleOverlay.anchoredPosition = new Vector2(0f, height * eased);
                yield return null;
            }
            titleOverlay.gameObject.SetActive(false);
            IsSliding = false;

            // 3. 遷移後から4回キー入力を受け付け
            yield return null;
            ReadyForInput = true;
            while (EnteredCount < dots.Length)
            {
                if (Keyboard.current is { } keyboard)
                {
                    foreach (var key in keyboard.allKeys)
                    {
                        if (key == null || !key.wasPressedThisFrame || IsIgnoredKey(key.keyCode)) continue;
                        PressKey(key.keyCode);
                        break;
                    }
                }
                yield return null;
            }

            // 4. 4桁入力直後に「ようこそ」スピナーを表示しつつDesktopを非同期ロード
            GameFlow.EnterDesktopFromTitle(MatchesDeveloperCode(), welcomeSeconds, () =>
            {
                loginPanel.SetActive(false);
                welcomePanel.SetActive(true);
            });
        }

        // Shift / Ctrl / Alt などの修飾キーやロックキーでログイン桁が進まないよう除外する
        private static bool IsIgnoredKey(Key keyCode) => keyCode switch
        {
            Key.None or Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftAlt or Key.RightAlt or Key.LeftMeta or Key.RightMeta
                or Key.CapsLock or Key.NumLock or Key.ScrollLock
                or Key.PrintScreen or Key.Pause or Key.ContextMenu => true,
            _ => false,
        };

        // パスワード入力ドットを1つ進める（BackSpace なら1つ戻す）
        public void PressKey() => PressKey(Key.None);

        public void PressKey(Key key)
        {
            if (enteredKeys == null || enteredKeys.Length != dots.Length)
                enteredKeys = new Key[dots.Length];

            if (key == Key.Backspace)
            {
                if (EnteredCount <= 0) return;
                EnteredCount--;
                enteredKeys[EnteredCount] = Key.None;
                dots[EnteredCount].sprite = emptyDot;
                return;
            }

            if (EnteredCount >= dots.Length) return;
            enteredKeys[EnteredCount] = key;
            dots[EnteredCount++].sprite = filledDot;
        }

        // 入力済みの4キーが開発者コード（2523）と一致するかを判定する
        private bool MatchesDeveloperCode()
        {
            if (enteredKeys == null || EnteredCount != DeveloperCode.Length) return false;
            for (int i = 0; i < DeveloperCode.Length; i++)
            {
                int digit = DeveloperCode[i] - '0';
                Key numberKey = digit == 0 ? Key.Digit0 : Key.Digit1 + (digit - 1);
                if (enteredKeys[i] != numberKey && enteredKeys[i] != Key.Numpad0 + digit)
                    return false;
            }
            return true;
        }
    }
}
