using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

/// <summary>Every line: the best of each stat, its male and females, what they can give, and reading screenshots into it.</summary>
public class LinesForm : Form
{
    const int WeakColumn = 11;
    const string FileFilter = "Helix lines (*.tbsbreeder)|*.tbsbreeder";
    static readonly string[] ActionNames = { "Put in male slot", "Add to females", "Move to To combine", "Fix values...", "Remove from line..." };

    readonly Store store;
    readonly ListBox species = new ListBox();
    readonly Label noLines = Theme.Label("", Theme.SmallHeading, Theme.Silver);
    readonly CheckBox[] matters = Rules.StatNames.Select(n => Theme.Chip(n)).ToArray();
    readonly CheckBox withPictures = Theme.Check("export with pictures");
    readonly DataGridView grid = new DataGridView();
    readonly PictureBox picture = new PictureBox();
    readonly TextBox note = new TextBox();
    readonly Button[] actions;
    readonly CardView card = new CardView();
    readonly TableLayoutPanel cardRow = new TableLayoutPanel();
    readonly Button cardSave, cardDiscard;
    PodCheck pending;           // read from a picture, waiting for Save or Discard
    Dino noteOf;                // the dino whose note is in the box
    bool filling;

    /// <summary>Opens without taking the keyboard (the developer's --lines).</summary>
    public bool Quiet;

    protected override bool ShowWithoutActivation { get { return Quiet; } }

    public LinesForm(Store store)
    {
        this.store = store;
        Theme.Window(this, "Helix: lines", 1180, 740);

        Theme.List(species);
        species.SelectedIndexChanged += delegate { if (!filling) ShowLine(); };

        var tools = Theme.Row();
        tools.Controls.Add(Theme.Primary("Read a screenshot...", delegate { ReadScreenshot(); }));
        tools.Controls.Add(Theme.Button("Paste screenshot", delegate { PasteScreenshot(); }));
        tools.Controls.Add(Theme.Button("Export this line...", delegate { Export(false); }));
        tools.Controls.Add(Theme.Button("Export all...", delegate { Export(true); }));
        withPictures.Checked = true;
        tools.Controls.Add(withPictures);
        tools.Controls.Add(Theme.Button("Import...", delegate { Import(); }));

        var stats = Theme.Row();
        stats.Controls.Add(Theme.Label("Stats that matter:", Theme.Body, Theme.Dim));
        for (int i = 0; i < 6; i++)
        {
            int stat = i;
            matters[i].CheckedChanged += delegate { SetMatters(stat); };
            stats.Controls.Add(matters[i]);
        }

        cardSave = Theme.Button("Save", delegate { SavePending(); });
        cardDiscard = Theme.Button("Discard", delegate { SetPending(null); });
        var cardButtons = Theme.Row();
        cardButtons.Controls.Add(cardSave);
        cardButtons.Controls.Add(cardDiscard);
        cardRow.AutoSize = true;
        cardRow.Dock = DockStyle.Fill;
        cardRow.BackColor = Theme.Panel;
        cardRow.ColumnCount = 2;
        cardRow.Controls.Add(card, 0, 0);
        cardRow.Controls.Add(cardButtons, 1, 0);
        cardRow.Visible = false;

        SetUpGrid();
        var perDino = Theme.Row();
        var menu = Theme.Menu();
        actions = new Button[ActionNames.Length];
        for (int i = 0; i < ActionNames.Length; i++)
        {
            int which = i;
            actions[i] = Theme.Button(ActionNames[i], delegate { Act(which); });
            perDino.Controls.Add(actions[i]);
            menu.Items.Add(ActionNames[i], null, delegate { Act(which); });
        }
        menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = Chosen.Length == 0; };
        grid.ContextMenuStrip = menu;

