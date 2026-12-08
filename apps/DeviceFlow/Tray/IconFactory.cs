using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace DeviceFlow.Tray;

/// <summary>Draws the app's icon at runtime, so the project needs no image files.</summary>
internal static class IconFactory
{
    private static readonly Color Accent = Color.FromArgb(0, 103, 192);
    private static readonly Color Muted = Color.FromArgb(118, 118, 118);

    /// <param name="active">Blue when Bluetooth is on, grey when it's off.</param>
    public static Icon Create(bool active, int size = 32)
    {
        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var background = new SolidBrush(active ? Accent : Muted);
            g.FillEllipse(background, 1, 1, size - 2, size - 2);

            // "Devices" glyph (a monitor with a phone) from the Windows icon font.
            using var font = new Font("Segoe MDL2 Assets", size * 0.48f, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("", font, Brushes.White, new RectangleF(0, 1, size, size), format);
        }

        var handle = bitmap.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(handle).Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
