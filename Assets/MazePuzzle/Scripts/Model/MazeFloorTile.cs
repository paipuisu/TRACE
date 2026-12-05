using UnityEngine;
using UnityEngine.Tilemaps;

namespace MazePuzzle
{
    [CreateAssetMenu(menuName = "Maze Puzzle/Floor Mark Tile")]
    public sealed class MazeFloorTile : Tile
    {
        public FloorMark mark;
    }
}
