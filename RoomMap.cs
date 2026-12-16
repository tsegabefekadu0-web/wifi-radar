using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Radar
{
    static readonly Rectangle RoomGrid = new Rectangle(45, 162, 384, 320);
    static Color WeakSignal {get{return Warning;}}
    const int PinInset = 23;

    static Point RoomPoint(int x, int y)
    {
        return new Point(
            RoomGrid.Left + PinInset + (int)Math.Round(x * (RoomGrid.Width - 2 * PinInset) / 1000.0),
            RoomGrid.Top + PinInset + (int)Math.Round(y * (RoomGrid.Height - 2 * PinInset) / 1000.0));
    }

    void RoomClick(Point p)
    {
        if (!RoomGrid.Contains(p) || target != "") return;
        var origin = RoomPoint(0, 0);
        var edge = RoomPoint(1000, 1000);
        mapX = Math.Max(0, Math.Min(1000, (int)Math.Round((p.X - origin.X) * 1000.0 / (edge.X - origin.X))));
        mapY = Math.Max(0, Math.Min(1000, (int)Math.Round((p.Y - origin.Y) * 1000.0 / (edge.Y - origin.Y))));
        Invalidate();
    }

    static Color RoomColor(double level)
    {
        return level >= 70 ? mint : level >= 45 ? blue : WeakSignal;
    }

    void DrawEstimates(Graphics g, List<Signal> pins)
    {
        const int step = 4, radius = 108;
        var scores = pins.Select(p=>MapStrength(p,pins)).ToArray();
        var points = pins.Select(s => RoomPoint(s.X, s.Y)).ToArray();
        using (var field = new Bitmap(RoomGrid.Width / step, RoomGrid.Height / step))
        {
            for (int y = 0; y < field.Height; ++y)
            for (int x = 0; x < field.Width; ++x)
            {
                double weight = 0, total = 0, opacity = 0;
                for (int i = 0; i < points.Length; ++i)
                {
                    int dx = RoomGrid.Left + x * step + step / 2 - points[i].X;
                    int dy = RoomGrid.Top + y * step + step / 2 - points[i].Y;
                    int squared = dx * dx + dy * dy;
                    if (squared >= radius * radius) continue;
                    double proximity = 1.0 - squared / (double)(radius * radius);
                    double w = proximity * proximity / Math.Max(1, squared);
                    total += scores[i] * w;
                    weight += w;
                    opacity = Math.Max(opacity, proximity);
                }
                if (weight > 0)
                    field.SetPixel(x, y, Color.FromArgb((int)(148 * opacity * opacity), RoomColor(total / weight)));
            }
            var state = g.Save();
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(field, RoomGrid);
            g.Restore(state);
        }
    }

    double MapStrength(Signal s,List<Signal> pins)
    {
        if(metric.SelectedIndex==0)return s.level;
        double hi=Preference(pins.First()),lo=Preference(pins.Last());
        return hi==lo?70:25+65*(Preference(s)-lo)/(hi-lo);
    }
    void DrawRoom(Graphics g)
    {
        Card(g, 22, 68, 430, 527);
        Txt(g, "Room map", 45, 86, 139, 21, white, true);
        Txt(g, current.level < 0 ? "Offline" : "Live   " + current.level + "%", 330, 90, 110, 16, mint, true);
        bool placed = mapX >= 0 && mapY >= 0;
        string hint = target != "" ? "Hold still until the test finishes."
            : placed ? "Pin placed. Select Test this spot or move the pin."
            : "Click where you are, then select Test this spot.";
        Txt(g, hint, 45, 125, 392, 15, soft);

        var pins = Scores().Where(s => s.X >= 0 && s.X <= 1000 && s.Y >= 0 && s.Y <= 1000).ToList();
        Fill(g, bg, RoomGrid.Left, RoomGrid.Top, RoomGrid.Width, RoomGrid.Height);
        if (pins.Count > 0) DrawEstimates(g, pins);
        using (var grid = new Pen(Color.FromArgb(43, soft)))
        {
            for (int x = RoomGrid.Left; x <= RoomGrid.Right; x += 32)
                g.DrawLine(grid, x, RoomGrid.Top, x, RoomGrid.Bottom);
            for (int y = RoomGrid.Top; y <= RoomGrid.Bottom; y += 32)
                g.DrawLine(grid, RoomGrid.Left, y, RoomGrid.Right, y);
        }
        if (pins.Count == 0 && !placed)
        {
            Center(g, "Click to place your first pin", 289, 18, white, true);
            Center(g, "Use the grid as a sketch of your room.", 324, 14, soft, false);
        }
        using (var font = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            for (int i = pins.Count - 1; i >= 0; --i)
            {
                var spot = pins[i];
                var p = RoomPoint(spot.X, spot.Y);
                if (i == 0) Dot(g, white, p.X, p.Y, 22);
                Dot(g, bg, p.X, p.Y, 19);
                Dot(g, RoomColor(MapStrength(spot,pins)), p.X, p.Y, 17);
                Pixels.Text(g, metric.SelectedIndex==0?spot.level+"%":"#"+(Scores().IndexOf(spot)+1), font, new Rectangle(p.X-18, p.Y-12, 36, 24),
                    bg, TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
        if (placed)
        {
            var p = RoomPoint(mapX, mapY);
            using (var pen = new Pen(white, 2))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawEllipse(pen, p.X-21, p.Y-21, 42, 42);
            }
            Dot(g, bg, p.X, p.Y, 10);
            Fill(g, white, p.X-6, p.Y-1, 13, 3);
            Fill(g, white, p.X-1, p.Y-6, 3, 13);
        }
        Dot(g, WeakSignal, 51, 507, 5);
        Txt(g, metric.SelectedIndex==0?"Weak":"Lower", 64, 494, 93, 14, soft);
        Dot(g, blue, 181, 507, 5);
        Txt(g, metric.SelectedIndex==0?"Fair":"Middle", 194, 494, 80, 14, soft);
        Dot(g, mint, 305, 507, 5);
        Txt(g, metric.SelectedIndex==0?"Strong":"Best", 318, 494, 102, 14, soft);
        Txt(g, pins.Count == 0 ? "Your measured spots will appear here."
            : "Best pin   " + ScoreText(pins[0])+"   /   " + pins[0].name, 45, 525, 383, 16, white, true);
        Txt(g, metric.SelectedIndex==0?"Dots are measured. Shading is an estimate.":"Pin numbers show rank. Shading estimates relative quality.", 45, 554, 388, 14, soft);
    }
}
