using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

/// <summary>What a welcome page shows under its words.</summary>
public enum WelcomeShow { Mark, Card, CardWithGaps, Chamber, Doors }

public class WelcomePage
{
    public string Title;
    public string[] Lines;
    public WelcomeShow Show;
}

/// <summary>The welcome a new user gets: what the app is, what it does and does not do to the game, the first
/// scan, how to read the card, where the lines and chambers are. Words only; the window is WelcomeForm.
/// The how-tos in full are the guide's "Getting started" topic.</summary>
public static class Welcome
{
    /// <summary>What the app does to the game, in one place: the welcome, the guide and the README say the same.</summary>
    public const string Safety = "What it does to the game: nothing. It takes a picture of your screen when you press the scan key, the way a screenshot does. "
        + "It never reads the game's memory, never draws inside the game and never presses a key for you.";

    /// <summary>Which servers it is for, said plainly: the scan reads the TBS mod's pod screen and no other.</summary>
    public const string OnTbs = "Helix is built for TBS. Its pod screen shows W, T and M boxes beside every stat, and that is what Helix reads. "
        + "A server without the TBS mod does not show those boxes, so the scan cannot read its pods.";

    public static List<WelcomePage> Pages(Settings settings)
    {
        return new List<WelcomePage>
        {
            new WelcomePage { Title = "Welcome to Helix", Show = WelcomeShow.Mark, Lines = new[]
            {
                "Helix reads a cryopod's stats off your screen and tells you what that dino is worth to your breeding line: your new male, one for the females, or one for the fridge.",
                Safety,
                OnTbs
            } },
            new WelcomePage { Title = "Scan a pod", Show = WelcomeShow.Card, Lines = new[]
            {
                "In the game, bring up a cryopod's stat panel.",
                "Press " + settings.Hotkey + ". A card shows at the top of your screen for " + CardForm.OpenSeconds + " seconds.",
                "Press " + settings.SaveHotkey + " while the card is up to save the dino to its line. A dino the line does not need has nothing to save.",
                "Both keys can be changed in Settings."
            } },
            new WelcomePage { Title = "Read the card", Show = WelcomeShow.CardWithGaps, Lines = new[]
            {
                "The headline is the call, and the line under it says what to do with the dino.",
                "Each tile is one stat: the points a baby can inherit. A green \u25b2 is above your male, a red \u25bc is below him, and a cyan M means part of the value is mutations.",
                "Only the stats you ticked for that line count. A grey tile is one you did not tick."
            } },
            new WelcomePage { Title = "Lines and chambers", Show = WelcomeShow.Chamber, Lines = new[]
            {
                "The Lines window holds every species you breed: its male, its females, and the dinos still to combine. Tick the stats that matter for each line there.",
                "The Chambers window works out from your lines how each Tier 1 chamber should be loaded, and lists what to move."
            } },
            new WelcomePage { Title = "You're set", Show = WelcomeShow.Doors, Lines = new[]
            {
                "Helix lives by the clock: right-click its egg for Lines, Chambers, Guide and Settings.",
                "The Guide explains breeding, mutations and what every card headline means. Start with its first topic.",
                "Export your lines from the Lines window now and then. That file is your backup."
            } },
        };
    }

    // A made-up line to draw the examples from. Nobody's dinos.
    static Library Example(Settings settings)
    {
        var male = new Dino { Id = "m", Name = "REX", Species = "REX", Sex = "M", Level = 406, Role = Role.Male, Stats = Points(new[] { 62, 48, 50, 60, 40, 45 }, new[] { 2, 0, 0, 0, 0, 0 }) };
        var match = new Dino { Id = "f1", Name = "REX", Species = "REX", Sex = "F", Level = 398, Role = Role.Female, Stats = Points(new[] { 64, 44, 50, 60, 38, 41 }, new int[6]) };
        var project = new Dino { Id = "f2", Name = "REX", Species = "REX", Sex = "F", Level = 391, Role = Role.Female, Stats = Points(new[] { 58, 46, 49, 66, 36, 35 }, new int[6]) };
        var line = new Line { Species = "REX", Matters = new[] { true, false, false, true, false, false } };
        line.Dinos.AddRange(new[] { male, match, project });
        var library = new Library { Settings = new Settings { CanChangeGender = settings.CanChangeGender, Hotkey = settings.Hotkey, SaveHotkey = settings.SaveHotkey } };
        library.Lines.Add(line);
        return library;
    }

