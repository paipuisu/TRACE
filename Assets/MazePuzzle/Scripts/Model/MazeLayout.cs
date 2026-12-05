using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace MazePuzzle
{
    // Tilemap で迷路ケースを編集・描画し、実行用の Maze モデルへ変換するコンポーネント
    // [ExecuteAlways] により、Play していないエディタ編集中も見た目が即時更新される
    [ExecuteAlways]
    public sealed class MazeLayout : MonoBehaviour
    {
        public MazeTheme theme;
        public Tilemap floor, horizontalWalls, verticalWalls;
        public Tilemap floorMarks;
        public Transform start, goal;
        public Heading facing;
        public MazeTile brush;
        private GameObject playerVisual, goalVisual, startVisual;
        private GameObject playerSource, goalSource, startSource;

        public static Vector3Int Index(Cell cell) => new Vector3Int(cell.x, cell.y, 0);
        public static Vector3 Center(Cell cell) => new Vector3(cell.x + .5f, cell.y + .5f, 0);

        // マーカーのローカル座標からマス座標を求める（Prefab アセット直読み時はワールド座標がないため localPosition を使用）
        public Cell MarkerCell(Transform marker)
        {
            var p = marker.localPosition;
            return new Cell(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
        }

        // 指定マスの指定方向にある壁の Tilemap とタイル座標を返す（水平壁(x,y)は上辺、垂直壁(x,y)は右辺に対応）
        public Tilemap WallAt(Cell cell, Heading dir, out Vector3Int index)
        {
            index = Index(cell);
            if (dir == Heading.West) index += Vector3Int.left;
            if (dir == Heading.South) index += Vector3Int.down;
            return dir == Heading.West || dir == Heading.East ? verticalWalls : horizontalWalls;
        }

        // 現在の Tilemap 配置を検証しながら実行用の Maze オブジェクトを構築する
        public Maze Build()
        {
            var first = MarkerCell(start);
            var last = MarkerCell(goal);
            if (!floor.HasTile(Index(first)) || !floor.HasTile(Index(last)))
                throw new InvalidOperationException(name + "：Start と Goal を床の上に配置してください。");
            var maze = new Maze(first, facing, last);
            foreach (var pos in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(pos)) continue;
                var c = new Cell(pos.x, pos.y);
                maze.AddPassage(c, c);
                if (floorMarks && floorMarks.GetTile<MazeFloorTile>(pos) is MazeFloorTile mark)
                    maze.SetFloor(c, mark.mark);
                for (int i = 0; i < 4; i++)
                {
                    var dir = (Heading)i;
                    var neighbor = c.Neighbor(dir);
                    var layer = WallAt(c, dir, out var edge);
                    if (layer.HasTile(edge)) continue;
                    if (!floor.HasTile(Index(neighbor)))
                        throw new InvalidOperationException($"{name}：({c.x},{c.y}) {dir} の外周壁がありません。");
                    if (dir == Heading.North || dir == Heading.East) maze.AddPassage(c, neighbor);
                }
            }
            return maze;
        }

        // 床の外周に壁タイルを自動補完し、床に接していない余分な壁を削除する
        public void CompletePerimeter()
        {
            foreach (var map in new[] { horizontalWalls, verticalWalls })
                foreach (var p in map.cellBounds.allPositionsWithin)
                {
                    var next = p + (map == horizontalWalls ? Vector3Int.up : Vector3Int.right);
                    if (map.HasTile(p) && !floor.HasTile(p) && !floor.HasTile(next)) map.SetTile(p, null);
                }
            foreach (var pos in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(pos)) continue;
                var c = new Cell(pos.x, pos.y);
                for (int i = 0; i < 4; i++)
                {
                    var dir = (Heading)i;
                    if (!floor.HasTile(Index(c.Neighbor(dir))))
                        WallAt(c, dir, out var edge).SetTile(edge, brush);
                }
            }
        }

        private void OnEnable() => RefreshAppearance();
#if UNITY_EDITOR
        // Inspector 変更直後は生成・破棄が制限されるため delayCall で次フレームに見た目を更新する
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= RefreshAppearance;
            UnityEditor.EditorApplication.delayCall += RefreshAppearance;
        }
