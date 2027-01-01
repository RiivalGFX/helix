using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

/// <summary>
/// Reads the number after the colon in one W, T or M box.
/// Windows OCR returns nothing at all for strings as short as "T: 0", so the digits are matched
/// against templates instead: the game's font is fixed. See DigitTemplates.
/// </summary>
public static class BoxReader
{
    const int WorkHeight = 80;          // every box is enlarged (or shrunk) to this height first
    public const double MinScore = 0.75;       // likeness a digit needs: real ones score 0.83 and up, a slash 0.6
    public const double MinLead = 0.15;        // and its lead over the runner-up: real ones lead by 0.3 and up

    /// <summary>One separate mark in a box: a letter, the colon or a digit.</summary>
    public class Glyph
    {
        public Rectangle Box;           // in the enlarged picture
        public bool IsColon;
        public float[] Cells;           // ink 0..1, DigitTemplates.Width x Height, stretched to the glyph
        public double Aspect { get { return Box.Width / (double)Box.Height; } }
    }

    /// <summary>The number, or -1 when any part of it is in doubt.</summary>
    public static int Read(Bitmap b, Rectangle box)
    {
        var glyphs = Glyphs(b, box);
        int colon = glyphs.FindIndex(g => g.IsColon);
        if (colon < 1) return -1;
        // A gap wide enough for a digit means one was too faint to see: "56" must not become "6".
        if (colon + 1 < glyphs.Count && Gap(glyphs, colon + 1) > glyphs[colon + 1].Box.Height * 0.8) return -1;
        return ReadNumber(glyphs, colon + 1);
    }

    /// <summary>The glyphs from one place on as a number of one to three digits, or -1.</summary>
    public static int ReadNumber(List<Glyph> glyphs, int from)
    {
        int digits = glyphs.Count - from;
        if (digits < 1 || digits > 3) return -1;
        int value = 0, height = glyphs[from].Box.Height;
        for (int i = from; i < glyphs.Count; i++)
        {
            if (Math.Abs(glyphs[i].Box.Height - height) > height * 0.15) return -1;
            if (i > from && Gap(glyphs, i) > height * 0.8) return -1;
            double score, lead;
            int digit = Match(glyphs[i], out score, out lead);
            if (score < MinScore || lead < MinLead) return -1;
            value = value * 10 + digit;
        }
        return value;
    }

    static int Gap(List<Glyph> glyphs, int i) { return glyphs[i].Box.Left - glyphs[i - 1].Box.Right; }

    /// <summary>The digit most like the glyph, how alike they are (at most 1) and its lead over the next digit.</summary>
    public static int Match(Glyph g, out double score, out double lead)
    {
        int best = -1;
        double first = -1, second = -1;
        for (int i = 0; i < DigitTemplates.Count; i++)
        {
            int digit = DigitTemplates.Digit(i);
            // Stretching hides the shape's width, which is what tells a 1 from the rest.
            double s = Correlation(g.Cells, DigitTemplates.Cells(i))
                - 0.5 * Math.Abs(Math.Log(g.Aspect / DigitTemplates.Aspect(i)));
            if (s > first)
            {
                if (digit != best) second = first;
                first = s;
                best = digit;
            }
            else if (digit != best && s > second) second = s;
        }
        score = first;
        lead = first - second;
        return best;
    }

    static double Correlation(float[] a, float[] b)
    {
        double ma = 0, mb = 0, ab = 0, aa = 0, bb = 0;
        for (int i = 0; i < a.Length; i++) { ma += a[i]; mb += b[i]; }
        ma /= a.Length;
        mb /= b.Length;
        for (int i = 0; i < a.Length; i++)
        {
            double x = a[i] - ma, y = b[i] - mb;
            ab += x * y; aa += x * x; bb += y * y;
        }
        return aa == 0 || bb == 0 ? 0 : ab / Math.Sqrt(aa * bb);
    }