        picture.Dock = DockStyle.Fill;
        picture.SizeMode = PictureBoxSizeMode.Zoom;
        picture.BackColor = Theme.Panel;
        note.Multiline = true;
        note.AcceptsReturn = true;
        var noteFrame = Theme.Boxed(note, 0);
        noteFrame.Dock = DockStyle.Fill;
        note.Leave += delegate { SaveNote(); };
        var bottom = Theme.Table(2, 2);
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottom.Controls.Add(picture, 0, 0);
        bottom.SetRowSpan(picture, 2);
        bottom.Controls.Add(Theme.Label("Note", Theme.Body, Theme.Dim), 1, 0);
        bottom.Controls.Add(noteFrame, 1, 1);

        var right = Theme.Table(1, 7);
        for (int i = 0; i < 7; i++)
            right.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100) : i == 6 ? new RowStyle(SizeType.Absolute, Theme.Px(220)) : new RowStyle(SizeType.AutoSize));
        var rows = new Control[] { tools, noLines, stats, cardRow, grid, perDino, bottom };
        for (int i = 0; i < rows.Length; i++) right.Controls.Add(rows[i], 0, i);

        var all = Theme.Table(2, 1);
        all.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Px(230)));
        all.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        all.Controls.Add(species, 0, 0);
        all.Controls.Add(right, 1, 0);
        Controls.Add(all);
        Controls.Add(Theme.Header("Lines", Theme.Button("Copy summary", delegate { CopySummary(); }), Theme.Button("Guide", delegate { GuideForm.Open(store); })));

        store.Changed += StoreChanged;
        Fill(null);
    }

    // ---- What the window shows, as plain text ----

    /// <summary>One row of the list: a dino or the BEST row, with name, sex, level and the six values, or a
    /// heading or sentence across the whole row.</summary>
    public class Row
    {
        /// <summary>Null for the BEST row, headings and sentences.</summary>
        public Dino Dino;
        /// <summary>One cell is a heading or a sentence.</summary>
        public string[] Cells;
        public bool Heading;
        /// <summary>How a breeding female compares with the male; null for the others.</summary>
        public StatCell[] Marks;
    }

    /// <summary>The line laid out as a chamber: the best of each stat, what the pairing gives, the male, the
    /// females (those with a weak stat last) and the dinos still to combine. "+M" marks mutations in a value,
    /// "*" one that is the line's best, and a female's values are marked against the male.</summary>
    public static List<Row> Rows(Line line, Settings settings)
    {
        var best = Rules.Best(line);
        var male = Rules.Male(line);
        var rows = new List<Row> { new Row { Cells = new[] { "BEST", "", "" }.Concat(best.Select(v => v.ToString())).ToArray() } };
        Action<string, bool> across = delegate(string text, bool heading) { rows.Add(new Row { Cells = new[] { text }, Heading = heading }); };
        Action<Dino> add = delegate(Dino d)
        {
            var marks = male == null || d.Role != Role.Female ? null : StatCell.Of(d.Stats, male.Stats, line.Matters);
            var values = d.Stats.Select((p, i) =>
            {
                string value = CardText.Value(p), star = p.Value == best[i] ? "*" : "";
                return value + star + (marks == null ? "" : marks[i].Text.Substring(value.Length));
            });
            string sex = (d.Sex == "F" ? "female" : "male") + (Rules.NeedsCg(d) ? ", needs /cg" : "");
            rows.Add(new Row { Dino = d, Marks = marks, Cells = new[] { d.Name, sex, d.Level.ToString() }.Concat(values).ToArray() });
        };
        foreach (string text in Summary(line, settings)) across(text, false);
        across("MALE", true);
        if (male == null) across("No male yet. Scan a male or pick one below.", false);
        else add(male);
        var females = Rules.Females(line);
        across("FEMALES (" + females.Count + ")", true);
        foreach (var d in females.OrderBy(d => Weak(d, line).Contains("weak")).ThenByDescending(d => d.Level)) add(d);
        across("TO COMBINE", true);
        foreach (var d in line.Dinos.Where(d => d.Role == Role.Combine).OrderByDescending(d => d.Level)) add(d);
        return rows;
    }

    /// <summary>What the male and his females give, and the pair to get the next step from.</summary>
    public static string[] Summary(Line line, Settings settings)
    {
        var male = Rules.Male(line);
        var females = Rules.Females(line);
        if (male == null) return new[] { "No male yet" };
        if (females.Count == 0) return new[] { "No females yet" };

        var parts = new List<string> { "Male " + male.Name + " " + male.Level + " x " + females.Count + (females.Count == 1 ? " female" : " females") };
        var worse = females.Where(d => Rules.Below(d.Stats, male.Stats, line.Matters).Count > 0).ToList();
        var better = females.Where(d => !worse.Contains(d) && Rules.Below(male.Stats, d.Stats, line.Matters).Count > 0).ToList();
        int same = females.Count - worse.Count - better.Count;
        if (!line.Matters.Contains(true)) parts.Add("no stat is ticked");
        else if (same > 0) parts.Add(same + (same == 1 ? " matches" : " match") + " him in every ticked stat");
        if (better.Count > 0) parts.Add(better.Count + (better.Count == 1 ? " beats him (" : " beat him (") + Stats(better, d => Rules.Below(male.Stats, d.Stats, line.Matters)) + ")");
        if (worse.Count > 0)
        {
            string stats = Stats(worse, d => Rules.Below(d.Stats, male.Stats, line.Matters));
            parts.Add(worse.Count + " can pass a worse stat (" + stats + ")");
        }

        double odds;
        var mate = Rules.BestMate(line, settings, out odds);
        return new[]
        {
            string.Join(" \u00b7 ", parts),
            "Best pairing: " + male.Name + " " + male.Level + " x " + mate.Name + " " + mate.Level + " \u00b7 " + Percent(odds)
                + (settings.CanChangeGender ? " for a baby" : " for a male baby") + " with every best"
        };
    }

    // The names of the stats found in any of the dinos.
    static string Stats(IEnumerable<Dino> dinos, Func<Dino, List<int>> found)
    {
        return string.Join(", ", dinos.SelectMany(found).Distinct().OrderBy(i => i).Select(i => Rules.StatNames[i]));
    }

    /// <summary>"weak: weight" for a breeding female below the male in a stat that matters, with "project" before
    /// it for one that stays only until a baby has both bests. Else nothing.</summary>
    public static string Weak(Dino dino, Line line)
    {
        var male = Rules.Male(line);
        if (dino.Role != Role.Female) return "";
        var below = male == null ? new List<int>() : Rules.Below(dino.Stats, male.Stats, line.Matters);
        string weak = below.Count == 0 ? "" : "weak: " + string.Join(", ", below.Select(i => Rules.StatNames[i]));
        // Worked out afresh, not from what was true when she was saved: the male may have changed since.
        var row = male == null ? null : Plan.RowOf(dino, line, new Settings());
        return row == null || row.Place != Place.Project ? weak : weak == "" ? "project" : "project, " + weak;
    }

    /// <summary>How good a female is as a mate: the chance that a baby of the male and her has the better value
    /// in every stat that matters. Nothing for a male, or while the slot is empty.</summary>
    public static string BabyOdds(Dino dino, Line line)
    {
        var male = Rules.Male(line);
        return male == null || dino == male || dino.Sex != "F" && dino.Role != Role.Female ? "" : Percent(Rules.PairOdds(male, dino, line.Matters, false));
    }

    /// <summary>A line in the list on the left, with how many dinos it holds.</summary>
    public static string Title(Line line) { return line.Species + " (" + line.Dinos.Count + ")"; }

    static string Percent(double odds) { return (odds * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

    // ---- Filling ----

    Line Current { get { return species.SelectedIndex < 0 || species.SelectedIndex >= store.Library.Lines.Count ? null : store.Library.Lines[species.SelectedIndex]; } }

    // The dinos selected in the list, from the top.
    Dino[] Chosen { get { return grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index).Select(r => r.Tag as Dino).Where(d => d != null).ToArray(); } }

    void StoreChanged(object sender, EventArgs e)
    {
        string name = species.SelectedIndex < 0 ? null : (string)species.Tag;
        Fill(name, Chosen);
    }

    // Selects the named line, or the first.
    void Fill(string name, params Dino[] chosen)
    {
        filling = true;
        species.BeginUpdate();
        species.Items.Clear();
        foreach (var line in store.Library.Lines) species.Items.Add(Title(line));
        int at = store.Library.Lines.FindIndex(l => l.Species == name);
        if (species.Items.Count > 0) species.SelectedIndex = Math.Max(0, at);
        species.EndUpdate();
        filling = false;
        ShowLine(chosen);
        // The line may have changed under a card that is waiting.
        if (pending != null && pending.Scan.Ok) SetPending(new PodCheck(pending.Scan, store.Library));
    }

    void ShowLine(params Dino[] chosen)
    {
        var line = Current;
        species.Tag = line == null ? null : line.Species;
        filling = true;
        noLines.Visible = line == null;
        noLines.Text = "No lines yet. Press " + store.Library.Settings.Hotkey + " with a pod on screen, or read a screenshot.";
        for (int i = 0; i < 6; i++)
        {
            matters[i].Enabled = line != null;
            matters[i].Checked = line != null && line.Matters[i];
            grid.Columns[3 + i].DefaultCellStyle.ForeColor = line != null && line.Matters[i] ? Theme.Blue : Theme.Dim;
        }
        grid.Rows.Clear();
        if (line != null)
        {
            bool first = true;
            foreach (var row in Rows(line, store.Library.Settings))
            {
                var d = row.Dino;
                var shown = grid.Rows[grid.Rows.Add()];
                shown.Tag = d;
                if (row.Cells.Length == 1)
                {
                    shown.HeaderCell.Value = row.Cells[0];      // painted across the row, see PaintAcross
                    shown.DefaultCellStyle.ForeColor = row.Heading ? Theme.Blue : Theme.Silver;
                    shown.DefaultCellStyle.Font = row.Heading ? Theme.SmallHeading : Theme.Body;
                    shown.DefaultCellStyle.BackColor = shown.DefaultCellStyle.SelectionBackColor = Theme.Back;
                    continue;
                }
                var more = d == null ? new string[0] : new[] { BabyOdds(d, line), d.ScannedAt, Weak(d, line) };
                shown.SetValues(row.Cells.Concat(more).ToArray<object>());
                if (d == null) shown.DefaultCellStyle.BackColor = shown.DefaultCellStyle.SelectionBackColor = Theme.Raised;
                for (int i = 0; row.Marks != null && i < 6; i++)
                    if (row.Marks[i].Kind == CellKind.Above || row.Marks[i].Kind == CellKind.Below)
                        shown.Cells[3 + i].Style.ForeColor = shown.Cells[3 + i].Style.SelectionForeColor = row.Marks[i].Color;
                shown.Cells[WeakColumn].Style.ForeColor = Theme.Bad;
                if (d == null) continue;
                // The first dino, until one that was chosen turns up; the rest of those join it.
                bool wanted = chosen.Contains(d);
                if (first || wanted && !chosen.Intersect(Chosen).Any()) grid.CurrentCell = shown.Cells[0];
                else if (wanted) shown.Selected = true;
                first = false;
            }
        }
        filling = false;
        ShowDino();
    }

    void ShowDino()
    {
        var chosen = Chosen;
        var dino = chosen.Length == 1 ? chosen[0] : null;
        for (int i = 0; i < actions.Length; i++) actions[i].Enabled = grid.ContextMenuStrip.Items[i].Enabled = CanAct(i, chosen, store.Library.Settings);
        note.Enabled = dino != null;
        noteOf = dino;
        note.Text = dino == null ? "" : dino.Note ?? "";
        var old = picture.Image;
        picture.Image = LoadPicture(store, dino);
        if (old != null) old.Dispose();
    }

    /// <summary>A dino's saved picture, or null when there is none or it cannot be read.</summary>
    public static Bitmap LoadPicture(Store store, Dino dino)
    {
        string file = dino == null ? null : store.PicturePath(dino);
        if (file == null || !File.Exists(file)) return null;
        try { return global::Capture.FromFile(file); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    void SetUpGrid()
    {
        Theme.Grid(grid);
        grid.MultiSelect = true;
        grid.RowPostPaint += PaintAcross;
        grid.CellPainting += PaintCell;
        foreach (string name in new[] { "Name", "Sex", "Level" }.Concat(Rules.StatNames).Concat(new[] { "baby odds", "Scanned", "weak" }))
            grid.Columns[grid.Columns.Add(name, name)].SortMode = DataGridViewColumnSortMode.NotSortable;
        // The last column takes what is left, so the rows run the width of the list.
        grid.Columns[WeakColumn].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns[WeakColumn].MinimumWidth = Theme.Px(90);
        // Room for the sign drawn before the word.
        grid.Columns[1].DefaultCellStyle.Padding = new Padding(0, 0, Theme.Px(22), 0);
        grid.SelectionChanged += delegate { if (!filling) ShowDino(); };
        grid.CellMouseDown += delegate(object sender, DataGridViewCellMouseEventArgs e)
        {
            // On one of several selected rows the menu is for all of them.
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !grid.Rows[e.RowIndex].Selected) grid.CurrentCell = grid.Rows[e.RowIndex].Cells[0];
        };
    }

    void PaintAcross(object sender, DataGridViewRowPostPaintEventArgs e)
    {
        var row = grid.Rows[e.RowIndex];
        var text = row.HeaderCell.Value as string;
        if (text == null) return;
        var area = new Rectangle(grid.DisplayRectangle.Left + Theme.Px(8), e.RowBounds.Top, grid.DisplayRectangle.Width - Theme.Px(16), e.RowBounds.Height);
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        var font = row.DefaultCellStyle.Font;
        // Cleared first: drawn twice over itself, smoothed text goes thick.
        using (var back = new SolidBrush(row.DefaultCellStyle.BackColor)) e.Graphics.FillRectangle(back, area.Left, area.Top + 1, area.Width, area.Height - 2);
        TextRenderer.DrawText(e.Graphics, text, font, area, row.DefaultCellStyle.ForeColor, flags);
        if (font != Theme.SmallHeading) return;
        // A heading gets a rule from its last letter to the edge of the list.
        int wide = TextRenderer.MeasureText(e.Graphics, text, font, new Size(int.MaxValue, area.Height), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        int from = area.Left + wide + Theme.Px(6), mid = e.RowBounds.Top + e.RowBounds.Height / 2;
        if (from < area.Right) using (var rule = new Pen(Theme.Edge)) e.Graphics.DrawLine(rule, from, mid, area.Right, mid);
    }

    static readonly Regex StatText = new Regex(@"^(\d+)(\+M)?(\*)?(?: ([\u25b2\u25bc]\d+))?$");
    static readonly Font SexFont = new Font("Segoe UI Symbol", 10f);

    // The sex with its sign, and a stat as its parts: the value (blue when it is the line's best, grey when
    // the stat is not ticked), an M for mutations and the gap to the male in green or red.
    void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
    {
        bool stat = e.ColumnIndex >= 3 && e.ColumnIndex <= 8;
        var text = e.Value as string;
        if (e.RowIndex < 0 || !stat && e.ColumnIndex != 1 || string.IsNullOrEmpty(text)) return;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        var g = e.Graphics;
        var area = Rectangle.FromLTRB(e.CellBounds.Left + Theme.Px(3), e.CellBounds.Top, e.CellBounds.Right - Theme.Px(2), e.CellBounds.Bottom - 1);
        Action<string, Font, Color> draw = delegate(string words, Font font, Color color)
        {
            TextRenderer.DrawText(g, words, font, area, color, flags);
            int used = TextRenderer.MeasureText(g, words, font, Size.Empty, flags).Width;
            area = Rectangle.FromLTRB(Math.Min(area.Right, area.Left + used), area.Top, area.Right, area.Bottom);
        };
        if (!stat)
        {
            bool female = text.StartsWith("female");
            e.PaintBackground(e.ClipBounds, (e.State & DataGridViewElementStates.Selected) != 0);
            draw(female ? "\u2640 " : "\u2642 ", SexFont, female ? Theme.FemaleInk : Theme.MaleInk);
            draw(text, e.CellStyle.Font, Theme.Silver);
            e.Handled = true;
            return;
        }
        var parts = StatText.Match(text);
        var line = Current;
        if (!parts.Success || line == null) return;
        bool ticked = line.Matters[e.ColumnIndex - 3], best = parts.Groups[3].Success || grid.Rows[e.RowIndex].Tag == null;
        e.PaintBackground(e.ClipBounds, (e.State & DataGridViewElementStates.Selected) != 0);
        draw(parts.Groups[1].Value, e.CellStyle.Font, !ticked ? Theme.Dim : best ? Theme.Blue : Theme.Silver);
        if (parts.Groups[2].Success) draw(" M", Theme.Tag, ticked ? Theme.Mutation : Theme.Dim);
        if (parts.Groups[4].Success) draw("  " + parts.Groups[4].Value, Theme.Small, parts.Groups[4].Value[0] == '\u25b2' ? Theme.Good : Theme.Bad);
        e.Handled = true;
    }

    // ---- Changing ----

    // Runs something that writes a file, and says so when it cannot.
    void Try(Action change)
    {
        try { change(); }
        catch (Exception e)
        {
            if (!(e is IOException) && !(e is UnauthorizedAccessException) && !(e is ExternalException)) throw;
            MessageBox.Show(this, "That did not work: " + e.Message, "Helix");
        }
    }

    void SetMatters(int stat)
    {
        if (filling || Current == null) return;
        Current.Matters[stat] = matters[stat].Checked;
        Try(store.Save);
    }

    void SaveNote()
    {
        if (noteOf == null || (noteOf.Note ?? "") == note.Text) return;
        noteOf.Note = note.Text;
        // The list shows no notes, and refilling it would pull the row from under the click that ended the note.
        store.Changed -= StoreChanged;
        Try(store.Save);
        store.Changed += StoreChanged;
    }

    /// <summary>Whether an action (by its place in the row of buttons) can be done to the chosen dinos.</summary>
    public static bool CanAct(int which, Dino[] chosen, Settings settings)
    {
        if (chosen.Length == 0) return false;
        if (which == 0) return chosen.Length == 1 && Rules.CanBe(chosen[0], Role.Male, settings);
        if (which == 1) return Array.TrueForAll(chosen, d => Rules.CanBe(d, Role.Female, settings));
        return which != 3 || chosen.Length == 1;
    }

    void Act(int which)
    {
        Line line = Current;
        var chosen = Chosen;
        if (line == null || !CanAct(which, chosen, store.Library.Settings)) return;
        if (which < 3) Try(() => store.SetRole(line, new[] { Role.Male, Role.Female, Role.Combine }[which], chosen));
        if (which == 3)
            using (var fix = new FixForm(chosen[0], LoadPicture(store, chosen[0])))
                if (fix.ShowDialog(this) == DialogResult.OK) Try(() => store.Fix(chosen[0], fix.Values));
        if (which == 4 && MessageBox.Show(this, RemoveText(line, chosen), "Helix", MessageBoxButtons.OKCancel) == DialogResult.OK)
            Try(() => store.Remove(line, chosen));
    }

    /// <summary>The question before dinos are removed.</summary>
    public static string RemoveText(Line line, Dino[] chosen)
    {
        string who = chosen.Length == 1 ? chosen[0].Name + " " + chosen[0].Level + " and its picture" : chosen.Length + " dinos and their pictures";
        return "Remove " + who + " from the line?" + (chosen.Length == line.Dinos.Count ? " Nothing is left in it then, so the line goes too." : "");
    }

    // ---- Reading a picture ----

    public void ReadScreenshot()
    {
        using (var open = new OpenFileDialog { Title = "Read a screenshot", Filter = "Pictures (*.png;*.jpg)|*.png;*.jpg;*.jpeg" })
            if (open.ShowDialog(this) == DialogResult.OK) Try(() => ReadPicture(global::Capture.FromFile(open.FileName)));
    }

    void PasteScreenshot()
    {
        Try(delegate
        {
            using (var image = Clipboard.GetImage())
                if (image != null) ReadPicture(new Bitmap(image));
                else MessageBox.Show(this, "There is no picture on the clipboard.", "Helix");
        });
    }

    // Takes over the picture; null is a file that was none.
    void ReadPicture(Bitmap from)
    {
        if (from == null)
        {
            MessageBox.Show(this, "That file is not a picture.", "Helix");
            return;
        }
        UseWaitCursor = true;
        try { using (from) SetPending(PodCheck.Of(from, store.Library)); }
        finally { UseWaitCursor = false; }
    }

    /// <summary>Puts a read on the card in the window. The one before it is dropped; null only drops it.</summary>
    public void SetPending(PodCheck next)
    {
        if (pending != null && (next == null || next.Scan != pending.Scan)) pending.Dispose();
        pending = next;
        cardRow.Visible = next != null;
        if (next == null) return;
        card.Show(CardText.Of(next));
        cardSave.Visible = next.CanSave;
        cardSave.Text = next.Same != null ? "Save as another one" : "Save";
        cardDiscard.Text = next.CanSave ? "Discard" : "Close";
    }

    /// <summary>Saves the dino on the card and selects it.</summary>
    public void SavePending()
    {
        var check = pending;
        if (check == null || !check.CanSave) return;
        pending = null;         // saving refills the window
        Try(delegate
        {
            try
            {
                var dino = check.Save(store);
                Fill(check.Scan.Species, dino);
                SetPending(null);
            }
            catch
            {
                pending = check;
                throw;
            }
        });
    }

    // ---- Files ----

    void Export(bool all)
    {
        if (Current == null) return;
        var names = all ? store.Library.Lines.Select(l => l.Species).ToList() : new List<string> { Current.Species };
        using (var save = new SaveFileDialog { Filter = FileFilter, FileName = all ? "all lines" : Current.Species.ToLowerInvariant() })
            if (save.ShowDialog(this) == DialogResult.OK) Try(() => store.Export(save.FileName, names, withPictures.Checked));
    }

    void Import()
    {
        using (var open = new OpenFileDialog { Filter = FileFilter })
        {
            if (open.ShowDialog(this) != DialogResult.OK) return;
            var answer = DialogResult.No;
            if (store.Library.Lines.Count > 0)
                answer = MessageBox.Show(this, "If the file holds a line you already have:\n\nYes: replace yours with it\nNo: bring it in beside yours", "Helix", MessageBoxButtons.YesNoCancel);
            if (answer == DialogResult.Cancel) return;
            Try(() => MessageBox.Show(this, store.Import(open.FileName, answer == DialogResult.Yes), "Helix"));
        }
    }

    void CopySummary()
    {
        if (Current != null) Try(() => Clipboard.SetText(store.Summary(Current)));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveNote();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            store.Changed -= StoreChanged;
            if (pending != null) pending.Dispose();
            pending = null;
            if (picture.Image != null) picture.Image.Dispose();
            picture.Image = null;
        }
        base.Dispose(disposing);
    }

    /// <summary>The same card as over the game, inside this window.</summary>
    class CardView : Control
    {
        CardText text;

        public CardView()
        {
            DoubleBuffered = true;
            BackColor = Theme.Back;
            Width = Theme.Px(CardText.Width);
        }

        public void Show(CardText next)
        {
            text = next;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Height = text.Height(g, Width);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (text != null) text.Paint(e.Graphics, ClientRectangle);
        }
    }
}

/// <summary>Corrects what was read wrong, with the picture beside it.</summary>
public class FixForm : Form
{
    readonly TextBox name = new TextBox();
    readonly ComboBox sex = Theme.Drop(ComboBoxStyle.DropDownList, 100);
    readonly NumericUpDown level = Number(9999);
    readonly NumericUpDown[,] points = new NumericUpDown[6, 3];
    readonly CheckBox anyway = Theme.Check("save anyway");
    readonly Label problem = Theme.Label("", Theme.Body, Theme.Bad);
    readonly Button save;

    /// <summary>What is in the boxes.</summary>
    public Scan Values
    {
        get
        {
            var scan = new Scan { Name = name.Text.Trim(), Sex = sex.SelectedIndex == 1 ? "F" : "M", Level = (int)level.Value, Stats = new StatPoints[6] };
            for (int i = 0; i < 6; i++) scan.Stats[i] = new StatPoints { W = (int)points[i, 0].Value, T = (int)points[i, 1].Value, M = (int)points[i, 2].Value };
            return scan;
        }
    }

    /// <summary>Takes over the picture, which may be null.</summary>
    public FixForm(Dino dino, Bitmap panel)
    {
        Theme.Window(this, "Fix values", 900, 460);
        StartPosition = FormStartPosition.CenterParent;
        Theme.Input(name);
        name.Text = dino.Name;
        name.Width = Theme.Px(160);
        sex.Items.AddRange(new object[] { "male", "female" });
        sex.SelectedIndex = dino.Sex == "F" ? 1 : 0;
        level.Value = Math.Min(level.Maximum, Math.Max(0, dino.Level));

        var boxes = Theme.Table(4, 10);
        boxes.Dock = DockStyle.None;
        boxes.AutoSize = true;
        Action<string, Control, int> field = delegate(string label, Control box, int row)
        {
            boxes.Controls.Add(Theme.Label(label, Theme.Body, Theme.Silver), 0, row);
            boxes.Controls.Add(box, 1, row);
            boxes.SetColumnSpan(box, 3);
        };
        field("Name", name, 0);
        field("Sex", sex, 1);
        field("Level", level, 2);
        for (int k = 0; k < 3; k++) boxes.Controls.Add(Theme.Label(new[] { "W wild", "T tamed", "M mutations" }[k], Theme.Small, Theme.Dim), k + 1, 3);
        for (int i = 0; i < 6; i++)
        {
            boxes.Controls.Add(Theme.Label(Rules.StatNames[i], Theme.Body, Theme.Silver), 0, 4 + i);
            int[] now = { dino.Stats[i].W, dino.Stats[i].T, dino.Stats[i].M };
            for (int k = 0; k < 3; k++)
            {
                points[i, k] = Number(999);
                points[i, k].Value = Math.Min(999, Math.Max(0, now[k]));
                points[i, k].ValueChanged += delegate { Check(); };
                boxes.Controls.Add(points[i, k], k + 1, 4 + i);
            }
        }
        level.ValueChanged += delegate { Check(); };
        anyway.CheckedChanged += delegate { Check(); };

        save = Theme.Button("Save", null);
        save.DialogResult = DialogResult.OK;
        var cancel = Theme.Button("Cancel", null);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        var buttons = Theme.Row();
        buttons.Controls.AddRange(new Control[] { save, cancel, anyway });
        problem.MaximumSize = new Size(Theme.Px(400), 0);

        var left = Theme.Table(1, 3);
        left.Controls.Add(boxes, 0, 0);
        left.Controls.Add(problem, 0, 1);
        left.Controls.Add(buttons, 0, 2);
        var all = Theme.Table(2, 1);
        all.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Px(420)));
        all.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        all.Controls.Add(left, 0, 0);
        all.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = panel }, 1, 0);
        Controls.Add(all);
        Disposed += delegate { if (panel != null) panel.Dispose(); };
        Check();
    }

    /// <summary>A sentence when the points do not make the level, else null.</summary>
    public static string Problem(Scan values)
    {
        if (PodReader.Checksum(values)) return null;
        return "The numbers don't add up to the level (level " + values.Level + ", points give " + (1 + values.Stats.Sum(p => p.W + p.T + p.M)) + ").";
    }

    /// <summary>Whether Save is open to him.</summary>
    public bool CanSave { get { return save.Enabled; } }

    public void SetAnyway(bool on) { anyway.Checked = on; }

    void Check()
    {
        string wrong = Problem(Values);
        problem.Text = wrong ?? "";
        save.Enabled = wrong == null || anyway.Checked;
    }

    static NumericUpDown Number(int most)
    {
        var box = new NumericUpDown { Maximum = most, Width = Theme.Px(70) };
        Theme.Input(box);
        return box;
    }
}
