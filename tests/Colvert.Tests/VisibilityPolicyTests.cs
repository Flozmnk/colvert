using Colvert.App;
using Colvert.App.Win32;

namespace Colvert.Tests;

public class VisibilityPolicyTests
{
    [Fact]
    public void Hides_on_dnd() =>
        Assert.True(VisibilityPolicy.ShouldHide(true, NotificationState.Normal, false));

    [Theory]
    [InlineData(NotificationState.Busy)]
    [InlineData(NotificationState.FullscreenD3D)]
    [InlineData(NotificationState.Presentation)]
    public void Hides_on_Busy_FullscreenD3D_Presentation(NotificationState s) =>
        Assert.True(VisibilityPolicy.ShouldHide(false, s, false));

    [Fact]
    public void Hides_when_foreground_covers_monitor() =>
        Assert.True(VisibilityPolicy.ShouldHide(false, NotificationState.Normal, true));

    [Theory]
    [InlineData(NotificationState.Normal)]
    [InlineData(NotificationState.Other)]
    public void Shows_otherwise(NotificationState s) =>
        Assert.False(VisibilityPolicy.ShouldHide(false, s, false));

    [Fact]
    public void Hides_on_fullscreen_regardless_of_state()
    {
        // La politique ne dépend pas de ce que fait Colvert : tenu, en chute ou endormi, il se cache.
        var parameters = typeof(VisibilityPolicy).GetMethod(nameof(VisibilityPolicy.ShouldHide))!.GetParameters();
        Assert.Equal(3, parameters.Length);
        Assert.True(VisibilityPolicy.ShouldHide(false, NotificationState.FullscreenD3D, true));
    }
}
