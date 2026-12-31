using System;
using System.Globalization;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A single-line text field drawn by the toolkit: a sunken frame, a caret that
/// blinks on a 300 ms timer while the box has the focus, a selection (shift + arrows/Home/End or a mouse drag),
/// keyboard editing, dead-key accents (<c>~ ^ ´ ` ¨</c> then a letter), Ctrl+A to select all and Ctrl+C/V/X through
/// <see cref="ClipboardGet"/> / <see cref="ClipboardSet"/>. ENTER fires an <see cref="ActionEvent"/> with the
/// text. The text scrolls horizontally to keep the caret visible.
/// </summary>
public class YahooTextBox : YahooComponent, ITimerHandler
{
    /// <summary>The dead keys.</summary>
    internal static readonly char[] Accents = ['~', '^', '´', '`', '¨'];

    /// <summary>
    /// Per base letter (column 0), the letter with each accent of <see cref="Accents"/>
    /// (columns 1–5; 0 where there is none).
    /// </summary>
    internal static readonly char[][] AccentedCharacters =
    [
        [' ', '~', '^', '´', '`', '¨'],
        ['A', 'Ã', 'Â', 'Á', 'À', 'Ä'], ['E', '\0', 'Ê', 'É', 'È', 'Ë'],
        ['I', '\0', 'Î', 'Í', 'Ì', 'Ï'], ['N', 'Ñ', '\0', '\0', '\0', '\0'],
        ['O', 'Õ', 'Ô', 'Ó', 'Ò', 'Ö'], ['U', '\0', 'Û', 'Ú', 'Ù', 'Ü'],
        ['Y', '\0', '\0', 'Ý', '\0', '\0'], [' ', '~', '^', '´', '`', '¨'],
        ['a', 'ã', 'â', 'á', 'à', 'ä'], ['e', '\0', 'ê', 'é', 'è', 'ë'],
        ['i', '\0', 'î', 'í', 'ì', 'ï'], ['n', 'ñ', '\0', '\0', '\0', '\0'],
        ['o', 'õ', 'ô', 'ó', 'ò', 'ö'], ['u', '\0', 'û', 'ú', 'ù', 'ü'],
        ['y', '\0', '\0', 'ý', '\0', 'ÿ'],
    ];

    /// <summary>For chars below 256, the row of <see cref="AccentedCharacters"/> (or -1).</summary>
    internal static readonly int[] AccentRow = CreateAccentRows();

    /// <summary>
    /// Platform clipboard read for Ctrl+V;
    /// null or unset means the clipboard has no text, and nothing is pasted.
    /// </summary>
    public static Func<string?>? ClipboardGet;

    /// <summary>
    /// Platform clipboard write for Ctrl+C / Ctrl+X. The argument is null
    /// when nothing is selected (the original put a null selection on the clipboard).
    /// </summary>
    public static Action<string?>? ClipboardSet;

    private FontMetrics? _metrics;

    /// <summary>The text, at most 1024 chars.</summary>
    internal char[] TextBuffer = new char[1024];

    /// <summary>The caret position.</summary>
    internal int Caret;

    /// <summary>The other end of the selection, or -1 for no selection.</summary>
    internal int SelectionAnchor = -1;

    internal int TextLength;

    /// <summary>The first visible char (horizontal scroll).</summary>
    internal int ScrollStart;

    /// <summary>The preferred width of the text area (the box is 6 wider).</summary>
    internal int TextWidth;

    /// <summary>Has the keyboard focus (set by GOT_FOCUS, cleared by LOST_FOCUS).</summary>
    internal bool Focused;

    /// <summary>False draws no frame and ignores input.</summary>
    internal bool Enabled = true;

    /// <summary>The caret's blink phase.</summary>
    internal bool CursorOn;

    /// <summary>The dead key typed last (index into <see cref="Accents"/>), or -1.</summary>
    internal int PendingAccent = -1;

    /// <summary>
    /// The echo character: when set (not <c>'\0'</c>), every character is shown as this one (a
    /// password field), and the text can't be copied or cut.
    /// </summary>
    public char EchoChar { get; set; }

    /// <summary>The 300 ms blink timer (it runs, and repaints, whether or not focused).</summary>
    public TimerEntry BlinkTimer;

    public YahooTextBox(TimerEngine timers)
        : this(timers, 0)
    {
    }

    public YahooTextBox(TimerEngine timers, int textWidth)
        : this(timers, "", textWidth)
    {
    }

