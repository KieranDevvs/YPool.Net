using System;
using YPool.Client.Drawing;
using YPool.Client.Pool;
using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// The table window's own preferences, saved in the player's properties: the table colour (one of
/// <see cref="ColorNames"/>, or a custom colour from <see cref="ColorEditor"/>), the aim marker style and the cue's
/// arrow-key controls (<see cref="CueEditor"/>). A named colour is saved as soon as it is chosen; a custom colour
/// and the cue controls when their panel closes.
/// </summary>
internal sealed class TablePreferences : ITableColorEditorOwner, ICueControlEditorOwner, IColorChannelSliderOwner
{
    private const string TableColorKey = "pool_table_color";
    private const string CueTapKey = "pool_cue_tap";
    private const string CueMaxKey = "pool_cue_max";
    private const string CueDelayKey = "pool_cue_delay";
    private const string CueRampKey = "pool_cue_ramp";

    /// <summary>Java <c>TABLE_COLOR_NAMES</c>.</summary>
    public static readonly string[] ColorNames =
    [
        "Classic", "Aqua", "Apricot", "Azure", "Berry", "Black", "Blush", "Bronze", "Cerise", "Charcoal", "Cherry", "Copper",
        "Coral", "Crimson", "Denim", "Emerald", "Forest", "Fuchsia", "Gold", "Indigo", "Ivory", "Jade", "Lagoon", "Lavender",
        "Lemon", "Lilac", "Lime", "Magenta", "Maroon", "Mauve", "Mint", "Mocha", "Navy", "Olive", "Orange", "Orchid", "Peach",
        "Peri", "Pine", "Plum", "Purple", "Rose", "Rosewd", "Ruby", "Salmon", "Sand", "Seafoam", "Sienna", "Silver", "Sky",
        "Slate", "Sun", "Tan", "Teal", "Tomato", "Turq", "Violet", "Wheat", "Custom",
    ];

    /// <summary>Java <c>TABLE_COLOR_VALUES</c> (the last, Custom, is null).</summary>
    public static readonly RgbColor?[] ColorValues =
    [
        new(45, 109, 43), new(0, 168, 168), new(238, 176, 112), new(96, 168, 224), new(130, 52, 108), new(18, 18, 18),
        new(224, 170, 196), new(140, 104, 46), new(214, 56, 118), new(54, 59, 64), new(168, 36, 48), new(150, 86, 48),
        new(205, 92, 92), new(163, 28, 48), new(42, 92, 132), new(33, 136, 79), new(42, 92, 42), new(208, 60, 156),
        new(166, 124, 0), new(57, 62, 151), new(214, 214, 194), new(56, 142, 96), new(0, 102, 153), new(123, 104, 238),
        new(208, 196, 72), new(170, 132, 214), new(75, 151, 32), new(178, 40, 123), new(108, 28, 44), new(145, 95, 160),
        new(80, 168, 112), new(112, 84, 62), new(28, 44, 92), new(78, 102, 35), new(204, 102, 0), new(186, 85, 211),
        new(228, 164, 116), new(102, 153, 255), new(44, 92, 52), new(110, 38, 98), new(92, 39, 143), new(196, 92, 132),
        new(101, 55, 55), new(145, 24, 52), new(219, 112, 147), new(194, 178, 128), new(52, 168, 128), new(132, 77, 49),
        new(142, 142, 142), new(42, 135, 218), new(96, 108, 132), new(184, 158, 0), new(210, 180, 140), new(0, 102, 102),
        new(214, 85, 56), new(35, 155, 166), new(118, 74, 188), new(222, 184, 135), null,
    ];

    private readonly PoolTableWindow _window;
    private RgbColor? _currentTableColor = ColorValues[0];
    private int _cueTapUnits = PoolTableDefaults.CueTapUnits;
    private int _cueMaxUnits = PoolTableDefaults.CueMaxUnits;
    private int _cueAccelerationDelayMilliseconds = PoolTableDefaults.CueAccelerationDelayMilliseconds;
    private int _cueAccelerationRampMilliseconds = PoolTableDefaults.CueAccelerationRampMilliseconds;
    private bool _loadingPreferences;
    private bool _tableColorPreferenceDirty;
    private bool _cueControlPreferenceDirty;

    public TablePreferences(PoolTableWindow window)
    {
        _window = window;
        ColorEditor = new TableColorEditor(this);
        CueEditor = new CueControlEditor(this);
    }

    public TableColorEditor ColorEditor { get; }

    public CueControlEditor CueEditor { get; }

    /// <summary>Reads the saved preferences (nothing is saved until <see cref="FinishLoading"/>).</summary>
    public void Load()
    {
        _loadingPreferences = true;
        LoadTableColorPreference();
        LoadCueControlPreferences();
    }

    /// <summary>The window is closing: saves a custom colour or cue controls whose panel is still open.</summary>
    public void SaveIfChanged()
    {
        SaveTableColorPreferenceIfDirty();
        SaveCueControlPreferencesIfDirty();
    }

