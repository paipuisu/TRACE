using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MazePuzzle
{
    // OS 標準カーソルの代わりにゲーム専用の UI カーソルを表示し、ホバー対象に応じて見た目を切り替える常駐ビュー
    public sealed class GameCursor : MonoBehaviour
    {
        private const int StateNormal = 0;
        private const int StateClickable = 1;
        private const int StateLoading = 2;
        private const int StateText = 3;
        // Unity固有: Animator パラメータ名を事前ハッシュ化しておくと毎フレームの負荷が軽くなる
        private static readonly int StateHash = Animator.StringToHash("State");

        public RectTransform cursorRect;
        public Animator cursorAnimator;

        private static GameCursor instance;
        private static float loadingPulseUntil;

        private int currentState = -1;
        private bool wasInside;

        // Unity固有: 再生開始ごとに静的参照をリセットする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            loadingPulseUntil = 0f;
        }

        // Unity固有: シーン読み込み後に Resources/GameCursor プレハブを自動生成して常駐させる
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance) return;
            var prefab = Resources.Load<GameCursor>("GameCursor");
            if (!prefab) return;
            instance = Instantiate(prefab);
            instance.name = "GameCursor";
            DontDestroyOnLoad(instance.gameObject);
        }

        // 添付ファイル起動時など、指定秒数だけ読み込み中カーソルを一時表示する
        public static void PulseLoading(float seconds)
        {
            loadingPulseUntil = Mathf.Max(loadingPulseUntil, Time.unscaledTime + seconds);
        }

        private void Awake()
        {
            if (cursorRect) cursorRect.gameObject.SetActive(false);
        }

        private void OnDisable() => Cursor.visible = true;
        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                Cursor.visible = true;
                if (cursorRect) cursorRect.gameObject.SetActive(false);
                wasInside = false;
            }
        }

        // 毎フレーム末尾にマウス座標へ追従させ、画面内外で OS カーソルとの表示を切り替える
        private void LateUpdate()
        {
            var mouse = Mouse.current;
            if (mouse == null || !cursorRect || !cursorAnimator) return;

            Vector2 pos = mouse.position.ReadValue();
            bool inside = Application.isFocused
                && pos.x >= 0f && pos.y >= 0f
                && pos.x <= Screen.width && pos.y <= Screen.height;

            if (inside != wasInside)
            {
                wasInside = inside;
                Cursor.visible = !inside;
                cursorRect.gameObject.SetActive(inside);
                if (inside) currentState = -1;
            }
            if (!inside) return;

            cursorRect.position = pos;
            ApplyState(ResolveState(mouse.deviceId));
        }

        private void ApplyState(int state)
        {
            if (state == currentState || !cursorAnimator || !cursorAnimator.isActiveAndEnabled) return;
            currentState = state;
            cursorAnimator.SetInteger(StateHash, state);
        }

        // Unity固有: EventSystem の最新レイキャスト結果から、カーソル直下の UI 種別（入力欄／ボタン／通常）を判定する
        private static int ResolveState(int pointerId)
        {
            if (SceneTransitionController.IsLoading || Time.unscaledTime < loadingPulseUntil)
                return StateLoading;

            var eventSystem = EventSystem.current;
            if (!eventSystem || eventSystem.currentInputModule is not InputSystemUIInputModule uiModule)
                return StateNormal;

            var hit = uiModule.GetLastRaycastResult(pointerId).gameObject;
            if (!hit) return StateNormal;

            var input = hit.GetComponentInParent<TMP_InputField>();
            if (input) return input.IsInteractable() ? StateText : StateNormal;

            var selectable = hit.GetComponentInParent<Selectable>();
            if (selectable && selectable.IsInteractable()) return StateClickable;

            return StateNormal;
        }
    }
}