    public YahooTextBox(TimerEngine timers, string text, int textWidth)
    {
        SetBackColor(RgbColor.White);
        SetForeColor(RgbColor.Black);
        TextWidth = textWidth;
        SetText(text);
        BlinkTimer = timers.Add(this, 300);
    }

    private static int[] CreateAccentRows()
    {
        var rows = new int[256];
        Array.Fill(rows, -1);

        for (var i = 0; i < AccentedCharacters.Length; i++)
        {
            rows[AccentedCharacters[i][0]] = i;
        }

        return rows;
    }

    internal static int IndexOfAccent(char character)
    {
        for (var i = 0; i < Accents.Length; i++)
        {
            if (Accents[i] == character)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsDefined(char character) => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.OtherNotAssigned;

    /// <summary>
    /// The default font's metrics. The original fetched them when the box was realised; here they
    /// are also available before that (they are always the default font's).
    /// </summary>
    protected FontMetrics Metrics => _metrics ??= GetFontMetrics(DefaultFont);

    public void DeleteSelectedText()
    {
        if (SelectionAnchor >= 0)
        {
            int from;
            int to;

            if (Caret < SelectionAnchor)
            {
                from = Caret;
                to = SelectionAnchor;
            }
            else
            {
                from = SelectionAnchor;
                to = Caret;
            }

            Array.Copy(TextBuffer, to, TextBuffer, from, TextLength - to);
            TextLength -= to - from;
            SelectionAnchor = -1;
            ScrollToCaret();
        }
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (Enabled)
        {
            SetFocus(this, false);
            MoveCaretTo(e, x, y);
            SelectionAnchor = Caret;
        }

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        MoveCaretTo(e, x, y);

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        MoveCaretTo(e, x, y);

        return true;
    }

    /// <summary>The caret and what is selected stay as they are.</summary>
    public override bool OnMouseTakenAway(MouseEvent e) => true;

    public override int GetPreferredHeight() => Metrics.Height + 6;

    /// <summary>The selected text, or null if there is no selection.</summary>
    public string? GetSelectedText()
    {
        if (SelectionAnchor >= 0)
        {
            int from;
            int to;

            if (Caret < SelectionAnchor)
            {
                from = Caret;
                to = SelectionAnchor;
            }
            else
            {
                from = SelectionAnchor;
                to = Caret;
            }

            return new string(TextBuffer, from, to - from);
        }

        return null;
    }

    public string GetText() => new(TextBuffer, 0, TextLength);

    /// <summary>The characters as drawn and measured: the text, or the echo character for each of them.</summary>
    private char[] Shown()
    {
        if (EchoChar == '\0')
        {
            return TextBuffer;
        }

        var shown = new char[TextBuffer.Length];
        Array.Fill(shown, EchoChar, 0, TextLength);

        return shown;
    }

    public override int GetPreferredWidth() => TextWidth + 6;

    /// <summary>The caret blinks.</summary>
    public void HandleTimer(long elapsedMs)
    {
        CursorOn = !CursorOn;
        Invalidate();
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetFont(DefaultFont);
        ScrollToCaret();
        var metrics = Metrics;

        if (Enabled)
        {
            g.SetColor(RgbColor.White);
            g.DrawRectangle(0, 0, Width - 1, Height - 1);
            g.SetColor(RgbColor.Black);
            g.DrawLine(1, 1, Width - 2, 1);
            g.DrawLine(1, 1, 1, Height - 2);
            g.SetColor(RgbColor.LightGray);
            g.DrawLine(Width - 2, 1, Width - 2, Height - 2);
            g.DrawLine(1, Height - 2, Width - 2, Height - 2);
        }

        var baseline = 3 + metrics.Ascent;
        var shown = Shown();
        g.SetColor(GetForeColor());
        g.DrawCharacters(shown, ScrollStart, TextLength - ScrollStart, 3, baseline, Width - 6, metrics);
        g.SetColor(DefaultColor);
        var caretX = metrics.CharactersWidth(shown, ScrollStart, Caret - ScrollStart);

        if (SelectionAnchor >= 0)
        {
            var anchorX = SelectionAnchor >= ScrollStart ? metrics.CharactersWidth(shown, ScrollStart, SelectionAnchor - ScrollStart) : 0;
            int start;
            int startX;

            if (Caret < SelectionAnchor)
            {
                start = Caret;
                startX = caretX;
            }
            else
            {
                start = SelectionAnchor;
                startX = anchorX;
            }

            var selectionWidth = Math.Min(Math.Abs(caretX - anchorX), Width - 6 - startX);
            g.FillRectangle(3 + startX, 3, selectionWidth, metrics.Height);
            g.SetColor(RgbColor.White);
            g.DrawCharacters(shown, start, TextLength - start, 3 + startX, baseline, selectionWidth, metrics);
        }

        if (Enabled && Focused && CursorOn)
        {
            g.SetColor(GetForeColor());
            g.DrawCursor(3 + caretX, baseline, metrics);
        }
    }

    public override bool ProcessEvent(UiEvent e)
    {
        ActionEvent? action = null;

        if (Enabled)
        {
            if (e is KeyEvent { Kind: KeyEventKind.Press } press)
            {
                if ((press.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    string? selection;

                    switch (press.Key)
                    {
                        case KeyCode.ControlA:
                            SelectAll();
                            break;
                        case KeyCode.ControlC when EchoChar == '\0':
                            selection = GetSelectedText();
                            ClipboardSet?.Invoke(selection);
                            break;
                        case KeyCode.ControlV:
                            selection = ClipboardGet?.Invoke();

                            if (selection is not null)
                            {
                                ReplaceSelectedText(selection);
                            }

                            break;
                        case KeyCode.ControlX when EchoChar == '\0':
                            selection = GetSelectedText();
                            ClipboardSet?.Invoke(selection);
                            DeleteSelectedText();
                            break;
                        case KeyCode.ControlE:
                            ReplaceSelectedText('°');
                            break;
                        case KeyCode.ControlW:
                            ReplaceSelectedText('?');
                            break;
                    }
                }
                else
                {
                    DeleteSelectedText();

                    if (press.Key == KeyCode.None)
                    {
                        return true;
                    }

                    if (press.Key == KeyCode.BackSpace)
                    {
                        if (Caret > 0)
                        {
                            Array.Copy(TextBuffer, Caret, TextBuffer, Caret - 1, TextLength - Caret);
                            Caret--;
                            TextLength--;
                        }
                    }
                    else if (press.Key == KeyCode.Enter)
                    {
                        action = new ActionEvent(this, GetText());
                    }
                    else if (press.Key == KeyCode.ControlD || press.Key == KeyCode.Delete)
                    {
                        // The original compared the key with the Meta modifier mask (4, so Ctrl+D) as well as DELETE.
                        if (Caret < TextLength)
                        {
                            // Kept from the original: this copies one char too many (TextLength - Caret + 1): harmless,
                            // except that with 1023 or 1024 chars it runs off the buffer and throws (as the original did).
                            Array.Copy(TextBuffer, Caret + 1, TextBuffer, Caret, TextLength - Caret + 1);
                            TextLength--;
                        }
                    }
                    else if (IsDefined(press.Character))
                    {
                        var character = press.Character;

                        if (PendingAccent != -1)
                        {
                            if (AccentRow[character] != -1 && AccentedCharacters[AccentRow[character]][PendingAccent + 1] != 0)
                            {
                                character = AccentedCharacters[AccentRow[character]][PendingAccent + 1];
                            }
                            else
                            {
                                ReplaceSelectedText(Accents[PendingAccent]);
                            }

                            PendingAccent = -1;
                            ReplaceSelectedText(character);
                        }
                        else
                        {
                            PendingAccent = IndexOfAccent(character);

                            if (PendingAccent == -1)
                            {
                                ReplaceSelectedText(character);
                            }
                        }
                    }
                }
            }
            else if (e is KeyEvent { Kind: KeyEventKind.ActionPress } actionKey)
            {
                var shift = (actionKey.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

                if (actionKey.Key == KeyCode.Left)
                {
                    if (Caret > 0)
                    {
                        if (shift)
                        {
                            if (SelectionAnchor == -1)
                            {
                                SelectionAnchor = Caret;
                            }
                        }
                        else
                        {
                            ClearSelection();
                        }

                        Caret--;
                    }
                }
                else if (actionKey.Key == KeyCode.Right)
                {
                    if (Caret < TextLength)
                    {
                        if (shift)
                        {
                            if (SelectionAnchor == -1)
                            {
                                SelectionAnchor = Caret;
                            }
                        }
                        else
                        {
                            ClearSelection();
                        }

                        Caret++;
                    }
                }
                else if (actionKey.Key == KeyCode.Home)
                {
                    if (shift)
                    {
                        if (SelectionAnchor == -1)
                        {
                            SelectionAnchor = Caret;
                        }
                    }
                    else
                    {
                        ClearSelection();
                    }

                    Caret = 0;
                }
                else if (actionKey.Key == KeyCode.End)
                {
                    if (shift)
                    {
                        if (SelectionAnchor == -1)
                        {
                            SelectionAnchor = Caret;
                        }
                    }
                    else
                    {
                        ClearSelection();
                    }

                    Caret = TextLength;
                }
            }
            else if (e is FocusEvent { Gained: false })
            {
                Focused = false;
            }
            else if (e is FocusEvent { Gained: true })
            {
                Focused = true;
            }
            else
            {
                return base.ProcessEvent(e);
            }

            Invalidate();
        }

        if (action is not null)
        {
            DoEvent(action);
            return true;
        }

        return base.ProcessEvent(e);
    }

    public override void Attach()
    {
        base.Attach();
        _metrics = GetFontMetrics(DefaultFont);
    }

    public void ReplaceSelectedText(char character)
    {
        DeleteSelectedText();

        if (TextLength < TextBuffer.Length)
        {
            Array.Copy(TextBuffer, Caret, TextBuffer, Caret + 1, TextLength - Caret);
            TextBuffer[Caret] = character;
            Caret++;
            TextLength++;
        }
    }

    public void ReplaceSelectedText(string newText)
    {
        DeleteSelectedText();

        for (var i = 0; i < newText.Length && TextLength < TextBuffer.Length; i++)
        {
            Array.Copy(TextBuffer, Caret, TextBuffer, Caret + 1, TextLength - Caret);
            TextBuffer[Caret] = newText[i];
            Caret++;
            TextLength++;
        }
    }

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        Invalidate();
    }

    /// <summary>Replaces the text (truncated to 1024 chars) and puts the caret at its end. Keeps any selection anchor.</summary>
    public void SetText(string text)
    {
        Caret = TextLength = Math.Min(TextBuffer.Length, text.Length);
        ScrollStart = 0;
        text.CopyTo(0, TextBuffer, 0, Caret);
        Invalidate();
    }

    /// <summary>
    /// The text as typed on a touch screen's keyboard (see <see cref="Hosting.ISoftKeyboard"/>): replaced whole, the
    /// caret at its end and in sight, no selection.
    /// </summary>
    public void SetTypedText(string text)
    {
        SetText(text);
        SelectionAnchor = -1;
        ScrollToCaret();
        Invalidate();
    }

    /// <summary>Selects all the text, the caret at its end (as Ctrl+A does).</summary>
    public void SelectAll()
    {
        Caret = TextLength;
        SelectionAnchor = TextLength > 0 ? 0 : -1;
        ScrollToCaret();
        Invalidate();
    }

    /// <summary>Drops the selection.</summary>
    internal void ClearSelection()
    {
        if (SelectionAnchor >= 0)
        {
            SelectionAnchor = -1;
            ScrollToCaret();
        }
    }

    /// <summary>Puts the caret at the char under x (with the scroll).</summary>
    internal void MoveCaretTo(MouseEvent uiEvent, int x, int y)
    {
        var metrics = Metrics;
        var shown = Shown();
        var scrolled = metrics.CharactersWidth(shown, 0, ScrollStart);
        int characterIndex;

        for (characterIndex = 0; characterIndex < TextLength; characterIndex++)
        {
            if (metrics.CharactersWidth(shown, 0, characterIndex) > x + scrolled - 3)
            {
                break;
            }
        }

        Caret = characterIndex;
        Invalidate();
    }

    /// <summary>Scrolls so the caret is visible and as much text as fits is shown.</summary>
    internal void ScrollToCaret()
    {
        var metrics = Metrics;
        var shown = Shown();

        if (Caret > TextLength)
        {
            Caret = TextLength;
        }

        if (ScrollStart > TextLength)
        {
            ScrollStart = TextLength;
        }

        for (; Caret > ScrollStart && metrics.CharactersWidth(shown, ScrollStart, Caret - ScrollStart) > Width - 6; ScrollStart++)
        {
        }

        for (; ScrollStart > 0 && metrics.CharactersWidth(shown, ScrollStart - 1, TextLength - ScrollStart + 1) < Width - 6; ScrollStart--)
        {
        }

        if (Caret < ScrollStart)
        {
            ScrollStart = Caret;
        }
    }
}
