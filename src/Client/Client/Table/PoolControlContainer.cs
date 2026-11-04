using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.po.PoolControlContainer</c>: the pool table's window content: <see cref="TableControlContainer"/>
/// plus the "ghost" (aim ghost style), "table" (cloth colour) and "cue" ("Adjust") panels in the buttons column,
/// and the custom colour / cue settings popups (absolutely placed in the column, hidden until wanted; a click
/// elsewhere hides them).
/// </summary>
public class PoolControlContainer : TableControlContainer
{
    /// <summary>Java <c>poolTable</c> (the same object as <see cref="TableControlContainer.Table"/>).</summary>
    private IGamesTable? _poolTable;

    public PoolControlContainer(IGamesTable table)
        : base(table)
    {
        _poolTable = table;
    }

    /// <remarks>As in Java, only the pool table reference is dropped (the base's <c>table</c> stays).</remarks>
    public override void Close() => _poolTable = null;

    public override bool CreateControlPanel(YahooControl container, int[] counter)
    {
        var result = base.CreateControlPanel(container, counter);
        var poolTable = _poolTable!;
        var table = Table!;

        var ghostControl = new YahooControl();
        YahooComponent obj = poolTable.GhostStyleComboBox;
        ghostControl.Add(obj, 10, 2, 0, 1, 1, 0, 0, 1, 0, 1, 0);
        var ghostPanel = new YahooPannel("ghost", ghostControl, table.TableSideTabColorBackground, table.TableSideTabColorForeground);
        container.Add(ghostPanel, 10, 1, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);

        var tableColorControl = new YahooControl();
        tableColorControl.Add(poolTable.TableColorComboBox, 10, 2, 0, 1, 1, 0, 0, 1, 0, 1, 0);
        var tablePanel = new YahooPannel("table", tableColorControl, table.TableSideTabColorBackground, table.TableSideTabColorForeground);
        container.Add(tablePanel, 10, 1, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);

        var cueControl = new YahooControl();
        cueControl.Add(poolTable.CueControlsButton, 10, 2, 0, 1, 1, 0, 0, 1, 0, 1, 0);
        var cuePanel = new YahooPannel("cue", cueControl, table.TableSideTabColorBackground, table.TableSideTabColorForeground);
        container.Add(cuePanel, 10, 1, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);

        poolTable.CustomTableColorPanel = poolTable.TableColorEditor;
        poolTable.TableColorEditor.Clipped = false;
        container.Add(poolTable.TableColorEditor, 0, 0, true);

        poolTable.CueControlPanel = poolTable.CueControlEditor;
        poolTable.CueControlEditor.Clipped = false;
        container.Add(poolTable.CueControlEditor, 0, 0, true);

        poolTable.ApplyTableColorSelection();

        return result;
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        var argument = e.Argument;

        var poolTable = _poolTable!;

        if (e.Target == poolTable.GhostStyleComboBox)
        {
            poolTable.ApplyGhostStyleSelection();
        }
        else if (e.Target == poolTable.TableColorComboBox)
        {
            poolTable.ApplyTableColorSelection();
        }
        else if (e.Target == poolTable.CueControlsButton)
        {
            poolTable.SetCueControlPanelVisible(!poolTable.IsCueControlPanelVisible());
        }
        else if (e.Target == Table!.SoundCheckBox)
        {
            Table.Applet.SetSoundPreference(Table.SoundCheckBox.IsChecked());
        }
        else
        {
            return base.OnActionEvent(e);
        }

        return true;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (_poolTable is not null && _poolTable.IsCustomTableColorPanelVisible()
            && e.Target != _poolTable.TableColorEditor && e.Target != _poolTable.TableColorComboBox)
        {
            _poolTable.SetCustomTableColorPanelVisible(false);
        }

        if (_poolTable is not null && _poolTable.IsCueControlPanelVisible()
            && e.Target != _poolTable.CueControlEditor && e.Target != _poolTable.CueControlsButton)
        {
            _poolTable.SetCueControlPanelVisible(false);
        }

        return base.OnMouseDown(e);
    }
}