    static StatPoints[] Points(int[] w, int[] m) { return w.Select((v, i) => new StatPoints { W = v, M = m[i] }).ToArray(); }

    /// <summary>The example card: a better male, or with gaps a dino that is above the male in one stat and below in another.</summary>
    public static CardText ExampleCard(Settings settings, bool gaps)
    {
        var library = Example(settings);
        var scan = new Scan { Ok = true, Name = "REX", Species = "REX", Sex = gaps ? "F" : "M", Level = gaps ? 402 : 412 };
        scan.Stats = gaps ? Points(new[] { 60, 47, 52, 68, 39, 44 }, new[] { 0, 0, 0, 2, 0, 0 }) : Points(new[] { 64, 48, 51, 64, 41, 45 }, new[] { 2, 0, 0, 2, 0, 0 });
        using (var check = new PodCheck(scan, library))
        {
            var text = CardText.Of(check);
            text.Help = CardText.SaveHelp(check, library.Settings, true);
            return text;
        }
    }

    /// <summary>The example chamber, from the same made-up line.</summary>
    public static ChamberPlan ExampleChamber(Settings settings) { return Plan.For(Example(settings))[0]; }
}

/// <summary>The welcome window. Fixed size, its own dark top bar instead of the Windows one, pages turned with
/// Back and Next. It opens by itself on a first start; later from the tray.</summary>
public class WelcomeForm : Form
{
    const int WM_NCHITTEST = 0x84, HTCAPTION = 2;
    const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    static WelcomeForm open;

    readonly Store store;
    readonly Action<string> go;
    readonly Button back, next;
    readonly Button[] doors;
    ChamberCard chamber;
    List<WelcomePage> pages;
    int at;

    /// <summary>Shows the one welcome window. go opens another window by its name: Lines, Guide, Settings.</summary>
    public static void Open(Store store, Action<string> go)
    {
        if (open == null || open.IsDisposed) open = new WelcomeForm(store, go);
        open.Show();
        if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
        open.Activate();
    }

    public WelcomeForm(Store store, Action<string> go)
    {
        this.store = store;
        this.go = go;
        Text = "Helix: getting started";
        Icon = Theme.MakeIcon();
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Theme.Px(820), Theme.Px(640));
        BackColor = Theme.Back;
        ForeColor = Theme.Silver;
        Font = Theme.Body;
        DoubleBuffered = true;
        KeyPreview = true;

        var close = Theme.Button("\u2715", delegate { Close(); });
        close.AutoSize = false;
        close.Size = new Size(Theme.Px(34), Theme.Px(30));
        close.Location = new Point(ClientSize.Width - close.Width - Theme.Px(12), Theme.Px(11));
        back = Theme.Button("Back", delegate { Turn(at - 1); });
        next = Theme.Primary("Next", delegate { if (at == pages.Count - 1) Close(); else Turn(at + 1); });
        foreach (var b in new[] { back, next })
        {
            b.AutoSize = false;
            b.Size = new Size(Theme.Px(96), Theme.Px(34));
        }
        next.Location = new Point(ClientSize.Width - next.Width - Theme.Px(24), ClientSize.Height - next.Height - Theme.Px(20));
        back.Location = new Point(next.Left - back.Width - Theme.Px(8), next.Top);

