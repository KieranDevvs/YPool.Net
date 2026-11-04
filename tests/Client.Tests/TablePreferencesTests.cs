using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;
using YPool.Client.Awt;
using YPool.Client.Pool;
using YPool.Client.Room;
using YPool.Client.Table;

namespace YPool.Client.Tests;

/// <summary>
/// The table window's own preferences: the table colour (named, or custom from the sliders), the aim marker style
/// and the cue's arrow-key controls. What a saved value loads as, what it changes on the table, and when changes
/// are saved back to the player's properties.
/// </summary>
[Collection("windows")]
public sealed class TablePreferencesTests : IAsyncLifetime
{
    private const string TableColorKey = "pool_table_color";
    private static readonly string[] CueKeys = ["pool_cue_tap", "pool_cue_max", "pool_cue_delay", "pool_cue_ramp"];
    private static readonly int Custom = PoolTableWindow.TableColorNames.Length - 1;

    private LiveRoom _room = null!;

    public async ValueTask InitializeAsync() => _room = await LiveRoom.StartAsync(("alice", "ta"));

    public async ValueTask DisposeAsync() => await _room.DisposeAsync();

    /// <summary>Alice, with <paramref name="preferences"/> as her saved properties, opens a table.</summary>
    private (RoomApplet Applet, PoolTableWindow Window) Open(PumpedContext context, Dictionary<string, string?>? preferences = null)
    {
        var applet = _room.SignIn(context, "alice", "ta");

        foreach (var (key, value) in preferences ?? [])
        {
            if (value is null)
            {
                applet.IdProperties.Remove(key);
            }
            else
            {
                applet.IdProperties[key] = value;
            }
        }

        return (applet, _room.OpenTable(context, applet));
    }

    private static int IndexOf(string name) => Array.IndexOf(PoolTableWindow.TableColorNames, name);

    /// <summary>The cloth colour the aimer draws for a table colour (its own adjustment of it).</summary>
    private static JColor ClothFor(JColor color) =>
        (JColor)typeof(PoolAimer).GetMethod("AdjustClothColor", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [color])!;

    private static TableColorEditor ColorEditor(PoolTableWindow window) => (TableColorEditor)window.TableColorEditor;

    private static CueControlEditor CueEditor(PoolTableWindow window) => (CueControlEditor)window.CueControlEditor;

    private static Dictionary<string, string> Saved(RoomApplet applet) =>
        applet.IdProperties.Where(pair => pair.Key == TableColorKey || CueKeys.Contains(pair.Key)).ToDictionary();

    private static void AssertColor(JColor expected, JColor actual) => Assert.Equal(expected.Rgb, actual.Rgb);

    // ---- loading ----

    public static TheoryData<string?, string> SavedColors => new()
    {
        { null, "Classic" },
        { "", "Classic" },
        { "Navy", "Navy" },
        { "nAvY", "Navy" },
        { "Rosewd", "Rosewd" },
        { "Custom", "Classic" },
        { "Nope", "Classic" },
        { "#12345", "Classic" },
        { "#12345G", "Classic" },
        { "123456", "Classic" },
    };