    /// <summary>The marks in a box, left to right: runs of columns that hold ink.</summary>
    public static List<Glyph> Glyphs(Bitmap b, Rectangle box)
    {
        var ink = Ink(b, box);
        int width = ink.GetLength(0), height = ink.GetLength(1);
        var glyphs = new List<Glyph>();
        int start = -1;
        for (int x = 0; x <= width; x++)
        {
            bool any = false;
            for (int y = 0; x < width && y < height && !any; y++) any = ink[x, y] > 0.5f;
            if (any && start < 0) start = x;
            if (!any && start >= 0)
            {
                var g = MakeGlyph(ink, start, x);
                // Specks (compression noise) are neither digit nor colon.
                if (g.Box.Height >= height * 0.2 && g.Box.Width >= 3) glyphs.Add(g);
                start = -1;
            }
        }
        return glyphs;
    }

    static Glyph MakeGlyph(float[,] ink, int left, int right)
    {
        int height = ink.GetLength(1), top = -1, bottom = 0, emptyRows = 0;
        var filled = new bool[height];
        for (int y = 0; y < height; y++)
        {
            for (int x = left; x < right && !filled[y]; x++) filled[y] = ink[x, y] > 0.5f;
            if (!filled[y]) continue;
            if (top < 0) top = y;
            bottom = y + 1;
        }
        for (int y = top; y < bottom; y++) if (!filled[y]) emptyRows++;

        var g = new Glyph { Box = Rectangle.FromLTRB(left, top, right, bottom) };
        // Two dots: narrow, with a clear gap between them.
        g.IsColon = g.Box.Width < g.Box.Height * 0.5 && emptyRows > g.Box.Height * 0.25;
        g.Cells = Shrink(ink, g.Box);
        return g;
    }

    // Average ink per cell of a fixed grid laid over the glyph.
    static float[] Shrink(float[,] ink, Rectangle r)
    {
        const int Sub = 4;
        int w = DigitTemplates.Width, h = DigitTemplates.Height;
        var cells = new float[w * h];
        for (int cy = 0; cy < h; cy++)
            for (int cx = 0; cx < w; cx++)
            {
                float sum = 0;
                for (int sy = 0; sy < Sub; sy++)
                    for (int sx = 0; sx < Sub; sx++)
                        sum += ink[r.Left + (int)((cx + (sx + 0.5) / Sub) * r.Width / w), r.Top + (int)((cy + (sy + 0.5) / Sub) * r.Height / h)];
                cells[cy * w + cx] = sum / (Sub * Sub);
            }
        return cells;
    }

    // White text on a coloured box, as ink 0..1 at the working height. Measured as brightness between
    // the box's own colour and its text: compression smears colour but leaves brightness mostly alone.
    static float[,] Ink(Bitmap b, Rectangle box)
    {
        int width = Math.Max(1, box.Width * WorkHeight / box.Height);
        using (var soft = new Bitmap(box.Width, box.Height, PixelFormat.Format24bppRgb))
        using (var big = new Bitmap(width, WorkHeight, PixelFormat.Format24bppRgb))
        {
            var luma = new double[box.Width, box.Height];
            var sorted = new List<double>();
            for (int y = 0; y < box.Height; y++)
                for (int x = 0; x < box.Width; x++)
                {
                    var p = b.GetPixel(box.X + x, box.Y + y);
                    luma[x, y] = 0.299 * p.R + 0.587 * p.G + 0.114 * p.B;
                    sorted.Add(luma[x, y]);
                }
            sorted.Sort();
            double back = sorted[sorted.Count / 2], text = sorted[sorted.Count * 98 / 100];
            double range = Math.Max(40, text - back);
            for (int y = 0; y < box.Height; y++)
                for (int x = 0; x < box.Width; x++)
                {
                    int v = (int)Math.Max(0, Math.Min(255, ((luma[x, y] - back) / range - 0.3) / 0.55 * 255));
                    soft.SetPixel(x, y, Color.FromArgb(v, v, v));
                }
            using (var g = Graphics.FromImage(big))
            using (var edges = new ImageAttributes())
            {
                edges.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(soft, new Rectangle(0, 0, width, WorkHeight), 0, 0, box.Width, box.Height, GraphicsUnit.Pixel, edges);
            }
            var ink = new float[width, WorkHeight];
            for (int y = 0; y < WorkHeight; y++)
                for (int x = 0; x < width; x++) ink[x, y] = big.GetPixel(x, y).G / 255f;
            return ink;
        }
    }
}
