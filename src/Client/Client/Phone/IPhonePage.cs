using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>The page on a phone, which shows what <see cref="PhoneScreen"/> tells it to.</summary>
public interface IPhonePage
{
    /// <summary>The words of the page's own and the pictures it needs, by their names. They come first, and stay as they are.</summary>
    void Start(IReadOnlyDictionary<string, string> words, IReadOnlyDictionary<string, string> pictures);

    /// <summary>All there is to show has changed to this (<see cref="PhoneState"/>, as JSON).</summary>
    void Show(string state);

    /// <summary>The cue has been pulled or the spin mark moved, which is too often for <see cref="Show"/>.</summary>
    /// <param name="pull">How far the cue is pulled back, from 0 to 120.</param>
    /// <param name="markX">Where the mark is, in half pixels from the centre of the ball: 26 is as far as it goes.</param>
    /// <param name="markY">The same, downwards.</param>
    void ShowCue(int pull, int markX, int markY);
}
