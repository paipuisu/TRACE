using UnityEngine;

namespace MazePuzzle
{
    // 迷路盤面の見た目（スプライト・色・壁の太さや隙間）をまとめて定義する ScriptableObject
    [CreateAssetMenu(menuName = "Maze Puzzle/Theme")]
    public sealed class MazeTheme : ScriptableObject
    {
        public Sprite floor, horizontalWall, verticalWall;
        public MazeFloorTile yellowFloorTile, greenFloorTile;
        public GameObject player, goal, startMarker;
        public Material dashedMaterial;
        public Color ground = Color.white;
        public Color wall = new Color32(0xF0, 0xEF, 0xE9, 0xFF);
        public Color trail = new Color32(0xF0, 0xEF, 0xE9, 0xFF);
        public Color matched = new Color32(0xA6, 0xA3, 0x9E, 0xFF);
        public Color reference = new Color32(0x9B, 0x99, 0x90, 0xFF);
        public Color error = new Color32(0xF0, 0x4B, 0x4D, 0xFF);
        [Tooltip("壁の端どうしの隙間（マス単位）。両端に半分ずつ余白が入ります。")]
        [Range(.015f, .3f)] public float gap = 8f / 94f;
        [Range(.015f, .18f)] public float thickness = 5f / 94f;

#if UNITY_EDITOR
        // エディタでテーマの数値を変えたとき、このテーマを使う全迷路の見た目を即時更新する
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= RefreshViews;
            UnityEditor.EditorApplication.delayCall += RefreshViews;
        }

        private void RefreshViews()
        {
            if (!this) return;
            foreach (var board in Resources.FindObjectsOfTypeAll<MazeLayout>())
                if (board.theme == this && board.gameObject.scene.IsValid()) board.RefreshAppearance();
        }
#endif
    }
}
