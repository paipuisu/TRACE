using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // メール画面の受信トレイ一覧と本文・添付ファイル表示を制御するビュー
    public sealed class MailView : MonoBehaviour
    {
        public Button exitButton, attachmentButton;
        public MailRowView mailRowTemplate;
        public TMP_Text inboxCountText, subjectText, senderText, receivedTimeText, bodyText, attachmentFilenameText;
        public Transform inboxListRoot;
        public GameObject attachmentsRoot;
        public TaskbarView taskbar;

        private MailEntry selected;
        private int totalMailCount;

        // 解放済みメールの行をテンプレートから複製して並べ、初期選択メールを開く
        private void Start()
        {
            exitButton.onClick.AddListener(GameFlow.Desktop);
            attachmentButton.onClick.AddListener(OpenSelectedAttachment);

            var mails = GameFlow.AvailableMails();
            totalMailCount = mails.Count;

            Toggle initialRow = null;
            for (int i = 0; i < mails.Count; i++)
            {
                var mail = mails[i];
                var row = i == 0 ? mailRowTemplate : Instantiate(mailRowTemplate, inboxListRoot);
                row.name = $"Mail_{mail.Id}";
                row.SetContent(mail.Sender, mail.Subject, mail.ReceivedTime, !GameFlow.IsMailRead(mail.Id));
                row.toggle.onValueChanged.AddListener(isOn => { if (isOn) SelectMail(mail, row); });
                row.gameObject.SetActive(true);
                if (!initialRow || mail.Id == GameFlow.SelectedMailId) initialRow = row.toggle;
            }

            if (initialRow)
                initialRow.isOn = true;
            else
            {
                RefreshInboxCount();
                taskbar.Refresh();
            }
        }

        // 選択したメールを既読にし、右側の本文・受信時刻・添付欄を更新する
        private void SelectMail(MailEntry mail, MailRowView row)
        {
            selected = mail;
            GameFlow.ReadMail(mail.Id);
            if (row) row.SetUnread(false);

            subjectText.text = mail.Subject;
            senderText.text = mail.Sender;
            if (receivedTimeText)
                receivedTimeText.text = string.IsNullOrEmpty(mail.ReceivedTime) ? "" : $"受信 {mail.ReceivedTime}";
            bodyText.text = mail.Body;

            bool hasFile = !string.IsNullOrEmpty(mail.Attachment);
            attachmentsRoot.SetActive(hasFile);
            if (hasFile) attachmentFilenameText.text = mail.Attachment;
            RefreshInboxCount();
            taskbar.Refresh();
        }

        private void RefreshInboxCount()
        {
            int unread = GameFlow.UnreadMailCount;
            inboxCountText.text = unread > 0 ? $"{totalMailCount}件 / {unread}未読" : $"{totalMailCount}件";
        }

        // 選択中メールの添付 PDF を外部アプリで開き、カーソルを一時的に読み込み表示にする
        private void OpenSelectedAttachment()
        {
            if (selected != null && MailAttachmentLauncher.TryOpen(selected.Attachment))
                GameCursor.PulseLoading(0.5f);
        }
    }
}
