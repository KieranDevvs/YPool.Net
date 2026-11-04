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
/// window hub: the generic table, the games table and the pool table in one. As the games table answers the forfeit
/// question, this is an <see cref="IYesNoHandler"/>.
/// </summary>
/// <remarks>
/// The layout hooks (which other games' tables could override) have default implementations here: the effective
/// behaviour of the pool table. Only <see cref="LayoutGameArea"/> and <see cref="LayoutStatusLabel"/> differ from
/// the generic games table's versions (the pool table overrides them); both forms are documented on them.
/// </remarks>
public interface IGamesTable : IYesNoHandler
{
    // ---------------- the applet ----------------

    /// <summary>The room applet the table belongs to.</summary>
    RoomApplet Applet { get; }

    // ---------------- the table ----------------

    /// <summary>The seats (created by the pool area through <see cref="YPool.Client.Pool.IPoolAreaHandler.GetSitContainer"/>); by screen position.</summary>
    SitContainer?[] Sits { get; }

    /// <summary>The number of seats (1 for a training table).</summary>
    int SeatCount { get; }

    /// <summary>The seat name's background when the seat is free (white).</summary>
    RgbColor BackColor { get; }

    /// <summary>The width of seat <paramref name="seat"/>'s avatar picture (34).</summary>
    int GetAvatarWidth(int seat);

    /// <summary>The height of seat <paramref name="seat"/>'s avatar picture (23).</summary>
    int GetAvatarHeight(int seat);

    /// <summary>The font of seat <paramref name="seat"/>'s name (font list [0], bold, 14).</summary>
    Font GetSeatFont(int seat);

    /// <summary>A click on seat <paramref name="index"/>'s picture (previous: right click).</summary>
    void ChangeAvatar(int index, bool previous);

    /// <summary>A click on seat <paramref name="index"/>'s name.</summary>
    void HandleInformation(int index);

    /// <summary>Open a player's information window.</summary>
    void Information(string name);

    /// <summary>The table number.</summary>
    int Number { get; }

    string? MyId { get; }

    /// <summary>A player of the room by name.</summary>
    Id? GetId(string name);

    /// <summary>Our seat, or -1 when watching.</summary>
    int MySitIndex { get; }

    Game GetGame();

    /// <summary>The table's properties.</summary>
    IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>The turn clock runs.</summary>
    bool IsTicking { get; }

    int FinishedGameCount { get; }

    bool IsSmallWindows();

    /// <summary>A line in the table chat.</summary>
    void LogMessage(string text, RgbColor? color);

    /// <summary>Sends a table command without arguments ('A' auto, '0'/'1' focus...).</summary>
    void Send(char command);

    /// <summary>Sends a table command with a byte argument ('!' quit and cancel/save, '{' resign...).</summary>
    void Send(char command, byte argument);

    /// <summary>Sends a table command with two byte arguments ('X' answer to a cancel request: accept, save).</summary>
    void Send(char command, byte firstArgument, byte secondArgument);

    /// <summary>Sends a table command with a text argument ('C' chat).</summary>
    void Send(char command, string argument);

    // ---------------- the games table: controls ----------------

    /// <summary>The table's privacy: Public / Protected / Private.</summary>
    YahooComboBox ChangePrivacyComboBox { get; }

    YahooCheckBox SoundCheckBox { get; }

    YahooButton HelpButton { get; }

    /// <summary>The Auto button (robot tables only).</summary>
    YahooButton AutoButton { get; }

    YahooButton StartGameButton { get; }

    YahooButton StandButton { get; }

    YahooButton BootButton { get; }

    YahooButton InviteButton { get; }

    /// <summary>The Quit button (the frame's default action, see <see cref="DefaultButton"/>).</summary>
    YahooButton QuitButton { get; }

    /// <summary>The Options button above Help and Quit (the shot recorder); null for none (not in the original).</summary>
    YahooButton? OptionsButton => null;

    YahooButton ResignButton { get; }

    /// <summary>Extra controls for the buttons column (the English control in small windows).</summary>
    List<YahooComponent> YahooObjects { get; }

    /// <summary>What the Options panel shows (the game name label).</summary>
    List<YahooComponent> Objects { get; }

    /// <summary>A second card shown instead of the game area (null for pool).</summary>
    YahooComponent? SecondaryArea { get; }

    /// <summary>The game's drawing area (the pool area).</summary>
    YahooControl GameArea { get; }

    /// <summary>Where a click on the table banner ad goes (null: no ad).</summary>
    string? TableAdvertisementUrl { get; }

    /// <summary>The panel tabs' colour.</summary>
    RgbColor TableSideTabColorBackground { get; }

    /// <summary>The panel titles' colour.</summary>
    RgbColor TableSideTabColorForeground { get; }

    /// <summary>The open "really forfeit?" question, or null.</summary>
    YesNoDialog? ResignDialog { get; set; }

    // ---------------- the games table: actions ----------------

    /// <summary>The window content.</summary>
    YahooControl GetTableControlContainer();

    /// <summary>Rows of the table chat (3 in small windows, else 4).</summary>
    int GetChatRows();

