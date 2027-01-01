using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// A picture in, a checked Scan out. Every place is worked out from the stat boxes (BoxGrid) in box
/// heights, so it does not matter where on the screen the panel is or how large it is drawn.
/// </summary>
public static class PodReader
{
    public static Scan Read(Bitmap picture, IEnumerable<string> knownSpecies)
    {
        var scan = new Scan();
        var grids = PanelFinder.Find(picture);
        if (grids.Count == 0) return Failed(scan, "No pod panel found.");
        if (grids.Count > 1) return Failed(scan, "More than one pod panel on screen.");

        var grid = grids[0];
        var title = TitleBar(picture, grid);
        if (title.IsEmpty) return Failed(scan, "Couldn't read the name and level.");
        scan.Crop = Panel(picture, grid, title);
        if (!ReadTitle(picture, title, scan)) return Failed(scan, "Couldn't read the name and level.");
        scan.Species = KnownSpecies(scan.Species, knownSpecies);
        scan.Sex = ReadSex(picture, grid, title);
        if (scan.Sex == null) return Failed(scan, "Couldn't read the sex.");
        scan.Colors = ReadColors(picture, grid, title);

        scan.Stats = new StatPoints[6];
        for (int s = 0; s < 6; s++)
        {
            var p = new StatPoints
            {
                W = BoxReader.Read(picture, grid.Boxes[s, 0]),
                T = BoxReader.Read(picture, grid.Boxes[s, 1]),
                M = BoxReader.Read(picture, grid.Boxes[s, 2])
            };
            scan.Stats[s] = p;
            if (p.W < 0 || p.T < 0 || p.M < 0) return Failed(scan, "Couldn't read a stat box.");
        }
        if (!Checksum(scan))
            return Failed(scan, "The numbers don't add up to the level (read " + scan.Level + ", boxes give " + LevelFromPoints(scan) + ").");
        scan.Ok = true;
        return scan;
    }

    /// <summary>A dino is level 1 plus one level per point, so one misread digit shows up here.</summary>
    public static bool Checksum(Scan s) { return LevelFromPoints(s) == s.Level; }

    static int LevelFromPoints(Scan s) { return 1 + s.Stats.Sum(p => p.W + p.T + p.M); }

    static Scan Failed(Scan scan, string problem)
    {
        scan.Ok = false;
        scan.Problem = problem;
        return scan;
    }

    static double BoxHeight(BoxGrid grid) { return grid.Scale * 18; }

