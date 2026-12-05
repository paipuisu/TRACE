using System;
using System.Collections.Generic;
using UnityEngine;

namespace MazePuzzle
{
    // ステージ選択画面の1フォルダ（章）分の名前と所属ステージ一覧
    [Serializable]
    public sealed class StageFolder
    {
        public string name = "folder 1";
        public PuzzleStage[] stages = Array.Empty<PuzzleStage>();
    }

    // 全ステージの並び順・フォルダ分け・解放条件を管理する ScriptableObject
    [CreateAssetMenu(menuName = "Maze Puzzle/Stage Catalog")]
    public sealed class StageCatalog : ScriptableObject
    {
        public StageFolder[] folders = Array.Empty<StageFolder>();
        // 全フォルダのステージを1列に連結した内部配列（Inspector 非表示・OnValidate で自動同期）
        [HideInInspector] public PuzzleStage[] stages = Array.Empty<PuzzleStage>();

        public int FolderCount => folders != null && folders.Length > 0 ? folders.Length : 1;

        public string GetFolderName(int folderIndex)
        {
            if (folders != null && folderIndex >= 0 && folderIndex < folders.Length)
                return string.IsNullOrWhiteSpace(folders[folderIndex]?.name) ? $"folder {folderIndex + 1}" : folders[folderIndex].name;
            return "folder 1";
        }

        public PuzzleStage[] GetFolderStages(int folderIndex)
        {
            if (folders != null && folders.Length > 0)
            {
                if (folderIndex < 0 || folderIndex >= folders.Length) return Array.Empty<PuzzleStage>();
                return folders[folderIndex]?.stages ?? Array.Empty<PuzzleStage>();
            }
            return folderIndex == 0 ? (stages ?? Array.Empty<PuzzleStage>()) : Array.Empty<PuzzleStage>();
        }

        // フォルダ番号とフォルダ内番号から、全ステージ通し番号（0始まり）を計算する
        public int GlobalStageIndex(int folderIndex, int localIndex)
        {
            if (folders == null || folders.Length == 0) return folderIndex == 0 ? localIndex : -1;
            if (folderIndex < 0 || folderIndex >= folders.Length) return -1;
            int offset = 0;
            for (int f = 0; f < folderIndex; f++)
                offset += folders[f]?.stages?.Length ?? 0;
            var list = folders[folderIndex]?.stages;
            if (list == null || localIndex < 0 || localIndex >= list.Length) return -1;
            return offset + localIndex;
        }

        // 指定したステージが属するフォルダ番号を返す
        public int FolderOfStage(PuzzleStage stage)
        {
            if (!stage || folders == null || folders.Length == 0) return 0;
            for (int f = 0; f < folders.Length; f++)
            {
                var list = folders[f]?.stages;
                if (list != null && Array.IndexOf(list, stage) >= 0) return f;
            }
            return 0;
        }

        // フォルダ内にステージがあり、その先頭ステージが解放済みなら true を返す
        public bool FolderUnlocked(int folderIndex, Func<string, bool> isStageCleared)
        {
            var list = GetFolderStages(folderIndex);
            if (list.Length == 0) return false;
            int firstGlobal = GlobalStageIndex(folderIndex, 0);
            return Unlocked(firstGlobal, isStageCleared);
        }

        // 最初のステージ、または1つ前のステージがクリア済みなら解放済みと判定する
        public bool Unlocked(int index, Func<string, bool> isStageCleared) =>
            stages != null && index >= 0 && index < stages.Length && (index == 0 || isStageCleared(stages[index - 1].stageId));

        // folders に登録されたステージを先頭から順に並べて stages 配列へ同期する
        public void SyncStagesFromFolders()
        {
            if (folders == null || folders.Length == 0) return;
            var all = new List<PuzzleStage>();
            foreach (var folder in folders)
                if (folder?.stages != null)
                    foreach (var stage in folder.stages)
                        if (stage) all.Add(stage);
            stages = all.ToArray();
        }

        // Inspector で編集されたときに stages を自動同期し、stageId の重複を検知する（Unity エディタ機能）
        private void OnValidate()
        {
            SyncStagesFromFolders();
            var ids = new HashSet<string>();
            foreach (var stage in stages ?? Array.Empty<PuzzleStage>())
                if (stage && (string.IsNullOrWhiteSpace(stage.stageId) || !ids.Add(stage.stageId)))
                    Debug.LogError("ステージには重複しない固定IDが必要です。", stage);
        }
    }
}
