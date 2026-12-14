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
    [InlineData(PetState.Sitting, Pose.Front)]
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
    }
}
