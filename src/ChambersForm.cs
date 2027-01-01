using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

/// <summary>His chambers as they should be loaded, worked out from his lines (Plan): what to go and do, then
/// one card for each chamber in the order they deserve one. Nothing here is typed in but how many he has.</summary>
public class ChambersForm : Form
{
    readonly Store store;
    readonly FlowLayoutPanel list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    readonly Stepper count = new Stepper();
    readonly CheckBox cave = Theme.Chip("Cave"), booster = Theme.Chip("Booster");
    // Controls taken off the window. One of them may still be busy with the click that led here, so they
    // go with the next refill.
    readonly List<Control> retired = new List<Control>();
    bool filling;

    public ChambersForm(Store store)
    {
        this.store = store;
        Theme.Window(this, "Helix: chambers", 940, 720);
        var setup = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, 0, 0, Theme.Px(6)) };
        setup.Controls.AddRange(new Control[]
        {
            Theme.Label("Tier 1 chambers I have", Theme.Body, Theme.Silver), count, cave, booster,
            Theme.Label("0 = not set: every line that can breed gets one", Theme.Small, Theme.Dim)
        });
        EventHandler changed = delegate { if (!filling) SaveSetup(); };
        count.ValueChanged += changed;
        cave.CheckedChanged += changed;
        booster.CheckedChanged += changed;

        Controls.Add(list);
        Controls.Add(setup);
        Controls.Add(Theme.Header("Chambers"));
        list.Resize += delegate { FitWidths(); };
        store.Changed += StoreChanged;
        Fill();
    }

    void StoreChanged(object sender, EventArgs e) { Fill(); }

    void SaveSetup()
    {
        var settings = store.Library.Settings;
        settings.Chambers = count.Value;
        settings.Cave = cave.Checked;
        settings.Booster = booster.Checked;
        Try(store.Save);
    }

    // The width a row may take: the list's, less its scroll bar.
    int RowWidth { get { return Math.Max(Theme.Px(300), list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Theme.Px(8)); } }

    void FitWidths()
    {
        foreach (Control c in list.Controls)
        {
            var card = c as ChamberCard;
            if (card != null) card.Fit(RowWidth);
            else if (c is Label) c.MaximumSize = new Size(RowWidth, 0);
        }
    }

    void Fill()
    {
        filling = true;
        var settings = store.Library.Settings;
        count.Value = settings.Chambers;
        cave.Checked = settings.Cave;
        booster.Checked = settings.Booster;
        filling = false;

        foreach (var c in retired) c.Dispose();
        retired.Clear();
        retired.AddRange(list.Controls.Cast<Control>());
        list.SuspendLayout();
        list.Controls.Clear();

        var plans = Plan.For(store.Library);
        string warning = Rules.ChamberWarning(settings);
        if (warning != null) list.Controls.Add(Wide(Theme.Label(warning, Theme.Body, Theme.Bad)));
        if (plans.Count == 0)
        {
            list.Controls.Add(Theme.Label("No lines yet.", Theme.Heading, Theme.Silver));
            list.Controls.Add(Wide(Theme.Label("Scan a dino and its line shows up here as a chamber: who goes in the male slot, which females go in with him, and what to move.", Theme.Body, Theme.Dim)));
            list.ResumeLayout();
            return;
        }

        list.Controls.Add(Part("To do"));
        var todos = Plan.ToDos(plans);
        if (todos.Count == 0) list.Controls.Add(Theme.Label("Nothing to move. Breed, and scan the babies.", Theme.Body, Theme.Dim));
        foreach (var todo in todos) list.Controls.Add(ToDoRow(todo));

        list.Controls.Add(Part("Your chambers"));
        list.Controls.Add(Wide(Theme.Label(Plan.Order, Theme.Small, Theme.Dim)));
        foreach (var plan in plans) list.Controls.Add(new ChamberCard(plan, RowWidth));
        list.ResumeLayout();
    }

    static Label Part(string name)
    {
        var label = Theme.Label(name, Theme.SmallHeading, Color.White);
        label.Margin = new Padding(Theme.Px(4), Theme.Px(14), Theme.Px(4), Theme.Px(2));
        return label;
    }

    Label Wide(Label label)
    {
        label.MaximumSize = new Size(RowWidth, 0);
        return label;
    }

    // One thing to do: the words, and a button when the app can write down that it was done.
    Control ToDoRow(ToDo todo)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        var words = Theme.Label(todo.Text, Theme.Body, Theme.Silver);
        words.MaximumSize = new Size(RowWidth - Theme.Px(todo.Button == null ? 0 : 130), 0);
        row.Controls.Add(words);
        if (todo.Button != null) row.Controls.Add(Theme.Button(todo.Button, delegate { Done(todo); }));
        return row;
    }

    /// <summary>What the app writes down when a thing to do was done, as a question to put to him first.</summary>
    public static string Ask(ToDo todo, Line line)
    {
        string who = todo.Dino.Name + " " + todo.Dino.Level;
        if (todo.Place == Place.TakeOut) return "Take " + who + " off the " + line.Species + " line? The dino itself goes to the community fridge.";
        if (todo.Place == Place.ToFemales) return "Move " + who + " to the females of the " + line.Species + " line?";
        var old = Rules.Male(line);
        return "Put " + who + " in the male slot of the " + line.Species + " line?" + (old == null || old == todo.Dino ? "" : " " + old.Name + " " + old.Level + " leaves the line.");
    }

    /// <summary>Writes down a thing that was done: the dino leaves the line, or takes its new place in it.</summary>
    public static void Apply(Store store, ToDo todo)
    {
        if (todo.Place == Place.TakeOut) store.Remove(todo.Line, todo.Dino);
        else store.SetRole(todo.Line, todo.Place == Place.ToMaleSlot ? Role.Male : Role.Female, todo.Dino);
    }

    void Done(ToDo todo)
    {
        if (MessageBox.Show(this, Ask(todo, todo.Line), "Helix", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        Try(delegate { Apply(store, todo); });
    }

    void Try(Action change)
    {
        try { change(); }
        catch (Exception e)
        {
            if (!(e is IOException) && !(e is UnauthorizedAccessException) && !(e is ArgumentException)) throw;
            MessageBox.Show(this, "That could not be saved: " + e.Message, "Helix");
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            store.Changed -= StoreChanged;
            foreach (var c in retired) c.Dispose();
            retired.Clear();
        }
        base.Dispose(disposing);
    }
}

/// <summary>One chamber, drawn: its place in the order and why, the male slot, each female with what to do
/// and the reason, the dinos to keep out, and what it is breeding for.</summary>
public class ChamberCard : Control
{
    const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding,
        One = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
    static readonly Font Sign = new Font("Segoe UI Symbol", 10f);

    readonly ChamberPlan plan;

    public ChamberCard(ChamberPlan plan, int width)
    {
        this.plan = plan;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Margin = new Padding(Theme.Px(3), Theme.Px(6), Theme.Px(3), Theme.Px(4));
        Fit(width);
    }

    /// <summary>Takes a width and the height its words need at it.</summary>
    public void Fit(int width)
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Size = new Size(width, Draw(g, width, false));
        Invalidate();
    }

    /// <summary>Everything the card says, top to bottom: for the self-test and for reading it aloud.</summary>
    public static string Words(ChamberPlan plan)
    {
        var lines = new List<string> { (plan.HasChamber ? plan.Number + " " : "") + plan.Title + " | " + Badge(plan) };
        lines.Add("Male slot: " + (plan.Male == null ? "empty" : plan.Male.Name + " " + plan.Male.Level));
        foreach (var row in plan.Females) lines.Add("In: " + Say(row));
        foreach (var row in plan.Out) lines.Add("Out: " + Say(row));
        lines.Add(plan.Goal);
        return string.Join("\n", lines);
    }

    static string Say(PlanRow row) { return row.Dino.Name + " " + row.Dino.Level + ", " + row.Action + (row.Reason == "" ? "" : ". " + row.Reason); }

    // The words at the right of the title: why it has its place, or why it has no chamber.
    static string Badge(ChamberPlan plan) { return !plan.Breeds ? "can't breed yet: " + plan.Why : plan.HasChamber ? plan.Why : "no chamber free: " + plan.Why; }

    public static Color Ink(Place place)
    {
        switch (place)
        {
            case Place.Better:
            case Place.ToMaleSlot: return Theme.Good;
            case Place.Project:
            case Place.ToFemales:
            case Place.Side: return Theme.Blue;
            case Place.Clean: return Theme.Mutation;
            case Place.TakeOut: return Theme.Bad;
            case Place.Weak: return Theme.Dim;
            default: return Theme.Silver;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Behind(this));
        Draw(e.Graphics, Width, true);
    }

    int Draw(Graphics g, int width, bool paint)
    {
        int pad = Theme.Px(12), bar = Theme.Px(4), gap = Theme.Px(6), left = bar + pad, right = width - pad, y = pad;
        Color accent = !plan.Breeds ? Theme.Off : plan.HasChamber ? Theme.Blue : Theme.Dim;
        if (paint)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(5)))
            using (var back = new SolidBrush(Theme.Panel))
            using (var edge = new Pen(Theme.Edge))
            {
                g.FillPath(back, shape);
                g.DrawPath(edge, shape);
            }
            g.SmoothingMode = old;
            using (var stripe = new SolidBrush(accent)) g.FillRectangle(stripe, 0, Theme.Px(5), bar, Height - Theme.Px(10));
        }

        // The title, with its place in front and its reason at the right.
        string title = (plan.HasChamber ? plan.Number + "   " : "") + plan.Title, badge = Badge(plan);
        int titleHeight = Theme.SmallHeading.Height, badgeWidth = Math.Min((right - left) / 2, TextRenderer.MeasureText(g, badge, Theme.Small, new Size(int.MaxValue, titleHeight), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + Theme.Px(4));
        if (paint)
        {
            TextRenderer.DrawText(g, title, Theme.SmallHeading, new Rectangle(left, y, right - left - badgeWidth - gap, titleHeight), plan.Breeds ? Color.White : Theme.Dim, One);
            TextRenderer.DrawText(g, badge, Theme.Small, new Rectangle(right - badgeWidth, y + Theme.Px(2), badgeWidth, titleHeight), plan.HasChamber || !plan.Breeds ? Theme.Dim : Theme.Bad, One | TextFormatFlags.Right);
        }
        y += titleHeight + gap + Theme.Px(2);

        // The male slot at the left, the females beside it.
        int slotWidth = Theme.Px(200), slotLeft = left, listLeft = left + slotWidth + pad, top = y;
        int slotHeight = Theme.Small.Height + Theme.Body.Height + Theme.Px(16);
        if (paint)
        {
            var slot = new Rectangle(slotLeft, top, slotWidth, slotHeight);
            using (var back = new SolidBrush(Theme.Raised)) g.FillRectangle(back, slot);
            using (var edge = new Pen(plan.Male == null ? Theme.Edge : Theme.Mix(Theme.MaleInk, Theme.Panel, 0.5))) g.DrawRectangle(edge, slot);
            TextRenderer.DrawText(g, "Male slot", Theme.Small, new Rectangle(slot.Left + Theme.Px(8), slot.Top + Theme.Px(6), slot.Width - Theme.Px(16), Theme.Small.Height), Theme.Dim, One);
            var who = new Rectangle(slot.Left + Theme.Px(8), slot.Top + Theme.Px(8) + Theme.Small.Height, slot.Width - Theme.Px(16), Theme.Body.Height);
            if (plan.Male == null) TextRenderer.DrawText(g, "empty", Theme.Body, who, Theme.Off, One);
            else Who(g, plan.Male, who, Color.White);
        }

        int rowsBottom = Rows(g, plan.Females, plan.Male == null && plan.Females.Count == 0 ? null : "Females", listLeft, right, top, paint);
        y = Math.Max(top + slotHeight, rowsBottom);
        if (plan.Out.Count > 0) y = Rows(g, plan.Out, "Keep out of the chamber", listLeft, right, y + gap, paint);

        // What it is breeding for.
        y += gap + Theme.Px(2);
        int goalHeight = TextRenderer.MeasureText(g, plan.Goal, Theme.Body, new Size(right - left, int.MaxValue), Wrap).Height;
        if (paint) TextRenderer.DrawText(g, plan.Goal, Theme.Body, new Rectangle(left, y, right - left, goalHeight), plan.Breeds ? Theme.Silver : Theme.Dim, Wrap);
        return y + goalHeight + pad;
    }

    // A named group of dinos: who, then what to do in its colour, then why in grey under it.
    int Rows(Graphics g, List<PlanRow> rows, string name, int left, int right, int y, bool paint)
    {
        if (name == null) return y;
        if (paint) TextRenderer.DrawText(g, name + (rows.Count == 0 ? ": none" : ""), Theme.Small, new Rectangle(left, y + Theme.Px(6), right - left, Theme.Small.Height), Theme.Dim, One);
        y += Theme.Small.Height + Theme.Px(10);
        int whoWidth = Theme.Px(170), textLeft = left + whoWidth, textWidth = Math.Max(Theme.Px(80), right - textLeft);
        foreach (var row in rows)
        {
            int actionHeight = TextRenderer.MeasureText(g, row.Action, Theme.Body, new Size(textWidth, int.MaxValue), Wrap).Height;
            int reasonHeight = row.Reason == "" ? 0 : TextRenderer.MeasureText(g, row.Reason, Theme.Small, new Size(textWidth, int.MaxValue), Wrap).Height;
            if (paint)
            {
                Who(g, row.Dino, new Rectangle(left, y, whoWidth - Theme.Px(8), Theme.Body.Height), Theme.Silver);
                TextRenderer.DrawText(g, row.Action, Theme.Body, new Rectangle(textLeft, y, textWidth, actionHeight), Ink(row.Place), Wrap);
                if (reasonHeight > 0) TextRenderer.DrawText(g, row.Reason, Theme.Small, new Rectangle(textLeft, y + actionHeight, textWidth, reasonHeight), Theme.Dim, Wrap);
            }
            y += actionHeight + reasonHeight + Theme.Px(7);
        }
        return y;
    }

    // A dino's sex sign, name and level.
    static void Who(Graphics g, Dino dino, Rectangle area, Color color)
    {
        bool female = dino.Sex == "F";
        string sign = female ? "\u2640 " : "\u2642 ";
        int used = TextRenderer.MeasureText(g, sign, Sign, new Size(int.MaxValue, area.Height), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        TextRenderer.DrawText(g, sign, Sign, area, female ? Theme.FemaleInk : Theme.MaleInk, One);
        TextRenderer.DrawText(g, dino.Name + " " + dino.Level, Theme.Body, Rectangle.FromLTRB(area.Left + used, area.Top, area.Right, area.Bottom), color, One);
    }
}
