using System;
using YPool.Client.Hosting;

namespace YPool.Client.Browser;

/// <summary>
/// The on-screen keyboard in a browser: it types into a hidden text input of the page (<c>ypool.js</c>), whose whole
/// text is copied to the toolkit's text box as it changes, so composing, correcting and deleting all work.
/// </summary>
internal sealed class PageKeyboard : ISoftKeyboard
{
    public void Show(string text, bool password, double top, double bottom, Action<string> changed, Action enter, Action closed) =>
        BrowserInterop.ShowKeyboard(text, password, top, bottom, changed, enter, closed);

    public void SetText(string text) => BrowserInterop.SetKeyboardText(text);

    public void Hide() => BrowserInterop.HideKeyboard();
}