    [Theory]
    [MemberData(nameof(SavedColors))]
    public void ASavedColourNameLoadsAsThatColour(string? saved, string expected) => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context, new() { [TableColorKey] = saved });
        var index = IndexOf(expected);

        Assert.Equal(index, window.TableColorComboBox.GetItemIndex());
        AssertColor(ClothFor(PoolTableWindow.TableColorValues[index]!), window.PoolArea.GetPoolAimer().ClothColor);
        Assert.False(window.IsCustomTableColorPanelVisible());
        // Loading doesn't write anything back.
        Assert.Equal(saved, applet.IdProperties.GetValueOrDefault(TableColorKey));
    });

    [Theory]
    [InlineData("#123456", 0x12, 0x34, 0x56)]
    [InlineData("#c80a14", 0xC8, 0x0A, 0x14)]
    public void ASavedRgbLoadsAsACustomColour(string saved, int red, int green, int blue) => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context, new() { [TableColorKey] = saved });
        var color = new JColor(red, green, blue);

        Assert.Equal(Custom, window.TableColorComboBox.GetItemIndex());
        AssertColor(color, ColorEditor(window).GetColor());
        AssertColor(ClothFor(color), window.PoolArea.GetPoolAimer().ClothColor);
        Assert.True(window.IsCustomTableColorPanelVisible());
        Assert.Equal(saved, applet.IdProperties[TableColorKey]);
    });

    // ---- choosing a colour ----

    [Fact]
    public void ChoosingANamedColourAppliesAndSavesItAtOnce() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context);

        window.TableColorComboBox.Select(IndexOf("Ruby"));
        window.ApplyTableColorSelection();

        Assert.Equal("Ruby", applet.IdProperties[TableColorKey]);
        AssertColor(ClothFor(PoolTableWindow.TableColorValues[IndexOf("Ruby")]!), window.PoolArea.GetPoolAimer().ClothColor);
        Assert.False(window.IsCustomTableColorPanelVisible());
    });

    [Fact]
    public void ChoosingCustomUsesTheEditorsColourShowsThePanelAndSavesTheRgb() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context, new() { [TableColorKey] = "Navy" });
        var navy = PoolTableWindow.TableColorValues[IndexOf("Navy")]!;
        // The editor shows the loaded colour.
        AssertColor(navy, ColorEditor(window).GetColor());

        window.TableColorComboBox.Select(Custom);
        window.ApplyTableColorSelection();

        Assert.Equal($"#{navy.RedChannel:X2}{navy.GreenChannel:X2}{navy.BlueChannel:X2}", applet.IdProperties[TableColorKey]);
        Assert.True(window.IsCustomTableColorPanelVisible());

        // Back to a named colour hides the panel.
        window.TableColorComboBox.Select(IndexOf("Lime"));
        window.ApplyTableColorSelection();
        Assert.False(window.IsCustomTableColorPanelVisible());
        Assert.Equal("Lime", applet.IdProperties[TableColorKey]);
    });

    [Fact]
    public void TheSlidersMakeACustomColourThatIsSavedWhenThePanelCloses() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context);
        var classic = PoolTableWindow.TableColorValues[0]!;
        var before = applet.IdProperties.GetValueOrDefault(TableColorKey);

        window.HandleTableColorSliderChange('R', 200);

        Assert.Equal(Custom, window.TableColorComboBox.GetItemIndex());
        AssertColor(new JColor(200, classic.GreenChannel, classic.BlueChannel), ColorEditor(window).GetColor());
        Assert.True(window.IsCustomTableColorPanelVisible());
        Assert.Equal(before, applet.IdProperties.GetValueOrDefault(TableColorKey));

        window.HandleTableColorSliderChange('g', 10);
        window.HandleTableColorSliderChange('B', 20);
        window.HandleTableColorSliderChange('x', 99);
        var color = new JColor(200, 10, 20);
        AssertColor(color, ColorEditor(window).GetColor());
        AssertColor(ClothFor(color), window.PoolArea.GetPoolAimer().ClothColor);
        Assert.Equal(before, applet.IdProperties.GetValueOrDefault(TableColorKey));

        window.SetCustomTableColorPanelVisible(false);
        Assert.Equal("#C80A14", applet.IdProperties[TableColorKey]);
        Assert.False(window.IsCustomTableColorPanelVisible());

        // Closing it again with nothing changed saves nothing.
        applet.IdProperties[TableColorKey] = "sentinel";
        window.SetCustomTableColorPanelVisible(true);
        window.SetCustomTableColorPanelVisible(false);
        Assert.Equal("sentinel", applet.IdProperties[TableColorKey]);
    });

    [Fact]
    public void ACustomColourFromTheEditorSwitchesTheListToCustom() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context, new() { [TableColorKey] = "Gold" });
        var color = new JColor(1, 2, 3);

        window.HandleCustomTableColorChange(color);

        Assert.Equal(Custom, window.TableColorComboBox.GetItemIndex());
        AssertColor(color, ColorEditor(window).GetColor());
        AssertColor(ClothFor(color), window.PoolArea.GetPoolAimer().ClothColor);
        Assert.Equal("Gold", applet.IdProperties[TableColorKey]);
        window.SetCustomTableColorPanelVisible(false);
        Assert.Equal("#010203", applet.IdProperties[TableColorKey]);
    });

    // ---- closing the window ----

    [Fact]
    public void ClosingTheWindowSavesChangesWhosePanelIsStillOpen() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context);

        window.HandleTableColorSliderChange('r', 1);
        window.HandleTableColorSliderChange('g', 2);
        window.HandleTableColorSliderChange('b', 3);
        window.SetCueControlPanelVisible(true);
        window.HandleCueControlChange(5, 50, 600, 700);
        window.CloseWindow();

        Assert.Equal("#010203", applet.IdProperties[TableColorKey]);
        Assert.Equal(["5", "50", "600", "700"], CueKeys.Select(key => applet.IdProperties[key]));
    });

    [Fact]
    public void ClosingTheWindowWithNothingChangedSavesNothing() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context, new() { [TableColorKey] = "#123456", [CueKeys[0]] = "9" });
        var before = Saved(applet);

        window.SetCueControlPanelVisible(true);
        window.CloseWindow();

        Assert.Equal(before, Saved(applet));
    });

    // ---- aim marker ----

    [Fact]
    public void TheMarkerStyleStartsAsTheGhostImageAndFollowsTheList() => PumpedContext.Run(context =>
    {
        var (_, window) = Open(context);
        var aimer = window.PoolArea.GetPoolAimer();
        Assert.Equal(3, window.GhostStyleComboBox.GetItemIndex());

        int[] styles = [Aim.StyleOutline, Aim.StyleGreenOutline, Aim.StyleRedOutline, Aim.StyleGhostImage];

        for (var i = 0; i < styles.Length; i++)
        {
            window.GhostStyleComboBox.Select(i);
            window.ApplyGhostStyleSelection();
            Assert.Equal(styles[i], aimer.GetGhostStyle());
        }
    });

    // ---- cue controls ----

    private static void AssertCueControls(PoolTableWindow window, int tap, int max, int delay, int ramp)
    {
        Assert.Equal((tap, max, (long)delay, (long)ramp), window.PoolArea.CueSprite.DirectionControl);
        var editor = CueEditor(window);
        Assert.Equal((tap, max, delay, ramp),
            (editor.GetTapUnits(), editor.GetMaxUnits(), editor.GetAccelerationDelayMilliseconds(), editor.GetAccelerationRampMilliseconds()));
    }

    public static TheoryData<string?, string?, string?, string?, int, int, int, int> SavedCueControls => new()
    {
        { null, null, null, null, PoolTableDefaults.CueTapUnits, PoolTableDefaults.CueMaxUnits,
            PoolTableDefaults.CueAccelerationDelayMilliseconds, PoolTableDefaults.CueAccelerationRampMilliseconds },
        { "12", "60", "250", "1200", 12, 60, 250, 1200 },
        { "100", "1", "-5", "99999", 40, 40, 0, 5000 },
        { "0", "200", "3001", "99", 1, 140, 3000, 100 },
        { "abc", "", " 7", "+300", PoolTableDefaults.CueTapUnits, PoolTableDefaults.CueMaxUnits,
            PoolTableDefaults.CueAccelerationDelayMilliseconds, 300 },
        { "30", null, null, null, 30, 30, PoolTableDefaults.CueAccelerationDelayMilliseconds, PoolTableDefaults.CueAccelerationRampMilliseconds },
    };

    [Theory]
    [MemberData(nameof(SavedCueControls))]
    public void SavedCueControlsLoadClamped(string? tap, string? max, string? delay, string? ramp,
        int expectedTap, int expectedMax, int expectedDelay, int expectedRamp) => PumpedContext.Run(context =>
    {
        var preferences = new Dictionary<string, string?> { [CueKeys[0]] = tap, [CueKeys[1]] = max, [CueKeys[2]] = delay, [CueKeys[3]] = ramp };
        var (applet, window) = Open(context, preferences);

        AssertCueControls(window, expectedTap, expectedMax, expectedDelay, expectedRamp);

        // Loading doesn't write anything back.
        foreach (var (key, value) in preferences)
        {
            Assert.Equal(value, applet.IdProperties.GetValueOrDefault(key));
        }
    });

    [Fact]
    public void ChangedCueControlsApplyClampedAndAreSavedWhenThePanelCloses() => PumpedContext.Run(context =>
    {
        var (applet, window) = Open(context);
        var before = Saved(applet);
        Assert.False(window.IsCueControlPanelVisible());

        window.SetCueControlPanelVisible(true);
        Assert.True(window.IsCueControlPanelVisible());
        window.HandleCueControlChange(0, 500, 9999, 1);
        AssertCueControls(window, 1, 140, 3000, 100);
        window.HandleCueControlChange(41, 99, 3000, 5000);
        AssertCueControls(window, 40, 99, 3000, 5000);
        Assert.Equal(before, Saved(applet));
        // What is saved is clamped too (the sprite and the editor clamp again on their own).
        window.SetCueControlPanelVisible(false);
        Assert.Equal(["40", "99", "3000", "5000"], CueKeys.Select(key => applet.IdProperties[key]));
        window.SetCueControlPanelVisible(true);
        before = Saved(applet);
        // The max can't go below the tap.
        window.HandleCueControlChange(30, 10, -1, 6000);
        AssertCueControls(window, 30, 30, 0, 5000);
        Assert.Equal(before, Saved(applet));

        window.SetCueControlPanelVisible(false);
        Assert.False(window.IsCueControlPanelVisible());
        Assert.Equal(["30", "30", "0", "5000"], CueKeys.Select(key => applet.IdProperties[key]));

        // Closing it again with nothing changed saves nothing.
        applet.IdProperties[CueKeys[0]] = "sentinel";
        window.SetCueControlPanelVisible(true);
        window.SetCueControlPanelVisible(false);
        Assert.Equal("sentinel", applet.IdProperties[CueKeys[0]]);
    });
}
