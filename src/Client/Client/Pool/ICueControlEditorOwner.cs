namespace YPool.Client.Pool;

/// <summary>What <see cref="CueControlEditor"/> calls on its owner.</summary>
public interface ICueControlEditorOwner
{
    /// <summary>The close box hides the panel (false).</summary>
    void SetCueControlPanelVisible(bool visible);

    /// <summary>A slider or the Default button changed the settings.</summary>
    void HandleCueControlChange(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds);
}
