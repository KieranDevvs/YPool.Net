using System.Collections.Generic;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Dialogs;
using YPool.Client.Toolkit.Input;
using YPool.Common.Games;

namespace YPool.Client.Table;

/// <summary>
/// What the table window's controls (<see cref="TableControlContainer"/>, <see cref="PoolControlContainer"/>,
/// <see cref="SitContainer"/>, <see cref="TableTitle"/>, <see cref="SaveCancel"/>, the table dialogs...) use of the
/// window hub: Java <c>y.yutils.YahooTable</c> + <c>YahooGamesTable</c> + <c>y.po.YahooPoolTable</c>. Each member
/// documents the Java member it stands for. As a Java <c>YahooGamesTable</c> is a <c>YesNoDialogHandler</c> (the
/// forfeit question), so is this.
/// </summary>
/// <remarks>
/// The layout hooks (Java <c>vq</c>, <c>wq</c>, <c>xq</c>... which game subclasses could override) have default
/// implementations here: the effective behaviour of a <c>y.po.YahooPoolTable</c>. Only <see cref="LayoutGameArea"/>
/// and <see cref="LayoutStatusLabel"/> differ from <c>YahooGamesTable</c>'s versions (the pool table overrides
/// <c>cd</c> and <c>dd</c>); both forms are documented on them.
/// </remarks>
public interface IGamesTable : IYesNoHandler
{
    // ---------------- the applet ----------------

    /// <summary>Java <c>getApplet()</c> / <c>getYahooGamesApplet()</c> (the same object).</summary>
    RoomApplet Applet { get; }

    // ---------------- YahooTable ----------------

    /// <summary>Java <c>sits</c>: the seats (created by the pool area through Java <c>Sz</c>); by screen position.</summary>
    SitContainer?[] Sits { get; }

    /// <summary>Java <c>getAutomat()</c>: the number of seats (1 for a training table).</summary>
    int SeatCount { get; }

    /// <summary>Java <c>getBackColor()</c>: the seat name's background when the seat is free (white).</summary>
    RgbColor BackColor { get; }

    /// <summary>Java <c>Kz(int)</c>: the width of seat <paramref name="seat"/>'s avatar picture (34).</summary>
    int GetAvatarWidth(int seat);

    /// <summary>Java <c>Jz(int)</c>: the height of seat <paramref name="seat"/>'s avatar picture (23).</summary>
    int GetAvatarHeight(int seat);

    /// <summary>Java <c>Oz(int)</c>: the font of seat <paramref name="seat"/>'s name (font list [0], bold, 14).</summary>
    Font GetSeatFont(int seat);

    /// <summary>Java <c>changeAvatar(int, boolean)</c>: a click on seat <paramref name="index"/>'s picture (previous: right click).</summary>
    void ChangeAvatar(int index, bool previous);

    /// <summary>Java <c>handleInformation(int)</c>: a click on seat <paramref name="index"/>'s name.</summary>
    void HandleInformation(int index);

    /// <summary>Java <c>information(String)</c>: open a player's information window.</summary>
    void Information(string name);

    /// <summary>Java <c>getNumber()</c>: the table number.</summary>
    int Number { get; }

    /// <summary>Java <c>getMyId()</c>.</summary>
    string? MyId { get; }

    /// <summary>Java <c>getId(String)</c>: a player of the room by name.</summary>
    Id? GetId(string name);

    /// <summary>Java <c>getMySitIndex()</c> (and the field <c>mySitIndex</c>): our seat, or -1 when watching.</summary>
    int MySitIndex { get; }

    /// <summary>Java <c>getGame()</c>.</summary>
    Game GetGame();

    /// <summary>Java <c>getPropertyes()</c>: the table's properties.</summary>
    IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>Java <c>isTicking()</c>: the turn clock runs.</summary>
    bool IsTicking { get; }

    /// <summary>Java <c>getFinishedGameCount()</c>.</summary>
    int FinishedGameCount { get; }

    /// <summary>Java <c>isSmallWidows()</c> (sic).</summary>
    bool IsSmallWindows();

    /// <summary>Java <c>logMessage(String, Color)</c>: a line in the table chat.</summary>
    void LogMessage(string text, RgbColor? color);

    /// <summary>Java <c>send(char)</c>: a table command without arguments ('A' auto, '0'/'1' focus...).</summary>
    void Send(char command);

    /// <summary>Java <c>send(char, byte)</c> ('!' quit and cancel/save, '{' resign...).</summary>
    void Send(char command, byte argument);

    /// <summary>Java <c>send(char, byte, byte)</c> ('X' answer to a cancel request: accept, save).</summary>
    void Send(char command, byte firstArgument, byte secondArgument);

    /// <summary>Java <c>send(char, String)</c> ('C' chat).</summary>
    void Send(char command, string argument);

    // ---------------- YahooGamesTable: fields ----------------