    /// <summary>Once the window's controls exist: applies what <see cref="Load"/> read.</summary>
    public void FinishLoading()
    {
        ApplyGhostStyleSelection();
        ApplyTableColorSelection();
        ApplyCueControlSettings();
        _loadingPreferences = false;
    }

    public void ApplyGhostStyleSelection()
    {
        if (_window.GhostStyleComboBox is null || _window.Aimer is null)
        {
            return;
        }

        _window.Aimer.SetGhostStyle(_window.GhostStyleComboBox.GetItemIndex() switch
        {
            0 => Aim.StyleOutline,
            1 => Aim.StyleGreenOutline,
            2 => Aim.StyleRedOutline,
            _ => Aim.StyleGhostImage,
        });
    }

    public void ApplyTableColorSelection()
    {
        if (_window.TableColorComboBox is null)
        {
            return;
        }

        var index = _window.TableColorComboBox.GetItemIndex();

        if (index < 0 || index >= ColorNames.Length)
        {
            index = 0;
        }

        if (index == ColorNames.Length - 1)
        {
            _currentTableColor = ColorEditor.GetColor();
        }
        else
        {
            _currentTableColor = ColorValues[index];
        }

        RefreshTableColorUi();
        ApplyCurrentTableColor();
        SaveTableColorPreference();
    }

    public void ApplyCurrentTableColor()
    {
        if (_currentTableColor is null)
        {
            return;
        }

        _window.Aimer?.SetTableColor(_currentTableColor);
        _window.PoolArea?.SetTableColor(_currentTableColor);
    }

    private void ApplyCueControlSettings()
    {
        _window.PoolArea?.CueSprite?.SetDirectionControl(_cueTapUnits, _cueMaxUnits, _cueAccelerationDelayMilliseconds, _cueAccelerationRampMilliseconds);
        CueEditor?.SetValues(_cueTapUnits, _cueMaxUnits, _cueAccelerationDelayMilliseconds, _cueAccelerationRampMilliseconds);
    }

    public void HandleCustomTableColorChange(RgbColor color)
    {
        if (_window.TableColorComboBox is null)
        {
            return;
        }

        if (_window.TableColorComboBox.GetItemIndex() != ColorNames.Length - 1)
        {
            _window.TableColorComboBox.Select(ColorNames.Length - 1);
        }

        _currentTableColor = color;
        RefreshTableColorUi();
        ApplyCurrentTableColor();
        _tableColorPreferenceDirty = true;
    }

    public void HandleTableColorSliderChange(char channel, int value)
    {
        var color = _currentTableColor ?? ColorValues[0]!;
        int red = color.RedChannel, green = color.GreenChannel, blue = color.BlueChannel;

        switch (channel)
        {
            case 'r':
            case 'R':
                red = value;
                break;
            case 'g':
            case 'G':
                green = value;
                break;
            case 'b':
            case 'B':
                blue = value;
                break;
            default:
                return;
        }

        HandleCustomTableColorChange(new RgbColor(red, green, blue));
    }

    public void HandleCueControlChange(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds)
    {
        _cueTapUnits = Math.Clamp(tapUnits, 1, 40);
        _cueMaxUnits = Clamp(maxUnits, _cueTapUnits, 140);
        _cueAccelerationDelayMilliseconds = Math.Clamp(accelerationDelayMilliseconds, 0, 3000);
        _cueAccelerationRampMilliseconds = Math.Clamp(accelerationRampMilliseconds, 100, 5000);
        ApplyCueControlSettings();
        _cueControlPreferenceDirty = true;
    }

    /// <summary>Java <c>clamp</c> (min wins when min &gt; max, unlike Math.Clamp which throws).</summary>
    private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

    public bool IsCueControlPanelVisible() => _window.CueControlPanel is { Clipped: true, HitTestDisabled: false };

    public void SetCueControlPanelVisible(bool visible)
    {
        if (_window.CueControlPanel is null)
        {
            return;
        }

        if (visible)
        {
            _window.CueControlPanel.Clipped = true;
            _window.CueControlPanel.HitTestDisabled = false;
            PopupPanels.PositionNear(_window.CueControlPanel, _window.CueControlsButton);
            PopupPanels.BringToFront(_window.CueControlPanel, _window.CueControlsButton);
        }
        else
        {
            SaveCueControlPreferencesIfDirty();
            _window.CueControlPanel.Clipped = false;
            _window.CueControlPanel.HitTestDisabled = true;
            _window.CueControlPanel.SetLocation(-1000, -1000, true);
        }

        _window.CueControlPanel.Invalidate();
        _window.CueControlPanel.GetParent()?.Invalidate();
    }

    public bool IsCustomTableColorPanelVisible() => _window.CustomTableColorPanel is { Clipped: true, HitTestDisabled: false };

    private bool IsCustomTableColorSelected() =>
        _window.TableColorComboBox is not null && _window.TableColorComboBox.GetItemIndex() >= 0 && ColorValues[_window.TableColorComboBox.GetItemIndex()] is null;

