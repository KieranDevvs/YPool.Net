using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>A question or a small window, shown as a panel over the screen.</summary>
/// <param name="Id">Tells it from the others.</param>
/// <param name="Title">Its title.</param>
/// <param name="MayClose">It can be closed without an answer.</param>
/// <param name="Items">What is in it, from top to bottom.</param>
public sealed record PhoneSheet(int Id, string Title, bool MayClose, IReadOnlyList<PhoneItem> Items);
