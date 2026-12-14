using Colvert.Core.Behavior;
using Colvert.Core.Emotion;

namespace Colvert.Tests;

public class BehaviorBrainTests
{
    /// <summary>Hasard figé : chaque tirage vaut la même valeur.</summary>
    private sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }

    private const double Dt = 1.0 / 30;

    private static BrainInput Input(double petX = 500, Mood mood = Mood.Neutral, bool grounded = true, bool held = false,
        double? target = null, bool ball = false, double x1 = 0, double x2 = 1000, double scale = 1,
        bool cursorNear = false, double cursorX = 0) =>
        new(mood, grounded, held, target, ball, petX, x1, x2, cursorNear, cursorX, scale);

    [Fact]
    public void Held_overrides_everything()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        brain.Trigger(PetState.Petted, 5);
        var o = brain.Update(Input(held: true, mood: Mood.Asleep), Dt);
        Assert.Equal(PetState.Held, o.State);
        Assert.Equal(0, o.DesiredVx);
    }

    [Fact]
    public void Not_grounded_is_Falling()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        Assert.Equal(PetState.Falling, brain.Update(Input(grounded: false), Dt).State);
    }

    [Fact]
    public void Surprised_hop_stays_surprised_in_the_air()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        brain.Trigger(PetState.Surprised, 0.8);
        Assert.Equal(PetState.Surprised, brain.Update(Input(grounded: false), Dt).State);
    }

    [Fact]
    public void Asleep_mood_sleeps_and_wakes_up()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        Assert.Equal(PetState.Sleeping, brain.Update(Input(mood: Mood.Asleep), Dt).State);
        Assert.NotEqual(PetState.Sleeping, brain.Update(Input(mood: Mood.Neutral), Dt).State);
    }

    [Fact]
    public void Idle_then_walks_within_platform_bounds()
    {
        // NextDouble = 0,1 : Idle 3,5 s, puis Marche (0,1 < 0,6) vers la gauche pendant 4,6 s.
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        double x = 140, x1 = 100, x2 = 600;
        bool walked = false;
        for (int i = 0; i < 30 * 10; i++)
        {
            var o = brain.Update(Input(petX: x, x1: x1, x2: x2), Dt);
            walked |= o.State == PetState.Walking;
            x += o.DesiredVx * Dt;
            Assert.InRange(x, x1 + 20, x2 - 20);
        }
        Assert.True(walked);
    }

    [Fact]
    public void Walking_speed_is_60_px_s_times_scale()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        BrainOutput o = default;
        for (int i = 0; i < 30 * 4 && o.State != PetState.Walking; i++)
            o = brain.Update(Input(scale: 1.5), Dt);
        Assert.Equal(PetState.Walking, o.State);
        Assert.Equal(90, Math.Abs(o.DesiredVx), 6);
    }

    [Fact]
    public void GoingToTarget_walks_at_double_speed_toward_target_and_stops_within_20px()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        var far = brain.Update(Input(petX: 500, target: 800), Dt);
        Assert.Equal(PetState.GoingToTarget, far.State);
        Assert.Equal(120, far.DesiredVx, 6);
        Assert.Equal(1, far.Facing);

        var near = brain.Update(Input(petX: 785, target: 800), Dt);
        Assert.Equal(0, near.DesiredVx);

        var ball = brain.Update(Input(petX: 500, target: 200, ball: true), Dt);
        Assert.Equal(PetState.ChasingBall, ball.State);
        Assert.Equal(-1, ball.Facing);
    }

    [Fact]
    public void Trigger_holds_state_for_duration()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        brain.Trigger(PetState.Petted, 1.5);
        for (int i = 0; i < 30; i++)
            Assert.Equal(PetState.Petted, brain.Update(Input(), Dt).State);
        for (int i = 0; i < 18; i++) brain.Update(Input(), Dt);
        Assert.NotEqual(PetState.Petted, brain.State);
    }

    [Fact]
    public void Idle_turns_toward_near_cursor()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        var o = brain.Update(Input(petX: 500, cursorNear: true, cursorX: 300), Dt);
        Assert.Equal(-1, o.Facing);
    }
}

public class BehaviorBrainStep2Tests
{
    private sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }

    private const double Dt = 1.0 / 30;

    private static BrainInput Input(bool grounded = true, bool onWindow = false, bool canSit = true,
        double? target = null, bool pester = false) =>
        new(Mood.Neutral, grounded, false, target, false, 500, 0, 1000, false, 0, 1,
            OnWindowTop: onWindow, CanSitOnWindows: canSit, TargetIsPester: pester);

    [Fact]
    public void Jumping_stays_jumping_in_air()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        brain.Trigger(PetState.Jumping, 3);
        Assert.Equal(PetState.Jumping, brain.Update(Input(grounded: false), Dt).State);
    }

    [Fact]
    public void Glued_and_cornered_hold_while_forced()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        brain.Trigger(PetState.Glued, 60);
        Assert.Equal(PetState.Glued, brain.Update(Input(grounded: false), Dt).State);
        brain.Trigger(PetState.Cornered, 300);
        Assert.Equal(PetState.Cornered, brain.Update(Input(), Dt).State);
    }

    [Fact]
    public void Sitting_on_window_requires_level()
    {
        // NextDouble = 0,7 : après le repos, le tirage choisirait « s'asseoir ».
        var brain = new BehaviorBrain(new FixedRandom(0.7));
        for (int i = 0; i < 30 * 120; i++)
            Assert.NotEqual(PetState.Sitting, brain.Update(Input(onWindow: true, canSit: false), Dt).State);

        var allowed = new BehaviorBrain(new FixedRandom(0.7));
        bool sat = false;
        for (int i = 0; i < 30 * 20; i++)
            sat |= allowed.Update(Input(onWindow: true, canSit: true), Dt).State == PetState.Sitting;
        Assert.True(sat);
    }

    [Fact]
    public void Pester_target_walks_at_1_5x()
    {
        var brain = new BehaviorBrain(new FixedRandom(0.1));
        var o = brain.Update(Input(target: 900, pester: true), Dt);
        Assert.Equal(PetState.GoingToTarget, o.State);
        Assert.Equal(90, o.DesiredVx, 6);
    }
}
