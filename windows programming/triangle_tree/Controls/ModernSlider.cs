using System.ComponentModel;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;

namespace triangle_tree.Controls
{
    /// <summary>
    /// Shadcn / Linear 風格手刻圓角滑桿：右上角附深色膠囊數值徽章、回復預設小按鈕（含平滑滑回與旋轉動效）。
    /// </summary>
    public sealed class ModernSlider : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private string _title = "參數";
        private string _unit = string.Empty;
        private float _minimum;
        private float _maximum = 100f;
        private float _value = 50f;
        private float _defaultValue = 50f;
        private bool _showResetButton;
        private bool _isInteger = true;
        private bool _isHovered;
        private bool _isDragging;
        private bool _isResetHovered;
        private float _resetSpinProgress;

        private readonly SmoothValue _visualValue = new(50f, 14f, 0.02f);
        private readonly SmoothValue _hoverAnim = new(0f, 15f, 0.005f);
        private readonly SmoothValue _trackAnim = new(0f, 16f, 0.005f);
        private readonly SmoothValue _tooltipAnim = new(0f, 18f, 0.005f);
        private readonly SpringValue _thumbScale = new(1.0f, 380f, 20f, 0.002f);
        private readonly SpringValue _badgePop = new(1.0f, 340f, 18f, 0.002f);

        public event EventHandler? ValueChanged;

