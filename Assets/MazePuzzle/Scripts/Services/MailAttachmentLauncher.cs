using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MazePuzzle
{
    // メール添付 PDF を StreamingAssets/Docs から探し、OS 既定のアプリで開くヘルパー
    public static class MailAttachmentLauncher
    {
        // Unity固有: StreamingAssets はビルド後もそのまま配置される外部ファイル格納先
        public static string ResolvePath(string fileName) =>
            string.IsNullOrEmpty(fileName) ? null : Path.Combine(Application.streamingAssetsPath, "Docs", fileName);

        // 指定ファイルが存在すれば OS の関連付けアプリ（PDF ビューア等）で起動する
        internal static bool TryOpen(string fileName)
        {
            string path = ResolvePath(fileName);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Debug.LogWarning($"添付PDFが見つかりません: {path}");
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"PDFを開けませんでした: {ex.Message}");
                return false;
            }
        }
    }
}
