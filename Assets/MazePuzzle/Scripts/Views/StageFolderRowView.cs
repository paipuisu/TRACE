using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // ステージ選択画面左側のフォルダ1行分（フォルダ名・進捗表示・選択状態）を表示する部品
    public sealed class StageFolderRowView : MonoBehaviour
    {
        public Toggle toggle;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private TMP_Text progressText;

        // フォルダの解放・選択状態に応じて文字色・下線／取消線・進捗表示を更新する
        public void SetContent(string folderName, int clearedCount, int totalCount, bool unlocked, bool selected)
        {
            if (labelText)
            {
                labelText.text = folderName;
                labelText.color = selected ? DesignTokens.SkyBlue
                    : unlocked ? DesignTokens.Ink : DesignTokens.StageGray;
                labelText.fontStyle = unlocked ? FontStyles.Underline : FontStyles.Strikethrough;
            }
            if (progressText)
            {
                progressText.text = $"{clearedCount:00} / {totalCount:00}";
                progressText.gameObject.SetActive(selected && totalCount > 0);
            }
            if (toggle) toggle.interactable = unlocked;
        }
    }
}