        public ModernSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = new Size(256, 60);
            Cursor = Cursors.Hand;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<Control, Graphics>? BackdropPainter { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title
        {
            get => _title;
            set { _title = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Unit
        {
            get => _unit;
            set { _unit = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;
                if (_maximum < _minimum) _maximum = _minimum + 1f;
                Value = _value;
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Maximum
        {
            get => _maximum;
            set
            {
                _maximum = Math.Max(value, _minimum + 0.001f);
                Value = _value;
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsInteger
        {
            get => _isInteger;
            set { _isInteger = value; Value = _value; }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float DefaultValue
        {
            get => _defaultValue;
            set { _defaultValue = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowResetButton
        {
            get => _showResetButton;
            set { _showResetButton = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Value
        {
            get => _value;
            set
            {
                float clamped = Math.Clamp(value, _minimum, _maximum);
                if (_isInteger) clamped = MathF.Round(clamped);
                if (MathF.Abs(clamped - _value) > 1e-4f)
                {
                    _value = clamped;
                    _visualValue.Target = clamped;
                    _badgePop.Impulse(2.0f);
                    Invalidate();
                    ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// 立即設定數值並同步視覺位置（不觸發 ValueChanged 與滑動動畫）。
        /// </summary>
        public void SetValueSilent(float value)
        {
            float clamped = Math.Clamp(value, _minimum, _maximum);
            if (_isInteger) clamped = MathF.Round(clamped);
            _value = clamped;
            _visualValue.Snap(clamped);
            Invalidate();
        }

        /// <summary>
        /// 平滑滑動至指定數值（不觸發 ValueChanged，用於「重設全部」時呈現搖桿歸位動畫）。
        /// </summary>
        public void AnimateToValueSilent(float value)
        {
            float clamped = Math.Clamp(value, _minimum, _maximum);
            if (_isInteger) clamped = MathF.Round(clamped);
            _value = clamped;
            _visualValue.Target = clamped;
            _badgePop.Impulse(1.8f);
            if (_showResetButton)
            {
                _resetSpinProgress = 0.001f;
            }
            Invalidate();
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            bool thumbActive = (_isHovered && !_isResetHovered) || _isDragging;
            _hoverAnim.Target = thumbActive ? 1f : 0f;
            _trackAnim.Target = _isDragging ? 1f : (thumbActive ? 0.5f : 0f);
            _tooltipAnim.Target = _isDragging ? 1f : 0f;
            _thumbScale.Target = _isDragging ? 1.24f : (thumbActive ? 1.12f : 1.0f);
            _badgePop.Target = 1.0f;

            bool changed = _visualValue.Update(dt);
            changed |= _hoverAnim.Update(dt);
            changed |= _trackAnim.Update(dt);
            changed |= _tooltipAnim.Update(dt);
            changed |= _thumbScale.Update(dt);
            changed |= _badgePop.Update(dt);

            if (_resetSpinProgress > 0f)
            {
                _resetSpinProgress += dt / 0.38f;
                if (_resetSpinProgress >= 1f)
                {
                    _resetSpinProgress = 0f;
                }
                changed = true;
            }

            if (changed) Invalidate();
            return changed;
        }

        private RectangleF GetTrackRect(float dpi)
        {
            float padX = 16f * dpi;
            float thickness = (6f + _trackAnim.Current * 2f) * dpi;
            float centerY = Height - 17f * dpi;
            return new RectangleF(padX, centerY - thickness * 0.5f, Math.Max(16f, Width - padX * 2f), thickness);
        }

        private RectangleF GetResetButtonRect(float dpi)
        {
            if (!_showResetButton) return RectangleF.Empty;
            float btnSize = 21f * dpi;
            float x = Width - btnSize - 4f * dpi;
            float y = 16f * dpi - btnSize * 0.5f;
            return new RectangleF(x, y, btnSize, btnSize);
        }

        private void UpdateValueFromX(int mouseX)
        {
            float dpi = GraphicsExtensions.GetDpiScale(this);
            var track = GetTrackRect(dpi);
            float ratio = Math.Clamp((mouseX - track.Left) / track.Width, 0f, 1f);
            float target = _minimum + (_maximum - _minimum) * ratio;
            Value = target;
            // 拖曳時緊貼游標，無延遲感
            _visualValue.Snap(_value);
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
            if (_isResetHovered)
            {
                _isResetHovered = false;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (_showResetButton)
            {
                float dpi = GraphicsExtensions.GetDpiScale(this);
                RectangleF hitRect = GetResetButtonRect(dpi);
                hitRect.Inflate(3f * dpi, 3f * dpi);
                if (hitRect.Contains(e.Location))
                {
                    _resetSpinProgress = 0.001f;
                    _thumbScale.Impulse(2.2f);
                    _badgePop.Impulse(2.2f);
                    // 觸發平滑滑回預設值動畫（不呼叫 _visualValue.Snap）
                    Value = _defaultValue;
                    Invalidate();
                    return;
                }
            }

            _isDragging = true;
            Capture = true;
            _thumbScale.Impulse(1.8f);
            UpdateValueFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                UpdateValueFromX(e.X);
                return;
            }

            if (_showResetButton)
            {
                float dpi = GraphicsExtensions.GetDpiScale(this);
                RectangleF hitRect = GetResetButtonRect(dpi);
                hitRect.Inflate(3f * dpi, 3f * dpi);
                bool hoveredNow = hitRect.Contains(e.Location);
                if (hoveredNow != _isResetHovered)
                {
                    _isResetHovered = hoveredNow;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                Capture = false;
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
            Font titleFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 12.5f, dpi, FontStyle.Regular);
            Font valueFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 11.5f, dpi, FontStyle.Bold);
            Font tipFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 11f, dpi, FontStyle.Bold);

            string valueText = _isInteger
                ? $"{MathF.Round(_value):0}{_unit}"
                : $"{_value:0.0}{_unit}";

            // 左側標題文字
            using (var titleBrush = new SolidBrush(_theme.TextSecondary))
            {
                var titleRect = new RectangleF(4f * dpi, 5f * dpi, Width * 0.56f, 22f * dpi);
                g.DrawString(_title, titleFont, titleBrush, titleRect, GraphicsExtensions.SfLeftCenter);
            }

            // 右上角回復預設值小圖示按鈕
            RectangleF resetRect = GetResetButtonRect(dpi);
            if (_showResetButton)
            {
                bool isDefault = MathF.Abs(_value - _defaultValue) < 1e-3f;
                Color btnBg = _isResetHovered ? _theme.ButtonHover : _theme.BadgeBg;
                Color btnBorder = _isResetHovered ? _theme.Accent : _theme.BadgeBorder;
                Color iconColor = _isResetHovered
                    ? _theme.AccentHover
                    : (isDefault ? _theme.TextMuted : _theme.TextSecondary);

                using (var btnPath = GraphicsExtensions.CreateRoundedRectPath(resetRect, 6.5f * dpi))
                using (var btnBrush = new SolidBrush(btnBg))
                using (var btnPen = new Pen(btnBorder, 1f))
                {
                    g.FillPath(btnBrush, btnPath);
                    g.DrawPath(btnPen, btnPath);
                }

                float spinDeg = _resetSpinProgress > 0f
                    ? -360f * Easing.EaseOutCubic(_resetSpinProgress)
                    : 0f;

                var iconRect = new RectangleF(
                    resetRect.X + 4f * dpi,
                    resetRect.Y + 4f * dpi,
                    resetRect.Width - 8f * dpi,
                    resetRect.Height - 8f * dpi);
                VectorIcons.Draw(g, VectorIcon.Reset, iconRect, iconColor, 1.55f * dpi, spinDeg);
            }

            // 右上角深色圓角膠囊數值徽章
            SizeF valSize = g.MeasureString(valueText, valueFont);
            float popScale = Math.Clamp(_badgePop.Current, 0.94f, 1.15f);
            float badgeW = (valSize.Width + 13f * dpi) * popScale;
            float badgeH = 21f * dpi * popScale;
            float badgeRight = _showResetButton ? (resetRect.Left - 5f * dpi) : (Width - 4f * dpi);
            float badgeX = badgeRight - badgeW;
            float badgeY = (16f * dpi) - badgeH * 0.5f;
            var badgeRect = new RectangleF(badgeX, badgeY, badgeW, badgeH);

            Color badgeBorder = ColorUtils.LerpRgb(_theme.BadgeBorder, _theme.Accent, _hoverAnim.Current * 0.5f);
            using (var badgePath = GraphicsExtensions.CreateRoundedRectPath(badgeRect, 7f * dpi))
            using (var badgeBrush = new SolidBrush(_theme.BadgeBg))
            using (var badgePen = new Pen(badgeBorder, 1f))
            using (var valBrush = new SolidBrush(_theme.TextPrimary))
            {
                g.FillPath(badgeBrush, badgePath);
                g.DrawPath(badgePen, badgePath);
                g.DrawString(valueText, valueFont, valBrush, badgeRect, GraphicsExtensions.SfCenter);
            }

            // 圓角滑軌與填滿進度（位置採用平滑補間 _visualValue，讓回復預設時具備優雅滑行動畫）
            RectangleF track = GetTrackRect(dpi);
            float ratio = (_visualValue.Current - _minimum) / Math.Max(0.0001f, _maximum - _minimum);
            ratio = Math.Clamp(ratio, 0f, 1f);
            float trackRadius = track.Height * 0.5f;

            using (var trackPath = GraphicsExtensions.CreateRoundedRectPath(track, trackRadius))
            using (var trackBrush = new SolidBrush(_theme.SliderTrack))
            {
                g.FillPath(trackBrush, trackPath);
            }

            float fillW = track.Width * ratio;
            if (fillW > 1.5f)
            {
                var fillRect = new RectangleF(track.X, track.Y, fillW, track.Height);
                using var fillPath = GraphicsExtensions.CreateRoundedRectPath(fillRect, trackRadius);
                if (fillW >= 4f)
                {
                    using var fillBrush = new LinearGradientBrush(
                        new PointF(fillRect.Left, fillRect.Top),
                        new PointF(fillRect.Right, fillRect.Bottom),
                        _theme.Accent,
                        _theme.AccentHover);
                    g.FillPath(fillBrush, fillPath);
                }
                else
                {
                    using var fillBrush = new SolidBrush(_theme.Accent);
                    g.FillPath(fillBrush, fillPath);
                }
            }

            // 純白實心圓形拇指搭配強調色細外環
            float thumbX = track.Left + fillW;
            float thumbY = track.Top + track.Height * 0.5f;
            float baseRadius = 7.5f * dpi;
            float radius = baseRadius * Math.Clamp(_thumbScale.Current, 0.85f, 1.45f);

            if (_hoverAnim.Current > 0.02f)
            {
                float haloRadius = radius + 5.5f * dpi * _hoverAnim.Current;
                int haloAlpha = Math.Clamp((int)(68 * _hoverAnim.Current), 0, 255);
                using var haloBrush = new SolidBrush(Color.FromArgb(haloAlpha, _theme.Accent));
                g.FillEllipse(haloBrush, thumbX - haloRadius, thumbY - haloRadius, haloRadius * 2f, haloRadius * 2f);
            }

            using (var thumbBrush = new SolidBrush(Color.White))
            using (var thumbPen = new Pen(_theme.Accent, 2f * dpi))
            {
                g.FillEllipse(thumbBrush, thumbX - radius, thumbY - radius, radius * 2f, radius * 2f);
                g.DrawEllipse(thumbPen, thumbX - radius, thumbY - radius, radius * 2f, radius * 2f);
            }

            // 拖曳時在拇指上方顯示即時浮動氣泡
            float tipFactor = Math.Clamp(_tooltipAnim.Current, 0f, 1f);
            if (tipFactor > 0.04f)
            {
                SizeF tipSize = g.MeasureString(valueText, tipFont);
                float tipW = tipSize.Width + 13f * dpi;
                float tipH = 20f * dpi;
                float tipX = Math.Clamp(thumbX - tipW * 0.5f, 4f, Math.Max(4f, Width - tipW - 4f));
                float tipY = Math.Max(1f, thumbY - radius - tipH - 6f * dpi + (1f - tipFactor) * 4f * dpi);

                int tipBgAlpha = Math.Clamp((int)(240 * tipFactor), 0, 255);
                int tipTextAlpha = Math.Clamp((int)(255 * tipFactor), 0, 255);

                var tipRect = new RectangleF(tipX, tipY, tipW, tipH);
                using var tipPath = GraphicsExtensions.CreateRoundedRectPath(tipRect, 6f * dpi);
                using var tipBgBrush = new SolidBrush(Color.FromArgb(tipBgAlpha, _theme.TooltipBg));
                using var tipTextBrush = new SolidBrush(Color.FromArgb(tipTextAlpha, _theme.TooltipText));

                g.FillPath(tipBgBrush, tipPath);

                float arrowX = Math.Clamp(thumbX, tipX + 6f * dpi, tipX + tipW - 6f * dpi);
                float arrowY = tipRect.Bottom - 0.5f;
                PointF[] arrow =
                [
                    new PointF(arrowX - 3.5f * dpi, arrowY),
                    new PointF(arrowX + 3.5f * dpi, arrowY),
                    new PointF(arrowX, arrowY + 4f * dpi)
                ];
                g.FillPolygon(tipBgBrush, arrow);
                g.DrawString(valueText, tipFont, tipTextBrush, tipRect, GraphicsExtensions.SfCenter);
            }
        }
    }
}
