using System.IO;
using UnityEditor;
using UnityEngine;

namespace MazePuzzle.Editor
{
    // Unity 上部メニュー「Tools/TRACE/Debug/」に通知テストやセーブ初期化を追加する開発用スクリプト
    public static class MailNotificationDebugMenu
    {
        // Unity固有: [MenuItem] でエディタ上部のメニュー項目を登録する
        [MenuItem("Tools/TRACE/Debug/Test Mail Notification (Play Mode)")]
        public static void TriggerMailNotification()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[MailDebug] Play Mode 中に実行してください。");
                return;
            }
            var taskbar = Object.FindFirstObjectByType<TaskbarView>();
            if (!taskbar)
            {
                Debug.LogWarning("[MailDebug] 現在のシーンに TaskbarView がありません（Desktop / StageSelect / Puzzle / Result / Mail で実行してください）。");
                return;
            }
            var mails = GameFlow.Inbox.GetAvailableMails(99);
            if (mails.Count == 0)
            {
                Debug.LogWarning("[MailDebug] MailCatalog にメールがありません。");
                return;
            }
            taskbar.ShowMailNotification(mails[0]);
        }

        // ローカルに保存されたセーブデータ JSON を削除して初期状態に戻す
        [MenuItem("Tools/TRACE/Debug/Reset Save Data")]
        public static void ResetSaveData()
        {
            string path = Path.Combine(Application.persistentDataPath, "trace_save.json");
            if (File.Exists(path))
            {
                File.Delete(path);
                Debug.Log($"[MailDebug] セーブデータを削除しました: {path}");
            }
            else
            {
                Debug.Log("[MailDebug] セーブデータはありませんでした。");
            }
        }
    }
}
