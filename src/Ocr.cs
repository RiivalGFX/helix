using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

public class OcrLine
{
    public string Text;
    /// <summary>Union of the line's word rectangles, in the bitmap's pixels.</summary>
    public Rectangle Bounds;
}

/// <summary>Windows' own text reader: a bitmap in, its text lines out.</summary>
public static class Ocr
{
    static readonly Lazy<OcrEngine> engine = new Lazy<OcrEngine>(OcrEngine.TryCreateFromUserProfileLanguages);

    public static List<OcrLine> Read(Bitmap b)
    {
        if (engine.Value == null) throw new InvalidOperationException("Windows has no text-reading language installed");

        // The picture goes to Windows as a PNG held in memory. Only Windows' own types are used for that, so the
        // program builds against the metadata every Windows 10 and 11 carries, with nothing installed.
        OcrResult result;
        using (var png = new MemoryStream())
        using (var stream = new InMemoryRandomAccessStream())
        {
            b.Save(png, ImageFormat.Png);
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(png.ToArray());
                Wait(writer.StoreAsync());
                writer.DetachStream();
            }
            stream.Seek(0);
            var decoder = Wait(BitmapDecoder.CreateAsync(stream));
            using (var picture = Wait(decoder.GetSoftwareBitmapAsync()))
                result = Wait(engine.Value.RecognizeAsync(picture));
        }

        var lines = new List<OcrLine>();
        foreach (var line in result.Lines)
        {
            var bounds = Rectangle.Empty;
            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                var wr = Rectangle.FromLTRB((int)r.Left, (int)r.Top, (int)Math.Ceiling(r.Right), (int)Math.Ceiling(r.Bottom));
                bounds = bounds.IsEmpty ? wr : Rectangle.Union(bounds, wr);
            }
            lines.Add(new OcrLine { Text = line.Text, Bounds = bounds });
        }
        return lines;
    }

    /// <summary>Waits for one of Windows' own operations and hands back what it made.</summary>
    static T Wait<T>(IAsyncOperation<T> operation)
    {
        if (operation.Status == AsyncStatus.Started)
        {
            var done = new ManualResetEvent(false);
            operation.Completed = delegate { done.Set(); };     // called at once when it has already finished
            done.WaitOne();
        }
        if (operation.Status == AsyncStatus.Error) throw operation.ErrorCode;
        if (operation.Status != AsyncStatus.Completed) throw new OperationCanceledException();
        return operation.GetResults();
    }
}
