using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // ステージ選択画面の左フォルダ一覧と右ステージ一覧、およびクレジット表示を制御するビュー
    public sealed class StageSelectView : MonoBehaviour
    {
        public StageCatalog catalog;
        public TMP_Text creditsBodyText;
        public Button exitButton;
        public StageFolderRowView folderRowTemplate;
        public Transform folderListRoot;
        public StageRowView stageRowTemplate;
        public Transform stageListRoot;
        public readonly List<Button> StageButtons = new List<Button>();
        public readonly List<StageFolderRowView> FolderRows = new List<StageFolderRowView>();

        private readonly List<StageRowView> stageRows = new List<StageRowView>();
        private int selectedFolderIndex;

        private bool IsFolderAvailable(int index) => GameFlow.DeveloperMode
            ? catalog.GetFolderStages(index).Length > 0
            : catalog.FolderUnlocked(index, GameFlow.IsStageCleared);

        private void Start()
        {
            exitButton.onClick.AddListener(GameFlow.Desktop);
            string noticePath = Path.Combine(Application.streamingAssetsPath, "THIRD_PARTY_NOTICES.txt");
            if (creditsBodyText && File.Exists(noticePath))
                creditsBodyText.text = File.ReadAllText(noticePath);

            int initialFolder = GameFlow.SelectedFolderIndex;
            if (!IsFolderAvailable(initialFolder))
                initialFolder = 0;

            BuildFolders(initialFolder);
            SelectFolder(initialFolder);
        }

        // 左パネルにフォルダ行を生成し、トグル切替で右側一覧を切り替えるイベントを登録する
        private void BuildFolders(int initialFolder)
        {
            if (!folderRowTemplate || !folderListRoot) return;
            FolderRows.Clear();
            int folderCount = catalog.FolderCount;
            for (int f = 0; f < folderCount; f++)
            {
                int folderIndex = f;
                var row = f == 0 ? folderRowTemplate : Instantiate(folderRowTemplate, folderListRoot);
                row.name = $"Folder{f + 1}";
                row.gameObject.SetActive(true);
                row.toggle.onValueChanged.RemoveAllListeners();
                row.toggle.SetIsOnWithoutNotify(f == initialFolder);
                row.toggle.onValueChanged.AddListener(isOn =>
                {
                    if (isOn && selectedFolderIndex != folderIndex)
                        SelectFolder(folderIndex);
                });
                FolderRows.Add(row);
            }
        }

        // 指定フォルダを選択状態にし、左の見た目と右のステージ一覧を更新する
        public void SelectFolder(int folderIndex)
        {
            selectedFolderIndex = folderIndex;
            GameFlow.SelectedFolderIndex = folderIndex;
            RefreshFolders();
            RebuildStageList(folderIndex);
        }

        // 全フォルダ行のクリア数・解放状態・選択状態を最新化する
        private void RefreshFolders()
        {
            for (int f = 0; f < FolderRows.Count; f++)
            {
                var folderStages = catalog.GetFolderStages(f);
                // LINQ: このフォルダ内でクリア済みのステージ件数を数える
                int clearedCount = folderStages.Count(s => s && GameFlow.IsStageCleared(s.stageId));
                bool unlocked = IsFolderAvailable(f);
                bool selected = f == selectedFolderIndex;
                FolderRows[f].SetContent(catalog.GetFolderName(f), clearedCount, folderStages.Length, unlocked, selected);
                FolderRows[f].toggle.SetIsOnWithoutNotify(selected);
            }
        }

        // 選択中フォルダのステージ一覧に合わせて右側リストの行を再利用・生成して並べ直す
        private void RebuildStageList(int folderIndex)
        {
            StageButtons.Clear();
            var folderStages = catalog.GetFolderStages(folderIndex);

            for (int i = 0; i < folderStages.Length; i++)
            {
                var stage = folderStages[i];
                int globalIndex = catalog.GlobalStageIndex(folderIndex, i);
                StageRowView row;
                if (i < stageRows.Count)
                {
                    row = stageRows[i];
                }
                else
                {
                    row = i == 0 ? stageRowTemplate : Instantiate(stageRowTemplate, stageListRoot);
                    stageRows.Add(row);
                }

                row.gameObject.SetActive(true);
                row.name = "Stage " + stage.stageId;

                bool cleared = GameFlow.IsStageCleared(stage.stageId);
                bool unlocked = GameFlow.DeveloperMode || catalog.Unlocked(globalIndex, GameFlow.IsStageCleared);
                bool available = unlocked && !cleared;
                var color = available ? DesignTokens.SkyBlue
                    : cleared ? DesignTokens.StageGray : DesignTokens.LockedStageInk;
                var decoration = unlocked || cleared ? FontStyles.Underline : FontStyles.Strikethrough;

                row.SetContent(globalIndex + 1, stage.title, available, color, decoration);
                row.button.onClick.RemoveAllListeners();
                row.button.interactable = unlocked;
                if (unlocked) row.button.onClick.AddListener(() => GameFlow.Open(catalog, globalIndex));
                StageButtons.Add(row.button);
            }

            // 前のフォルダより行数が減った分は破棄せず非表示にして再利用に備える
            for (int i = folderStages.Length; i < stageRows.Count; i++)
                stageRows[i].gameObject.SetActive(false);

            if (folderStages.Length == 0 && stageRows.Count == 0 && stageRowTemplate)
                stageRowTemplate.gameObject.SetActive(false);
        }
    }
}
