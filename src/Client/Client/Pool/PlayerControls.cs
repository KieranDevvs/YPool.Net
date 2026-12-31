using System;
using YPool.Client.Toolkit;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Pool;

/// <summary>
/// The player's controls at a table: the proved ones (<see cref="Controls"/>). Every press, drag, key and piece of news goes to them, and
/// what they answer is carried out here. Nothing else moves our cue, our spin mark or the ball in our hand.
/// </summary>
public sealed class PlayerControls(IPoolAreaHandler table)
{
    public ControlState State { get; private set; } = Controls.Start();

    /// <summary>How fast the arrow keys turn the cue.</summary>
    public TurnSpeed Speed { get; set; } = new(PoolTableDefaults.CueTapUnits, PoolTableDefaults.CueMaxUnits,
        PoolTableDefaults.CueAccelerationDelayMilliseconds, PoolTableDefaults.CueAccelerationRampMilliseconds);

    /// <summary>The cue is ours to aim, and no ball is in our hand.</summary>
    public bool IsAiming => State is { Stage: ControlStage.Aiming, Carried: Controls.NoBall };

    /// <summary>Something that the screen shows of the controls may have changed.</summary>
    public event Action? Changed;

    /// <summary>There is news of the table.</summary>
    public void Follow() => Change(Controls.Follow(State, table.Lineup, table.GetPool().Engine.Now.Balls));

    /// <summary>Something happens that needs no more telling, such as the server's answer or the tick of the clock.</summary>
    public void Do(InputKind kind) => Do(default(Input) with { Kind = kind });

    public void Do(Input input)
    {
        var (state, sent) = Controls.Next(State, table.Lineup, table.GetPool().Engine.Now.Balls, input with { Now = ClientTime.NowMilliseconds, Speed = Speed });
        Change(state);

        if (!IsCarriedOut(sent))
        {
            // It wasn't even sent, so that is the answer.
            Do(InputKind.Answer);
        }
    }

    private bool IsCarriedOut(Sent sent)
    {
        switch (sent.Kind)
        {
            case SentKind.Strike:
                return table.Strike(sent.Ball, sent.At, sent.Spin);
            case SentKind.PlaceBall:
                return table.PlaceBall(sent.Ball, sent.At);
            case SentKind.CallPocket:
                table.CallPocket(sent.Pocket);
                break;
            case SentKind.Show:
                table.TellCue(sent.View);
                break;
        }

        return true;
    }

    private void Change(ControlState state)
    {
        if (state != State)
        {
            State = state;
            Changed?.Invoke();
        }
    }
}
