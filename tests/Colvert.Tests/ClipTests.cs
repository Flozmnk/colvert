using Colvert.Core.Animation;
using Colvert.Core.Behavior;
using Colvert.Core.Emotion;

namespace Colvert.Tests;

public class ClipTimelineTests
{
    [Fact]
    public void Once_plays_then_holds_last_frame()
    {
        var p = new ClipPlan("love", ClipDirection.Front, 0, 5, ClipMode.Once, 10);
        Assert.Equal(0, ClipTimeline.FrameAt(p, 0));
        Assert.Equal(3, ClipTimeline.FrameAt(p, 0.35));
        Assert.Equal(5, ClipTimeline.FrameAt(p, 10));
    }

    [Fact]
    public void Loop_from_plays_intro_then_loops_tail()
    {
        var p = new ClipPlan("sleepy_sit", ClipDirection.Front, 0, 5, ClipMode.Loop, 1, LoopFrom: 3);
        var seq = Enumerable.Range(0, 12).Select(i => ClipTimeline.FrameAt(p, i + 0.5)).ToArray();
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 3, 4, 5, 3, 4, 5 }, seq);
    }

    [Fact]
    public void PingPong_goes_back_and_forth()
    {
        var p = new ClipPlan("shock", ClipDirection.Front, 1, 4, ClipMode.PingPong, 1);
        var seq = Enumerable.Range(0, 8).Select(i => ClipTimeline.FrameAt(p, i + 0.5)).ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4, 3, 2, 1, 2 }, seq);
    }

    [Fact]
    public void Single_frame_range_and_negative_time()
    {
        var p = new ClipPlan("joy", ClipDirection.Front, 2, 2, ClipMode.Loop, 5);
        Assert.Equal(2, ClipTimeline.FrameAt(p, 3));
        var q = new ClipPlan("joy", ClipDirection.Front, 0, 5, ClipMode.Loop, 5);
        Assert.Equal(0, ClipTimeline.FrameAt(q, -1));
    }

    [Fact]
    public void Frames_always_in_0_5()
    {
        foreach (var s in Enum.GetValues<PetState>())
            foreach (var pose in Enum.GetValues<Pose>())
                foreach (var m in Enum.GetValues<Mood>())
                    for (double t = 0; t < 20; t += 0.37)
                        if (ClipChooser.Choose(s, pose, m, t, cursorNear: t % 2 < 1) is { } plan)
                            Assert.InRange(ClipTimeline.FrameAt(plan, t), 0, 5);
    }
}

public class ClipChooserTests
{
    [Theory]
    [InlineData(PetState.Petted, "love")]
    [InlineData(PetState.Surprised, "surprise")]
    [InlineData(PetState.Held, "shock")]
    [InlineData(PetState.Falling, "shock")]
    [InlineData(PetState.Grumpy, "angry")]
    [InlineData(PetState.Sulking, "sad")]
    [InlineData(PetState.Sleeping, "sleepy_sit")]
    [InlineData(PetState.Waving, "joy")]
    [InlineData(PetState.Glued, "cry")]
    public void State_clips(PetState s, string clip) =>
        Assert.Equal(clip, ClipChooser.Choose(s, Pose.Front, Mood.Neutral, 0, false)!.Name);

    [Fact]
    public void Best_friends_get_heart_eyes_and_bored_is_puzzled()
    {
        Assert.Equal("lovestruck", ClipChooser.Choose(PetState.Petted, Pose.Love, Mood.Happy, 0, false, hearts: 7)!.Name);
        Assert.Equal("love", ClipChooser.Choose(PetState.Petted, Pose.Love, Mood.Happy, 0, false, hearts: 6)!.Name);
        Assert.Equal("puzzled", ClipChooser.Choose(PetState.Idle, Pose.Think, Mood.Bored, 0, false)!.Name);
    }

    [Fact]
    public void Cornered_shows_his_back()
    {
        var p = ClipChooser.Choose(PetState.Cornered, Pose.Back, Mood.Sulking, 0, false)!;
        Assert.Equal(("sad", ClipDirection.Back), (p.Name, p.Direction));
    }

    [Fact]
    public void Walking_keeps_the_puppet() =>
        Assert.Null(ClipChooser.Choose(PetState.Walking, Pose.Profile, Mood.Neutral, 0, false));

    [Fact]
    public void Idle_clips_turn_toward_cursor()
    {
        Assert.Equal(ClipDirection.ThreeQuarter, ClipChooser.Choose(PetState.Idle, Pose.Joy, Mood.Happy, 0, true)!.Direction);
        Assert.Equal(ClipDirection.Front, ClipChooser.Choose(PetState.Idle, Pose.Joy, Mood.Happy, 0, false)!.Direction);
        Assert.Null(ClipChooser.Choose(PetState.Idle, Pose.Front, Mood.Neutral, 0, false));
    }

    [Fact]
    public void Dancing_alternates_joy_and_singing()
    {
        Assert.Equal("joy", ClipChooser.Choose(PetState.Dancing, Pose.Joy, Mood.Happy, 1, false)!.Name);
        Assert.Equal("sing", ClipChooser.Choose(PetState.Dancing, Pose.Joy, Mood.Happy, 5, false)!.Name);
    }
}
