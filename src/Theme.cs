using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

/// <summary>The look: deep navy, brushed silver, electric blue.</summary>
public static class Theme
{
    public static readonly Color Back = Color.FromArgb(0x0A, 0x0F, 0x1C), Panel = Color.FromArgb(0x12, 0x1A, 0x2B),
        Edge = Color.FromArgb(0x2A, 0x36, 0x4F), Silver = Color.FromArgb(0xC8, 0xCE, 0xD8), Dim = Color.FromArgb(0x8A, 0x94, 0xA6),
        Blue = Color.FromArgb(0x1E, 0x90, 0xFF), Good = Color.FromArgb(0x3D, 0xDC, 0x84), Bad = Color.FromArgb(0xFF, 0x5C, 0x5C);

    /// <summary>A step above Panel (buttons, the chosen row), one above that (under the mouse), and text that is switched off.</summary>
    public static readonly Color Raised = Color.FromArgb(0x1A, 0x24, 0x38), Hover = Color.FromArgb(0x24, 0x31, 0x50), Off = Color.FromArgb(0x56, 0x60, 0x79);

    /// <summary>Mutation points, in the colour the game's pod screen gives its M box.</summary>
    public static readonly Color Mutation = Color.FromArgb(0x3F, 0xD0, 0xE0);

    public static readonly Color MaleInk = Color.FromArgb(0x7D, 0xB7, 0xFF), FemaleInk = Color.FromArgb(0xF0, 0x8A, 0xB8);

    public static readonly Font Heading = HeadingFont("Bahnschrift SemiBold", 15), Number = HeadingFont("Bahnschrift SemiBold Condensed", 17),
        SmallHeading = HeadingFont("Bahnschrift SemiBold", 11), Title = HeadingFont("Bahnschrift SemiBold", 17),
        Body = new Font("Segoe UI", 9.5f), Small = new Font("Segoe UI", 8.25f), Tag = new Font("Segoe UI", 7.5f, FontStyle.Bold);

    static Font HeadingFont(string family, float size)
    {
        var font = new Font(family, size);
        // A missing family does not throw: Windows quietly gives another one.
        return font.Name.StartsWith("Bahnschrift") ? font : new Font("Segoe UI Semibold", size);
    }

    static readonly float scale = ScreenScale();

