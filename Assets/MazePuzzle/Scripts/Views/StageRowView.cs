using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // ステージ選択画面右側のステージ1行分（番号・タイトル・解放状態に応じた高さと装飾）を表示する部品
    public sealed class StageRowView : MonoBehaviour
    {
        public Button button;
        [SerializeField] private TMP_Text numberText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private float regularHeight = 30f, availableHeight = 39f;

        public void SetContent(int number, string title, bool available, Color color, FontStyles decoration)
        {
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                available ? availableHeight : regularHeight);
            numberText.text = $"{number:00}";
            numberText.color = color;
            titleText.text = title;
            titleText.color = color;
            // 下線・取消線ビットだけを差し替え、太字など元のスタイルは保つ
            const FontStyles lineStyles = FontStyles.Underline | FontStyles.Strikethrough;
            titleText.fontStyle = (titleText.fontStyle & ~lineStyles) | decoration;
        }
    }
}