        doors = new[] { "Lines", "Chambers", "Guide", "Settings" }.Select(name => Theme.Button("Open " + name, delegate { go(name); })).ToArray();
        Controls.AddRange(new Control[] { close, back, next });
        Controls.AddRange(doors);
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        Turn(0);
    }

    /// <summary>The page on show, from 0.</summary>
    public int Page { get { return at; } }

    /// <summary>Everything the page says, for the self-test.</summary>
    public string Words { get { return pages[at].Title + "\n" + string.Join("\n", pages[at].Lines); } }

    public void Turn(int to)
    {
        pages = Welcome.Pages(store.Library.Settings);
        at = Math.Max(0, Math.Min(pages.Count - 1, to));
        var page = pages[at];
        back.Visible = at > 0;
        next.Text = at == pages.Count - 1 ? "Done" : "Next";
        foreach (var door in doors) door.Visible = page.Show == WelcomeShow.Doors;
        if (chamber != null)
        {
            Controls.Remove(chamber);
            chamber.Dispose();
            chamber = null;
        }
        if (page.Show == WelcomeShow.Chamber)
        {
            chamber = new ChamberCard(Welcome.ExampleChamber(store.Library.Settings), ClientSize.Width - Theme.Px(96));
            Controls.Add(chamber);
        }
        Place();
        Invalidate();
    }

    // Lays the page out, and draws it when there is something to draw on.
    int Place(Graphics g = null)
    {
        bool paint = g != null;
        Graphics own = paint ? null : CreateGraphics();
        g = g ?? own;
        try
        {
            var page = pages[at];
            int left = Theme.Px(48), width = ClientSize.Width - 2 * left, y = Theme.Px(84);
            if (paint) TextRenderer.DrawText(g, page.Title, Theme.Heading, new Rectangle(left, y, width, Theme.Heading.Height), Color.White, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            y += Theme.Heading.Height + Theme.Px(14);
            for (int i = 0; i < page.Lines.Length; i++)
            {
                int height = TextRenderer.MeasureText(g, page.Lines[i], Theme.Body, new Size(width, int.MaxValue), Wrap).Height;
                if (paint) TextRenderer.DrawText(g, page.Lines[i], Theme.Body, new Rectangle(left, y, width, height), Theme.Silver, Wrap);
                y += height + Theme.Px(10);
            }
            y += Theme.Px(12);
            if (page.Show == WelcomeShow.Card || page.Show == WelcomeShow.CardWithGaps)
            {
                var card = Welcome.ExampleCard(store.Library.Settings, page.Show == WelcomeShow.CardWithGaps);
                int cardWidth = Theme.Px(CardText.Width), cardHeight = card.Height(g, cardWidth);
                if (paint) card.Paint(g, new Rectangle((ClientSize.Width - cardWidth) / 2, y, cardWidth, cardHeight));
                y += cardHeight;
            }
            else if (page.Show == WelcomeShow.Chamber && chamber != null)
            {
                chamber.Location = new Point(left, y);
                y += chamber.Height;
            }
            else if (page.Show == WelcomeShow.Doors)
            {
                int x = left;
                foreach (var door in doors)
                {
                    door.Location = new Point(x, y);
                    x += door.Width + Theme.Px(8);
                }
                y += doors[0].Height;
            }
            return y;
        }
        finally { if (own != null) own.Dispose(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // The top bar: the mark, the name, and a rule under them.
        int side = Theme.Px(30);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(Theme.Mark(), new Rectangle(Theme.Px(18), Theme.Px(11), side, side));
        TextRenderer.DrawText(g, "Helix", Theme.Title, new Rectangle(Theme.Px(58), 0, Theme.Px(300), Theme.Px(52)), Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        using (var rule = new Pen(Theme.Edge))
        {
            g.DrawLine(rule, 0, Theme.Px(52), ClientSize.Width, Theme.Px(52));
            g.DrawRectangle(rule, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }
        if (pages[at].Show == WelcomeShow.Mark)
            g.DrawImage(Theme.Mark(), new Rectangle(ClientSize.Width - Theme.Px(230), ClientSize.Height - Theme.Px(300), Theme.Px(190), Theme.Px(190)));
        Place(g);

        // Where he is in the pages: one dot each, the current one lit.
        int dot = Theme.Px(8), x = Theme.Px(48), y = back.Top + (back.Height - dot) / 2;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < pages.Count; i++)
            using (var fill = new SolidBrush(i == at ? Theme.Blue : Theme.Edge))
                g.FillEllipse(fill, x + i * (dot + Theme.Px(8)), y, dot, dot);
    }

    // The top bar drags the window, as a title bar does.
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WM_NCHITTEST) return;
        long packed = m.LParam.ToInt64();
        var where = PointToClient(new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF)));
        if (where.Y >= 0 && where.Y < Theme.Px(52) && where.X < ClientSize.Width - Theme.Px(56)) m.Result = (IntPtr)HTCAPTION;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        if (store.Library.Settings.Welcomed) return;
        store.Library.Settings.Welcomed = true;
        try { store.Save(); }
        catch (System.IO.IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
