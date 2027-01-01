using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

/// <summary>The info area: a list of topics and the text of the one picked. Read only.</summary>
public class GuideForm : Form
{
    static readonly Color Amber = Color.FromArgb(0xFF, 0xB8, 0x4D);
    static readonly Color[] LabelColors = { Theme.Dim, Theme.Blue, Amber, Theme.Good };
    static readonly Font TagFont = Theme.Tag, GapFont = new Font("Segoe UI", 3f);

    static GuideForm open;

    readonly Store store;
    readonly ListBox topics = new ListBox();
    readonly RichTextBox text = new RichTextBox();
    List<GuideTopic> shown;
    bool shownCg;

    /// <summary>Shows the one guide window, making it when there is none.</summary>
    public static void Open(Store store)
    {
        if (open == null || open.IsDisposed) open = new GuideForm(store);
        open.Show();
        if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
        open.Activate();
    }

    public GuideForm(Store store)
    {
        this.store = store;
        Theme.Window(this, "Helix: guide", 1000, 700);

        Theme.List(topics);
        topics.SelectedIndexChanged += delegate { if (topics.SelectedIndex >= 0) ShowTopic(topics.SelectedIndex); };

        text.Dock = DockStyle.Fill;
        text.ReadOnly = true;
        text.BorderStyle = BorderStyle.None;
        text.BackColor = Theme.Panel;
        text.ForeColor = Theme.Silver;
        text.Font = Theme.Body;
        text.DetectUrls = false;
        text.TabStop = false;
        text.ScrollBars = RichTextBoxScrollBars.Vertical;
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(Theme.Px(14), Theme.Px(10), Theme.Px(6), Theme.Px(10)), Margin = new Padding(Theme.Px(8), 0, 0, 0) };
        page.Controls.Add(text);

        var legend = new Label { Text = Guide.Legend, Font = Theme.Small, ForeColor = Theme.Dim, Dock = DockStyle.Fill, UseMnemonic = false, Margin = new Padding(0, 0, 0, Theme.Px(8)) };

        var table = Theme.Table(2, 2);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Px(210)));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.Px(36)));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.Controls.Add(legend, 0, 0);
        table.SetColumnSpan(legend, 2);
        table.Controls.Add(topics, 0, 1);
        table.Controls.Add(page, 1, 1);
        Controls.Add(table);
        Controls.Add(Theme.Header("Guide"));

        Fill(0);
        // The /cg box in Settings changes the wording.
        Activated += delegate { if (shownCg != store.Library.Settings.CanChangeGender) Fill(Math.Max(0, topics.SelectedIndex)); };
    }

    void Fill(int pick)
    {
        shownCg = store.Library.Settings.CanChangeGender;
        shown = Guide.Topics(store.Library.Settings);
        topics.Items.Clear();
        foreach (var topic in shown) topics.Items.Add(topic.Title);
        topics.SelectedIndex = Math.Min(pick, shown.Count - 1);
    }

    /// <summary>Puts a topic's text on the page and returns it as plain text.</summary>
    public string ShowTopic(int index)
    {
        if (topics.SelectedIndex != index) { topics.SelectedIndex = index; return text.Text; }
        text.Clear();
        bool first = true;
        foreach (string raw in shown[index].Body.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("# "))
            {
                if (!first) Add("\n", Theme.Body, Theme.Silver, 0, 0);
                Add(line.Substring(2) + "\n", Theme.SmallHeading, Color.White, 0, 0);
            }
            else
            {
                int label = Array.FindIndex(Guide.Labels, l => line.StartsWith(l));
                int hang = Theme.Px(16);
                if (label >= 0)
                {
                    Add(Guide.LabelWords[label] + "  ", TagFont, LabelColors[label], 0, hang);
                    line = line.Substring(Guide.Labels[label].Length);
                }
                Add(line + "\n", Theme.Body, Theme.Silver, 0, hang);
            }
            Add("\n", GapFont, Theme.Silver, 0, 0);     // a little air between paragraphs
            first = false;
        }
        text.SelectionStart = 0;
        text.SelectionLength = 0;
        text.ScrollToCaret();
        return text.Text;
    }

    void Add(string words, Font font, Color color, int indent, int hang)
    {
        text.SelectionStart = text.TextLength;
        text.SelectionLength = 0;
        text.SelectionIndent = indent;
        text.SelectionHangingIndent = hang;
        text.SelectionFont = font;
        text.SelectionColor = color;
        text.AppendText(words);
    }
}
