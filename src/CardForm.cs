using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

/// <summary>How a stat compares with the standard. Off is a stat that is not ticked.</summary>
public enum CellKind { Off, Equal, Above, Below }

/// <summary>A stat as it is shown: "61 \u25b25" is five above the standard.</summary>
public class StatCell
{
    public string Text;
    public CellKind Kind;

    public Color Color { get { return Kind == CellKind.Above ? Theme.Good : Kind == CellKind.Below ? Theme.Bad : Kind == CellKind.Equal ? Theme.Silver : Theme.Dim; } }

    /// <summary>The six stats held against the standard, which may be null: then nothing is marked.</summary>
    public static StatCell[] Of(StatPoints[] stats, StatPoints[] standard, bool[] matters)
    {
        return stats.Select((p, i) =>
        {
            int gap = standard == null || !matters[i] ? 0 : p.Value - standard[i].Value;
            return new StatCell
            {
                Text = CardText.Value(p) + (gap > 0 ? " \u25b2" + gap : gap < 0 ? " \u25bc" + -gap : ""),
                Kind = !matters[i] ? CellKind.Off : gap > 0 ? CellKind.Above : gap < 0 ? CellKind.Below : CellKind.Equal
            };
        }).ToArray();
    }
}

/// <summary>Everything a card says, and how it is drawn. The lines window draws the same thing.</summary>
public class CardText
{
    const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding,
        Centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

    public string Headline;
    public Color HeadlineColor;
    /// <summary>These are null on a card that only carries a message.</summary>
    public string Instruction, Who, Reason;
    public StatCell[] Cells;
    /// <summary>What the keys do; null for no such line.</summary>
    public string Help;
    /// <summary>Seconds until the card closes, drawn as a line that runs out; 0 for a card that stays.</summary>
    public int Seconds;
    /// <summary>The seconds the card started with.</summary>
    public int Full;

    public const int Width = 480;
    /// <summary>In place of the save key, for a spare or a cull.</summary>
    public const string NotForLine = "Not for the line: community fridge";

    public static CardText Message(string text)
    {
        return new CardText { Headline = text, HeadlineColor = Theme.Bad };
    }

    /// <summary>A failed read shows its problem and nothing else.</summary>
    public static CardText Of(PodCheck check)
    {
        var scan = check.Scan;
        if (!scan.Ok) return Message(scan.Problem);
        var kind = check.Verdict.Kind;
        var text = new CardText
        {
            Headline = check.Verdict.Headline,
            HeadlineColor = kind == VerdictKind.Cull ? Theme.Bad : kind == VerdictKind.StartsLine ? Theme.Silver : Theme.Good,
            Instruction = check.Instruction,
            Who = scan.Name + " \u00b7 " + scan.Species + " \u00b7 " + (scan.Sex == "F" ? "female" : "male") + " \u00b7 level " + scan.Level,
            Cells = StatCell.Of(scan.Stats, check.Standard == null ? null : check.Standard.Stats, check.Matters),
            Reason = check.Verdict.Reason,
            Help = check.CanSave ? null : NoSaveHelp(check)
        };
        if (check.Same != null)
        {
            text.Headline = "ALREADY IN YOUR LINE";
            text.HeadlineColor = Theme.Silver;
            text.Instruction = null;        // it is for a dino that still has to be placed
            text.Reason = "Saved as: " + (check.Same.Role == Role.Combine ? "to combine" : check.Same.Role) + ".";
        }
        return text;
    }

    /// <summary>What a baby can inherit, marked when part of it is mutations: "56+M".</summary>
    public static string Value(StatPoints p) { return p.Value + (p.M > 0 ? "+M" : ""); }

    // A dino that is in the line already is not one for the fridge.
    static string NoSaveHelp(PodCheck check) { return check.Same != null ? "Nothing to save" : NotForLine; }

    /// <summary>The help line for a card with a good read.</summary>
    public static string SaveHelp(PodCheck check, Settings settings, bool keyWorks)
    {
        if (!check.CanSave) return NoSaveHelp(check);
        string saveKey = settings.SaveHotkey;
        if (!keyWorks) return saveKey + " is taken by another program, so this can't be saved from here";
        return saveKey + (check.Same != null ? " save as another one" : " save");
    }

    /// <summary>The height the text needs at this width.</summary>
    public int Height(Graphics g, int width) { return Layout(g, new Rectangle(0, 0, width, 0), false); }

    public void Paint(Graphics g, Rectangle area) { Layout(g, area, true); }

