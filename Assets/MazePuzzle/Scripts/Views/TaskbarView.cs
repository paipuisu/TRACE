using TMPro;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    public enum TaskbarTab { Desktop, Trace, Mail, Archive }

    // 各画面下部に表示されるタスクバー（画面切替・シャットダウン・未読バッジ・新着メール通知）を制御するビュー
    public sealed class TaskbarView : MonoBehaviour
    {
        public Button desktopButton, traceButton, mailButton, archiveButton, quitButton;
        public GameObject unreadBadge;
        public TMP_Text unreadBadgeText;
        public AudioSource mailNotificationAudio;
        public Button mailBalloonButton;
        public TMP_Text mailBalloonSubjectText;
        public float mailBalloonDuration = 4f;

        private MailEntry notifiedMail;
        private Coroutine hideBalloonRoutine;

        // Unity固有: 有効化時にイベント購読し、無効化時に解除することで破棄済みオブジェクトへの通知を防ぐ
        private void OnEnable() => GameFlow.MailArrived += ShowMailNotification;
        private void OnDisable() => GameFlow.MailArrived -= ShowMailNotification;

        private void Start()
        {
            desktopButton.onClick.AddListener(GameFlow.Desktop);
            traceButton.onClick.AddListener(GameFlow.OpenTrace);
            mailButton.onClick.AddListener(GameFlow.Mail);
            if (archiveButton)
            {
                archiveButton.gameObject.SetActive(GameFlow.DeveloperMode);
                archiveButton.onClick.AddListener(GameFlow.OpenArchive);
            }
            if (quitButton) quitButton.onClick.AddListener(GameFlow.QuitGame);
            if (mailBalloonButton)
            {
                mailBalloonButton.gameObject.SetActive(false);
                mailBalloonButton.onClick.AddListener(OpenNotifiedMail);
            }
            Refresh();
        }

        // 未読メール件数バッジを最新化する
        public void Refresh()
        {
            int unread = GameFlow.UnreadMailCount;
            unreadBadge.SetActive(unread > 0);
            if (unread > 0) unreadBadgeText.text = unread.ToString();
        }

        // 新着メールの通知音を鳴らし、件名バルーンを一定時間表示する
        public void ShowMailNotification(MailEntry mail)
        {
            notifiedMail = mail;
            if (mailNotificationAudio) mailNotificationAudio.Play();
            if (!mailBalloonButton) return;

            if (mailBalloonSubjectText) mailBalloonSubjectText.text = mail.Subject;
            mailBalloonButton.gameObject.SetActive(true);
            if (hideBalloonRoutine != null) StopCoroutine(hideBalloonRoutine);
            hideBalloonRoutine = StartCoroutine(HideBalloonAfterDelay());
        }

        // Unity固有: コルーチンで指定秒数（実時間）待ってから通知バルーンを閉じる
        private IEnumerator HideBalloonAfterDelay()
        {
            yield return new WaitForSecondsRealtime(mailBalloonDuration);
            if (mailBalloonButton) mailBalloonButton.gameObject.SetActive(false);
            hideBalloonRoutine = null;
        }

        // 通知バルーンをクリックしたとき、そのメールを選択した状態でメール画面へ遷移する
        private void OpenNotifiedMail()
        {
            if (GameFlow.Mail(notifiedMail?.Id) && mailBalloonButton)
                mailBalloonButton.gameObject.SetActive(false);
        }
    }
}
