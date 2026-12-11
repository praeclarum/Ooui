using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Relay.ViewModels;

namespace Relay.Maui;

/// <summary>
/// A horizontal bar chart for a <see cref="GraphicsView"/>: label, bar and number per row, in the app's theme
/// colors. Plain Microsoft.Maui.Graphics: it draws the same on every platform.
/// </summary>
public sealed class BarChartDrawable : IDrawable
{
    const float LabelWidth = 138;
    const float ValueWidth = 36;

    public IReadOnlyList<ChartBar> Bars { get; set; } = [];

    /// <summary>The bar the agent tapped, drawn in full color; the others are lighter.</summary>
    public ChartBar? Selected { get; set; }

    RectF area;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        area = dirtyRect;
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var ink = Color.FromArgb(dark ? "#E8ECF3" : "#141B2B");
        var muted = Color.FromArgb(dark ? "#9AA4B5" : "#586174");
        var track = Color.FromArgb(dark ? "#263042" : "#EEF0F4");
        var accent = Color.FromArgb(dark ? "#7B93FF" : "#3B5BDB");
        if (Bars.Count == 0)
        {
            canvas.FontColor = muted;
            canvas.FontSize = 14;
            canvas.DrawString("No tickets yet.", dirtyRect.X, dirtyRect.Y, dirtyRect.Width, dirtyRect.Height, HorizontalAlignment.Left, VerticalAlignment.Center);
            return;
        }

        var max = Math.Max(1, Bars.Max(bar => bar.Value));
        var row = dirtyRect.Height / Bars.Count;
        var barHeight = Math.Min(22, row * 0.6f);
        var trackWidth = Math.Max(10, dirtyRect.Width - LabelWidth - ValueWidth);
        for (var i = 0; i < Bars.Count; i++)
        {
            var bar = Bars[i];
            var middle = dirtyRect.Top + row * i + row / 2;
            var faded = Selected is not null && Selected != bar;

            canvas.FontSize = 13;
            canvas.FontColor = faded ? muted : ink;
            canvas.DrawString(bar.Label, dirtyRect.Left, middle - row / 2, LabelWidth - 12, row, HorizontalAlignment.Left, VerticalAlignment.Center);

            canvas.FillColor = track;
            canvas.FillRoundedRectangle(dirtyRect.Left + LabelWidth, middle - barHeight / 2, trackWidth, barHeight, barHeight / 2);
            var width = trackWidth * bar.Value / max;
            if (width > 0)
            {
                canvas.FillColor = faded ? accent.WithAlpha(0.45f) : accent;
                canvas.FillRoundedRectangle(dirtyRect.Left + LabelWidth, middle - barHeight / 2, Math.Max(width, barHeight), barHeight, barHeight / 2);
            }

            canvas.FontColor = ink;
            canvas.DrawString(bar.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                dirtyRect.Right - ValueWidth, middle - row / 2, ValueWidth, row, HorizontalAlignment.Right, VerticalAlignment.Center);
        }
    }

    /// <summary>The bar in the row under a point of the last drawing.</summary>
    public ChartBar? BarAt(PointF point)
    {
        if (Bars.Count == 0 || area.Height <= 0 || point.Y < area.Top || point.Y > area.Bottom)
            return null;
        var index = (int)((point.Y - area.Top) / (area.Height / Bars.Count));
        return index >= 0 && index < Bars.Count ? Bars[index] : null;
    }
}
