namespace YPool.Client.Pool;

/// <summary>What <see cref="ColorChannelSlider"/> calls on its owner (Java: <c>YahooPoolTable</c>).</summary>
public interface IColorChannelSliderOwner
{
    /// <summary>Java <c>handleTableColorSliderChange</c>: channel 'r', 'g' or 'b' is now <paramref name="value"/>.</summary>
    void HandleTableColorSliderChange(char channel, int value);
}
