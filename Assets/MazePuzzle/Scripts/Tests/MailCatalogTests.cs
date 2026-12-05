using System.Collections;
using System.Linq;
using MazePuzzle;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class MailCatalogTests
{
    [Test]
    public void InboxUsesTheAuthoredCatalogAndKeepsTheExistingReleaseOrder()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>("Assets/MazePuzzle/Resources/MailCatalog.asset");
        Assert.That(catalog, Is.Not.Null);
        Assert.That(GameFlow.Inbox, Is.EqualTo(catalog));

        Assert.That(catalog.GetAvailableMails(0).Select(mail => mail.Id), Is.EqualTo(new[] { "mail-01" }));
        Assert.That(catalog.GetAvailableMails(1).Select(mail => mail.Id), Is.EqualTo(new[] { "mail-02", "mail-01" }));

        var allMails = catalog.GetAvailableMails(2);
        Assert.That(allMails.Select(mail => mail.Id), Is.EqualTo(new[] { "mail-02", "mail-01" }));
        Assert.That(allMails.Select(mail => mail.Attachment),
            Is.EqualTo(new[] { "TRACE_SPEC_Rev2.0.pdf", "TRACE_SPEC_Rev1.0.pdf" }));
        Assert.That(catalog.GetAvailableMails(7).Select(mail => mail.Id), Is.EqualTo(allMails.Select(mail => mail.Id)));
        allMails = catalog.GetAvailableMails(8);
        Assert.That(allMails.Select(mail => mail.Id), Is.EqualTo(new[] { "mail-04", "mail-02", "mail-01" }));
        Assert.That(allMails[0].Attachment, Is.EqualTo("TRACE_SPEC_Rev3.0.pdf"));
        Assert.That(catalog.GetAvailableMails(10).Select(mail => mail.Id), Is.EqualTo(allMails.Select(mail => mail.Id)));
        allMails = catalog.GetAvailableMails(11);
        Assert.That(allMails.Select(mail => mail.Id), Is.EqualTo(new[] { "mail-06", "mail-04", "mail-02", "mail-01" }));
        Assert.That(allMails[0].Attachment, Is.EqualTo("TRACE_SPEC_Rev4.0.pdf"));
        Assert.That(catalog.GetAvailableMails(13)[0].Id, Is.EqualTo("mail-06"));
        allMails = catalog.GetAvailableMails(14);
        Assert.That(allMails[0].Id, Is.EqualTo("mail-07"));
        Assert.That(allMails[0].Attachment, Is.EqualTo("TRACE_SPEC_Rev5.0.pdf"));
        Assert.That(catalog.GetAvailableMails(18)[0].Id, Is.EqualTo("mail-07"));
        allMails = catalog.GetAvailableMails(19);
        Assert.That(allMails[0].Id, Is.EqualTo("mail-08"));
        Assert.That(allMails[0].Attachment, Is.EqualTo("TRACE_SPEC_Rev6.0.pdf"));
        Assert.That(catalog.GetAvailableMails(25)[0].Id, Is.EqualTo("mail-08"));
        allMails = catalog.GetAvailableMails(26);
        Assert.That(allMails[0].Id, Is.EqualTo("mail-09"));
        Assert.That(allMails[0].Attachment, Is.Empty);
        foreach (var mail in allMails.Where(mail => !string.IsNullOrEmpty(mail.Attachment)))
            Assert.That(System.IO.File.Exists(MailAttachmentLauncher.ResolvePath(mail.Attachment)), Is.True, mail.Attachment);
        Assert.That(allMails.All(mail => !string.IsNullOrWhiteSpace(mail.Subject) &&
            !string.IsNullOrWhiteSpace(mail.Sender) && !string.IsNullOrWhiteSpace(mail.Body)), Is.True);
    }

    [Test]
    public void UnreadCountUsesTheExistingSavedIdsAndNewlyUnlockedMail()
    {
        GameFlow.ResetForTest();
        try
        {
            Assert.That(GameFlow.UnreadMailCount, Is.EqualTo(1));
            GameFlow.MarkMailRead("mail-01");
            Assert.That(GameFlow.UnreadMailCount, Is.Zero);

            GameFlow.RecordStageClear("straight");
            Assert.That(GameFlow.UnreadMailCount, Is.EqualTo(1));
            GameFlow.MarkMailRead("mail-02");
            Assert.That(GameFlow.UnreadMailCount, Is.Zero);

            GameFlow.RecordStageClear("right-turn");
            Assert.That(GameFlow.UnreadMailCount, Is.Zero);
        }
        finally
        {
            GameFlow.ResetForTest();
        }
    }

    [UnityTest]
    public IEnumerator NewMailIsDeliveredAfterNavigationAndRefreshOnlyUpdatesTheBadge()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Desktop.unity");
        yield return new EnterPlayMode();
        yield return CheckNotificationDelivery();
        yield return new ExitPlayMode();
    }

    private static IEnumerator CheckNotificationDelivery()
    {
        GameFlow.ResetForTest();
        GameFlow.MarkMailRead("mail-01");
        GameFlow.Select();
        yield return WaitForScene("StageSelect");

        var taskbar = Object.FindFirstObjectByType<TaskbarView>();
        GameFlow.RecordStageClear("straight");
        taskbar.Refresh();
        Assert.That(taskbar.unreadBadgeText.text, Is.EqualTo("1"));
        Assert.That(taskbar.mailBalloonButton.gameObject.activeSelf, Is.False);

        GameFlow.Desktop();
        yield return WaitForScene("Desktop");
        taskbar = Object.FindFirstObjectByType<TaskbarView>();
        Assert.That(taskbar.mailBalloonButton.gameObject.activeSelf, Is.True);
        Assert.That(taskbar.mailBalloonSubjectText.text, Is.EqualTo(GameFlow.AvailableMails()[0].Subject));
        Assert.That(GameFlow.IsMailRead("mail-02"), Is.False);

        taskbar.mailBalloonButton.onClick.Invoke();
        yield return WaitForScene("Mail");
        Assert.That(GameFlow.SelectedMailId, Is.EqualTo("mail-02"));
        Assert.That(GameFlow.IsMailRead("mail-02"), Is.True);
        Assert.That(Object.FindFirstObjectByType<TaskbarView>().mailBalloonButton.gameObject.activeSelf, Is.False);
    }

    private static IEnumerator WaitForScene(string sceneName)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 10.0;
        while ((SceneManager.GetActiveScene().name != sceneName || SceneTransitionController.IsLoading) &&
            Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(sceneName));
        Assert.That(SceneTransitionController.IsLoading, Is.False);
        yield return null;
    }
}
