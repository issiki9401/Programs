using System.ComponentModel;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 雙欄調色盤圓角預設按鈕：帶有圓形雙色漸層色票預覽、Indigo 選中框線與安全縮放內距（Hover 不切邊）。
    /// </summary>
    public sealed class PaletteChip : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private PalettePreset? _preset;
        private bool _isSelected;
        private bool _isHovered;

        private readonly SmoothValue _hoverAnim = new(0f, 15f, 0.005f);
        private readonly SmoothValue _selectAnim = new(0f, 14f, 0.005f);
        private readonly SpringValue _scaleSpring = new(1.0f, 400f, 22f, 0.002f);

        public PaletteChip()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = new Size(124, 38);
            Cursor = Cursors.Hand;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<Control, Graphics>? BackdropPainter { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PalettePreset? Preset
        {
            get => _preset;
            set { _preset = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    if (value) _scaleSpring.Impulse(-1.3f);
                    Invalidate();
                }
            }
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            _hoverAnim.Target = _isHovered ? 1f : 0f;
            _selectAnim.Target = _isSelected ? 1f : 0f;
            _scaleSpring.Target = _isHovered ? 1.02f : 1.0f;

            bool changed = _hoverAnim.Update(dt);
            changed |= _selectAnim.Update(dt);
            changed |= _scaleSpring.Update(dt);
            if (changed) Invalidate();
            return changed;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (BackdropPainter != null)
            {
                BackdropPainter(this, e.Graphics);
            }
            else
            {
                e.Graphics.Clear(_theme.CardBg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_preset == null) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float dpi = GraphicsExtensions.GetDpiScale(this);
            // 預留 3px 安全內距，確保 Hover 放大時四邊圓角與亮框完整顯示不被裁切
            float baseInset = 3f * dpi;
            float baseW = Math.Max(12f, Width - baseInset * 2f);
            float baseH = Math.Max(12f, Height - baseInset * 2f);
            float scale = Math.Clamp(_scaleSpring.Current, 0.94f, 1.025f);

            float rw = baseW * scale;
            float rh = baseH * scale;
            float rx = Math.Max(1.2f * dpi, (Width - rw) * 0.5f);
            float ry = Math.Max(1.2f * dpi, (Height - rh) * 0.5f);
            rw = Math.Min(rw, Width - rx * 2f);
            rh = Math.Min(rh, Height - ry * 2f);

            var rect = new RectangleF(rx, ry, rw, rh);

            Color idleBg = ColorUtils.LerpRgb(_theme.ButtonBg, _theme.ButtonHover, _hoverAnim.Current);
            Color selectedBg = ColorUtils.LerpRgb(_theme.ButtonBg, _theme.Accent, _theme.Mode == ThemeMode.Dark ? 0.25f : 0.14f);
            Color bg = ColorUtils.LerpRgb(idleBg, selectedBg, _selectAnim.Current);

            Color borderIdle = ColorUtils.LerpRgb(_theme.GlassCardBorder, _theme.Accent, _hoverAnim.Current * 0.4f);
            Color border = ColorUtils.LerpRgb(borderIdle, _theme.Accent, _selectAnim.Current);

            using (var path = GraphicsExtensions.CreateRoundedRectPath(rect, 9f * dpi))
            using (var bgBrush = new SolidBrush(bg))
            using (var borderPen = new Pen(border, _isSelected ? 1.5f : 1f))
            {
                g.FillPath(bgBrush, path);
                g.DrawPath(borderPen, path);
            }

            // 圓形漸層色票預覽
            float dotSize = 15.5f * dpi;
            float dotX = rect.X + 8f * dpi;
            float dotY = rect.Y + (rect.Height - dotSize) * 0.5f;
            var dotRect = new RectangleF(dotX, dotY, dotSize, dotSize);

            if (_preset.IsRainbow)
            {
                using var dotBrush = new LinearGradientBrush(
                    dotRect,
                    Color.FromArgb(244, 63, 94),
                    Color.FromArgb(99, 102, 241),
                    LinearGradientMode.ForwardDiagonal);
                var blend = new ColorBlend
                {
                    Colors = [Color.FromArgb(244, 63, 94), Color.FromArgb(250, 204, 21), Color.FromArgb(34, 197, 94), Color.FromArgb(99, 102, 241)],
                    Positions = [0f, 0.35f, 0.68f, 1f]
                };
                dotBrush.InterpolationColors = blend;
                g.FillEllipse(dotBrush, dotRect);
            }
            else
            {
                using var dotBrush = new LinearGradientBrush(dotRect, _preset.TrunkColor, _preset.LeafColor, LinearGradientMode.ForwardDiagonal);
                g.FillEllipse(dotBrush, dotRect);
            }

            using (var dotBorder = new Pen(Color.FromArgb(140, Color.White), 1f))
            {
                g.DrawEllipse(dotBorder, dotRect);
            }

            // 調色盤名稱
            Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11.8f, dpi, _isSelected ? FontStyle.Bold : FontStyle.Regular);
            using var textBrush = new SolidBrush(_isSelected ? _theme.TextPrimary : _theme.TextSecondary);
            float textX = dotRect.Right + 6.5f * dpi;
            var textRect = new RectangleF(textX, rect.Y, Math.Max(20f, rect.Right - textX - 4f), rect.Height);
            g.DrawString(_preset.Name, font, textBrush, textRect, GraphicsExtensions.SfLeftCenter);
        }
    }
}
