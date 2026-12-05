using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace MazePuzzle
{
    // パズル画面の迷路ボード（タイルマップ・ロボット・軌跡ライン）の描画とカメラ調整を担当するビュー
    public sealed class BoardViewport : MonoBehaviour
    {
        public Camera boardCamera;
        public MazeLayout preview;
        [SerializeField] private LineRenderer referenceLine, trail, mistake;

        private MazeLayout displayedAsset;
        private Material referenceFallback;
        private Tilemap highlightLayer;
        private Vector3Int highlightIndex;

        private void Awake() => referenceFallback = referenceLine.sharedMaterial;

        // 指定された迷路レイアウトプレハブを差し替え、見た目・カメラ・ラインを初期化する
        public void Show(MazeLayout asset)
        {
            if (displayedAsset == asset) return;
            if (preview) { preview.gameObject.SetActive(false); Destroy(preview.gameObject); }
            highlightLayer = null;
            displayedAsset = asset;
            preview = Instantiate(asset, transform, false);
            preview.RefreshAppearance();
            Frame();
            var dashedMaterial = preview.theme ? preview.theme.dashedMaterial : null;
            referenceLine.sharedMaterial = dashedMaterial ? dashedMaterial : referenceFallback;
            referenceLine.positionCount = trail.positionCount = mistake.positionCount = 0;
        }

        // 迷路の床サイズに合わせて 2D カメラの位置と表示倍率（orthographicSize）を自動調整する
        public void Frame()
        {
            if (!preview || !boardCamera) return;
            boardCamera.backgroundColor = DesignTokens.Bg;
            var b = preview.floor.localBounds;
            var center = preview.floor.transform.TransformPoint(b.center);
            boardCamera.transform.position = new Vector3(center.x, center.y, -10);
            float aspect = boardCamera.targetTexture ? (float)boardCamera.targetTexture.width / boardCamera.targetTexture.height : 856f / 546f;
            float padY = Mathf.Max(0.85f, b.size.y * 0.16f);
            float padX = Mathf.Max(0.85f, b.size.x * 0.16f);
            boardCamera.orthographicSize = Mathf.Max(1.8f, (b.size.y + padY) / 2f, (b.size.x + padX) / (2f * aspect));
        }

        // 現在のセッション状態に応じて、ロボット位置・模範経路・走行軌跡・衝突壁の赤強調を更新する
        public void Display(StageSession s)
        {
            Show(s.Cases[s.CaseIndex].layout);
            var a = s.Attempt;
            var t = preview.theme;

            // 前回赤く塗った壁があれば元の壁色へ戻す
            if (highlightLayer) highlightLayer.SetColor(highlightIndex, t.wall);
            highlightLayer = null;

            bool useAttempt = a != null && s.Mode != Mode.Edit;
            bool showActual = a != null && (s.Mode == Mode.Run || s.Mode == Mode.Paused || s.Mode == Mode.Failed || s.Mode == Mode.Cleared);
            preview.Pose(useAttempt ? a.Machine.Position : s.Board.Start, useAttempt ? a.Machine.Facing : s.Board.Facing);
            // 行動記録の再生（デモ）ではお手本が置いた床マーカーを見せず、自分のコード実行時のみリアルタイム反映する
            preview.SyncFloorMarks(showActual ? (System.Func<Cell, FloorMark>)a.Machine.GetFloor : s.Board.GetFloor);

            // 公開ケースのみ点線の模範経路を表示する（デモ中は現在進んだ分まで）
            var refCells = !s.Cases[s.CaseIndex].isPublic ? null
                : s.Mode == Mode.Demo && a != null ? a.Trail
                : s.ReferenceRoute(s.CaseIndex);
            SetLine(referenceLine, refCells, refCells?.Count ?? 0, t.reference);

            if (!showActual) { trail.positionCount = mistake.positionCount = 0; return; }

            // 経路不一致時は最後の1歩だけ赤線（mistake）で分けて描く
            bool wrong = a.Result == Outcome.WrongRoute && a.Trail.Count >= 2;
            SetLine(trail, a.Trail, wrong ? a.Trail.Count - 1 : a.Trail.Count, s.Mode == Mode.Failed ? t.matched : t.trail);
            SetLine(mistake, wrong ? new[] { a.Trail[a.Trail.Count - 2], a.Trail[a.Trail.Count - 1] } : null, wrong ? 2 : 0, t.error);

            // 壁衝突時はぶつかった壁タイルだけ Tilemap.SetColor で赤く強調する
            if (a.Result == Outcome.Wall)
            {
                highlightLayer = preview.WallAt(a.Last.Position, a.Last.Facing, out highlightIndex);
                if (highlightLayer) highlightLayer.SetColor(highlightIndex, t.error);
            }
        }

        // マス座標のリストを LineRenderer の頂点へ変換して描画する
        private static void SetLine(LineRenderer line, IReadOnlyList<Cell> cells, int count, Color color)
        {
            if (cells == null || count <= 1) { line.positionCount = 0; return; }
            line.positionCount = count;
            line.startColor = line.endColor = color;
            for (int i = 0; i < count; i++) line.SetPosition(i, MazeLayout.Center(cells[i]));
        }
    }
}
