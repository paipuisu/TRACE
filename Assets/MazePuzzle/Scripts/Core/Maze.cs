using System;
using System.Collections.Generic;

namespace MazePuzzle
{
    // 盤面上の向き（北・東・南・西を時計回り順に定義）
    public enum Heading { North, East, South, West }

    public enum FloorMark { None, Yellow, Green }

    // 迷路上の1マス座標を表す構造体
    [Serializable]
    public struct Cell : IEquatable<Cell>
    {
        public int x, y;
        public Cell(int x, int y) { this.x = x; this.y = y; }
        public bool Equals(Cell other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => unchecked(x * 397 ^ y);

        // 指定した向きに1マス隣り合う座標を返す
        public Cell Neighbor(Heading heading)
        {
            switch (heading)
            {
                case Heading.North: return new Cell(x, y + 1);
                case Heading.East: return new Cell(x + 1, y);
                case Heading.South: return new Cell(x, y - 1);
                default: return new Cell(x - 1, y);
            }
        }
    }

    // 1つのテストケース分の迷路構造（マスと通路のつながり）を保持する純C#モデル
    public sealed class Maze
    {
        // A↔Bの向きを問わず同じ1本の通路として扱うため、正規化したペアで管理する
        private readonly HashSet<(Cell, Cell)> passages = new HashSet<(Cell, Cell)>();
        private readonly HashSet<Cell> cells = new HashSet<Cell>();
        private readonly Dictionary<Cell, FloorMark> floorMarks = new Dictionary<Cell, FloorMark>();
        public IEnumerable<Cell> Cells => cells;
        public Cell Start { get; }
        public Heading Facing { get; }
        public Cell Goal { get; }

        public Maze(Cell start, Heading facing, Cell goal)
        {
            if (start.Equals(goal)) throw new ArgumentException("開始マスとゴールが同じです");
            Start = start;
            Facing = facing;
            Goal = goal;
        }

        // 2マス間の通路キーを常に小さい座標が先になるよう揃える
        private static (Cell, Cell) Edge(Cell a, Cell b) =>
            a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);

        // 指定マスから指定方向へ壁がなく進めるかを返す
        public bool Open(Cell from, Heading direction) => passages.Contains(Edge(from, from.Neighbor(direction)));

        public FloorMark GetFloor(Cell cell) =>
            floorMarks.TryGetValue(cell, out FloorMark mark) ? mark : FloorMark.None;

        public void SetFloor(Cell cell, FloorMark mark)
        {
            if (mark == FloorMark.None) floorMarks.Remove(cell);
            else floorMarks[cell] = mark;
        }

        // 縦または横の直線区間にあるマスと通路をまとめて登録する
        public void AddPassage(Cell from, Cell to)
        {
            if (from.x != to.x && from.y != to.y) throw new ArgumentException("通路は縦または横に指定してください");
            int dx = Math.Sign(to.x - from.x), dy = Math.Sign(to.y - from.y);
            cells.Add(from);
            while (!from.Equals(to))
            {
                var next = new Cell(from.x + dx, from.y + dy);
                passages.Add(Edge(from, next));
                cells.Add(next);
                from = next;
            }
        }
    }
}