    // The light bar across the top of the panel: solid, so its rows above the grid are unmistakable.
    static Rectangle TitleBar(Bitmap b, BoxGrid grid)
    {
        double h = BoxHeight(grid);
        int top = -1, bottom = -1;
        for (int y = (int)(grid.Bounds.Top - 9 * h); y >= Math.Max(0, grid.Bounds.Top - 17 * h); y--)
        {
            int light = 0, seen = 0;
            for (int x = grid.Bounds.Left; x < grid.Bounds.Right; x += 2, seen++)
                if (IsTitleColor(b.GetPixel(x, y))) light++;
            // The title's own letters cover up to half of a row.
            if (light >= seen * 0.4)
            {
                if (bottom < 0) bottom = y + 1;
                top = y;
            }
            else if (bottom >= 0) break;
        }
        if (bottom < 0 || bottom - top < h) return Rectangle.Empty;

        // Just inside the bar's lower edge no letter is in the way.
        int line = bottom - Math.Max(2, (int)(h * 0.15)), left = grid.Bounds.Left, right = grid.Bounds.Right;
        while (left > 0 && IsTitleColor(b.GetPixel(left - 1, line))) left--;
        while (right < b.Width && IsTitleColor(b.GetPixel(right, line))) right++;
        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    static bool IsTitleColor(Color c)
    {
        float hue = c.GetHue();
        return c.G > 200 && c.B > 200 && c.R < 200 && hue > 170 && hue < 200;
    }

    static Bitmap Panel(Bitmap b, BoxGrid grid, Rectangle title)
    {
        int bottom = (int)Math.Min(b.Height, grid.Bounds.Bottom + 5.8 * BoxHeight(grid));
        return b.Clone(Rectangle.FromLTRB(title.Left, title.Top, title.Right, bottom), PixelFormat.Format24bppRgb);
    }

    static bool ReadTitle(Bitmap b, Rectangle bar, Scan scan)
    {
        List<OcrLine> lines;
        using (var big = Enlarge(b, bar, 110))
        {
            JoinKs(big);
            lines = Ocr.Read(big);
        }
        string text = string.Join(" ", lines.OrderBy(l => l.Bounds.Left).Select(l => l.Text)).ToUpperInvariant();
        return ParseTitle(text, scan);
    }

    /// <summary>
    /// The title bar's text into name, level and species. Two forms exist: "NAME - LVL 366 (SPECIES)" for a
    /// dino he has named, and "DODO LVL 34" for one he has not, where the one word is both name and species.
    /// </summary>
    public static bool ParseTitle(string text, Scan scan)
    {
        text = (text ?? "").ToUpperInvariant().Replace('\u2013', '-').Replace('\u2014', '-').Trim();
        var m = Regex.Match(text, @"^(.*?)\s*-\s*LVL\s*(\d{1,4})\s*\((.*?)\s*\)");
        if (m.Success)
        {
            scan.Name = m.Groups[1].Value.Trim();
            scan.Level = int.Parse(m.Groups[2].Value);
            scan.Species = m.Groups[3].Value.Trim();
            return scan.Species.Length > 0;
        }
        m = Regex.Match(text, @"^([^()]*?[A-Z][^()]*?)\s+LVL\s*(\d{1,4})\s*$");
        if (!m.Success) return false;
        scan.Name = m.Groups[1].Value.Trim().TrimEnd('-').Trim();
        scan.Level = int.Parse(m.Groups[2].Value);
        scan.Species = scan.Name;
        return scan.Species.Length > 0;
    }

    // The game's font draws K in two parts, a stem and a "<" that do not touch, and Windows then reads
    // "I<" ("ROCKDRAI<E"). This finds a stem with a "<" point close to its right and joins the two. No
    // other letter that can follow a stem comes nearest at mid-height and falls away that fast.
    static void JoinKs(Bitmap title)
    {
        int width = title.Width, height = title.Height;
        var paper = title.GetPixel(2, 2);
        var ink = new bool[width, height];
        var perRow = new int[height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Halfway between the bar's light blue and the text's dark blue.
                if (title.GetPixel(x, y).GetBrightness() >= paper.GetBrightness() * 0.67f) continue;
                ink[x, y] = true;
                perRow[y]++;
            }
        int busy = (int)(perRow.Max() * 0.3), top = Array.FindIndex(perRow, n => n > busy), bottom = Array.FindLastIndex(perRow, n => n > busy);
        int cap = bottom - top + 1;
        if (busy == 0 || cap < 10) return;

        var filled = new double[width];     // how much of the capital height each column covers
        for (int x = 0; x < width; x++)
        {
            int n = 0;
            for (int y = top; y <= bottom; y++) if (ink[x, y]) n++;
            filled[x] = n / (double)cap;
        }
        Func<int, double, int> gapAt = delegate(int x, double down)
        {
            int y = top + (int)(down * cap), d = 0;
            while (d < cap && x + d < width && !ink[x + d, y]) d++;
            return d;
        };

        using (var g = Graphics.FromImage(title))
        using (var pen = new SolidBrush(Color.FromArgb(17, 75, 110)))
            for (int x = 1; x < width - 1; x++)
            {
                if (filled[x] < 0.9 || filled[x + 1] >= 0.9) continue;      // x is a stem's last column
                int left = x, after = x + 1;
                while (left > 0 && filled[left] >= 0.9) left--;
                while (after < width - 1 && filled[after] > 0.3) after++;    // its soft edge
                if (x - left > cap * 0.35 || filled[after] > 0.15) continue;
                int point = int.MaxValue;
                for (int p = 35; p <= 65; p++) point = Math.Min(point, gapAt(after, p / 100.0));
                if (point > cap * 0.25 || gapAt(after, 0.18) < point + cap * 0.15 || gapAt(after, 0.82) < point + cap * 0.15) continue;
                g.FillRectangle(pen, x, top + (int)(cap * 0.42), after - x + point + 2, (int)(cap * 0.16));
            }
    }

    static Bitmap Enlarge(Bitmap b, Rectangle from, int height)
    {
        int width = from.Width * height / from.Height, pad = height / 4;
        var big = new Bitmap(width + 2 * pad, height + 2 * pad, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(big))
        using (var edges = new ImageAttributes())
        {
            g.Clear(b.GetPixel(from.Left + 1, from.Bottom - 2));
            edges.SetWrapMode(WrapMode.TileFlipXY);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(b, new Rectangle(pad, pad, width, height), from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, edges);
        }
        return big;
    }

    // The only known species within two letters, if there is exactly one ("ROCK DRAI<E"). A name that
    // holds the other whole is a variant (X-YUTYRANNUS, YUTYRANNUS), not a misreading.
    static string KnownSpecies(string read, IEnumerable<string> known)
    {
        var all = known.Select(k => k.ToUpperInvariant()).Distinct().ToList();
        if (all.Contains(read)) return read;
        var near = all.Where(k => Distance(k, read) <= 2 && !k.Contains(read) && !read.Contains(k)).ToList();
        return near.Count == 1 ? near[0] : read;
    }

    static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = row[0];
            row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = Math.Min(Math.Min(row[j], row[j - 1]) + 1, diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = row[j];
                row[j] = cost;
            }
        }
        return row[b.Length];
    }

    // The triangle in the corner of the portrait, just under the bar's left end: pink for a female,
    // cyan (32,214,255) for a male, null for neither or both. The panel's edges and the portrait are cyan
    // too, but darker or greener. The search stops well above the pink number boxes and the pink
    // "Mutations (Mat.)" row.
    static string ReadSex(Bitmap b, BoxGrid grid, Rectangle title)
    {
        double h = BoxHeight(grid);
        int pink = 0, cyan = 0;
        int right = Math.Min(b.Width, (int)(title.Left + 3.5 * h)), bottom = Math.Min(b.Height, (int)(title.Bottom + 3.5 * h));
        for (int y = title.Bottom; y < bottom; y++)
            for (int x = title.Left; x < right; x++)
            {
                var c = b.GetPixel(x, y);
                float hue = c.GetHue();
                int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
                if (hue >= 300 && hue <= 340 && max > 150 && max - min > max * 0.3) pink++;
                if (hue >= 187 && hue <= 199 && c.B > 225 && c.R < 90) cyan++;
            }
        bool isPink = pink > h * h * 0.4, isCyan = cyan > h * h * 0.4;
        return isPink == isCyan ? null : isPink ? "F" : "M";
    }

    // The numbers in the row of colour boxes, each in the middle of one of six (or five) equal parts of
    // the panel. White numbers on white or near-white boxes do not read; then none of the row is kept.
    static int[] ReadColors(Bitmap b, BoxGrid grid, Rectangle title)
    {
        double h = BoxHeight(grid);
        int top = (int)(grid.Bounds.Top - 4.5 * h), height = (int)h, half = (int)(h * 1.4);
        foreach (int count in new[] { 6, 5 })
        {
            var numbers = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int middle = (int)(title.Left + title.Width * (i + 0.5) / count);
                var part = Rectangle.Intersect(new Rectangle(middle - half, top, 2 * half, height), new Rectangle(0, 0, b.Width, b.Height));
                int n = part.Width < 2 * half || part.Height < height ? -1 : BoxReader.ReadNumber(BoxReader.Glyphs(b, part), 0);
                if (n < 0 || n > 255) break;
                numbers.Add(n);
            }
            if (numbers.Count == count) return numbers.ToArray();
        }
        return null;
    }
}
