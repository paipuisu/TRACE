using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    public sealed class ArchiveView : MonoBehaviour
    {
        private static readonly string[] SpecPdfFiles =
        {
            "TRACE_SPEC_Rev1.0.pdf",
            "TRACE_SPEC_Rev2.0.pdf",
            "TRACE_SPEC_Rev3.0.pdf",
            "TRACE_SPEC_Rev4.0.pdf",
            "TRACE_SPEC_Rev5.0.pdf",
            "TRACE_SPEC_Rev6.0.pdf"
        };

        [SerializeField] private StageCatalog catalog;
        [SerializeField] private Button closeButton, openPdfButton, loadAnswersButton;
        [SerializeField] private Button[] folderButtons;
        [SerializeField] private TMP_Text[] folderLabels;
        [SerializeField] private GameObject[] folderIndicators;
        [SerializeField] private TMP_Text folderCount, breadcrumb, fileTitle, answerCount, status, listCount;
        [SerializeField] private GameObject taskbarIndicator, desktopIndicator, quitButton;
        [SerializeField] private Button specFolderButton;
        [SerializeField] private TMP_Text specFolderLabel;
        [SerializeField] private GameObject specFolderIndicator, answerFileCard, applyNote, specFilesRoot;
        [SerializeField] private Button[] specOpenButtons;

        private int selectedFolder = -1;
        private bool viewingSpecs;

        private void Awake()
        {
            closeButton.onClick.AddListener(Close);
            loadAnswersButton.onClick.AddListener(() => ShowLoaded(GameFlow.LoadArchiveAnswers(catalog, selectedFolder)));
            openPdfButton.onClick.AddListener(() =>
            {
                if (!MailAttachmentLauncher.TryOpen($"TRACE_Answers_Folder{selectedFolder + 1:00}.pdf"))
                {
                    status.color = DesignTokens.Red;
                    status.text = "回答集を開けませんでした";
                }
            });
            for (int index = 0; index < folderButtons.Length; index++)
            {
                int folder = index;
                folderButtons[index].onClick.AddListener(() => SelectFolder(folder));
            }
            if (specFolderButton) specFolderButton.onClick.AddListener(SelectSpecs);
            if (specOpenButtons != null)
            {
                for (int index = 0; index < specOpenButtons.Length && index < SpecPdfFiles.Length; index++)
                {
                    string pdfName = SpecPdfFiles[index];
                    if (specOpenButtons[index])
                    {
                        specOpenButtons[index].onClick.AddListener(() =>
                        {
                            if (!MailAttachmentLauncher.TryOpen(pdfName))
                            {
                                status.color = DesignTokens.Red;
                                status.text = "技術仕様書を開けませんでした";
                            }
                        });
                    }
                }
            }
        }

        internal void BindTaskbarIndicator(GameObject indicator)
        {
            if (indicator) taskbarIndicator = indicator;
        }

        internal void Open()
        {
            if (!GameFlow.DeveloperMode || gameObject.activeSelf) return;
            gameObject.SetActive(true);
            if (taskbarIndicator) taskbarIndicator.SetActive(true);
            desktopIndicator.SetActive(false);
            quitButton.SetActive(false);
            int count = 0;
            int firstFolder = -1;
            for (int index = 0; index < folderButtons.Length; index++)
            {
                bool hasStages = catalog.GetFolderStages(index).Length > 0;
                folderButtons[index].gameObject.SetActive(hasStages);
                if (!hasStages) continue;
                if (firstFolder < 0) firstFolder = index;
                folderLabels[index].text = catalog.GetFolderName(index);
                count++;
            }
            if (specFolderButton)
            {
                specFolderButton.gameObject.SetActive(true);
                count++;
            }
            folderCount.text = $"{count}件";
            if (viewingSpecs && specFolderButton) SelectSpecs();
            else SelectFolder(selectedFolder < 0 ? firstFolder : selectedFolder);
        }

        private void Close()
        {
            if (taskbarIndicator) taskbarIndicator.SetActive(false);
            desktopIndicator.SetActive(true);
            quitButton.SetActive(true);
            gameObject.SetActive(false);
        }

        private void SelectFolder(int index)
        {
            if (index < 0) return;
            viewingSpecs = false;
            selectedFolder = index;
            for (int i = 0; i < folderButtons.Length; i++)
            {
                bool selected = i == index;
                folderButtons[i].image.color = selected ? DesignTokens.Editor : Color.clear;
                folderLabels[i].color = selected ? DesignTokens.Ink : DesignTokens.Dim;
                folderIndicators[i].SetActive(selected);
            }
            SetSpecFolderSelected(false);
            SetContentMode(specs: false);
            int count = catalog.GetFolderStages(index).Length;
            int first = catalog.GlobalStageIndex(index, 0) + 1;
            breadcrumb.text = catalog.GetFolderName(index);
            if (listCount) listCount.text = "1件";
            fileTitle.text = $"行動モード{first:00}–{first + count - 1:00} 回答集";
            answerCount.text = $"{count}件のお手本コード";
            ShowLoaded(GameFlow.LoadedAnswerCount(index));
        }

        // 技術仕様書（全バージョン一覧）フォルダを表示する
        private void SelectSpecs()
        {
            viewingSpecs = true;
            for (int i = 0; i < folderButtons.Length; i++)
            {
                folderButtons[i].image.color = Color.clear;
                folderLabels[i].color = DesignTokens.Dim;
                folderIndicators[i].SetActive(false);
            }
            SetSpecFolderSelected(true);
            SetContentMode(specs: true);
            breadcrumb.text = "技術仕様書";
            if (listCount) listCount.text = $"{SpecPdfFiles.Length}件";
            status.text = "";
        }

        private void SetSpecFolderSelected(bool selected)
        {
            if (!specFolderButton) return;
            specFolderButton.image.color = selected ? DesignTokens.Editor : Color.clear;
            if (specFolderLabel) specFolderLabel.color = selected ? DesignTokens.Ink : DesignTokens.Dim;
            if (specFolderIndicator) specFolderIndicator.SetActive(selected);
        }

        private void SetContentMode(bool specs)
        {
            if (answerFileCard) answerFileCard.SetActive(!specs);
            if (loadAnswersButton) loadAnswersButton.gameObject.SetActive(!specs);
            if (applyNote) applyNote.SetActive(!specs);
            if (specFilesRoot) specFilesRoot.SetActive(specs);
        }

        private void ShowLoaded(int count)
        {
            status.color = DesignTokens.PassGreen;
            status.text = count > 0 ? $"{catalog.GetFolderName(selectedFolder)} のお手本コードを{count}件読み込みました" : "";
        }
    }
}
