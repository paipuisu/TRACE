using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // デスクトップ画面のショートカットアイコンとメール未読バッジを制御するビュー
    public sealed class DesktopView : MonoBehaviour
    {
        public Button traceShortcut, mailShortcut;
        public GameObject mailUnreadBadge;
        public TMP_Text mailUnreadBadgeText;
        [SerializeField] private Button archiveShortcut, archiveTaskbarButton;
        [SerializeField] private ArchiveView archive;

        private void OnEnable()
        {
            if (archive) GameFlow.ArchiveOpenRequested += archive.Open;
        }

        private void OnDisable()
        {
            if (archive) GameFlow.ArchiveOpenRequested -= archive.Open;
        }

        private void Start()
        {
            traceShortcut.onClick.AddListener(GameFlow.Select);
            mailShortcut.onClick.AddListener(GameFlow.Mail);
            archiveShortcut.gameObject.SetActive(GameFlow.DeveloperMode);
            archiveShortcut.onClick.AddListener(archive.Open);
            if (archiveTaskbarButton) archiveTaskbarButton.gameObject.SetActive(false);

            var taskbar = GetComponentInChildren<TaskbarView>(true);
            if (taskbar && taskbar.archiveButton)
            {
                var underline = taskbar.archiveButton.transform.Find("ActiveUnderline");
                if (underline) archive.BindTaskbarIndicator(underline.gameObject);
            }

            int unread = GameFlow.UnreadMailCount;
            mailUnreadBadge.SetActive(unread > 0);
            if (unread > 0) mailUnreadBadgeText.text = unread.ToString();

            if (GameFlow.ConsumePendingArchiveOpen()) archive.Open();
        }
    }
}
