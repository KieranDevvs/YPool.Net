using System.Collections.Generic;
using System.Globalization;
using YPool.Client.Core.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;

namespace YPool.Client.Room;

/// <summary>
/// <c>y.ycontrols.TableCreator</c>: makes a new table: shows a dialog that collects the table's properties
/// (<see cref="AddProperty"/>), then asks the room for the table (<see cref="MakeTable"/>).
/// </summary>
public class TableCreator
{
    /// <summary>Java <c>properties</c> (a <c>Hashtable(7)</c>; its order is rebuilt by <see cref="TableOptions.ToProperties"/>).</summary>
    private readonly Dictionary<string, string> _properties = new(7);

    /// <summary>Java <c>yahooDialog</c>.</summary>
    private YahooDialog? _dialog;

    /// <summary>Java <c>applet</c>.</summary>
    public RoomApplet? Applet { get; set; }

    /// <summary>Java <c>container</c>: what the dialog is shown over.</summary>
    public YahooControl? Container { get; set; }

    /// <summary>The properties collected so far.</summary>
    public IReadOnlyDictionary<string, string> Properties => _properties;

    /// <summary>What <see cref="MakeTable"/> last asked the room for.</summary>
    public TableOptions? Options { get; private set; }

    /// <summary>Java <c>addProperty</c>.</summary>
    public void AddProperty(string key, string value) => _properties[key] = value;

    /// <summary>Java <c>cancel</c>.</summary>
    public virtual void Cancel() => _dialog?.Close();

    /// <summary>Java <c>createDialog</c>.</summary>
    public virtual void CreateDialog() => _dialog = new TableLabelDialog(this, Container!);

    /// <summary>Java <c>getApplet</c>.</summary>
    public RoomApplet GetApplet() => Applet!;

    /// <summary>
    /// Java <c>makeTable</c>: <c>applet.makeTable(properties)</c>. The room takes a <see cref="TableOptions"/>,
    /// which gives the same properties (in the Java Hashtable's order).
    /// </summary>
    public void MakeTable()
    {
        Options = ToTableOptions(_properties);
        Applet!.MakeTable(Options);
    }

    /// <summary>
    /// The <see cref="TableOptions"/> whose <see cref="TableOptions.ToProperties"/> are <paramref name="properties"/>
    /// (as the pool dialogs make them). A timer that is not a number (the box takes any two characters) is dropped:
    /// Java sent it, and every reader of it (<c>Pool.getTimer</c>) took it as no timer.
    /// </summary>
    public static TableOptions ToTableOptions(IReadOnlyDictionary<string, string> properties)
    {
        int? timer = null;

        if (properties.TryGetValue("timer", out var text)
            && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds))
        {
            timer = seconds;
        }

        return new TableOptions
        {
            Rated = properties.ContainsKey("rd"),
            AllowForceForfeit = !properties.ContainsKey("ff"),
            Training = properties.ContainsKey("training"),
            NineBall = properties.ContainsKey("nineBallGame"),
            TimerSeconds = timer,
            Description = properties.GetValueOrDefault("dc"),
        };
    }
}
