using Colvert.Core.Interaction;

namespace Colvert.Tests;

public class CursorTrackerTests
{
    [Fact]
    public void Slow_stroke_for_1_5s_fires_Petting_then_again()
    {
        var tr = new CursorTracker();
        var pet = new RectD(0, 0, 100, 100);
        int pets = 0;
        for (int i = 0; i <= 150; i++)
        {
            double t = i / 30.0;
            // va-et-vient doux de ±20 px (≈ 80 px/s au plus)
            if (tr.Update(50 + 20 * Math.Sin(4 * t), 50, t, pet, 1) == CursorEvent.Petting) pets++;
        }
        Assert.InRange(pets, 2, 3);
    }

    [Fact]
    public void Resting_cursor_does_not_pet()
    {
        var tr = new CursorTracker();
        var pet = new RectD(0, 0, 100, 100);
        for (int i = 0; i <= 300; i++)
            Assert.NotEqual(CursorEvent.Petting, tr.Update(50, 50, i / 30.0, pet, 1));
    }

    [Fact]
    public void Fast_hover_does_not_pet()
    {
        var tr = new CursorTracker();
        var pet = new RectD(0, 0, 2000, 200);
        for (int i = 0; i <= 54; i++)
        {
            double t = i / 30.0;
            Assert.NotEqual(CursorEvent.Petting, tr.Update(10 + 1000 * t, 100, t, pet, 1));
        }
    }

    private static int Pass(CursorTracker tr, double t0)
    {
        var pet = new RectD(450, 450, 550, 550);
        int rushes = 0;
        for (int i = 0; i <= 10; i++)
        {
            double t = t0 + i / 100.0;
            if (tr.Update(300 + 3000 * (t - t0), 500, t, pet, 1) == CursorEvent.Rush) rushes++;
        }
        return rushes;
    }

    [Fact]
    public void Rush_fires_when_speed_over_2500_within_150_and_approaching()
    {
        var tr = new CursorTracker();
        Assert.Equal(1, Pass(tr, 0));
        Assert.Equal(0, Pass(tr, 1.0));   // délai de 2 s
        Assert.Equal(1, Pass(tr, 3.0));
    }

    [Fact]
    public void Slow_approach_is_not_a_rush()
    {
        var tr = new CursorTracker();
        var pet = new RectD(450, 450, 550, 550);
        for (int i = 0; i <= 60; i++)
        {
            double t = i / 30.0;
            Assert.NotEqual(CursorEvent.Rush, tr.Update(300 + 100 * t, 500, t, pet, 1));
        }
    }

    [Fact]
    public void Six_clicks_in_3s_fires_ClickSpam_once()
    {
        var tr = new CursorTracker();
        int spam = 0;
        for (int i = 0; i < 7; i++)
            if (tr.RegisterClick(i * 0.4) == CursorEvent.ClickSpam) spam++;
        Assert.Equal(1, spam);
    }

    [Fact]
    public void Slow_clicks_never_spam()
    {
        var tr = new CursorTracker();
        for (int i = 0; i < 20; i++)
            Assert.Equal(CursorEvent.None, tr.RegisterClick(i * 1.0));
    }

    [Fact]
    public void Velocity_averages_last_100ms()
    {
        var tr = new CursorTracker();
        var pet = new RectD(5000, 5000, 5100, 5100);
        for (int i = 0; i <= 30; i++)
        {
            double t = i / 100.0;
            tr.Update(1000 * t, 0, t, pet, 1);
        }
        Assert.Equal(1000, tr.Velocity.vx, 3);
        Assert.Equal(0, tr.Velocity.vy, 3);
    }
}
