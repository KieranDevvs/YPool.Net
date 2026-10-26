namespace YPool.Client.Pool;

/// <summary>What <see cref="CueControlEditor"/> calls on its owner (Java: <c>YahooPoolTable</c>).</summary>
public interface ICueControlEditorOwner
{
    /// <summary>Java <c>setCueControlPanelVisible</c>: the close box hides the panel (false).</summary>
    void SetCueControlPanelVisible(bool visible);

    /// <summary>Java <c>handleCueControlChange</c>: a slider or the Default button changed the settings.</summary>
    void HandleCueControlChange(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds);
}
