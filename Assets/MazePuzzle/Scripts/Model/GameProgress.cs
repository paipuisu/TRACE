using System.Collections.Generic;
using System.Linq;

namespace MazePuzzle
{
    // プレイヤーの進行状況（クリア済みステージ・既読メール・保存コード）をメモリ上で保持するモデル
    internal sealed class GameProgress
    {
        private readonly HashSet<string> cleared = new HashSet<string>();
        private readonly HashSet<string> readMails = new HashSet<string>();
        private readonly Dictionary<string, string> sources = new Dictionary<string, string>();

        internal int ClearedStageCount => cleared.Count;
        internal string SelectedMailId { get; private set; }
        internal bool IsStageCleared(string stageId) => cleared.Contains(stageId);
        internal bool IsMailRead(string mailId) => readMails.Contains(mailId);
        internal bool MarkStageCleared(string stageId) => !string.IsNullOrEmpty(stageId) && cleared.Add(stageId);
        internal bool MarkMailRead(string mailId) => !string.IsNullOrEmpty(mailId) && readMails.Add(mailId);
        internal void SelectMail(string mailId) => SelectedMailId = mailId;
        internal bool TryGetSource(string stageId, out string source) => sources.TryGetValue(stageId, out source);

        // ステージのコードが変わった場合のみ更新し、保存が必要なら true を返す
        internal bool UpdateSource(string stageId, string source)
        {
            if (sources.TryGetValue(stageId, out var previous) && previous == source) return false;
            sources[stageId] = source;
            return true;
        }

        // セーブデータから進行状況を復元する
        internal void Restore(IEnumerable<string> clearedIds, IEnumerable<string> readIds,
            IEnumerable<KeyValuePair<string, string>> savedSources)
        {
            cleared.UnionWith(clearedIds);
            readMails.UnionWith(readIds);
            foreach (var source in savedSources) sources[source.Key] = source.Value;
        }

        // 保存用に現在の進行状況をリストへコピーして返す（LINQ: ToList でスナップショット化）
        internal (List<string> Cleared, List<string> ReadMails, List<KeyValuePair<string, string>> Sources) Snapshot() =>
            (cleared.ToList(), readMails.ToList(), sources.ToList());
    }
}