    public void SetCustomTableColorPanelVisible(bool visible)
    {
        if (_window.CustomTableColorPanel is null)
        {
            return;
        }

        if (visible)
        {
            _window.CustomTableColorPanel.Clipped = true;
            _window.CustomTableColorPanel.HitTestDisabled = false;

            if (_window.TableColorComboBox is not null)
            {
                PopupPanels.PositionNear(_window.CustomTableColorPanel, _window.TableColorComboBox);
            }

            PopupPanels.BringToFront(_window.CustomTableColorPanel, _window.TableColorComboBox);
        }
        else
        {
            SaveTableColorPreferenceIfDirty();
            _window.CustomTableColorPanel.Clipped = false;
            _window.CustomTableColorPanel.HitTestDisabled = true;
            _window.CustomTableColorPanel.SetLocation(-1000, -1000, true);
        }

        _window.CustomTableColorPanel.Invalidate();
        _window.CustomTableColorPanel.GetParent()?.Invalidate();
    }

    private void RefreshTableColorUi()
    {
        if (_currentTableColor is not null)
        {
            ColorEditor?.SetColor(_currentTableColor);
        }

        if (_window.CustomTableColorPanel is not null)
        {
            SetCustomTableColorPanelVisible(IsCustomTableColorSelected());
        }
    }

    private void LoadCueControlPreferences()
    {
        _cueTapUnits = ReadIntPreference(CueTapKey, PoolTableDefaults.CueTapUnits, 1, 40);
        _cueMaxUnits = ReadIntPreference(CueMaxKey, PoolTableDefaults.CueMaxUnits, _cueTapUnits, 140);
        _cueAccelerationDelayMilliseconds = ReadIntPreference(CueDelayKey, PoolTableDefaults.CueAccelerationDelayMilliseconds, 0, 3000);
        _cueAccelerationRampMilliseconds = ReadIntPreference(CueRampKey, PoolTableDefaults.CueAccelerationRampMilliseconds, 100, 5000);
    }

    private void LoadTableColorPreference()
    {
        var value = _window.Applet.GetIdProperty(TableColorKey);

        if (string.IsNullOrEmpty(value))
        {
            _window.TableColorComboBox.Select(0);
            _currentTableColor = ColorValues[0];

            return;
        }

        for (var i = 0; i < ColorNames.Length - 1; i++)
        {
            if (string.Equals(ColorNames[i], value, StringComparison.OrdinalIgnoreCase))
            {
                _window.TableColorComboBox.Select(i);
                _currentTableColor = ColorValues[i];

                return;
            }
        }

        if (ParseColorPreference(value) is { } custom)
        {
            _currentTableColor = custom;
            ColorEditor.SetColor(custom);
            _window.TableColorComboBox.Select(ColorNames.Length - 1);

            return;
        }

        _window.TableColorComboBox.Select(0);
        _currentTableColor = ColorValues[0];
    }

    private static RgbColor? ParseColorPreference(string value)
    {
        if (value.Length == 7 && value[0] == '#'
            && int.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var rgb))
        {
            return new RgbColor(rgb);
        }

        return null;
    }

    private int ReadIntPreference(string key, int defaultValue, int min, int max)
    {
        var value = _window.Applet.GetIdProperty(key);

        if (!string.IsNullOrEmpty(value) && int.TryParse(value, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            return Clamp(parsed, min, max);
        }

        return Clamp(defaultValue, min, max);
    }

    private void SaveCueControlPreferences()
    {
        if (_loadingPreferences)
        {
            return;
        }

        _window.Applet.ChangeIdProperty(CueTapKey, _cueTapUnits.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _window.Applet.ChangeIdProperty(CueMaxKey, _cueMaxUnits.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _window.Applet.ChangeIdProperty(CueDelayKey, _cueAccelerationDelayMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _window.Applet.ChangeIdProperty(CueRampKey, _cueAccelerationRampMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void SaveCueControlPreferencesIfDirty()
    {
        if (!_cueControlPreferenceDirty)
        {
            return;
        }

        _cueControlPreferenceDirty = false;
        SaveCueControlPreferences();
    }

    private void SaveTableColorPreference()
    {
        if (_loadingPreferences || _window.TableColorComboBox is null || _currentTableColor is null)
        {
            return;
        }

        var index = _window.TableColorComboBox.GetItemIndex();

        if (index >= 0 && index < ColorNames.Length - 1)
        {
            _window.Applet.ChangeIdProperty(TableColorKey, ColorNames[index]);
            return;
        }

        _window.Applet.ChangeIdProperty(TableColorKey, $"#{_currentTableColor.RedChannel:X2}{_currentTableColor.GreenChannel:X2}{_currentTableColor.BlueChannel:X2}");
    }

    private void SaveTableColorPreferenceIfDirty()
    {
        if (!_tableColorPreferenceDirty)
        {
            return;
        }

        _tableColorPreferenceDirty = false;
        SaveTableColorPreference();
    }
}
