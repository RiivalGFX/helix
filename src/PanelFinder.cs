using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

public class BoxGrid
{
    /// <summary>[stat 0..5, kind 0..2]; stats in panel reading order, kinds W, T, M.</summary>
    public Rectangle[,] Boxes;
    /// <summary>Union of the 18 boxes.</summary>
    public Rectangle Bounds;
    /// <summary>Box height against the samples' usual 18 pixels.</summary>
    public float Scale;
}

/// <summary>
/// Finds the pod panel by its only solid parts: the orange W, green T and blue M boxes.
/// Everything is measured in box heights, so the panel's place and size on the screen do not matter.
/// </summary>
public static class PanelFinder
{
    const byte Orange = 1, Green = 2, Blue = 3;

    class Region { public byte Kind; public Rectangle Box; }

    class Triplet
    {
        public Rectangle W, T, M;
        public int Middle { get { return W.Top + W.Height / 2; } }
    }

    /// <summary>Three triplets under each other: one half of a panel.</summary>
    class Column { public Triplet[] Rows; public bool Used; }

    /// <summary>Every complete six-row grid in the picture, left to right.</summary>
    public static List<BoxGrid> Find(Bitmap b)
    {
        var columns = Columns(Triplets(Regions(b))).OrderBy(c => c.Rows[0].W.Left).ToList();
        var grids = new List<BoxGrid>();
        foreach (var first in columns)
        {
            if (first.Used) continue;
            var level = columns.Where(c => !c.Used && SameRows(first, c)).ToList();
            foreach (var c in level) c.Used = true;
            // An odd column out means half a panel is hidden, and nothing says which half:
            // pairing anyway could join two panels.
            if (level.Count % 2 != 0) continue;
            for (int i = 0; i < level.Count; i += 2) grids.Add(MakeGrid(level[i], level[i + 1]));
        }
        return grids;
    }

    static BoxGrid MakeGrid(Column left, Column right)
    {
        var g = new BoxGrid { Boxes = new Rectangle[6, 3] };
        for (int row = 0; row < 3; row++)
            for (int side = 0; side < 2; side++)
            {
                var t = (side == 0 ? left : right).Rows[row];
                g.Boxes[row * 2 + side, 0] = t.W;
                g.Boxes[row * 2 + side, 1] = t.T;
                g.Boxes[row * 2 + side, 2] = t.M;
            }
        g.Bounds = g.Boxes[0, 0];
        double height = 0;
        foreach (var r in g.Boxes) { g.Bounds = Rectangle.Union(g.Bounds, r); height += r.Height / 18.0; }
        g.Scale = (float)(height / 18.0);
        return g;
    }

    static bool Near(int a, int b, double tolerance) { return Math.Abs(a - b) <= Math.Max(1.5, tolerance); }

    static bool SameRows(Column a, Column b)
    {
        double h = a.Rows[0].W.Height;
        for (int i = 0; i < 3; i++)
            if (!Near(a.Rows[i].Middle, b.Rows[i].Middle, h * 0.3) || !Near(a.Rows[i].W.Height, b.Rows[i].W.Height, h * 0.25)) return false;
        return true;
    }

    // Same left edge, same size, evenly spaced and about two box heights apart.
    static List<Column> Columns(List<Triplet> triplets)
    {
        var columns = new List<Column>();
        var sorted = triplets.OrderBy(t => t.W.Top).ToList();
        var used = new HashSet<Triplet>();
        foreach (var a in sorted)
        {
            if (used.Contains(a)) continue;
            var b = Below(a, sorted, used);
            var c = b == null ? null : Below(b, sorted, used);
            if (c == null || !Near(b.Middle - a.Middle, c.Middle - b.Middle, a.W.Height * 0.3)) continue;
            used.Add(a); used.Add(b); used.Add(c);
            columns.Add(new Column { Rows = new[] { a, b, c } });
        }
        return columns;
    }

