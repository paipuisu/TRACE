using TMPro;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace MazePuzzle
{
    // ステージクリア後のリザルト画面（提出行数・基準行数・目標行数・通過テスト一覧）を表示するビュー
    public sealed class ResultView : MonoBehaviour
    {
        public StageCatalog catalog;
        public TMP_Text stageLabel, playerLineCount, baselineLineCount, targetLineCount, baselineStatusText, targetStatusText, passingCasesText;
        public Button retryButton, listButton;
        public Transform resultRowsRoot;
        public ResultRowView resultRowTemplate;

        private void Start()
        {
            var s = GameFlow.Current;
            if (s?.Mode != Mode.Cleared) { GameFlow.Select(); return; }

            int stageIndex = Mathf.Max(0, Array.IndexOf(catalog.stages, s.Stage));
            stageLabel.text = $"{stageIndex + 1:00} / {s.Stage.title}";
            playerLineCount.text = $"{s.Score:00}";
            baselineLineCount.text = $"{s.Stage.benchmark:00}";
            SetAchievement(baselineStatusText, s.Score <= s.Stage.benchmark);

            bool hasTarget = s.Stage.targetLines > 0;
            if (targetLineCount)
            {
                targetLineCount.text = hasTarget ? $"{s.Stage.targetLines:00}" : "--";
                targetLineCount.color = hasTarget ? DesignTokens.Ink : DesignTokens.Dim;
            }
            if (hasTarget) SetAchievement(targetStatusText, s.Score <= s.Stage.targetLines);
            else if (targetStatusText) targetStatusText.text = "";

            passingCasesText.text = $"{s.Passed:00} / {s.Cases.Length:00}";
            retryButton.onClick.AddListener(() => GameFlow.Open(catalog, stageIndex));
            listButton.onClick.AddListener(GameFlow.Select);

            for (int i = 0; i < s.Cases.Length; i++)
            {
                var row = i == 0 ? resultRowTemplate : Instantiate(resultRowTemplate, resultRowsRoot);
                row.name = $"Test {i + 1:00}";
                row.SetCase(i + 1, s.Cases[i].isPublic);
            }
        }

        // 基準行数・目標行数の達成／未達成ラベルと色を設定する
        private static void SetAchievement(TMP_Text label, bool achieved)
        {
            if (!label) return;
            label.text = achieved ? "達成" : "未達成";
            label.color = achieved ? DesignTokens.PassGreen : DesignTokens.Dim;
        }
    }
}
