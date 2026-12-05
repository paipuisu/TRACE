using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // メール一覧の1件分の行（差出人・件名・受信時刻・未読ドット）を表示する部品
    public sealed class MailRowView : MonoBehaviour
    {
        public Toggle toggle;
        [SerializeField] private TMP_Text senderText, subjectText, receivedTimeText;
        [SerializeField] private GameObject unreadIndicator;

        public void SetContent(string sender, string subject, string receivedTime = "", bool unread = false)
        {
            senderText.text = sender;
            subjectText.text = subject;
            if (receivedTimeText) receivedTimeText.text = receivedTime ?? "";
            SetUnread(unread);
        }

        public void SetUnread(bool unread)
        {
            if (unreadIndicator) unreadIndicator.SetActive(unread);
        }
    }
}
