namespace YPool.Common.Tests.Reference;

/// <summary>What happened to a ball in a tick of the reference.</summary>
public enum ReferenceEventKind
{
    /// <summary>Two balls collided (<see cref="ReferenceEvent.Ball"/> the one of the pair found moving, <see cref="ReferenceEvent.Other"/> the other).</summary>
    BallCollision,

    /// <summary>A ball bounced off a cushion (<see cref="ReferenceEvent.Other"/>: the cushion's index).</summary>
    Cushion,

    /// <summary>A ball hit a cushion for being on its line (the cushion's time was zero).</summary>
    CushionOnLine,

    /// <summary>A ball dropped into a pocket (<see cref="ReferenceEvent.Other"/>: the pocket's index).</summary>
    Pocketed,

    /// <summary>A ball's path in a step passed over a pocket and it was put there.</summary>
    CaughtOverPocket,

    /// <summary>A ball ended a step inside a cushion and was put back on it.</summary>
    PutBack,

    /// <summary>A pair of balls was nudged apart by the settle step (<see cref="ReferenceEvent.Other"/>: the second ball).</summary>
    Nudged,

    /// <summary>A ball was pushed towards the centre by the settle step.</summary>
    Shifted,

    /// <summary>The settle step ran.</summary>
    Settled,

    /// <summary>A step was made to take time after 64 that took none.</summary>
    StepGuard,

    /// <summary>
    /// A decision of the friction step (<see cref="ReferenceEvent.Other"/>: which, <see cref="ReferenceBall.SlideTest"/>)
    /// was nearer its threshold than 16.16 can tell (lengths are rounded down to 1/256 of a pixel, so a short vector's
    /// direction is off by as much as 1/256 of a pixel over its length): the engine may have gone the other way.
    /// </summary>
    SlideThreshold,

    /// <summary>
    /// As <see cref="SlideThreshold"/>, for a direction test of the friction step with a vector (velocity or roll)
    /// shorter than a quarter of a pixel: its length rounded down to 1/256 of a pixel makes its "unit" direction
    /// longer than 1, so the engine's cosine can be off by several percent.
    /// </summary>
    SlideShortVector,
}
