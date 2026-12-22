using Xunit;

namespace TrueVolumetrics
{
    public class NodeKeyTests
    {
        [Fact]
        public void OverlapsItsAncestorsAndDescendants()
        {
            var key = new NodeKey(3, 2, 1, 2);

            Assert.True(key.Overlaps(key));

            for (int i = 0; i < 4; i++)
            {
                Assert.True(key.Overlaps(key.Child(i).Child(3 - i)));
                Assert.True(key.Child(i).Child(3 - i).Overlaps(key));
            }

            Assert.False(key.Child(0).Overlaps(key.Child(1)));
            Assert.False(key.Overlaps(new NodeKey(3, 2, 2, 2)));
            Assert.False(key.Overlaps(new NodeKey(3, 3, 4, 4)));
            Assert.False(key.Overlaps(new NodeKey(4, 2, 1, 2)));
        }
    }
}
