using UnityEngine;
using UnityEngine.SceneManagement;

namespace MazePuzzle
{
    // シーン切替やアプリ終了のタイミングを監視し、遅延セーブの書き出しと新着メール通知を行う常駐オブジェクト
    internal sealed class GameFlowLifecycle : MonoBehaviour
    {
        private bool mailDeliveryPending = true;

        // Unity固有: DontDestroyOnLoad でシーンをまたいで生き残るオブジェクトを生成する
        internal static void Install()
        {
            var host = new GameObject(nameof(GameFlowLifecycle));
            DontDestroyOnLoad(host);
            host.AddComponent<GameFlowLifecycle>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            GameFlow.FlushPendingSave();
        }

        // 新しいシーンが読み込まれたら、UI 準備後の LateUpdate で新着メール通知を行う
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => mailDeliveryPending = true;
        private void OnSceneUnloaded(Scene scene) => GameFlow.FlushPendingSave();

        // アプリのフォーカス喪失・一時停止・終了時に未保存データを確実に書き出す
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) GameFlow.FlushPendingSave();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) GameFlow.FlushPendingSave();
        }

        private void OnApplicationQuit() => GameFlow.FlushPendingSave();
        private void Update() => GameFlow.SavePendingIfDue();

        // Unity固有: LateUpdate は全オブジェクトの Update/Start 後に呼ばれるため、通知先 UI が確実に揃った状態で配信できる
        private void LateUpdate()
        {
            if (!mailDeliveryPending) return;
            mailDeliveryPending = false;
            GameFlow.PublishMailArrivals();
        }
    }
}
