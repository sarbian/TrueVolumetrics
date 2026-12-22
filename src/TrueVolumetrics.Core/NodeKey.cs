using System;

namespace TrueVolumetrics
{
    /// <summary>A node of a face's quadtree: at Level, the face holds 2^Level by 2^Level nodes of Cells by Cells cells.</summary>
    public readonly struct NodeKey : IEquatable<NodeKey>
    {
        public const int Cells = 32;

        public readonly int Face;
        public readonly int Level;
        public readonly int X;
        public readonly int Y;

        public NodeKey(int face, int level, int x, int y)
        {
            Face  = face;
            Level = level;
            X     = x;
            Y     = y;
        }

        /// <summary>One of the four children: bit 0 of i is the half along u, bit 1 the half along v.</summary>
        public NodeKey Child(int i) => new NodeKey(Face, Level + 1, 2 * X + (i & 1), 2 * Y + (i >> 1));

        /// <summary>Whether the two cover some of the same ground: they are one node, or one is inside the other.</summary>
        public bool Overlaps(NodeKey other)
        {
            if (Level > other.Level)
                return other.Overlaps(this);

            int deeper = other.Level - Level;

            return Face == other.Face && X == other.X >> deeper && Y == other.Y >> deeper;
        }

        public bool Equals(NodeKey other) => Face == other.Face && Level == other.Level && X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is NodeKey other && Equals(other);

        public override int GetHashCode() => (((Face * 397) ^ Level) * 397 ^ X) * 397 ^ Y;

        public override string ToString() => $"face {Face} level {Level} ({X}, {Y})";
    }
}
