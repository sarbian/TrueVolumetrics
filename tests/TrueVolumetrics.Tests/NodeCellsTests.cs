using Xunit;

namespace TrueVolumetrics
{
    public class NodeCellsTests
    {
        [Fact]
        public void CellsMatchTheField()
        {
            var field = new CloudField(1, 0.40, 6);
            var cells = new NodeCells();

            // Inside a face, then at a face's corner, where the margin runs past two edges. One instance, refilled.
            foreach (var key in new[] { new NodeKey(0, 3, 3, 4), new NodeKey(2, 3, 7, 7) })
            {
                cells.Fill(field, key);

                Assert.Equal(key, cells.Key);

                int size = NodeKey.Cells << key.Level;
                int compared = 0, filled = 0;

                for (int y = -NodeCells.Margin; y < NodeKey.Cells + NodeCells.Margin; y++)
                    for (int x = -NodeCells.Margin; x < NodeKey.Cells + NodeCells.Margin; x++)
                    {
                        int cx = key.X * NodeKey.Cells + x, cy = key.Y * NodeKey.Cells + y;

                        // Past both edges at once, three faces meet and there is no cell to compare with.
                        if ((cx < 0 || cx >= size) && (cy < 0 || cy >= size))
                            continue;

                        bool expected = field.Filled(key.Face, key.Level, cx, cy);

                        Assert.Equal(expected, cells[x, y]);

                        compared++;

                        if (expected)
                            filled++;
                    }

                Assert.True(compared >= 48 * 48 - 8 * 8, $"only {compared} cells compared");
                Assert.InRange(filled, 1, compared - 1);
            }
        }
    }
}