    /// <summary>Java <c>cmbChangePrivacy</c>: Public / Protected / Private.</summary>
    YahooComboBox ChangePrivacyComboBox { get; }

    /// <summary>Java <c>chkSound</c>.</summary>
    YahooCheckBox SoundCheckBox { get; }

    /// <summary>Java <c>btnHelp</c>.</summary>
    YahooButton HelpButton { get; }

    /// <summary>Java <c>btnAuto</c> (robot tables only).</summary>
    YahooButton AutoButton { get; }

    /// <summary>Java <c>btnStartGame</c>.</summary>
    YahooButton StartGameButton { get; }

    /// <summary>Java <c>btnStand</c>.</summary>
    YahooButton StandButton { get; }

    /// <summary>Java <c>btnBoot</c>.</summary>
    YahooButton BootButton { get; }

    /// <summary>Java <c>btnInvite</c>.</summary>
    YahooButton InviteButton { get; }

    /// <summary>Java <c>ygt_l</c>: the Quit button (the frame's default action, see <see cref="DefaultButton"/>).</summary>
    YahooButton QuitButton { get; }

    /// <summary>The Options button above Help and Quit (the shot recorder); null for none (not in Java).</summary>
    YahooButton? OptionsButton => null;

    /// <summary>Java <c>btnResign</c>.</summary>
    YahooButton ResignButton { get; }

    /// <summary>Java <c>yahooObjects</c>: extra controls for the buttons column (the English control in small windows).</summary>
    List<YahooComponent> YahooObjects { get; }

    /// <summary>Java <c>objects</c>: what the Options panel shows (the game name label).</summary>
    List<YahooComponent> Objects { get; }

    /// <summary>Java <c>o</c>: a second card shown instead of the game area (null for pool).</summary>
    YahooComponent? SecondaryArea { get; }

    /// <summary>Java <c>gameArea</c>: the game's drawing area (the pool area).</summary>
    YahooControl GameArea { get; }

    /// <summary>Java <c>A</c>: where a click on the table banner ad goes (null: no ad).</summary>
    string? TableAdvertisementUrl { get; }

    /// <summary>Java <c>table_side_tabcolor_bg</c>: the panel tabs' colour.</summary>
    RgbColor TableSideTabColorBackground { get; }

    /// <summary>Java <c>table_side_tabcolor_fg</c>: the panel titles' colour.</summary>
    RgbColor TableSideTabColorForeground { get; }

    /// <summary>Java <c>resignDialog</c>: the open "really forfeit?" question, or null.</summary>
    YesNoDialog? ResignDialog { get; set; }

    // ---------------- YahooGamesTable: methods ----------------

    /// <summary>Java <c>getTableControlContainer()</c>: the window content.</summary>
    YahooControl GetTableControlContainer();

    /// <summary>Java <c>Op()</c>: rows of the table chat (3 in small windows, else 4).</summary>
    int GetChatRows();

    /// <summary>Java <c>Vp()</c>: shows the chat even in a kids' room (false).</summary>
    bool AllowsKidsChat();

    /// <summary>Java <c>getWhiteColor()</c>: the chat box background.</summary>
    RgbColor WhiteColor { get; }

    /// <summary>Java <c>getBlackColor()</c>: the chat box text colour.</summary>
    RgbColor BlackColor { get; }

    /// <summary>Java <c>isRobot()</c>: the table has an Auto button (false).</summary>
    bool IsRobot { get; }

    /// <summary>Java <c>Tp()</c>: the window has a Start Game button (true).</summary>
    bool ShowsStartButton();

    /// <summary>Java <c>Sp()</c>: the window has a Stand Up button (true).</summary>
    bool ShowsStandButton();

    /// <summary>Java <c>Pp()</c>: the control that closes the window (the Quit button).</summary>
    YahooComponent? DefaultButton { get; }

    /// <summary>Java <c>sit(int)</c>: ask to sit in a seat.</summary>
    void Sit(int seat);

    /// <summary>Java <c>resign()</c>: forfeit (our seat).</summary>
    void Resign();

    /// <summary>Java <c>resign(int)</c>: forfeit for a seat ("/force forfeit", the force-forfeit dialog).</summary>
    void Resign(int seat);

    /// <summary>Java <c>bootAll()</c> ("/boot all").</summary>
    void BootAll();

    /// <summary>Java <c>canSave()</c>: the game can be saved when cancelled (false).</summary>
    bool CanSave();

    /// <summary>Java <c>exit()</c>: leave the table, unless a helper or an ad holds it.</summary>
    void Exit();

    /// <summary>Java <c>hide()</c>: leave the table now.</summary>
    void Hide();

    /// <summary>Java <c>processEvent(Event)</c>: the window content's unhandled events (the hub's buttons, privacy combo...).</summary>
    void ProcessEvent(UiEvent uiEvent);

    // ---------------- YahooPoolTable ----------------

    /// <summary>Java <c>cmbGhostStyle</c>: White / Green / Red / Ghost.</summary>
    YahooComboBox GhostStyleComboBox { get; }

