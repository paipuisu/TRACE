using UnityEngine;
using UnityEngine.Tilemaps;

namespace MazePuzzle
{
    // 床・横壁・縦壁のどの Tilemap に塗られたかで見た目を自動切替する共通ブラシタイル
    public sealed class MazeTile : TileBase
    {
        public Sprite paletteIcon;

        // Unity の Tilemap 描画時に呼ばれ、レイヤーと MazeTheme に応じたスプライト・サイズを返す
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData data)
        {
            var map = tilemap.GetComponent<Tilemap>();
            var layout = map ? map.GetComponentInParent<MazeLayout>() : null;
            data.flags = TileFlags.LockTransform;
            data.color = Color.white;
            data.transform = Matrix4x4.identity;
            data.sprite = paletteIcon;
            if (!layout || !layout.theme) return;
            var t = layout.theme;
            bool horizontal = map == layout.horizontalWalls;
            bool vertical = map == layout.verticalWalls;
            data.sprite = horizontal ? t.horizontalWall : vertical ? t.verticalWall : t.floor;
            data.color = horizontal || vertical ? t.wall : t.ground;
            if (!data.sprite) return;
            var bounds = data.sprite.bounds;
            float width = horizontal ? 1 - t.gap : vertical ? t.thickness : 1;
            float height = vertical ? 1 - t.gap : horizontal ? t.thickness : 1;
            var scale = new Vector3(width / bounds.size.x, height / bounds.size.y, 1);
            data.transform = Matrix4x4.TRS(-Vector3.Scale(bounds.center, scale), Quaternion.identity, scale);
        }
    }
}
