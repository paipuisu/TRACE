using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // リザルト画面のテスト通過一覧1行分（ケース番号・公開／未公開）を表示する部品
    public sealed class ResultRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text numberText, typeText;

        public void SetCase(int number, bool isPublic)
        {
            numberText.text = $"{number:00}";
            typeText.text = isPublic ? "公開" : "未公開";
        }
    }
}
