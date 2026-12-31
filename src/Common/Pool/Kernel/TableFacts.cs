namespace YPool.Common.Pool.Kernel;

/// <summary>What the server finds out for itself about a command before it is judged.</summary>
/// <param name="Fits">A strike is one the controls can make, or a ball's new spot is free (<see cref="Strike"/>, <see cref="Placing"/>).</param>
/// <param name="IsBreak">Every ball but the one struck is where it was racked.</param>
/// <param name="Reaches">An invited player is in the room, takes invitations and doesn't ignore the host.</param>
/// <param name="Draw">The seat drawn for the first shot, in case the start needs one.</param>
public readonly record struct TableFacts(bool Fits, bool IsBreak, bool Reaches, int Draw);
