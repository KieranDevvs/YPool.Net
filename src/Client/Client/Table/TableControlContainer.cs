using System;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.TableControlContainer</c>: a table window's content: the banner row, the buttons column
/// (Start Game, Resign, Stand Up, Table Type, Invite, Boot, Options, Sound... then Help and Quit), the game area
/// with its status line (inside the <see cref="Advertisement"/>'s cards), the chat box over the chat list, and the
/// player list. The table window hub (<see cref="IGamesTable"/>) owns the shared buttons; the layout hooks place
/// the parts.
/// </summary>
public class TableControlContainer : YahooControl
{
    /// <summary>Java <c>evalJS</c> (the applet called the page's JavaScript, e.g. <c>startVoice("n")</c>): set by the platform.</summary>
    public static Action<string>? EvaluateJavaScript { get; set; }

    /// <summary>Java <c>table</c>.</summary>
    public IGamesTable? Table;

    /// <summary>Java <c>tcc_b</c>: holds the table's <see cref="IGamesTable.YahooObjects"/> in the buttons column.</summary>
    public YahooControl ExtraControls = null!;

    /// <summary>Java <c>tcc_c</c>: holds the table's <see cref="IGamesTable.Objects"/> (the Options panel's content).</summary>
    public YahooControl OptionsControls = null!;

    /// <summary>Java <c>lblStatus</c>: the status line under the game area.</summary>
    public YahooLabel StatusLabel = null!;

    /// <summary>Java <c>idList</c>: the players at the table.</summary>
    public YahooListBox IdList = null!;

    /// <summary>Java <c>tcc_f</c>: the table chat.</summary>
    public YahooListBox ChatList = null!;

    /// <summary>Java <c>txtChat</c>: the chat box (null in a kids' room or with popup tables).</summary>
    public YahooTextBox? ChatTextBox;

    /// <summary>Java <c>btnVoice</c> (only with the voice flag).</summary>
    public YahooButton? VoiceButton;

    /// <summary>Java <c>image</c>: the banner ad (234x60; a click opens <see cref="IGamesTable.TableAdvertisementUrl"/>).</summary>
    public YahooImage? Image;

    /// <summary>Java <c>j</c>: game area / <see cref="IGamesTable.SecondaryArea"/> cards (only when the table has one).</summary>
    public YahooControl? GameAreaCards;

    /// <summary>Java <c>advertisement</c>.</summary>
    public Advertisement Advertisement = null!;

    public TableControlContainer(IGamesTable table) => Table = table;

    public virtual void Close() => Table = null;

