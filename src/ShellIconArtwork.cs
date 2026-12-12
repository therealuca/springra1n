using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class ShellIconArtwork
{
    public static Bitmap Render(int size)
    {
        const int supersampling = 4;
        using (var artwork = new Bitmap(size * supersampling, size * supersampling, PixelFormat.Format32bppArgb))
        {
            using (var canvas = Graphics.FromImage(artwork))
            {
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                canvas.ScaleTransform(artwork.Width / 24f, artwork.Height / 24f);
                var tile = new RectangleF(0.8f, 0.8f, 22.4f, 22.4f);
                using (var outline = Rounded(tile, 5.1f))
                using (var gradient = new LinearGradientBrush(tile, Color.FromArgb(81, 44, 184),
                    Color.FromArgb(17, 106, 213), 49f))
                    canvas.FillPath(gradient, outline);

                using (var arrow = new Pen(Color.White, 2.05f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    DrawArrow(canvas, arrow, 187f, 128f);
                    DrawArrow(canvas, arrow, 7f, 128f);
                }
                DrawGrid(canvas, size <= 20 ? 2 : 3);
            }

            var icon = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var canvas = Graphics.FromImage(icon))
            {
                canvas.CompositingMode = CompositingMode.SourceCopy;
                canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
                canvas.DrawImage(artwork, new Rectangle(0, 0, size, size));
            }
            return icon;
        }
    }

    private static void DrawArrow(Graphics canvas, Pen pen, float start, float sweep)
    {
        const float center = 12f;
        const float radius = 7.05f;
        canvas.DrawArc(pen, center - radius, center - radius, radius * 2, radius * 2, start, sweep);
        double angle = (start + sweep) * Math.PI / 180;
        float dx = (float)-Math.Sin(angle);
        float dy = (float)Math.Cos(angle);
        float x = center + radius * dy;
        float y = center - radius * dx;
        canvas.FillPolygon(Brushes.White, new[]
        {
            new PointF(x + dx * 2.15f, y + dy * 2.15f),
            new PointF(x - dx * 1.25f - dy * 1.95f, y - dy * 1.25f + dx * 1.95f),
            new PointF(x - dx * 1.25f + dy * 1.95f, y - dy * 1.25f - dx * 1.95f)
        });
    }

    private static void DrawGrid(Graphics canvas, int columns)
    {
        float tile = columns == 2 ? 2.55f : 1.8f;
        float gap = columns == 2 ? 1.2f : 0.8f;
        float origin = (24 - columns * tile - (columns - 1) * gap) / 2;
        using (var brush = new SolidBrush(Color.FromArgb(225, 239, 255)))
            for (int row = 0; row < columns; row++)
                for (int column = 0; column < columns; column++)
                    using (var square = Rounded(new RectangleF(origin + column * (tile + gap),
                        origin + row * (tile + gap), tile, tile), 0.45f))
                        canvas.FillPath(brush, square);
    }

    private static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        float diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
