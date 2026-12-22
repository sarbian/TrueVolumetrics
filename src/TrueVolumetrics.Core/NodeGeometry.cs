using System.Collections.Generic;

namespace TrueVolumetrics
{
    /// <summary>
    /// The block faces of one node's clouds. A block stands on the directions of its cell's four grid corners, so that
    /// touching blocks share their edges. Only the faces with no block behind them are built, each a quad with its own
    /// four vertices and two triangles, front side out as Unity sees it (clockwise, in its left-handed frame).
    /// Each Build replaces the last one in the same lists, so that once these are large enough nothing is allocated.
    /// </summary>
    public sealed class NodeGeometry
    {
        private const int Points = NodeKey.Cells + 1;

        // The grid's points at the bottom and at the top of the blocks, from Center.
        private readonly Vec3[] _low  = new Vec3[Points * Points];
        private readonly Vec3[] _high = new Vec3[Points * Points];

        /// <summary>The node centre at the clouds' base, from the planet's centre.</summary>
        public Vec3 Center { get; private set; }

        /// <summary>x, y and z of each vertex, from Center.</summary>
        public List<float> Positions { get; } = new List<float>();

        public List<int> Triangles { get; } = new List<int>();

        /// <summary>The cell each vertex belongs to, as y * 32 + x.</summary>
        public List<int> CellOfVertex { get; } = new List<int>();

        public List<bool> UndersideOfVertex { get; } = new List<bool>();

        /// <summary>Whether each vertex is of an upright face. Those of a top are neither side nor underside.</summary>
        public List<bool> SideOfVertex { get; } = new List<bool>();

        public void Build(NodeCells cells, double radius, double baseAltitude, double thickness)
        {
            Positions.Clear();
            Triangles.Clear();
            CellOfVertex.Clear();
            UndersideOfVertex.Clear();
            SideOfVertex.Clear();

            NodeKey key = cells.Key;
            double faceCells = NodeKey.Cells << key.Level;

            double GridU(double x) => (key.X * NodeKey.Cells + x) * 2 / faceCells - 1;
            double GridV(double y) => (key.Y * NodeKey.Cells + y) * 2 / faceCells - 1;

            double baseRadius = radius + baseAltitude;
            Center = CubeSphere.Direction(key.Face, GridU(NodeKey.Cells / 2.0), GridV(NodeKey.Cells / 2.0)) * baseRadius;

            for (int i = 0; i < _low.Length; i++)
            {
                Vec3 dir = CubeSphere.Direction(key.Face, GridU(i % Points), GridV(i / Points));

                _low[i]  = dir * baseRadius - Center;
                _high[i] = dir * (baseRadius + thickness) - Center;
            }

            for (int y = 0; y < NodeKey.Cells; y++)
                for (int x = 0; x < NodeKey.Cells; x++)
                {
                    if (!cells[x, y])
                        continue;

                    int cell = y * NodeKey.Cells + x;

                    // The grid points of the cell: the first digit is the step along u, the second along v.
                    int p00 = y * Points + x, p10 = p00 + 1, p01 = p00 + Points, p11 = p01 + 1;

                    Quad(_high[p00], _high[p10], _high[p11], _high[p01], cell, false, false);
                    Quad(_low[p00], _low[p01], _low[p11], _low[p10], cell, true, false);

                    if (!cells[x - 1, y])
                        Quad(_low[p00], _high[p00], _high[p01], _low[p01], cell, false, true);

                    if (!cells[x + 1, y])
                        Quad(_low[p10], _low[p11], _high[p11], _high[p10], cell, false, true);

                    if (!cells[x, y - 1])
                        Quad(_low[p00], _low[p10], _high[p10], _high[p00], cell, false, true);

                    if (!cells[x, y + 1])
                        Quad(_low[p01], _high[p01], _high[p11], _low[p11], cell, false, true);
                }
        }

        private void Quad(Vec3 a, Vec3 b, Vec3 c, Vec3 d, int cell, bool under, bool upright)
        {
            int first = CellOfVertex.Count;

            Vertex(a, cell, under, upright);
            Vertex(b, cell, under, upright);
            Vertex(c, cell, under, upright);
            Vertex(d, cell, under, upright);

            Triangles.Add(first);
            Triangles.Add(first + 1);
            Triangles.Add(first + 2);
            Triangles.Add(first);
            Triangles.Add(first + 2);
            Triangles.Add(first + 3);
        }

        private void Vertex(Vec3 p, int cell, bool under, bool upright)
        {
            Positions.Add((float)p.X);
            Positions.Add((float)p.Y);
            Positions.Add((float)p.Z);
            CellOfVertex.Add(cell);
            UndersideOfVertex.Add(under);
            SideOfVertex.Add(upright);
        }
    }
}
