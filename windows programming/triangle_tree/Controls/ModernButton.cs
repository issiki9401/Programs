using System.ComponentModel;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    public enum ButtonVariant
    {
        Primary,
        Secondary,
        Ghost,
        Glass
    }

    /// <summary>
    /// Shadcn / Linear 現代化圓角按鈕：支援向量圖示、毛玻璃底圖模式、彈簧按壓回彈與點擊水波紋。
    /// </summary>
    public sealed class ModernButton : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private ButtonVariant _variant = ButtonVariant.Secondary;
        private VectorIcon _icon = VectorIcon.None;
        private bool _isHovered;
        private bool _isPressed;
        private float _cornerRadius = 10f;

        private readonly SmoothValue _hoverAnim = new(0f, 14f, 0.005f);
        private readonly SpringValue _scaleSpring = new(1.0f, 420f, 22f, 0.002f);

        private bool _rippleActive;
        private PointF _rippleCenter;
        private float _rippleProgress;

        private Func<Bitmap?>? _glassSourceProvider;
        private Bitmap? _glassBlurCache;

        public ModernButton()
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
        public ButtonVariant Variant
        {
            get => _variant;
            set { _variant = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public VectorIcon Icon
        {
            get => _icon;
            set { _icon = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float CornerRadius
        {
            get => _cornerRadius;
            set { _cornerRadius = value; Invalidate(); }
        }

        /// <summary>
        /// 為懸浮於畫布上的毛玻璃按鈕綁定底層畫布來源（例如收合後左上角展開按鈕）。
        /// </summary>
        public void BindGlassBackdrop(Func<Bitmap?> sourceProvider)
        {
            _glassSourceProvider = sourceProvider;
            Invalidate();
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            _hoverAnim.Target = _isPressed ? 1.0f : (_isHovered ? 0.85f : 0f);
            _scaleSpring.Target = _isPressed ? 0.95f : 1.0f;

            bool changed = _hoverAnim.Update(dt);
            changed |= _scaleSpring.Update(dt);

            if (_rippleActive)
            {
                _rippleProgress += dt * 2.5f;
                if (_rippleProgress >= 1f)
                {
                    _rippleActive = false;
                    _rippleProgress = 0f;
                }
                changed = true;
            }

            if (changed) Invalidate();
            return changed;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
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
            _isPressed = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = true;
                _rippleActive = true;
                _rippleCenter = new PointF(e.X, e.Y);
                _rippleProgress = 0f;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPressed)
            {
                _isPressed = false;
                _scaleSpring.Impulse(1.25f);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (BackdropPainter != null)
            {
                BackdropPainter(this, e.Graphics);
            }
            else if (_variant == ButtonVariant.Glass && _glassSourceProvider != null)
            {
                Bitmap? src = _glassSourceProvider();
                if (src != null)
                {
                    var srcBounds = new Rectangle(0, 0, src.Width, src.Height);
                    var intersect = Rectangle.Intersect(srcBounds, Bounds);
                    e.Graphics.Clear(_theme.WindowBg);
                    if (intersect.Width > 0 && intersect.Height > 0)
                    {
                        var dest = new Rectangle(intersect.X - Left, intersect.Y - Top, intersect.Width, intersect.Height);
                        e.Graphics.DrawImage(src, dest, intersect, GraphicsUnit.Pixel);
                    }
                    return;
                }
                e.Graphics.Clear(_theme.WindowBg);
            }
            else
            {
                e.Graphics.Clear(_theme.CardBg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float dpi = GraphicsExtensions.GetDpiScale(this);
            float scale = Math.Clamp(_scaleSpring.Current, 0.90f, 1.04f);

            float insetX = 1.5f * dpi + (1f - scale) * (Width * 0.5f);
            float insetY = 1.5f * dpi + (1f - scale) * (Height * 0.5f);
            float rectW = Math.Max(8f, Width - 3f * dpi - (1f - scale) * Width);
            float rectH = Math.Max(8f, Height - 3f * dpi - (1f - scale) * Height);
            float radius = _cornerRadius * dpi;

            var rect = new RectangleF(insetX, insetY, rectW, rectH);
            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, radius);

            // 若為獨立毛玻璃懸浮按鈕，重用 _glassBlurCache 繪製 StackBlur 底圖
            if (_variant == ButtonVariant.Glass && _glassSourceProvider != null)
            {
                StackBlur.UpdateBlurredRegion(_glassSourceProvider(), Bounds, ref _glassBlurCache, blurRadius: 6, downscale: 0.18f);
                if (_glassBlurCache != null)
                {
                    GraphicsState clipState = g.Save();
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(_glassBlurCache, new RectangleF(0f, 0f, Width, Height), new RectangleF(0f, 0f, _glassBlurCache.Width, _glassBlurCache.Height), GraphicsUnit.Pixel);
                    g.Restore(clipState);
                }
            }

            Color baseBg;
            Color hoverBg;
            Color textColor;

            switch (_variant)
            {
                case ButtonVariant.Primary:
                    baseBg = _theme.Accent;
                    hoverBg = _theme.AccentHover;
                    textColor = Color.White;
                    break;
                case ButtonVariant.Ghost:
                    baseBg = Color.FromArgb(0, _theme.ButtonBg);
                    hoverBg = _theme.ButtonHover;
                    textColor = _theme.TextPrimary;
                    break;
                case ButtonVariant.Glass:
                    baseBg = _theme.GlassTint;
                    hoverBg = ColorUtils.LerpRgb(_theme.GlassTint, _theme.ButtonHover, 0.45f);
                    textColor = _theme.TextPrimary;
                    break;
                default:
                    baseBg = _theme.ButtonBg;
                    hoverBg = _theme.ButtonHover;
                    textColor = _theme.TextPrimary;
                    break;
            }

            Color fillColor = ColorUtils.LerpRgb(baseBg, hoverBg, _hoverAnim.Current);
            using (var fillBrush = new SolidBrush(fillColor))
            {
                g.FillPath(fillBrush, path);
            }

            // 點擊水波紋
            if (_rippleActive)
            {
                GraphicsState state = g.Save();
                g.SetClip(path);
                float maxRadius = MathF.Sqrt(Width * Width + Height * Height);
                float r = maxRadius * Easing.EaseOutQuad(_rippleProgress);
                int rippleAlpha = Math.Clamp((int)(85 * (1f - _rippleProgress)), 0, 255);
                Color rippleColor = _variant == ButtonVariant.Primary
                    ? Color.FromArgb(rippleAlpha, Color.White)
                    : Color.FromArgb(rippleAlpha, _theme.Accent);

                using var rippleBrush = new SolidBrush(rippleColor);
                g.FillEllipse(rippleBrush, _rippleCenter.X - r, _rippleCenter.Y - r, r * 2f, r * 2f);
                g.Restore(state);
            }

            if (_variant == ButtonVariant.Secondary || _variant == ButtonVariant.Glass)
            {
                Color baseBorder = _variant == ButtonVariant.Glass ? _theme.GlassBorder : _theme.GlassCardBorder;
                Color border = ColorUtils.LerpRgb(baseBorder, _theme.Accent, _hoverAnim.Current * 0.45f);
                using var borderPen = new Pen(border, 1f);
                g.DrawPath(borderPen, path);
            }

            // 圖示與文字置中繪製（使用全域快取字型與共用 StringFormat）
            bool hasIcon = _icon != VectorIcon.None;
            bool hasText = !string.IsNullOrEmpty(Text);
            Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 12.2f, dpi, FontStyle.Bold);
            using var textBrush = new SolidBrush(textColor);

            float iconSize = 15f * dpi;
            float gap = (hasIcon && hasText) ? 6f * dpi : 0f;
            SizeF textSize = hasText ? g.MeasureString(Text, font) : SizeF.Empty;
            float totalW = (hasIcon ? iconSize : 0f) + gap + textSize.Width;

            float startX = rect.X + (rect.Width - totalW) * 0.5f;
            float centerY = rect.Y + rect.Height * 0.5f;

            if (hasIcon)
            {
                var iconBounds = new RectangleF(startX, centerY - iconSize * 0.5f, iconSize, iconSize);
                VectorIcons.Draw(g, _icon, iconBounds, textColor, 1.7f * dpi);
                startX += iconSize + gap;
            }

            if (hasText)
            {
                var textRect = new RectangleF(startX - 2f, rect.Y, textSize.Width + 4f, rect.Height);
                g.DrawString(Text, font, textBrush, textRect, GraphicsExtensions.SfCenter);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _glassBlurCache?.Dispose();
                _glassBlurCache = null;
            }
            base.Dispose(disposing);
        }
    }
}
