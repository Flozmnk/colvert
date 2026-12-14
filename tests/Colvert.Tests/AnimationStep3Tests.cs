using Colvert.Core.Animation;
using Colvert.Core.Behavior;
using Colvert.Core.Emotion;

namespace Colvert.Tests;

public class HeadAnimatorTests
{
    [Fact]
    public void Tilt_is_always_within_10_degrees()
    {
        foreach (var s in Enum.GetValues<PetState>())
            foreach (var p in Enum.GetValues<Pose>())
                for (double t = 0; t < 4; t += 0.07)
                {
                    var h = HeadAnimator.Compute(s, p, t, t, talk: 1, look: 1);
                    Assert.InRange(h.RotationDeg, -10, 10);
                    Assert.InRange(h.OffsetY, -8, 8);
                }
    }

    [Fact]
    public void Talking_lifts_the_head()
    {
        var quiet = HeadAnimator.Compute(PetState.Idle, Pose.Front, 1, 1, talk: 0, look: 0);
        var talking = HeadAnimator.Compute(PetState.Idle, Pose.Front, 1, 1, talk: 1, look: 0);
        Assert.Equal(quiet.OffsetY - 2.5, talking.OffsetY, 6);
    }

    [Fact]
    public void Idle_tilts_toward_cursor()
    {
        var left = HeadAnimator.Compute(PetState.Idle, Pose.Front, 0, 0, 0, look: -1);
        var right = HeadAnimator.Compute(PetState.Idle, Pose.Front, 0, 0, 0, look: 1);
        Assert.True(right.RotationDeg - left.RotationDeg > 9);
    }

    [Fact]
    public void Thinking_tilts_the_head()
    {
        var think = HeadAnimator.Compute(PetState.Idle, Pose.Think, 0, 0, 0, 0);
        Assert.True(think.RotationDeg >= 6);
    }
}

public class EmoteTests
{
    [Theory]
    [InlineData(PetState.Sleeping, Pose.Sleep, EmoteKind.Zzz)]
    [InlineData(PetState.Petted, Pose.Love, EmoteKind.Hearts)]
    [InlineData(PetState.Dancing, Pose.Joy, EmoteKind.Notes)]
    [InlineData(PetState.Grumpy, Pose.Angry, EmoteKind.Anger)]
    [InlineData(PetState.Surprised, Pose.Surprised, EmoteKind.Exclaim)]
    [InlineData(PetState.Held, Pose.Surprised, EmoteKind.Sweat)]
    [InlineData(PetState.Sulking, Pose.Sad, EmoteKind.Gloom)]
    [InlineData(PetState.Walking, Pose.Profile, EmoteKind.None)]
    [InlineData(PetState.Idle, Pose.Joy, EmoteKind.Sparkles)]
    [InlineData(PetState.Idle, Pose.Laugh, EmoteKind.Flowers)]
    [InlineData(PetState.Idle, Pose.Think, EmoteKind.Question)]
    [InlineData(PetState.Idle, Pose.Front, EmoteKind.None)]
    public void Resolves_emote(PetState s, Pose p, EmoteKind expected) =>
        Assert.Equal(expected, EmoteResolver.Resolve(s, p));

    [Fact]
    public void Particles_stay_around_the_head_and_are_valid()
    {
        foreach (var k in Enum.GetValues<EmoteKind>())
            for (double t = 0; t < 6; t += 0.033)
                foreach (var p in EmoteAnimator.Particles(k, t))
                {
                    Assert.InRange(p.X, -90, 90);
                    Assert.InRange(p.Y, -110, 40);
                    Assert.InRange(p.Opacity, 0, 1);
                    Assert.InRange(p.Scale, 0, 1.6);
                }
    }

    [Fact]
    public void None_has_no_particles() => Assert.Empty(EmoteAnimator.Particles(EmoteKind.None, 1));

    [Fact]
    public void Pop_overshoots_then_settles()
    {
        Assert.Equal(0, EmoteAnimator.Pop(0));
        Assert.Equal(1.25, EmoteAnimator.Pop(0.18), 6);
        Assert.Equal(1, EmoteAnimator.Pop(1), 6);
    }

    [Fact]
    public void Slots_are_stable_for_rendering()
    {
        var a = EmoteAnimator.Particles(EmoteKind.Notes, 0.5).Select(p => p.Slot).ToList();
        var b = EmoteAnimator.Particles(EmoteKind.Notes, 1.7).Select(p => p.Slot).ToList();
        Assert.Equal(a, b);
    }
}

public class Step3StatesTests
{
    [Fact]
    public void Grumpy_and_dancing_poses()
    {
        Assert.Equal(Pose.Angry, PoseResolver.Resolve(PetState.Grumpy, Mood.Neutral, false, 0));
        Assert.Equal(Pose.Joy, PoseResolver.Resolve(PetState.Dancing, Mood.Neutral, false, 1));
        Assert.Equal(Pose.Laugh, PoseResolver.Resolve(PetState.Dancing, Mood.Neutral, false, 3.5));
    }
}

public class LimbAnimatorTests
{
    [Fact]
    public void Walking_feet_alternate()
    {
        for (double t = 0; t < 2; t += 0.05)
        {
            var l = LimbAnimator.Compute(PetState.Walking, Pose.Profile, t, t);
            Assert.Equal(-l.Foot1.Dx, l.Foot2.Dx, 6);
            Assert.True(l.Foot1.Dy <= 0 && l.Foot2.Dy <= 0);
            Assert.False(l.Foot1.Dy < -0.01 && l.Foot2.Dy < -0.01);   // jamais les deux pattes levées
        }
    }

    [Fact]
    public void Held_feet_dangle_and_falling_feet_paddle()
    {
        var held = Enumerable.Range(0, 40).Select(i => LimbAnimator.Compute(PetState.Held, Pose.Surprised, i * 0.05, 1).Foot1.RotationDeg);
        Assert.True(held.Max() > 8 && held.Min() < -8);
        var fall = Enumerable.Range(0, 40).Select(i => LimbAnimator.Compute(PetState.Falling, Pose.Surprised, i * 0.02, 1).Foot1.RotationDeg);
        Assert.True(fall.Max() > 12);
    }

    [Fact]
    public void Blinks_about_every_4_seconds_only_with_open_eyes()
    {
        int blinkFrames = 0, total = 0;
        for (double t = 0; t < 41; t += 1.0 / 60, total++)
            if (LimbAnimator.IsBlinking(PetState.Idle, Pose.Front, t)) blinkFrames++;
        Assert.InRange(blinkFrames / (double)total, 0.025, 0.06);

        Assert.False(LimbAnimator.IsBlinking(PetState.Sleeping, Pose.Sleep, 0.01));
        Assert.False(LimbAnimator.IsBlinking(PetState.Idle, Pose.Joy, 0.01));
        Assert.True(LimbAnimator.IsBlinking(PetState.Idle, Pose.Front, 0.01));
    }

    [Fact]
    public void Jump_crouches_then_stretches()
    {
        var crouch = ProceduralAnimator.Compute(PetState.Jumping, 0, 0.11, 10);
        Assert.True(crouch.ScaleY < 0.9 && crouch.ScaleX > 1.05);
        var stretch = ProceduralAnimator.Compute(PetState.Jumping, 0, 0.13, 10);
        Assert.True(stretch.ScaleY > 1.05);
    }
}
