using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MazePuzzle
{
    // 非同期シーン読み込みを一元管理し、二重遷移の防止や最低待機時間の制御を行うコントローラ
    public sealed class SceneTransitionController : MonoBehaviour
    {
        private static SceneTransitionController instance;
        private AsyncOperation operation;

        public static bool IsLoading { get; private set; }

        // Unity固有: 再生開始ごとに静的状態をリセットする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            IsLoading = false;
        }

        // 読み込み中でなければ指定シーンの非同期読み込みを開始する
        internal static bool TryLoad(string scene, Action onAccepted = null, float minimumSeconds = 0f)
        {
            if (IsLoading) return false;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"シーンを読み込めません: {scene}");
                return false;
            }

            if (!instance)
            {
                instance = new GameObject(nameof(SceneTransitionController)).AddComponent<SceneTransitionController>();
                DontDestroyOnLoad(instance.gameObject);
            }

            IsLoading = true;
            try
            {
                onAccepted?.Invoke();
                instance.StartCoroutine(instance.Load(scene, minimumSeconds));
                return true;
            }
            catch
            {
                IsLoading = false;
                throw;
            }
        }

        // Unity固有: LoadSceneAsync で裏読み込みし、minimumSeconds が指定されていれば完了後に時間を待ってから切り替える
        private IEnumerator Load(string scene, float minimumSeconds)
        {
            double activateAt = Time.unscaledTimeAsDouble + minimumSeconds;
            try
            {
                yield return null;
                operation = SceneManager.LoadSceneAsync(scene);
                if (operation == null) yield break;
                if (minimumSeconds > 0f)
                {
                    // allowSceneActivation = false にすると進捗 0.9 で待機し、true にした瞬間に切り替わる
                    operation.allowSceneActivation = false;
                    while (operation.progress < 0.9f || Time.unscaledTimeAsDouble < activateAt)
                        yield return null;
                    operation.allowSceneActivation = true;
                }
                while (!operation.isDone) yield return null;
            }
            finally
            {
                Release();
            }
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            Release();
            instance = null;
        }

        private void Release()
        {
            if (operation != null && !operation.allowSceneActivation)
                operation.allowSceneActivation = true;
            operation = null;
            IsLoading = false;
        }
    }
}
