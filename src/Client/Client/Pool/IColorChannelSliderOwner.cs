namespace YPool.Client.Pool;

/// <summary>What <see cref="ColorChannelSlider"/> calls on its owner.</summary>
public interface IColorChannelSliderOwner
{
    /// <summary>Channel 'r', 'g' or 'b' is now <paramref name="value"/>.</summary>
    void HandleTableColorSliderChange(char channel, int value);
}
