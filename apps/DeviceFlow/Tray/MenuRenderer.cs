using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeviceFlow.Tray;

/// <summary>Draws the tray menu in light or dark colours to match the app.</summary>
internal sealed class MenuRenderer : ToolStripProfessionalRenderer
{
    private readonly Palette _palette;

    private MenuRenderer(Palette palette) : base(new Colors(palette))
    {
        _palette = palette;
        RoundedEdges = false;
    }

    public static MenuRenderer Create(bool dark) => new(dark ? Palette.Dark : Palette.Light);

    public Color TextColor => _palette.Text;

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _palette.Text : _palette.DisabledText;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = _palette.Text;
        base.OnRenderArrow(e);
    }

    // The built-in check mark is always black, which disappears on a dark menu, so draw our own.
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(_palette.Check, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float x = r.Left, y = r.Top, w = r.Width, h = r.Height;
        g.DrawLines(pen, new[]
        {
            new PointF(x + w * 0.22f, y + h * 0.52f),
            new PointF(x + w * 0.42f, y + h * 0.72f),
            new PointF(x + w * 0.78f, y + h * 0.30f),
        });
    }

    internal sealed record Palette(Color Background, Color Text, Color DisabledText, Color Highlight, Color HighlightBorder, Color Separator, Color Border, Color Check)
    {
        public static readonly Palette Light = new(
            Color.White, Color.FromArgb(27, 27, 27), Color.FromArgb(150, 150, 150),
            Color.FromArgb(229, 239, 249), Color.FromArgb(153, 201, 239), Color.FromArgb(220, 220, 220),
            Color.FromArgb(200, 200, 200), Color.FromArgb(0, 103, 192));

        public static readonly Palette Dark = new(
            Color.FromArgb(43, 43, 43), Color.White, Color.FromArgb(130, 130, 130),
            Color.FromArgb(61, 61, 61), Color.FromArgb(80, 80, 80), Color.FromArgb(70, 70, 70),
            Color.FromArgb(70, 70, 70), Color.FromArgb(96, 205, 255));
    }

    private sealed class Colors : ProfessionalColorTable
    {
        private readonly Palette _p;

        public Colors(Palette p)
        {
            _p = p;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground => _p.Background;
        public override Color ImageMarginGradientBegin => _p.Background;
        public override Color ImageMarginGradientMiddle => _p.Background;
        public override Color ImageMarginGradientEnd => _p.Background;
        public override Color MenuBorder => _p.Border;
        public override Color MenuItemBorder => _p.HighlightBorder;
        public override Color MenuItemSelected => _p.Highlight;
        public override Color MenuItemSelectedGradientBegin => _p.Highlight;
        public override Color MenuItemSelectedGradientEnd => _p.Highlight;
        public override Color MenuItemPressedGradientBegin => _p.Highlight;
        public override Color MenuItemPressedGradientEnd => _p.Highlight;
        public override Color SeparatorDark => _p.Separator;
        public override Color SeparatorLight => _p.Background;
        public override Color CheckBackground => _p.Background;
        public override Color CheckSelectedBackground => _p.Highlight;
        public override Color CheckPressedBackground => _p.Highlight;
    }
}
