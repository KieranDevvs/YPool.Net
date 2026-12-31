namespace YPool.Client.Phone;

/// <summary>A line of a chat.</summary>
/// <param name="Text">What was said, and by whom.</param>
/// <param name="Color">Its colour, as CSS has it.</param>
/// <param name="Picture">The picture of who said it, where the chat shows one.</param>
public sealed record PhoneLine(string Text, string? Color, string? Picture);
