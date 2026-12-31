namespace YPool.Common.Pool.Kernel;

/// <summary>A shooter's cue and spin mark, as every screen at the table shows them.</summary>
/// <param name="Shot">The number of the shot they are for.</param>
/// <param name="Ball">The ball the cue is on, or -1.</param>
/// <param name="Cue">From its tip to its butt: 150 px.</param>
/// <param name="Pull">How far it is pulled back.</param>
/// <param name="Mark">Where the spin mark is, from the centre, in half pixels.</param>
public readonly record struct CueView(int Shot, int Ball, Vec Cue, int Pull, Vec Mark);
