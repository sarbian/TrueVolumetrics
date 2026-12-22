using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// Which cells of one node, and of a margin around it, hold a cloud. x runs along u and y along v, 0 to 31 inside
    /// the node and from -Margin to 31 + Margin in all.
    /// </summary>
    public sealed class NodeCells
    {
        public const int Margin = 8;

        private const int Width = NodeKey.Cells + 2 * Margin;

        private readonly bool[] _filled = new bool[Width * Width];

        public NodeKey Key { get; private set; }

        public bool this[int x, int y] => _filled[(y + Margin) * Width + x + Margin];

        public void Fill(CloudField f, NodeKey key)
        {
            Key = key;

            for (int i = 0; i < _filled.Length; i++)
                _filled[i] = f.Filled(key.Face, key.Level,
                    key.X * NodeKey.Cells + i % Width - Margin,
                    key.Y * NodeKey.Cells + i / Width - Margin);
        }

        internal void Fill(NodeKey key, Func<int, int, bool> filled)
        {
            Key = key;

            for (int i = 0; i < _filled.Length; i++)
                _filled[i] = filled(i % Width - Margin, i / Width - Margin);
        }
    }
}
