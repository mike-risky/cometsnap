using Cometsnap.Core.Geometry;
using Xunit;

namespace Cometsnap.Core.Tests;

public class CornerAnchorTests
{
    [Fact]
    public void Sits_in_the_bottom_right_corner()
    {
        var (x, y) = CornerAnchor.BottomRight(0, 0, 1920, 1040, 420, 100, 4);
        Assert.Equal(1920 - 420 - 4, x);
        Assert.Equal(1040 - 100 - 4, y);
    }

    [Fact]
    public void Wider_card_moves_left_and_keeps_its_right_edge()
    {
        var narrow = CornerAnchor.BottomRight(0, 0, 1920, 1040, 420, 100, 4);
        var wide = CornerAnchor.BottomRight(0, 0, 1920, 1040, 640, 100, 4);
        Assert.Equal(narrow.X + 420, wide.X + 640);
    }

    [Theory]
    [InlineData(1920, 0, 3840, 1040)]     // second screen on the right
    [InlineData(-2560, -200, 0, 1240)]    // screen on the left, higher up
    public void Stays_inside_any_screen(int l, int t, int r, int b)
    {
        foreach (var w in new[] { 200, 420, 900 })
        {
            var (x, y) = CornerAnchor.BottomRight(l, t, r, b, w, 100, 6);
            Assert.True(x >= l && x + w <= r, $"x {x} w {w}");
            Assert.True(y >= t && y + 100 <= b);
        }
    }

    [Fact]
    public void Card_wider_than_the_screen_starts_at_its_left_edge()
    {
        var (x, _) = CornerAnchor.BottomRight(100, 0, 900, 600, 1200, 100, 4);
        Assert.Equal(100, x);
        Assert.Equal(792, CornerAnchor.MaxExtent(800, 4));
    }
}