    static float ScreenScale() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96; }

    /// <summary>A size given for 100% display scaling, in pixels of this display.</summary>
    public static int Px(int size) { return (int)(size * scale); }

    public static void Window(Form form, string title, int width, int height)
    {
        form.Text = title;
        form.Icon = MakeIcon();
        form.AutoScaleMode = AutoScaleMode.None;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ClientSize = new Size(Px(width), Px(height));
        form.BackColor = Back;
        form.ForeColor = Silver;
        form.Font = Body;
        form.Padding = new Padding(Px(8));
    }

    public static TableLayoutPanel Table(int columns, int rows)
    {
        return new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Margin = Padding.Empty };
    }

    /// <summary>Controls beside each other, wrapping when the window is narrow.</summary>
    public static FlowLayoutPanel Row()
    {
        return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = Padding.Empty };
    }

    public static Label Label(string text, Font font, Color color)
    {
        return new Label { Text = text, Font = font, ForeColor = color, AutoSize = true, UseMnemonic = false, Margin = new Padding(Px(4), Px(7), Px(4), Px(4)) };
    }

    public static CheckBox Check(string text)
    {
        return new SkinCheck { Text = text, AutoSize = true, ForeColor = Silver, Margin = new Padding(Px(6), Px(6), Px(4), Px(4)) };
    }

    /// <summary>A tick box drawn as a pill that is lit when on: the six stats of a line.</summary>
    public static CheckBox Chip(string text)
    {
        return new SkinCheck { Text = text, Chip = true, AutoSize = true, ForeColor = Silver, Padding = new Padding(Px(4), Px(3), Px(4), Px(3)), Margin = new Padding(Px(3), Px(4), Px(3), Px(4)) };
    }

    public static Button Button(string text, EventHandler click)
    {
        var b = new SkinButton { Text = text, AutoSize = true, ForeColor = Silver, Padding = new Padding(Px(8), Px(3), Px(8), Px(3)), Margin = new Padding(Px(3)) };
        if (click != null) b.Click += click;
        return b;
    }

    /// <summary>The one button a window is for.</summary>
    public static Button Primary(string text, EventHandler click)
    {
        var b = (SkinButton)Button(text, click);
        b.Primary = true;
        return b;
    }

    /// <summary>A text box inside a thin frame that lights up while it is typed in. The box loses its own border.</summary>
    public static Framed Boxed(TextBoxBase box, int width)
    {
        Input(box);
        box.BorderStyle = BorderStyle.None;
        box.Dock = DockStyle.Fill;
        var frame = new Framed { Margin = new Padding(Px(3)) };
        if (width > 0) frame.Size = new Size(Px(width), box.PreferredSize.Height + frame.Padding.Vertical);
        frame.Controls.Add(box);
        box.Enter += delegate { frame.Invalidate(); };
        box.Leave += delegate { frame.Invalidate(); };
        return frame;
    }

    /// <summary>The band at the top of a window: the mark, the window's name and, on the right, its own buttons.</summary>
    public static HeaderBar Header(string title, params Control[] actions)
    {
        var bar = new HeaderBar { Text = title, Dock = DockStyle.Top, Height = Px(50) };
        if (actions.Length > 0)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Padding = new Padding(0, Px(3), 0, 0), BackColor = Color.Transparent };
            row.Controls.AddRange(actions);
            bar.Controls.Add(row);
        }
        return bar;
    }

    /// <summary>A list whose chosen item gets a blue bar. "NAME (3)" is drawn as the name with its count at the right.</summary>
    public static void List(ListBox list)
    {
        list.Dock = DockStyle.Fill;
        list.BorderStyle = BorderStyle.None;
        list.BackColor = Panel;
        list.ForeColor = Silver;
        list.Font = SmallHeading;
        list.IntegralHeight = false;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = Px(34);
        list.DrawItem += delegate(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(on ? Raised : Panel)) e.Graphics.FillRectangle(back, e.Bounds);
            if (on) using (var bar = new SolidBrush(Blue)) e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top, Px(3), e.Bounds.Height);
            string text = list.GetItemText(list.Items[e.Index]), count = null;
            var m = Regex.Match(text, @"^(.*) \((\d+)\)$");
            if (m.Success) { text = m.Groups[1].Value; count = m.Groups[2].Value; }
            var area = Rectangle.FromLTRB(e.Bounds.Left + Px(12), e.Bounds.Top, e.Bounds.Right - Px(10), e.Bounds.Bottom);
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            if (count != null)
            {
                TextRenderer.DrawText(e.Graphics, count, Body, area, on ? Silver : Dim, flags | TextFormatFlags.Right);
                area.Width -= Px(28);
            }
            TextRenderer.DrawText(e.Graphics, text, list.Font, area, on ? Color.White : Silver, flags | TextFormatFlags.EndEllipsis);
        };
    }

    /// <summary>A right-click menu in the app's colours instead of Windows' white.</summary>
    public static ContextMenuStrip Menu()
    {
        return new ContextMenuStrip { Renderer = new MenuLook(), ShowImageMargin = false, BackColor = Panel, ForeColor = Silver, Font = Body };
    }

    /// <summary>A rectangle with its corners rounded off.</summary>
    public static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = Math.Max(1, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Colour a laid over colour b, a share of 0 to 1.</summary>
    public static Color Mix(Color a, Color b, double share)
    {
        return Color.FromArgb((int)(a.R * share + b.R * (1 - share)), (int)(a.G * share + b.G * (1 - share)), (int)(a.B * share + b.B * (1 - share)));
    }

    /// <summary>The colour behind a control: its parent's, whatever that inherits.</summary>
    public static Color Behind(Control control)
    {
        for (var parent = control.Parent; parent != null; parent = parent.Parent)
            if (parent.BackColor.A == 255) return parent.BackColor;
        return Back;
    }

    public static void Input(Control box)
    {
        box.BackColor = Panel;
        box.ForeColor = Silver;
        // A thin dark edge in place of the raised white one.
        var text = box as TextBoxBase;
        if (text != null) text.BorderStyle = BorderStyle.FixedSingle;
        var number = box as UpDownBase;
        if (number != null) number.BorderStyle = BorderStyle.FixedSingle;
    }

    /// <summary>A list to pick from. It draws its own items, because the usual look ignores the colours.</summary>
    public static ComboBox Drop(ComboBoxStyle style, int width)
    {
        var box = new ComboBox { DropDownStyle = style, FlatStyle = FlatStyle.Flat, Width = Px(width), DrawMode = DrawMode.OwnerDrawFixed };
        Input(box);
        box.DrawItem += delegate(object sender, DrawItemEventArgs e)
        {
            bool on = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var back = new SolidBrush(on ? Edge : Panel)) e.Graphics.FillRectangle(back, e.Bounds);
            if (e.Index >= 0)
                TextRenderer.DrawText(e.Graphics, box.GetItemText(box.Items[e.Index]), box.Font, e.Bounds, box.Enabled ? Silver : Dim,
                    TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        return box;
    }

    public static void Grid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.BackgroundColor = Panel;
        grid.GridColor = Edge;
        grid.DefaultCellStyle.BackColor = Panel;
        grid.DefaultCellStyle.ForeColor = Silver;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0x1B, 0x3A, 0x63);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.BackColor = grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Panel;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Dim;
        grid.ColumnHeadersDefaultCellStyle.Font = Small;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(0, Px(5), 0, Px(5));
        grid.RowTemplate.Height = Px(30);
    }

    static Bitmap mark;

    /// <summary>The app's picture, 256 pixels square: assets\icon.png when the build holds one, else a drawn egg with a helix.</summary>
    public static Bitmap Mark()
    {
        if (mark != null) return mark;
        using (var held = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png"))
            if (held != null)
                try
                {
                    using (var picture = new Bitmap(held)) return mark = Scaled(picture, 256);
                }
                catch (ArgumentException) { }      // not a picture after all
        var drawn = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(drawn))
        using (var shell = new Pen(Silver, 13))
        using (var strand = new Pen(Blue, 11) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var rung = new Pen(Mix(Blue, Back, 0.55), 7))
        using (var egg = new GraphicsPath())
        using (var inside = new SolidBrush(Panel))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            // An egg: wider below the middle.
            egg.AddBezier(128, 14, 205, 14, 232, 120, 232, 156);
            egg.AddBezier(232, 156, 232, 212, 186, 244, 128, 244);
            egg.AddBezier(128, 244, 70, 244, 24, 212, 24, 156);
            egg.AddBezier(24, 156, 24, 120, 51, 14, 128, 14);
            g.FillPath(inside, egg);
            g.SetClip(egg);
            var a = new PointF[25];
            var b = new PointF[25];
            for (int i = 0; i < 25; i++)
            {
                float y = 30 + i * 8.2f, swing = (float)(46 * Math.Sin(i * Math.PI / 8));
                a[i] = new PointF(128 + swing, y);
                b[i] = new PointF(128 - swing, y);
                if (i % 4 == 2) g.DrawLine(rung, a[i], b[i]);
            }
            g.DrawCurve(strand, a);
            g.DrawCurve(strand, b);
            g.ResetClip();
            g.DrawPath(shell, egg);
        }
        return mark = drawn;
    }

    static Bitmap Scaled(Image picture, int size)
    {
        var small = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(picture, new Rectangle(0, 0, size, size));
        }
        return small;
    }

    /// <summary>The tray and window icon: the mark at 32 pixels.</summary>
    public static Icon MakeIcon()
    {
        using (var picture = Scaled(Mark(), 32))
        using (var png = new MemoryStream())
        using (var file = new MemoryStream())
        {
            picture.Save(png, ImageFormat.Png);
            // An .ico file holding one 32 x 32 PNG.
            var w = new BinaryWriter(file);
            w.Write((short)0); w.Write((short)1); w.Write((short)1);
            w.Write((byte)32); w.Write((byte)32); w.Write((short)0); w.Write((short)1); w.Write((short)32);
            w.Write((int)png.Length); w.Write(22);
            w.Write(png.ToArray());
            file.Position = 0;
            return new Icon(file, 32, 32);
        }
    }
}

