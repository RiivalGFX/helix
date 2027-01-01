using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

/// <summary>Pictures to read: a copy of a monitor, as a screenshot tool makes it, or a picture file.</summary>
public static class Capture
{
    public const string BlackText = "The screen read as black. Run ARK in borderless or windowed mode.";

    public static Screen UnderCursor() { return System.Windows.Forms.Screen.FromPoint(Cursor.Position); }

    /// <summary>The whole monitor in real pixels, which needs the process to be DPI aware (see Program).</summary>
    public static Bitmap Screen(Screen s)
    {
        var picture = new Bitmap(s.Bounds.Width, s.Bounds.Height, PixelFormat.Format32bppRgb);
        try
        {
            using (var g = Graphics.FromImage(picture))
                g.CopyFromScreen(s.Bounds.Location, Point.Empty, s.Bounds.Size);
        }
        catch
        {
            picture.Dispose();
            throw;
        }
        return picture;
    }

    /// <summary>A picture file copied into memory, so the file is not held open, or null when it is not a picture.</summary>
    public static Bitmap FromFile(string path)
    {
        try
        {
            using (var stream = new MemoryStream(File.ReadAllBytes(path)))
            using (var picture = new Bitmap(stream))
                return new Bitmap(picture);
        }
        catch (ArgumentException) { return null; }
    }

    /// <summary>What Windows hands out for a game in exclusive fullscreen: nothing lit anywhere.</summary>
    public static bool IsBlack(Bitmap b)
    {
        for (int y = 0; y < b.Height; y += 11)
            for (int x = 0; x < b.Width; x += 11)
            {
                var c = b.GetPixel(x, y);
                if (c.R > 8 || c.G > 8 || c.B > 8) return false;
            }
        return true;
    }

    /// <summary>Which of the screens to show a card on: the captured one, or another when that one is black.</summary>
    public static int CardScreen(int captured, int count, bool black)
    {
        return black && count > 1 ? (captured + 1) % count : Math.Max(0, captured);
    }
}
