using Colvert.Core.Behavior;
using Colvert.Core.Emotion;

namespace Colvert.Tests;

public class PoseResolverTests
{
    [Theory]
    [InlineData(PetState.Walking, Pose.Profile)]
    [InlineData(PetState.GoingToTarget, Pose.Profile)]
    [InlineData(PetState.Sleeping, Pose.Sleep)]
    [InlineData(PetState.Petted, Pose.Love)]
    [InlineData(PetState.Surprised, Pose.Surprised)]
    [InlineData(PetState.Held, Pose.Surprised)]
    [InlineData(PetState.Sulking, Pose.Sad)]
    [InlineData(PetState.Eating, Pose.Joy)]
    [InlineData(PetState.Sitting, Pose.Sit)]
    public void State_poses(PetState state, Pose expected) =>
        Assert.Equal(expected, PoseResolver.Resolve(state, Mood.Neutral, cursorNear: false, t: 0));

    [Fact]
    public void Idle_happy_is_joy() =>
        Assert.Equal(Pose.Joy, PoseResolver.Resolve(PetState.Idle, Mood.Happy, false, 0));

    [Fact]
    public void Idle_hungry_is_sad() =>
        Assert.Equal(Pose.Sad, PoseResolver.Resolve(PetState.Idle, Mood.Hungry, false, 0));

    [Fact]
    public void Idle_with_cursor_near_is_three_quarter() =>
        Assert.Equal(Pose.ThreeQuarter, PoseResolver.Resolve(PetState.Idle, Mood.Happy, true, 0));

    [Fact]
    public void Idle_neutral_is_mostly_front_sometimes_think()
    {
        Assert.Equal(Pose.Front, PoseResolver.Resolve(PetState.Idle, Mood.Neutral, false, 3));
        Assert.Equal(Pose.Think, PoseResolver.Resolve(PetState.Idle, Mood.Neutral, false, 17));
        Assert.Equal(Pose.Front, PoseResolver.Resolve(PetState.Idle, Mood.Neutral, false, 23));
        Assert.Equal(Pose.ThreeQuarter, PoseResolver.Resolve(PetState.Idle, Mood.Neutral, false, 11));
    }
}

public class PoseResolverStep2Tests
{
    [Theory]
    [InlineData(PetState.Cornered, Pose.Back)]
    [InlineData(PetState.Waving, Pose.Wave)]
    [InlineData(PetState.Jumping, Pose.Joy)]
    public void New_state_poses(PetState s, Pose p) =>
        Assert.Equal(p, PoseResolver.Resolve(s, Mood.Neutral, false, 0));

    [Fact]
    public void Glued_cycles_front_sad_think()
    {
        Assert.Equal(Pose.Front, PoseResolver.Resolve(PetState.Glued, Mood.Bored, false, 1));
        Assert.Equal(Pose.Sad, PoseResolver.Resolve(PetState.Glued, Mood.Bored, false, 4));
        Assert.Equal(Pose.Think, PoseResolver.Resolve(PetState.Glued, Mood.Bored, false, 7));
        Assert.Equal(Pose.Front, PoseResolver.Resolve(PetState.Glued, Mood.Bored, false, 10));
    }
}
