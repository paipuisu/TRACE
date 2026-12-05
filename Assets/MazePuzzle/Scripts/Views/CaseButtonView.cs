using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // パズル画面上部のテストケース番号ボタン1個分の表示部品
    public sealed class CaseButtonView : MonoBehaviour
    {
        public Button button;
        [SerializeField] private Image border, fill;
        [SerializeField] private TMP_Text label;

        public void SetNumber(int number) => label.text = number.ToString();

        // 枠線・塗りつぶし・番号文字の色をまとめて更新する
        public void SetColors(Color borderColor, Color fillColor, Color textColor)
        {
            border.color = borderColor;
            fill.color = fillColor;
            label.color = textColor;
        }
    }
}