    /// <summary>Shows the chat even in a kids' room (false).</summary>
    bool AllowsKidsChat();

    /// <summary>The chat box background.</summary>
    RgbColor WhiteColor { get; }

    /// <summary>The chat box text colour.</summary>
    RgbColor BlackColor { get; }

    /// <summary>The table has an Auto button (false).</summary>
    bool IsRobot { get; }

    /// <summary>The window has a Start Game button (true).</summary>
    bool ShowsStartButton();

    /// <summary>The window has a Stand Up button (true).</summary>
    bool ShowsStandButton();

    /// <summary>The control that closes the window (the Quit button).</summary>
    YahooComponent? DefaultButton { get; }

    /// <summary>Ask to sit in a seat.</summary>
    void Sit(int seat);

    /// <summary>Forfeit (our seat).</summary>
    void Resign();

    /// <summary>Forfeit for a seat ("/force forfeit", the force-forfeit dialog).</summary>
    void Resign(int seat);

    /// <summary>Boots everyone from the table ("/boot all").</summary>
    void BootAll();

    /// <summary>The game can be saved when cancelled (false).</summary>
    bool CanSave();

    /// <summary>Leave the table, unless a helper or an ad holds it.</summary>
    void Exit();

    /// <summary>Leave the table now.</summary>
    void Hide();

    /// <summary>The window content's unhandled events (the hub's buttons, privacy combo...).</summary>
    void ProcessEvent(UiEvent uiEvent);

    // ---------------- the pool table ----------------

    /// <summary>The ghost ball style: White / Green / Red / Ghost.</summary>
    YahooComboBox GhostStyleComboBox { get; }

    /// <summary>The cloth colours (last: Custom).</summary>
    YahooComboBox TableColorComboBox { get; }

    /// <summary>The "Adjust" button, which shows the cue controls.</summary>
    YahooButton CueControlsButton { get; }

    /// <summary>A <see cref="YPool.Client.Pool.TableColorEditor"/>, the custom colour sliders.</summary>
    YahooComponent TableColorEditor { get; }

    /// <summary>A <see cref="YPool.Client.Pool.CueControlEditor"/>, the cue speed settings.</summary>
    YahooComponent CueControlEditor { get; }

    /// <summary>The popup shown for a custom cloth colour.</summary>
    YahooComponent? CustomTableColorPanel { get; set; }

    /// <summary>The popup shown by "Adjust".</summary>
    YahooComponent? CueControlPanel { get; set; }

    void ApplyGhostStyleSelection();

    void ApplyTableColorSelection();

    bool IsCueControlPanelVisible { get; }

    void SetCueControlPanelVisible(bool visible);

    bool IsCustomTableColorPanelVisible { get; }

    void SetCustomTableColorPanelVisible(bool visible);

    // ---------------- layout hooks ----------------

    /// <summary>Places the chat column (chat box over the chat list) in the window content.</summary>
    void LayoutChatPanel(YahooControl content, YahooComponent panel) => content.Add(panel, 1, 1, 1, 3, true);

    /// <summary>Places the chat box row in the chat column.</summary>
    void LayoutChatInput(YahooControl panel, YahooComponent input) => panel.Add(input, 10, 2, 2, 1, 1, 0, 1);

    /// <summary>Places the player list in the window content.</summary>
    void LayoutIdList(YahooControl content, YahooComponent idList) => content.Add(idList, 1, 1, 2, 3, false);

    /// <summary>Places the chat list in the chat column.</summary>
    void LayoutChatList(YahooControl panel, YahooComponent chatList) => panel.Add(chatList, 1, 1, 0, 2, true);

    /// <summary>Places the banner row in the window content.</summary>
    void LayoutBanner(YahooControl content, YahooComponent banner) => content.Add(banner, 3, 1, 0, 0, false, 2, 2, 2, 2);

    /// <summary>Places the buttons column in the window content.</summary>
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

    /// <summary>Fills the stretchable gap above Help / Quit (nothing).</summary>
    void LayoutButtonsGap(YahooControl gap)
    {
    }

    /// <summary>
    /// Places the status line under the game area. The generic games table:
    /// <c>Add(label, 10, 2, 2, 1, 1, 0, 1)</c>; the pool table (this default): the same, but not in small windows.
    /// </summary>
    void LayoutStatusLabel(YahooControl area, YahooComponent label)
    {
        if (!IsSmallWindows())
        {
            area.Add(label, 10, 2, 2, 1, 1, 0, 1);
        }
    }

    /// <summary>
    /// Places the game area. The generic games table: <c>Add(area, 1, 1, 0, 0, false)</c>;
    /// the pool table (this default): <c>Add(area, 18, 0, 0, 1, 1, 0, 0)</c>.
    /// </summary>
    void LayoutGameArea(YahooControl area, YahooComponent gameArea) => area.Add(gameArea, 18, 0, 0, 1, 1, 0, 0);

    /// <summary>Places the game area + status line (inside the advertisement's cards) in the window content.</summary>
    void LayoutAdvertisement(YahooControl content, YahooControl advertisement) => content.Add(advertisement, 2, 2, 1, 1, false);
}
