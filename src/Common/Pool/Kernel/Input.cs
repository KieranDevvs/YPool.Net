namespace YPool.Common.Pool.Kernel;

/// <summary>One thing that happens to the controls. What it doesn't need is 0.</summary>
/// <param name="Kind">What happens.</param>
/// <param name="Hand">Which finger or button.</param>
/// <param name="With">What kind of hand it is.</param>
/// <param name="Again">The second tap of a double tap.</param>
/// <param name="On">What it went down on.</param>
/// <param name="X">Where it is, in whole pixels: on the table, or, for the spin ball, from its centre.</param>
/// <param name="Y">The same, downwards.</param>
/// <param name="Ball">The ball under it, or -1.</param>
/// <param name="BallX">Where that ball is shown, if it is in a pocket.</param>
/// <param name="BallY">The same, downwards.</param>
/// <param name="Pocket">The pocket under it, or -1.</param>
/// <param name="Key">The key that goes down or comes up.</param>
/// <param name="Fast">The shift key is down.</param>
/// <param name="Now">The time, in milliseconds.</param>
/// <param name="Speed">How fast the player has set the arrow keys to turn the cue.</param>
public readonly record struct Input(
    InputKind Kind,
    int Hand,
    HandKind With,
    bool Again,
    Spot On,
    int X,
    int Y,
    int Ball,
    int BallX,
    int BallY,
    int Pocket,
    ControlKey Key,
    bool Fast,
    long Now,
    TurnSpeed Speed);