#endif

        // テーマの色・スプライトと Start/Player/Goal の見た目オブジェクトを最新化する
        public void RefreshAppearance()
        {
            if (!this || !gameObject.scene.IsValid() || !isActiveAndEnabled || !theme || !start || !goal) return;
            floor.RefreshAllTiles();
            horizontalWalls.RefreshAllTiles();
            verticalWalls.RefreshAllTiles();
            if (floorMarks) floorMarks.RefreshAllTiles();
            SyncTileColors(floor, theme.ground);
            SyncTileColors(horizontalWalls, theme.wall);
            SyncTileColors(verticalWalls, theme.wall);
            BindVisual(ref startVisual, ref startSource, start, theme.startMarker);
            BindVisual(ref playerVisual, ref playerSource, start, theme.player);
            BindVisual(ref goalVisual, ref goalSource, goal, theme.goal);
            if (playerVisual) playerVisual.transform.localRotation = Quaternion.Euler(0, 0, -90 * (int)facing);
        }

        private static void SyncTileColors(Tilemap map, Color color)
        {
            foreach (var pos in map.cellBounds.allPositionsWithin)
            {
                if (!map.HasTile(pos)) continue;
                map.SetTileFlags(pos, TileFlags.LockTransform);
                map.SetColor(pos, color);
            }
        }

        // プレハブを保存対象外のプレビュー用オブジェクト（DontSave）として差し替える
        private void BindVisual(ref GameObject view, ref GameObject source, Transform anchor, GameObject prefab)
        {
            if (view && source == prefab) return;
            RemoveVisual(view);
            source = prefab;
            view = prefab ? Instantiate(prefab, anchor, false) : null;
            if (view) view.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
        }

        private void OnDisable()
        {
            RemoveVisual(startVisual);
            RemoveVisual(playerVisual);
            RemoveVisual(goalVisual);
        }

        private static void RemoveVisual(GameObject view)
        {
            if (!view) return;
            if (Application.IsPlaying(view)) Destroy(view);
            else DestroyImmediate(view);
        }

        // プレイヤーの見た目オブジェクトを指定マス・指定向きへ配置する
        public void Pose(Cell position, Heading direction)
        {
            if (!playerVisual) return;
            playerVisual.transform.position = floor.GetCellCenterWorld(Index(position));
            playerVisual.transform.rotation = transform.rotation * Quaternion.Euler(0, 0, -90 * (int)direction);
        }

        // 実行中・デモ中の床マーカー状態に合わせて FloorMarks タイルマップをリアルタイム同期する
        public void SyncFloorMarks(Func<Cell, FloorMark> getMark)
        {
            if (!floor || !theme || getMark == null) return;
            foreach (var pos in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(pos)) continue;
                var mark = getMark(new Cell(pos.x, pos.y));
                if (!floorMarks)
                {
                    if (mark == FloorMark.None) continue;
                    EnsureRuntimeFloorMarks();
                }
                TileBase desired = mark == FloorMark.Yellow ? theme.yellowFloorTile
                    : mark == FloorMark.Green ? theme.greenFloorTile : null;
                if (floorMarks.GetTile(pos) != desired) floorMarks.SetTile(pos, desired);
            }
        }

        // FloorMarks レイヤーを持たない旧プレハブ上で書き込みが行われたとき用の描画レイヤーを生成する
        private void EnsureRuntimeFloorMarks()
        {
            var layer = new GameObject("FloorMarks");
            layer.transform.SetParent(transform, false);
            floorMarks = layer.AddComponent<Tilemap>();
            floorMarks.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            var renderer = layer.AddComponent<TilemapRenderer>();
            var floorRenderer = floor.GetComponent<TilemapRenderer>();
            if (floorRenderer) renderer.sharedMaterial = floorRenderer.sharedMaterial;
            renderer.sortingOrder = 1;
        }
    }
}