    // Top to bottom: the headline, what to do, who it is, six stat tiles, the reason, the keys. A bar in the
    // headline's colour runs down the left edge, and a line along the bottom runs out as the card's time does.
    int Layout(Graphics g, Rectangle area, bool paint)
    {
        float scale = g.DpiX / 96;
        int bar = (int)(5 * scale), pad = (int)(14 * scale), gap = (int)(6 * scale);
        int left = area.Left + bar + pad, width = area.Width - bar - 2 * pad, y = area.Top + pad;
        if (paint)
        {
            using (var back = new LinearGradientBrush(area, Theme.Raised, Theme.Back, LinearGradientMode.Vertical)) g.FillRectangle(back, area);
            using (var accent = new SolidBrush(HeadlineColor)) g.FillRectangle(accent, area.Left, area.Top, bar, area.Height);
        }
        y = Block(g, Headline, Theme.Heading, HeadlineColor, left, y, width, paint);
        if (Instruction != null) y = Block(g, Instruction, Theme.SmallHeading, Color.White, left, y + gap / 2, width, paint);
        if (Who != null) y = Block(g, Who, Theme.Body, Theme.Dim, left, y + gap / 2, width, paint);
        if (Cells != null)
        {
            y += gap + gap / 2;
            int between = (int)(4 * scale), inner = (int)(5 * scale), label = Theme.Small.Height, number = Theme.Number.Height, mark = Theme.Small.Height;
            int tall = inner + label + number + mark + inner;
            for (int i = 0; i < Cells.Length && paint; i++)
            {
                var tile = Rectangle.FromLTRB(left + (width + between) * i / Cells.Length, y, left + (width + between) * (i + 1) / Cells.Length - between, y + tall);
                PaintTile(g, Cells[i], Rules.StatNames[i], tile, inner, label, number, scale);
            }
            y += tall;
        }
        if (Reason != null) y = Block(g, Reason, Theme.Body, Theme.Silver, left, y + gap + gap / 2, width, paint);
        if (Help != null) y = Block(g, Help, Theme.Small, Theme.Dim, left, y + gap, width, paint);
        int bottom = y + pad;
        if (paint)
        {
            using (var edge = new Pen(Theme.Edge)) g.DrawRectangle(edge, area.Left, area.Top, area.Width - 1, area.Height - 1);
            if (Seconds > 0 && Full > 0)
                using (var left1 = new SolidBrush(Theme.Mix(HeadlineColor, Theme.Back, 0.7)))
                    g.FillRectangle(left1, area.Left + bar, area.Bottom - (int)(3 * scale), (area.Width - bar) * Math.Min(Seconds, Full) / Full, (int)(3 * scale));
        }
        return bottom - area.Top;
    }

    // One stat: its name, the value a baby can inherit, and under it what sets it apart: the gap to the standard
    // and an M when part of the value is mutations. A stat that is not ticked is drawn flat and grey.
    static void PaintTile(Graphics g, StatCell cell, string name, Rectangle tile, int inner, int label, int number, float scale)
    {
        bool off = cell.Kind == CellKind.Off;
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = Theme.Round(new Rectangle(tile.Left, tile.Top, tile.Width - 1, tile.Height - 1), (int)(4 * scale)))
        using (var back = new SolidBrush(off ? Theme.Back : Theme.Mix(Color.White, Theme.Raised, 0.04)))
        using (var edge = new Pen(cell.Kind == CellKind.Above ? Theme.Mix(Theme.Good, Theme.Back, 0.6) : cell.Kind == CellKind.Below ? Theme.Mix(Theme.Bad, Theme.Back, 0.6) : Theme.Edge))
        {
            g.FillPath(back, shape);
            g.DrawPath(edge, shape);
        }
        g.SmoothingMode = old;

        // "61+M \u25b25" is the value, an M for mutations, and the gap.
        string value = cell.Text, gapText = "";
        int space = value.IndexOf(' ');
        if (space > 0) { gapText = value.Substring(space + 1); value = value.Substring(0, space); }
        bool mutated = value.EndsWith("+M");
        if (mutated) value = value.Substring(0, value.Length - 2);