    /// <summary>Java <c>cmbTableColor</c>: the cloth colours (last: Custom).</summary>
    YahooComboBox TableColorComboBox { get; }

    /// <summary>Java <c>btnCueControls</c>: "Adjust".</summary>
    YahooButton CueControlsButton { get; }

    /// <summary>Java <c>tableColorEditor</c> (a <c>y.po.TableColorEditor</c>, the custom colour sliders).</summary>
    YahooComponent TableColorEditor { get; }

    /// <summary>Java <c>cueControlEditor</c> (a <c>y.po.CueControlEditor</c>, the cue speed settings).</summary>
    YahooComponent CueControlEditor { get; }

    /// <summary>Java <c>customTableColorPanel</c>: the popup shown for a custom cloth colour.</summary>
    YahooComponent? CustomTableColorPanel { get; set; }

    /// <summary>Java <c>cueControlPanel</c>: the popup shown by "Adjust".</summary>
    YahooComponent? CueControlPanel { get; set; }

    /// <summary>Java <c>applyGhostStyleSelection()</c>.</summary>
    void ApplyGhostStyleSelection();

    /// <summary>Java <c>applyTableColorSelection()</c>.</summary>
    void ApplyTableColorSelection();

    /// <summary>Java <c>isCueControlPanelVisible()</c>.</summary>
    bool IsCueControlPanelVisible { get; }

    /// <summary>Java <c>setCueControlPanelVisible(boolean)</c>.</summary>
    void SetCueControlPanelVisible(bool visible);

    /// <summary>Java <c>isCustomTableColorPanelVisible()</c>.</summary>
    bool IsCustomTableColorPanelVisible { get; }

    /// <summary>Java <c>setCustomTableColorPanelVisible(boolean)</c>.</summary>
    void SetCustomTableColorPanelVisible(bool visible);

    // ---------------- layout hooks ----------------

    /// <summary>Java <c>vq</c>: places the chat column (chat box over the chat list) in the window content.</summary>
    void LayoutChatPanel(YahooControl content, YahooComponent panel) => content.Add(panel, 1, 1, 1, 3, true);

    /// <summary>Java <c>zq</c>: places the chat box row in the chat column.</summary>
    void LayoutChatInput(YahooControl panel, YahooComponent input) => panel.Add(input, 10, 2, 2, 1, 1, 0, 1);

    /// <summary>Java <c>Bq</c>: places the player list in the window content.</summary>
    void LayoutIdList(YahooControl content, YahooComponent idList) => content.Add(idList, 1, 1, 2, 3, false);

    /// <summary>Java <c>wq</c>: places the chat list in the chat column.</summary>
    void LayoutChatList(YahooControl panel, YahooComponent chatList) => panel.Add(chatList, 1, 1, 0, 2, true);

    /// <summary>Java <c>Aq</c>: places the banner row in the window content.</summary>
    void LayoutBanner(YahooControl content, YahooComponent banner) => content.Add(banner, 3, 1, 0, 0, false, 2, 2, 2, 2);

    /// <summary>Java <c>xq</c>: places the buttons column in the window content.</summary>
    void LayoutButtonsColumn(YahooControl content, YahooComponent column)
    {
        if (!Applet.NoPopupTables)
        {
            content.Add(column, 17, 2, 2, 2, 1, 1, 3);
        }
        else
        {
            content.Add(column, 10, 3, 0, 1, 3, 0, 1);
        }
    }

    /// <summary>Java <c>yq</c>: fills the stretchable gap above Help / Quit (nothing).</summary>
    void LayoutButtonsGap(YahooControl gap)
    {
    }

    /// <summary>
    /// Java <c>dd</c>: places the status line under the game area. <c>YahooGamesTable</c>:
    /// <c>add(label, 10, 2, 2, 1, 1, 0, 1)</c>; <c>YahooPoolTable</c> (this default): the same, but not in small windows.
    /// </summary>
    void LayoutStatusLabel(YahooControl area, YahooComponent label)
    {
        if (!IsSmallWindows())
        {
            area.Add(label, 10, 2, 2, 1, 1, 0, 1);
        }
    }

    /// <summary>
    /// Java <c>cd</c>: places the game area. <c>YahooGamesTable</c>: <c>add(area, 1, 1, 0, 0, false)</c>;
    /// <c>YahooPoolTable</c> (this default): <c>add(area, 18, 0, 0, 1, 1, 0, 0)</c>.
    /// </summary>
    void LayoutGameArea(YahooControl area, YahooComponent gameArea) => area.Add(gameArea, 18, 0, 0, 1, 1, 0, 0);

    /// <summary>Java <c>uq</c>: places the game area + status line (inside the advertisement's cards) in the window content.</summary>
    void LayoutAdvertisement(YahooControl content, YahooControl advertisement) => content.Add(advertisement, 2, 2, 1, 1, false);
}
