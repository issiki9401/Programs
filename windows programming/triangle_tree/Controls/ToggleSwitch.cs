using System.ComponentModel;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;

namespace triangle_tree.Controls
{
    /// <summary>
    /// Shadcn / Linear 現代扁平化膠囊開關控制項，具備流暢彈簧滑塊與標題右側驚嘆號說明圖示。
    /// </summary>
    public sealed class ToggleSwitch : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private string _label = "選項";
        private string? _infoTooltipText;
        private bool _checked;
        private bool _isHovered;
        private bool _isInfoHovered;
        private RectangleF _infoIconRect = RectangleF.Empty;
        private RectangleF _infoHitRect = RectangleF.Empty;

        private readonly SpringValue _toggleSpring = new(0f, 380f, 22f, 0.002f);
        private readonly SmoothValue _hoverAnim = new(0f, 14f, 0.005f);

        public event EventHandler? CheckedChanged;
        public event Action<ToggleSwitch, bool>? InfoHoverChanged;

        public ToggleSwitch()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = new Size(256, 34);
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
        public string? InfoTooltipText
        {
            get => _infoTooltipText;
            set { _infoTooltipText = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    _toggleSpring.Target = _checked ? 1f : 0f;
                    Invalidate();
                    CheckedChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public void SetCheckedSilent(bool value)
        {
            _checked = value;
            _toggleSpring.Snap(value ? 1f : 0f);
            Invalidate();
        }

        /// <summary>
        /// 回傳驚嘆號圖示中心點的螢幕座標，供懸浮說明氣泡精準緊貼定位。
        /// </summary>
        public Point GetInfoIconScreenCenter()
        {
            if (!_infoIconRect.IsEmpty)
            {
                var local = new Point(
                    (int)MathF.Round(_infoIconRect.X + _infoIconRect.Width * 0.5f),
                    (int)MathF.Round(_infoIconRect.Y + _infoIconRect.Height * 0.5f));
                return PointToScreen(local);
            }
            return PointToScreen(new Point(Width / 2, Height / 2));
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            _toggleSpring.Target = _checked ? 1f : 0f;
            _hoverAnim.Target = (_isHovered && !_isInfoHovered) ? 1f : 0f;

            bool changed = _toggleSpring.Update(dt);
            changed |= _hoverAnim.Update(dt);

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
            if (_isInfoHovered)
            {
                _isInfoHovered = false;
                Invalidate();
                InfoHoverChanged?.Invoke(this, false);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!string.IsNullOrEmpty(_infoTooltipText) && !_infoHitRect.IsEmpty)
            {
                bool hovered = _infoHitRect.Contains(e.Location);
                if (hovered != _isInfoHovered)
                {
                    _isInfoHovered = hovered;
                    Invalidate();
                    InfoHoverChanged?.Invoke(this, _isInfoHovered);
                }
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            if (!string.IsNullOrEmpty(_infoTooltipText) && !_infoHitRect.IsEmpty && _infoHitRect.Contains(e.Location))
            {
                return;
            }

            Checked = !Checked;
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

            // Hover 微底色
            if (_hoverAnim.Current > 0.02f)
            {
                var hoverRect = new RectangleF(0f, 1f, Width - 1f, Height - 2f);
                int alpha = Math.Clamp((int)(32 * _hoverAnim.Current), 0, 255);
                using var hoverPath = GraphicsExtensions.CreateRoundedRectPath(hoverRect, 8f * dpi);
                using var hoverBrush = new SolidBrush(Color.FromArgb(alpha, _theme.Accent));
                g.FillPath(hoverBrush, hoverPath);
            }

            float switchW = 42f * dpi;
            float switchH = 22f * dpi;

            // 左側標題文字＋選配驚嘆號說明圖示
            Font labelFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 12.5f, dpi, FontStyle.Regular);
            using (var textBrush = new SolidBrush(_checked ? _theme.TextPrimary : _theme.TextSecondary))
            {
                float textX = 4f * dpi;
                float maxTextW = Math.Max(20f, Width - switchW - 14f * dpi);
                var textRect = new RectangleF(textX, 0f, maxTextW, Height);
                g.DrawString(_label, labelFont, textBrush, textRect, GraphicsExtensions.SfLeftCenter);

                if (!string.IsNullOrEmpty(_infoTooltipText))
                {
                    SizeF labelSize = g.MeasureString(_label, labelFont);
                    float iconSize = 15f * dpi;
                    float iconX = Math.Min(Width - switchW - iconSize - 10f * dpi, textX + labelSize.Width + 5f * dpi);
                    float iconY = (Height - iconSize) * 0.5f;
                    _infoIconRect = new RectangleF(iconX, iconY, iconSize, iconSize);

                    _infoHitRect = _infoIconRect;
                    _infoHitRect.Inflate(4f * dpi, 4f * dpi);

                    if (_isInfoHovered)
                    {
                        var haloRect = _infoIconRect;
                        haloRect.Inflate(2.5f * dpi, 2.5f * dpi);
                        using var haloBrush = new SolidBrush(_theme.AccentSoftStrong);
                        g.FillEllipse(haloBrush, haloRect);
                    }

                    Color iconColor = _isInfoHovered ? _theme.AccentHover : _theme.TextMuted;
                    VectorIcons.Draw(g, VectorIcon.InfoExclamation, _infoIconRect, iconColor, 1.45f * dpi);
                }
                else
                {
                    _infoIconRect = RectangleF.Empty;
                    _infoHitRect = RectangleF.Empty;
                }
            }

            // 右側扁平化圓角膠囊
            float switchX = Width - switchW - 4f * dpi;
            float switchY = (Height - switchH) * 0.5f;
            var capsuleRect = new RectangleF(switchX, switchY, switchW, switchH);

            float t = Math.Clamp(_toggleSpring.Current, 0f, 1f);
            Color trackColor = ColorUtils.LerpRgb(_theme.ToggleOff, _theme.Accent, t);
            using (var capsulePath = GraphicsExtensions.CreateRoundedRectPath(capsuleRect, switchH * 0.5f))
            using (var capsuleBrush = new SolidBrush(trackColor))
            {
                g.FillPath(capsuleBrush, capsulePath);
            }

            // 白色滑塊（帶速度感微拉伸）
            float knobBase = 16f * dpi;
            float stretch = Math.Clamp(MathF.Abs(_toggleSpring.Velocity) * 0.9f, 0f, 4.5f) * dpi;
            float knobW = knobBase + stretch;
            float knobH = knobBase - stretch * 0.15f;

            float pad = 3f * dpi;
            float travel = switchW - knobW - pad * 2f;
            float knobX = switchX + pad + Math.Max(0f, travel) * Math.Clamp(_toggleSpring.Current, -0.04f, 1.04f);
            knobX = Math.Clamp(knobX, switchX + pad, switchX + switchW - knobW - pad);
            float knobY = switchY + (switchH - knobH) * 0.5f;

            using var knobPath = GraphicsExtensions.CreateRoundedRectPath(new RectangleF(knobX, knobY, knobW, knobH), knobH * 0.5f);
            using var knobBrush = new SolidBrush(Color.White);
            g.FillPath(knobBrush, knobPath);
        }
    }
}
