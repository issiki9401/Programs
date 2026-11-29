using System.ComponentModel;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 圓角雙欄自訂色票選擇器：顯示色票預覽、名稱與 Hex 色碼，具備安全內距確保 Hover 放大不被裁切。
    /// </summary>
    public sealed class ColorSwatch : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private string _label = "色彩";
        private Color _selectedColor = Color.Crimson;
        private bool _isHovered;
        private bool _isActive;

        private readonly SmoothValue _hoverAnim = new(0f, 16f, 0.005f);
        private readonly SmoothValue _activeAnim = new(0f, 16f, 0.005f);
        private readonly SpringValue _scaleSpring = new(1.0f, 400f, 22f, 0.002f);

        public event EventHandler? ColorChanged;
        public event EventHandler? PickerRequested;

        public ColorSwatch()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = new Size(124, 42);
            Cursor = Cursors.Hand;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<Control, Graphics>? BackdropPainter { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Label
        {
            get => _label;
            set { _label = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsActive
        {
            get => _isActive;
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Invalidate();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color SelectedColor
        {
            get => _selectedColor;
            set
            {
                if (_selectedColor.ToArgb() != value.ToArgb())
                {
                    _selectedColor = value;
                    _scaleSpring.Impulse(-1.6f);
                    Invalidate();
                    ColorChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public void SetColorSilent(Color color)
        {
            _selectedColor = color;
            Invalidate();
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            _hoverAnim.Target = _isHovered ? 1f : 0f;
            _activeAnim.Target = _isActive ? 1f : 0f;
            _scaleSpring.Target = _isHovered ? 1.02f : 1.0f;

            bool changed = _hoverAnim.Update(dt);
            changed |= _activeAnim.Update(dt);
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

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            _scaleSpring.Impulse(-1.8f);
            if (PickerRequested != null)
            {
                PickerRequested.Invoke(this, EventArgs.Empty);
                return;
            }

            using var dlg = new ColorDialog
            {
                Color = _selectedColor,
                FullOpen = true
            };
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                SelectedColor = dlg.Color;
            }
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
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float dpi = GraphicsExtensions.GetDpiScale(this);
            // 預留 3px 安全內距，防止 Hover 放大與高光邊框在邊緣被切斷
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

            var cardRect = new RectangleF(rx, ry, rw, rh);
            Color idleBg = ColorUtils.LerpRgb(_theme.ButtonBg, _theme.ButtonHover, _hoverAnim.Current);
            Color activeBg = ColorUtils.LerpRgb(_theme.ButtonBg, _theme.Accent, _theme.Mode == ThemeMode.Dark ? 0.24f : 0.14f);
            Color bg = ColorUtils.LerpRgb(idleBg, activeBg, _activeAnim.Current);

            float borderMix = Math.Clamp(MathF.Max(_hoverAnim.Current, _activeAnim.Current), 0f, 1f);
            Color border = ColorUtils.LerpRgb(_theme.GlassCardBorder, _theme.Accent, borderMix);

            using (var cardPath = GraphicsExtensions.CreateRoundedRectPath(cardRect, 9f * dpi))
            using (var bgBrush = new SolidBrush(bg))
            using (var borderPen = new Pen(border, _isActive ? 1.5f : 1f))
            {
                g.FillPath(bgBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // 圓角色票預覽
            float pad = 6.5f * dpi;
            float boxSize = Math.Max(14f, cardRect.Height - pad * 2f);
            var swatchRect = new RectangleF(cardRect.X + pad, cardRect.Y + pad, boxSize, boxSize);

            using (var swatchBrush = new SolidBrush(_selectedColor))
            using (var swatchPen = new Pen(Color.FromArgb(145, Color.White), 1.1f))
            {
                g.FillEllipse(swatchBrush, swatchRect);
                g.DrawEllipse(swatchPen, swatchRect);
            }

            // 標籤＋Hex 色碼
            float textX = swatchRect.Right + 6.5f * dpi;
            float textW = Math.Max(20f, cardRect.Right - textX - 4f * dpi);
            Font labelFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11.5f, dpi, FontStyle.Bold);
            Font hexFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 9.8f, dpi, FontStyle.Regular);
            using var textBrush = new SolidBrush(_theme.TextPrimary);
            using var hexBrush = new SolidBrush(_theme.TextMuted);

            g.DrawString(_label, labelFont, textBrush, new RectangleF(textX, cardRect.Y + 3f * dpi, textW, 16f * dpi));
            string hex = $"#{_selectedColor.R:X2}{_selectedColor.G:X2}{_selectedColor.B:X2}";
            g.DrawString(hex, hexFont, hexBrush, new RectangleF(textX, cardRect.Y + 18f * dpi, textW, 14f * dpi));
        }
    }
}
