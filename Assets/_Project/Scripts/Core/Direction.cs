using UnityEngine;

namespace Dacapo
{
    public enum Direction { Up, Down, Left, Right }

    internal static class DirectionExtensions
    {
        public static Vector2Int ToVector(this Direction direction)
        {
            return direction switch
            {
                Direction.Up => new Vector2Int(0, -1),
                Direction.Down => new Vector2Int(0, 1),
                Direction.Left => Vector2Int.left,
                _ => Vector2Int.right
            };
        }
    }
}
