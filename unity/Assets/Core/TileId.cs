using System;

namespace Shackleton.Core
{
    /// <summary>A square of the map grid. Level n+1 squares are twice as wide as level n squares.</summary>
    public readonly struct TileId : IEquatable<TileId>
    {
        public readonly int Level, X, Y;

        public TileId(int level, int x, int y) { Level = level; X = x; Y = y; }

        public TileId Child(int index) => new TileId(Level - 1, X * 2 + index % 2, Y * 2 + index / 2);
        public bool Equals(TileId other) => Level == other.Level && X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is TileId other && Equals(other);
        public override int GetHashCode() => (Level, X, Y).GetHashCode();
        public override string ToString() => $"{Level}/{X}_{Y}";
    }
}
