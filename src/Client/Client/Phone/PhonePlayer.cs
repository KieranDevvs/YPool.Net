namespace YPool.Client.Phone;

/// <summary>A player in a list.</summary>
/// <param name="Name">What the server calls them.</param>
/// <param name="Caption">Their name as it is shown.</param>
/// <param name="Rating">Their rating, in words, if the room has ratings.</param>
/// <param name="Picture">Their picture.</param>
/// <param name="Color">The colour of their rating, as CSS has it.</param>
/// <param name="NameColor">The colour of their name, as CSS has it: friends have one.</param>
/// <param name="Tables">The tables they are at, in the room's list of players.</param>
/// <param name="IsMe">It is us.</param>
public sealed record PhonePlayer(string Name, string Caption, string Rating, string? Picture, string? Color, string? NameColor, string Tables, bool IsMe);