        var row = new Rectangle(tile.Left, tile.Top + inner, tile.Width, label);
        TextRenderer.DrawText(g, name, Theme.Small, row, off ? Theme.Off : Theme.Dim, Centered);
        row = new Rectangle(tile.Left, row.Bottom, tile.Width, number);
        TextRenderer.DrawText(g, value, Fitting(g, value, tile.Width), row, cell.Kind == CellKind.Equal ? Color.White : cell.Color, Centered);
        row = new Rectangle(tile.Left, row.Bottom, tile.Width, label);
        if (gapText != "" && mutated)
        {
            // The gap at the left of the middle, the M at the right of it.
            int half = TextRenderer.MeasureText(g, gapText + "  M", Theme.Tag, Size.Empty, Centered).Width, x = row.Left + (row.Width - half) / 2;
            int first = TextRenderer.MeasureText(g, gapText + "  ", Theme.Tag, Size.Empty, Centered).Width;
            TextRenderer.DrawText(g, gapText, Theme.Tag, new Rectangle(x, row.Top, first, row.Height), cell.Color, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, "M", Theme.Tag, new Rectangle(x + first, row.Top, half - first + 4, row.Height), Theme.Mutation, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
        else if (gapText != "") TextRenderer.DrawText(g, gapText, Theme.Tag, row, cell.Color, Centered);
        else if (mutated) TextRenderer.DrawText(g, "M", Theme.Tag, row, off ? Theme.Off : Theme.Mutation, Centered);
    }

    /// <summary>The largest font in which a value fits its column: "100+M \u25bc100" is long.</summary>
    public static Font Fitting(Graphics g, string text, int width)
    {
        foreach (var font in new[] { Theme.Number, Theme.SmallHeading, Theme.Body })
            if (TextRenderer.MeasureText(g, text, font, Size.Empty, Centered).Width <= width) return font;
        return Theme.Small;
    }

    static int Block(Graphics g, string text, Font font, Color color, int left, int top, int width, bool paint)
    {
        int height = TextRenderer.MeasureText(g, text, font, new Size(width, int.MaxValue), Wrap).Height;
        if (paint) TextRenderer.DrawText(g, text, font, new Rectangle(left, top, width, height), color, Wrap);
        return top + height;
    }
}

/// <summary>
/// The card over the game. It is always on top, never takes the keyboard, has nothing to click and closes
/// by itself. One form per card.
/// </summary>
public class CardForm : Form
{
    const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
    public const int OpenSeconds = 8, SavedSeconds = 2;

    readonly CardText text;
    readonly Timer clock = new Timer { Interval = 1000 };

    public CardForm(CardText text, Rectangle screen)
    {
        this.text = text;
        text.Seconds = text.Full = OpenSeconds;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Theme.Back;
        Text = "Helix";
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
        {
            float scale = g.DpiX / 96;
            int width = (int)(CardText.Width * scale);
            Bounds = Place(screen, new Size(width, text.Height(g, width)), (int)(24 * scale));
        }
        clock.Tick += delegate { Tick(); };
    }

    // Set as window styles, not with the TopMost property: that one activates the form when it is shown.
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TOOLWINDOW;
            return p;
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = new IntPtr(MA_NOACTIVATE); return; }
        base.WndProc(ref m);
    }

    /// <summary>Top centre of the screen.</summary>
    public static Rectangle Place(Rectangle screen, Size card, int margin)
    {
        return new Rectangle(screen.Left + (screen.Width - card.Width) / 2, screen.Top + margin, card.Width, card.Height);
    }

    /// <summary>Changes the headline for a moment, then the card closes.</summary>
    public void Flash(string headline, Color color)
    {
        text.Headline = headline;
        text.HeadlineColor = color;
        text.Help = null;
        text.Seconds = text.Full = SavedSeconds;
        Invalidate();
    }

    void Tick()
    {
        text.Seconds--;
        if (text.Seconds <= 0) Close();
        else Invalidate();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        clock.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        text.Paint(e.Graphics, ClientRectangle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) clock.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>Puts one card at a time on screen, with the save key while it can be used.</summary>
public class CardDeck : IDisposable
{
    readonly Store store;
    CardForm card;
    PodCheck check;
    Hotkey saveKey;

    /// <summary>The card is gone, by itself or for the next one.</summary>
    public event EventHandler Closed;

    public CardDeck(Store store) { this.store = store; }

    public bool IsOpen { get { return card != null; } }

    /// <summary>Takes over the check and disposes it when the card closes.</summary>
    public void Show(PodCheck next, Screen screen)
    {
        Close();
        check = next;
        var text = CardText.Of(check);
        if (check.CanSave)      // the key stays free for a card that has nothing to save
        {
            saveKey = new Hotkey(store.Library.Settings.SaveHotkey);
            saveKey.Pressed += delegate { Save(); };
            text.Help = CardText.SaveHelp(check, store.Library.Settings, saveKey.Registered);
        }
        Show(text, screen);
    }

    public void Show(string message, Screen screen)
    {
        Close();
        Show(CardText.Message(message), screen);
    }

    void Show(CardText text, Screen screen)
    {
        card = new CardForm(text, screen.Bounds);
        card.FormClosed += delegate { Close(); };
        card.Show();
    }

    void Save()
    {
        if (check == null) return;
        string headline = "SAVED";
        var color = Theme.Good;
        try { check.Save(store); }
        catch (Exception e)     // a full disk, a locked file, GDI+: whatever it is, he has to hear of it
        {
            headline = "NOT SAVED: " + e.Message;
            color = Theme.Bad;
        }
        LetGo();
        if (card != null) card.Flash(headline, color);
    }

    // The save key and the picture.
    void LetGo()
    {
        if (saveKey != null) saveKey.Dispose();
        if (check != null) check.Dispose();
        saveKey = null;
        check = null;
    }

    public void Close()
    {
        LetGo();
        if (card == null) return;
        var old = card;
        card = null;        // closing it comes back here
        old.Dispose();
        if (Closed != null) Closed(this, EventArgs.Empty);
    }

    public void Dispose() { Close(); }
}
