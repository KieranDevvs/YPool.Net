using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>A text, or something to press or fill in.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Id">What to call it when it is used (<see cref="PhoneScreen.Do"/>), or 0.</param>
/// <param name="Text">Its caption, or what is typed in it.</param>
/// <param name="IsEnabled">It can be used now.</param>
/// <param name="IsOn">It is ticked.</param>
/// <param name="Choices">What there is to choose from.</param>
/// <param name="Chosen">Which of them is chosen, or -1.</param>
/// <param name="Picture">A picture.</param>
/// <param name="Lines">The lines of a chat.</param>
public sealed record PhoneItem(
    PhoneItemKind Kind,
    int Id = 0,
    string Text = "",
    bool IsEnabled = true,
    bool IsOn = false,
    IReadOnlyList<string>? Choices = null,
    int Chosen = -1,
    string? Picture = null,
    IReadOnlyList<PhoneLine>? Lines = null);
