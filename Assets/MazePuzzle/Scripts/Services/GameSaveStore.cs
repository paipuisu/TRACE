using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MazePuzzle
{
    // GameProgress を JSON ファイルとしてローカル保存・復元するクラス（遅延保存・一時ファイル置換に対応）
    internal sealed class GameSaveStore
    {
        // Unity固有: JsonUtility は [Serializable] 付きクラスと public フィールドを JSON 化する
        [Serializable] private sealed class SaveEntry { public string stageId, source; }

        [Serializable] private sealed class SaveData
        {
            public List<string> cleared = new List<string>();
            public List<string> readMails = new List<string>();
            public List<SaveEntry> sources = new List<SaveEntry>();
        }

        private const double SourceSaveDelaySeconds = 0.75;
        private const double SaveRetryDelaySeconds = 5.0;
        private readonly GameProgress progress;
        private readonly string path;
        private bool pending;
        private double nextSaveTime;

        // Unity固有: persistentDataPath は OS ごとの安全なユーザーデータ保存先ディレクトリ
        internal static string DefaultPath => Path.Combine(Application.persistentDataPath, "trace_save.json");

        internal GameSaveStore(GameProgress progress, string path)
        {
            this.progress = progress;
            this.path = path;
        }

        // セーブファイルが存在すれば JSON から読み込み、GameProgress へ復元する
        internal bool TryLoad()
        {
            if (!File.Exists(path)) return false;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null) return false;
                // LINQ: ステージ ID が有効な項目だけ抽出し、(stageId, source) のペア列へ変換する
                var sources = (data.sources ?? Enumerable.Empty<SaveEntry>())
                    .Where(entry => !string.IsNullOrEmpty(entry?.stageId))
                    .Select(entry => new KeyValuePair<string, string>(entry.stageId, entry.source ?? ""));
                progress.Restore(data.cleared ?? Enumerable.Empty<string>(), data.readMails ?? Enumerable.Empty<string>(), sources);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"セーブデータの読み込みに失敗しました: {ex.Message}");
                return false;
            }
        }

        // コード編集時の頻繁な書き込みを避けるため、0.75 秒後にまとめて保存するよう予約する
        internal void ScheduleSourceSave()
        {
            pending = true;
            nextSaveTime = Time.realtimeSinceStartupAsDouble + SourceSaveDelaySeconds;
        }

        internal void SaveNow()
        {
            pending = true;
            Flush();
        }

        // 予約時刻に達していれば保存を実行する（毎フレーム Update から呼ばれる）
        internal void FlushIfDue()
        {
            if (pending && Time.realtimeSinceStartupAsDouble >= nextSaveTime) Flush();
        }

        // 未保存の変更を一時ファイルへ書いてから差し替えることで、書き込み途中の破損を防ぐ
        internal void Flush()
        {
            if (!pending) return;
            try
            {
                var snapshot = progress.Snapshot();
                var data = new SaveData
                {
                    cleared = snapshot.Cleared,
                    readMails = snapshot.ReadMails,
                    // LINQ: 辞書の各要素を JSON 化用の SaveEntry に変換してリスト化する
                    sources = snapshot.Sources.Select(source => new SaveEntry { stageId = source.Key, source = source.Value }).ToList()
                };
                string temporaryPath = path + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(temporaryPath, path, null);
                else File.Move(temporaryPath, path);
                pending = false;
            }
            catch (Exception ex)
            {
                nextSaveTime = Time.realtimeSinceStartupAsDouble + SaveRetryDelaySeconds;
                Debug.LogWarning($"セーブデータの保存に失敗しました: {ex.Message}");
            }
        }
    }
}