/// <summary>A button drawn in the app's look. Primary is the filled blue one.</summary>
public class SkinButton : Button
{
    public bool Primary;
    bool over, down;

    public SkinButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        MinimumSize = new Size(0, Theme.Px(30));
    }

    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Behind(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill, line, ink;
        if (!Enabled) { fill = Theme.Behind(this); line = Theme.Edge; ink = Theme.Off; }
        else if (Primary)
        {
            fill = down ? Theme.Mix(Theme.Blue, Theme.Back, 0.75) : over ? Theme.Mix(Theme.Blue, Color.White, 0.85) : Theme.Blue;
            line = fill;
            ink = Color.White;
        }
        else
        {
            fill = down ? Theme.Edge : over ? Theme.Hover : Theme.Raised;
            line = over ? Theme.Dim : Theme.Edge;
            ink = over ? Color.White : Theme.Silver;
        }
        if (Enabled && Focused && ShowFocusCues) line = Primary ? Color.White : Theme.Blue;
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var shape = Theme.Round(box, Theme.Px(4)))
        using (var back = new SolidBrush(fill))
        using (var edge = new Pen(line))
        {
            g.FillPath(back, shape);
            g.DrawPath(edge, shape);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

/// <summary>A tick box drawn in the app's look: a small box with a tick, or (Chip) a pill that is lit when on.</summary>
public class SkinCheck : CheckBox
{
    public bool Chip;
    bool over;

    public SkinCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    // The box or the pill, and the words: the usual tick box is narrower than this one.
    public override Size GetPreferredSize(Size proposed)
    {
        var words = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        if (Chip) return new Size(words.Width + Theme.Px(20) + Padding.Horizontal, Math.Max(Theme.Px(28), words.Height + Theme.Px(8) + Padding.Vertical));
        return new Size(Theme.Px(16 + 7 + 4) + words.Width, Math.Max(Theme.Px(22), words.Height + Theme.Px(4)));
    }

    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Color behind = Theme.Behind(this);
        g.Clear(behind);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool focus = Enabled && Focused && ShowFocusCues;
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        if (Chip)
        {
            var pill = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = Checked && Enabled ? Theme.Mix(Theme.Blue, behind, 0.24) : over && Enabled ? Theme.Raised : behind;
            Color line = !Enabled ? Theme.Edge : focus ? Color.White : Checked ? Theme.Blue : over ? Theme.Dim : Theme.Edge;
            Color ink = !Enabled ? Theme.Off : Checked ? Color.White : Theme.Dim;
            using (var shape = Theme.Round(pill, pill.Height / 2))
            using (var back = new SolidBrush(fill))
            using (var edge = new Pen(line))
            {
                g.FillPath(back, shape);
                g.DrawPath(edge, shape);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, flags | TextFormatFlags.HorizontalCenter);
            return;
        }
        int side = Theme.Px(16);
        var box = new Rectangle(0, (Height - side) / 2, side, side);
        using (var shape = Theme.Round(box, Theme.Px(3)))
        using (var back = new SolidBrush(Checked && Enabled ? Theme.Blue : Theme.Panel))
        using (var edge = new Pen(focus ? Color.White : Checked && Enabled ? Theme.Blue : over && Enabled ? Theme.Dim : Theme.Edge))
        {
            g.FillPath(back, shape);
            g.DrawPath(edge, shape);
        }
        if (Checked)
            using (var tick = new Pen(Enabled ? Color.White : Theme.Off, Theme.Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(tick, new[]
                {
                    new PointF(box.Left + side * 0.24f, box.Top + side * 0.52f), new PointF(box.Left + side * 0.43f, box.Top + side * 0.71f),
                    new PointF(box.Left + side * 0.78f, box.Top + side * 0.30f)
                });
        var words = Rectangle.FromLTRB(box.Right + Theme.Px(7), 0, Width, Height);
        TextRenderer.DrawText(g, Text, Font, words, Enabled ? ForeColor : Theme.Off, flags);
    }
}

/// <summary>A thin frame around a box to type in; blue while the box has the keyboard.</summary>
public class Framed : Panel
{
    public Framed()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Theme.Panel;
        Padding = new Padding(Theme.Px(7), Theme.Px(6), Theme.Px(7), Theme.Px(6));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var edge = new Pen(ContainsFocus ? Theme.Blue : Theme.Edge))
            e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>The band at the top of a window. Its Text is the window's name.</summary>
public class HeaderBar : Panel
{
    public HeaderBar()
    {
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Theme.Back;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        int side = Theme.Px(30), top = (Height - Theme.Px(8) - side) / 2;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(Theme.Mark(), new Rectangle(Theme.Px(2), top, side, side));
        var words = Rectangle.FromLTRB(side + Theme.Px(12), 0, Width, Height - Theme.Px(8));
        TextRenderer.DrawText(g, Text, Theme.Title, words, Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        using (var line = new Pen(Theme.Edge)) g.DrawLine(line, 0, Height - Theme.Px(8), Width, Height - Theme.Px(8));
    }
}

/// <summary>How the app's menus are drawn: dark, with the item under the mouse a step lighter.</summary>
public class MenuLook : ToolStripProfessionalRenderer
{
    class Colours : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
        public override Color MenuBorder { get { return Theme.Edge; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Panel; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Panel; } }
        public override Color SeparatorDark { get { return Theme.Edge; } }
        public override Color SeparatorLight { get { return Theme.Edge; } }
    }

    public MenuLook() : base(new Colours()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? Theme.Off : e.Item.Selected ? Color.White : Theme.Silver;
        base.OnRenderItemText(e);
    }
}

/// <summary>A small whole number with a minus and a plus beside it, in the app's look.</summary>
public class Stepper : FlowLayoutPanel
{
    readonly Label shown = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = Theme.SmallHeading, Margin = Padding.Empty };
    int value;

    public int Minimum = 0, Maximum = 99;
    public event EventHandler ValueChanged;

    public Stepper()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Margin = new Padding(Theme.Px(3));
        shown.Size = new Size(Theme.Px(38), Theme.Px(30));
        shown.Text = "0";
        Controls.Add(Step("\u2212", -1));
        Controls.Add(shown);
        Controls.Add(Step("+", 1));
    }

    Button Step(string sign, int by)
    {
        var b = Theme.Button(sign, delegate { Value = value + by; });
        b.AutoSize = false;
        b.Size = new Size(Theme.Px(30), Theme.Px(30));
        b.Margin = Padding.Empty;
        return b;
    }

    public int Value
    {
        get { return value; }
        set
        {
            int next = Math.Max(Minimum, Math.Min(Maximum, value));
            if (next == this.value) return;
            this.value = next;
            shown.Text = next.ToString();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }
}