    static Triplet Below(Triplet a, List<Triplet> sorted, HashSet<Triplet> used)
    {
        double h = a.W.Height;
        return sorted.FirstOrDefault(t => !used.Contains(t)
            && t.Middle > a.Middle + h && t.Middle < a.Middle + h * 3.5
            && Near(t.W.Left, a.W.Left, h * 0.4) && Near(t.M.Right, a.M.Right, h * 0.4)
            && Near(t.W.Height, a.W.Height, h * 0.25));
    }

    static List<Triplet> Triplets(List<Region> regions)
    {
        var found = new List<Triplet>();
        foreach (var w in regions.Where(r => r.Kind == Orange))
        {
            var t = NextTo(w, Green, regions);
            var m = t == null ? null : NextTo(t, Blue, regions);
            if (m != null) found.Add(new Triplet { W = w.Box, T = t.Box, M = m.Box });
        }
        return found;
    }

    static Region NextTo(Region left, byte kind, List<Region> regions)
    {
        double h = left.Box.Height;
        return regions.FirstOrDefault(r => r.Kind == kind
            && Near(r.Box.Top, left.Box.Top, h * 0.25) && Near(r.Box.Height, left.Box.Height, h * 0.25)
            && r.Box.Left >= left.Box.Right - 2 && r.Box.Left <= left.Box.Right + Math.Max(3, h * 0.6));
    }

    // Connected patches of one of the three colours that have the shape of a box.
    static List<Region> Regions(Bitmap b)
    {
        int width = b.Width, height = b.Height;
        var kinds = Classify(b);
        var regions = new List<Region>();
        var stack = new Stack<int>();
        for (int start = 0; start < kinds.Length; start++)
        {
            byte kind = kinds[start];
            if (kind == 0) continue;
            int left = width, right = 0, top = height, bottom = 0, count = 0;
            kinds[start] = 0;
            stack.Push(start);
            while (stack.Count > 0)
            {
                int p = stack.Pop(), x = p % width, y = p / width;
                count++;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                if (y > bottom) bottom = y;
                if (x > 0 && kinds[p - 1] == kind) { kinds[p - 1] = 0; stack.Push(p - 1); }
                if (x < width - 1 && kinds[p + 1] == kind) { kinds[p + 1] = 0; stack.Push(p + 1); }
                if (y > 0 && kinds[p - width] == kind) { kinds[p - width] = 0; stack.Push(p - width); }
                if (y < height - 1 && kinds[p + width] == kind) { kinds[p + width] = 0; stack.Push(p + width); }
            }
            var box = Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
            if (box.Height >= 9 && box.Width >= box.Height * 1.4 && box.Width <= box.Height * 5
                && count >= box.Width * box.Height * 0.45)
                regions.Add(new Region { Kind = kind, Box = box });
        }
        return regions;
    }

    static byte[] Classify(Bitmap b)
    {
        int width = b.Width, height = b.Height;
        var kinds = new byte[width * height];
        var data = b.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new byte[width * 4];
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                for (int x = 0, i = 0; x < width; x++, i += 4)
                    kinds[y * width + x] = KindOf(row[i + 2], row[i + 1], row[i]);
            }
        }
        finally { b.UnlockBits(data); }
        return kinds;
    }

    // Saturation at least 0.55, brightness at least 0.45, then by hue in degrees.
    static byte KindOf(int r, int g, int b)
    {
        int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), range = max - min;
        if (max < 115 || range * 100 < max * 55) return 0;
        double hue;
        if (max == r) hue = 60.0 * (g - b) / range;
        else if (max == g) hue = 120 + 60.0 * (b - r) / range;
        else hue = 240 + 60.0 * (r - g) / range;
        if (hue >= 22 && hue <= 45) return Orange;
        if (hue >= 95 && hue <= 140) return Green;
        if (hue >= 180 && hue <= 200) return Blue;
        return 0;
    }
}
