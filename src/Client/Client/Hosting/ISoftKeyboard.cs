using System;

namespace YPool.Client.Hosting;

/// <summary>
/// A touch screen's keyboard, typing into a text input of the platform's own (the browser page's) that stands in for a
/// toolkit text box: the keyboard edits it as it would any text input (composing words, correcting them, deleting),
/// and its whole text is copied to the text box as it changes.
/// </summary>
public interface ISoftKeyboard
{
    /// <summary>
    /// Brings the keyboard up for a text box holding <paramref name="text"/>, which sits at <paramref name="top"/> to
    /// <paramref name="bottom"/> on the page (device-independent pixels; kept in sight above the keyboard).
    /// <paramref name="changed"/> gets the text each time it changes, <paramref name="enter"/> the Enter key, and
    /// <paramref name="closed"/> the keyboard going away by itself (its own close key, say).
    /// </summary>
    void Show(string text, bool password, double top, double bottom, Action<string> changed, Action enter, Action closed);

    /// <summary>The text box's text changed by itself (the chat box, emptied as a line is sent).</summary>
    void SetText(string text);

    void Hide();
}