    /// <summary>
    /// Java <c>createControlPannel</c>: builds the chat, player list, banner and buttons column into
    /// <paramref name="container"/> (the column) and returns true for the popup-tables layout (buttons in a row).
    /// <paramref name="counter"/> is the next free row (column in the popup layout).
    /// </summary>
    public virtual bool CreateControlPanel(YahooControl container, int[] counter)
    {
        var table = Table!;
        var applet = table.Applet;
        var flag = table.IsSmallWindows();

        StatusLabel = new YahooLabel();
        IdList = applet.CreateIdList(false, 2);
        ChatList = new YahooListBox(table.GetChatRows(), 200, 1, -1, null, false, false, true, null);
        ChatList.SetWrapLines(true);

        var chatPanel = new YahooControl();
        table.LayoutChatPanel(this, chatPanel);

        IdList.SetBackColor(RgbColor.White);
        ChatList.SetBackColor(RgbColor.White);
        StatusLabel.SetBackColor(new RgbColor(0x999966));
        StatusLabel.SetForeColor(RgbColor.White);
        StatusLabel.SetFont(0, 1, 12);

        YahooComponent component;

        if ((applet.IsKids() && !table.AllowsKidsChat()) || !applet.NoPopupTables)
        {
            var color = new RgbColor(0xffcc66);
            StatusLabel.SetBackColor(color);
            StatusLabel.SetForeColor(RgbColor.Black);
            component = new YahooComponent();
            component.SetBackColor(color);
        }
        else
        {
            var inputRow = new YahooControl();
            ChatTextBox = new YahooTextBox(applet.GetTimerHandler());
            ChatTextBox.SetBackColor(table.GetWhiteColor());
            ChatTextBox.SetForeColor(table.GetBlackColor());
            inputRow.Add(ChatTextBox, 10, 2, 2, 1, 1, 0, 0);

            if (applet.IdPropertyContains(2L))
            {
                var voice = new YahooControl();
                voice.Add(new YahooImage(applet.VoiceButtonImage), 1, 1, 0, 0);
                voice.Add(new YahooLabel(applet.LookupString(0x665016ba)), 1, 1, 1, 0);
                VoiceButton = new YahooButton(voice);
                inputRow.Add(VoiceButton, 1, 1, 1, 0);
            }

            table.LayoutChatInput(chatPanel, inputRow);
            table.LayoutIdList(this, IdList);
            component = ChatList;
        }

        table.LayoutChatList(chatPanel, component);

        if (applet.NoPopupTables)
        {
            var banner = new YahooControl();
            table.LayoutBanner(this, banner);
            // Java cyga_b: the applet's banner picture, never loaded (always null).
            var bannerImage = new YahooImage(null, 394, 64);
            // Java then asked for a table ad (applet.Jm(table, true)); the C# client fetches no ads.
            Image = new YahooImage(null, 234, 60, true);
            banner.Add(bannerImage, 17, 0, 0, 1, 1, 0, 0);
            banner.Add(Image, 13, 0, 1, 1, 1, 1, 0);
        }

        var column = new YahooControl();
        var color1 = applet.GetYahooColor("yahoo.games.table_side_foreground", 0);
        var color2 = applet.GetYahooColor("yahoo.games.table_side_background", 0x669999);
        var color3 = applet.GetYahooColor("yahoo.games.table_side_bbbackground", 0x99cccc);
        var color4 = applet.GetYahooColor("yahoo.games.table_side_bboutlinelight", 0x99cccc);
        var color5 = applet.GetYahooColor("yahoo.games.table_side_bbshadow", 0x669999);
        var color6 = applet.GetYahooColor("yahoo.games.table_side_bboutlinedark", 0x669999);

        column.SetColors(color1, color2, color3, color6, color4, color5);
        table.LayoutButtonsColumn(this, column);
        column.Add(container, 10, 1, 1, 1, 1, 0, 0, flag ? 4 : 8, 4, flag ? 4 : 8, 4);

        var flag1 = applet.NoPopupTables ^ true;

        if (table.IsRobot())
        {
            if (flag1)
            {
                container.Add(table.AutoButton, 10, 2, 0, 1, 1, ++counter[0], 0, 2, 2, 0, 2);
            }
            else
            {
                container.Add(table.AutoButton, 10, 2, 0, 1, 1, 0, ++counter[0], 2, 0, 0, 0);
            }
        }

        if (table.ShowsStartButton() && !flag1)
        {
            component = new YahooImage(null, 1, 1);
            component.SetBackColor(RgbColor.White);
            container.Add(component, 10, 2, 0, 1, 1, 0, ++counter[0], flag ? 2 : 4, 8, flag ? 2 : 4, 8);
        }

        ExtraControls = new YahooControl();

        if (flag1)
        {
            container.Add(ExtraControls, 10, 2, 0, 1, 1, ++counter[0], 0);
        }
        else
        {
            container.Add(ExtraControls, 10, 2, 0, 1, 1, 0, ++counter[0]);
        }

        if (table.YahooObjects.Count > 0 && !flag1)
        {
            component = new YahooComponent(1, 1);
            component.SetBackColor(RgbColor.White);
            container.Add(component, 10, 2, 0, 1, 1, 0, ++counter[0], flag ? 2 : 4, 8, flag ? 2 : 4, 8);
        }

        component = flag ? table.ChangePrivacyComboBox
            : new YahooPannel(applet.LookupString(0x66500035), table.ChangePrivacyComboBox, table.TableSideTabColorBackground, table.TableSideTabColorForeground);

        if (table.GetSeatCount() > 0)
        {
            if (table.ShowsStartButton())
            {
                if (flag1)
                {
                    container.Add(table.StartGameButton, 10, 2, 0, 1, 1, 0, 0, 0, 2, 0, 2);
                }
                else
                {
                    container.Add(table.StartGameButton, 10, 2, 0, 1, 1, 0, 0);
                }
            }

            container.Add(table.ResignButton, 10, 2, 0, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
            table.ResignButton.SetEnabled(false);

            if (table.ShowsStandButton())
            {
                if (flag1)
                {
                    container.Add(table.StandButton, 10, 2, 0, 1, 1, ++counter[0], 0, 1, 2, 1, 2);
                }
                else
                {
                    container.Add(table.StandButton, 10, 2, 0, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
                }
            }

            if (!applet.IsKids() && applet.NoPopupTables)
            {
                container.Add(component, 10, 2, 0, 1, 1, 0, ++counter[0], 1, 0, 1, 0);

                if (flag)
                {
                    var inviteBoot = new YahooControl();
                    container.Add(inviteBoot, 10, 2, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
                    inviteBoot.Add(table.InviteButton, 10, 2, 2, 1, 1, 0, 0);
                    inviteBoot.Add(table.BootButton, 10, 2, 2, 1, 1, 1, 0);
                }
                else
                {
                    container.Add(table.InviteButton, 10, 2, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
                    container.Add(table.BootButton, 10, 2, 2, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
                }
            }
        }

        OptionsControls = new YahooControl();
        component = !flag && !flag1
            ? new YahooPannel(applet.LookupString(0x66500034), OptionsControls, table.TableSideTabColorBackground, table.TableSideTabColorForeground)
            : OptionsControls;

        if (table.Objects.Count > 0)
        {
            if (flag1)
            {
                container.Add(component, 10, 2, 0, 1, 1, ++counter[0], 0, 1, 2, 1, 2);
            }
            else
            {
                container.Add(component, 10, 2, 0, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
            }
        }

        component = table.SoundCheckBox;

        if (!flag1)
        {
            container.Add(component, 10, 2, 0, 1, 1, 0, ++counter[0], 1, 0, 1, 0);
        }

        return flag1;
    }

    public override bool OnActionEvent(ActionEvent e)
    {
        var argument = e.Argument;

        var table = Table!;

        for (var seat = 0; seat < table.GetSeatCount(); seat++)
        {
            if (e.Target == table.Sits[seat]?.SitButton)
            {
                table.Sit(seat);
                return true;
            }
        }

        if (e.Target == ChatTextBox && ChatTextBox is not null)
        {
            var translated = TranslateMessage((string)argument!);

            if (!ParseCommand(translated))
            {
                ChatList.ResumeAutoScroll();
                table.Send('C', translated);
            }

            ChatTextBox.SetText("");
        }
        else if (e.Target == table.ResignButton)
        {
            var message = table.Applet.LookupString(0x66500742);

            if (message.Equals("X", StringComparison.Ordinal))
            {
                message = table.Applet.UiText("forfeit_confirm", "Do you really want to forfeit this game?");
            }

            table.ResignDialog ??= new YesNoDialog(table.Applet, this, message, table);
        }
        else if (e.Target == table.SoundCheckBox)
        {
            table.Applet.SetSoundPreference(table.SoundCheckBox.IsChecked());
        }
        else if (e.Target == VoiceButton && VoiceButton is not null)
        {
            EvaluateJavaScript?.Invoke($"startVoice(\"{table.GetNumber().ToString(System.Globalization.CultureInfo.InvariantCulture)}\")");
        }
        else if (e.Target == IdList)
        {
            var id = IdList.GetSelected();

            if (id is not null)
            {
                table.Information(((Id)id.Data!).Name);
            }
        }
        else
        {
            return false;
        }

        return true;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        if (e.Target == Image && Image is not null)
        {
            if (Table!.TableAdvertisementUrl is not null)
            {
                ClientPlatform.OpenUrl?.Invoke(Table.TableAdvertisementUrl);
            }

            return true;
        }

        return false;
    }

    /// <summary>Java <c>initialize</c>: builds the whole content (called by the table once its controls exist).</summary>
    public void Initialize()
    {
        var table = Table!;
        int[] counter = [0];
        var column = new YahooControl();
        var flag1 = CreateControlPanel(column, counter);
        var row = counter[0];
        var gap = new YahooControl();

        if (!flag1)
        {
            column.Add(gap, 10, 1, 1, 1, 1, 0, ++row);
            table.LayoutButtonsGap(gap);

            if (table.OptionsButton is { } options)
            {
                column.Add(options, 10, 2, 0, 1, 1, 0, ++row, 0, 0, 2, 0);
            }

            var helpQuit = new YahooControl(1);
            column.Add(helpQuit, 10, 1, 2, 1, 1, 0, ++row);
            helpQuit.Add(table.HelpButton, 0, 0, 2);
            helpQuit.Add(table.QuitButton, 1, 0, 2);
        }

        var area = new YahooControl();
        table.LayoutStatusLabel(area, StatusLabel);

        if (table.SecondaryArea is null)
        {
            table.LayoutGameArea(area, table.GameArea);
        }
        else
        {
            GameAreaCards = new YahooControl(2);
            GameAreaCards.Add(table.GameArea, 0);
            GameAreaCards.Add(table.SecondaryArea, 1);
            GameAreaCards.ShowCard(0);
            table.LayoutGameArea(area, GameAreaCards);
        }

        Advertisement = new Advertisement(area, table.Applet, table.Applet.LookupString(0x66501129));
        table.LayoutAdvertisement(this, Advertisement);
    }

    /// <summary>
    /// Java <c>common.yutils.YahooUtils.translateMessage</c>: "##" becomes "#", and any other "#x" becomes "?x" (a
    /// trailing "#" becomes "?"), so typed text can't carry the chat's # codes.
    /// </summary>
    public static string TranslateMessage(string message)
    {
        var result = new System.Text.StringBuilder();
        var position = 0;

        while (position < message.Length)
        {
            var character = message[position];

            if (character == '#')
            {
                position++;

                if (position >= message.Length)
                {
                    result.Append('?');
                    break;
                }

                character = message[position];

                if (character == '#')
                {
                    result.Append('#');
                }
                else
                {
                    result.Append('?');
                    result.Append(character);
                }
            }
            else
            {
                result.Append(character);
            }

            position++;
        }

        return result.ToString();
    }

    /// <summary>Java <c>parseCommand</c>: the chat commands "/auto", "/boot all" and "/force forfeit".</summary>
    public bool ParseCommand(string command)
    {
        var table = Table!;

        if (command.Equals("/auto", StringComparison.Ordinal))
        {
            table.Send('A');
        }
        else if (command.Equals("/boot all", StringComparison.Ordinal))
        {
            table.BootAll();
        }
        else if (command.StartsWith("/force forfeit", StringComparison.Ordinal))
        {
            table.Resign(1 - table.GetMySitIndex());
        }
        else
        {
            return false;
        }

        return true;
    }

    public override bool ProcessEvent(UiEvent e)
    {
        if (!base.ProcessEvent(e))
        {
            Table?.ProcessEvent(e);
            return false;
        }

        return true;
    }
}
