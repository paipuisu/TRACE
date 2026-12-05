using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MazePuzzle
{
    // メール1通分のデータ定義（Inspector で編集可能）
    [Serializable]
    public sealed class MailEntry
    {
        [SerializeField, Tooltip("既読状態を保存する固定IDです。")] private string id;
        [SerializeField] private string sender = "検証管理室";
        [SerializeField] private string receivedTime = "09:00";
        [SerializeField] private string subject;
        [SerializeField, TextArea(3, 8)] private string body;
        [SerializeField] private string attachment;
        [SerializeField, Min(0)] private int requiredCleared;

        public string Id => id;
        public string Sender => sender;
        public string ReceivedTime => receivedTime;
        public string Subject => subject;
        public string Body => body;
        public string Attachment => attachment;
        public int RequiredCleared => requiredCleared;
    }

    // ゲーム内の全メールを管理するデータアセット（ScriptableObject: シーンに置かずプロジェクト内に保存できるデータ）
    [CreateAssetMenu(menuName = "Maze Puzzle/Mail Catalog")]
    public sealed class MailCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("受信箱には下のメールから順に表示します。")]
        private MailEntry[] entries = Array.Empty<MailEntry>();

        // 解放済みのメールだけを抽出し、新着が上に来るよう逆順で返す（LINQ: Where で絞り込み、Reverse で反転）
        public List<MailEntry> GetAvailableMails(int clearedCount) =>
            entries.Where(mail => clearedCount >= mail.RequiredCleared).Reverse().ToList();

        // 解放済みかつ未読のメール件数を数える（LINQ: Count で条件に合う要素数を集計）
        public int CountUnread(int clearedCount, Func<string, bool> isMailRead) =>
            entries.Count(mail => clearedCount >= mail.RequiredCleared && !isMailRead(mail.Id));

        // Inspector で値が変更されたときに自動で呼ばれ、ID の空欄・重複をチェックする（Unity エディタ機能）
        private void OnValidate()
        {
            var ids = new HashSet<string>();
            foreach (var mail in entries)
                if (string.IsNullOrWhiteSpace(mail?.Id) || !ids.Add(mail.Id))
                    Debug.LogError("メールには重複しない固定IDが必要です。", this);
        }
    }
}
