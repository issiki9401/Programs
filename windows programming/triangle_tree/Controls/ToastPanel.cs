using System.Drawing.Drawing2D;
using triangle_tree.Animation;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 懸浮毛玻璃提示氣泡（純 GDI+ 繪製於 TreeCanvas 表面，重用模糊 Bitmap 與快取字型）。
    /// </summary>
    public sealed class ToastOverlay : IDisposable
    {
        private string _message = string.Empty;
        private float _remainingSeconds;
        private bool _visible;
        private Bitmap? _blurredCache;
        private readonly SmoothValue _opacityAnim = new(0f, 13f, 0.01f);
        private readonly SpringValue _slideSpring = new(-14f, 340f, 20f, 0.05f);

        public bool IsVisible => _visible || _opacityAnim.Current > 0.02f;

        /// <summary>
        /// 顯示提示訊息，預設停留 2.2 秒後平滑淡出。
        /// </summary>
        public void ShowMessage(string text, float durationSeconds = 2.2f)
        {
            _message = text;
            _remainingSeconds = durationSeconds;
            _visible = true;
            _opacityAnim.Target = 1f;
            _slideSpring.Snap(-12f);
            _slideSpring.Target = 0f;
        }

        /// <summary>
        /// 推進提示框動畫狀態，回傳是否需要更新畫布表面。
        /// </summary>
        public bool StepAnimation(float dt)
        {
            if (!_visible && _opacityAnim.Current <= 0.01f) return false;

            if (_remainingSeconds > 0f)
            {
                _remainingSeconds -= dt;
                if (_remainingSeconds <= 0f)
                {
                    _opacityAnim.Target = 0f;
                    _slideSpring.Target = -8f;
                }
            }

            bool changed = _opacityAnim.Update(dt);
            changed |= _slideSpring.Update(dt);

            if (_opacityAnim.Target == 0f && _opacityAnim.Current <= 0.02f)
            {
                _visible = false;
                _opacityAnim.Snap(0f);
                return true;
            }

            return changed || _remainingSeconds > 0f;
        }

        /// <summary>
        /// 在畫布上方繪製具即時背景模糊的圓角 Toast 提示氣泡。
        /// </summary>
        public void Draw(Graphics g, Bitmap? backdrop, Size canvasSize, AppTheme theme, float dpiScale)
        {
            float alphaFactor = Math.Clamp(_opacityAnim.Current, 0f, 1f);
            if (!_visible || alphaFactor <= 0.01f || string.IsNullOrEmpty(_message)) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 13f, dpiScale, FontStyle.Bold);
            SizeF textSize = g.MeasureString(_message, font);

            float dotSize = 7.5f * dpiScale;
            float pillW = Math.Clamp(textSize.Width + 44f * dpiScale, 150f * dpiScale, Math.Max(180f, canvasSize.Width - 40f));
            float pillH = Math.Max(36f * dpiScale, textSize.Height + 16f * dpiScale);

            float x = (canvasSize.Width - pillW) * 0.5f;
            float y = 18f * dpiScale + _slideSpring.Current * dpiScale;
            var rect = new RectangleF(x, y, pillW, pillH);

            int tintAlpha = Math.Clamp((int)(theme.GlassTint.A * alphaFactor), 0, 255);
            int borderAlpha = Math.Clamp((int)(theme.GlassBorder.A * alphaFactor), 0, 255);
            int textAlpha = Math.Clamp((int)(255 * alphaFactor), 0, 255);

            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, pillH * 0.5f);

            var intBounds = Rectangle.Round(rect);
            if (backdrop != null && alphaFactor > 0.25f)
            {
                StackBlur.UpdateBlurredRegion(backdrop, intBounds, ref _blurredCache, blurRadius: 5, downscale: 0.18f);
                if (_blurredCache != null)
                {
                    GraphicsState state = g.Save();
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(_blurredCache, rect, new RectangleF(0f, 0f, _blurredCache.Width, _blurredCache.Height), GraphicsUnit.Pixel);
                    g.Restore(state);
                }
            }

            using var bgBrush = new SolidBrush(Color.FromArgb(tintAlpha, theme.GlassTint));
            using var borderPen = new Pen(Color.FromArgb(borderAlpha, theme.GlassBorder), 1f);
            using var dotBrush = new SolidBrush(Color.FromArgb(textAlpha, theme.Accent));
            using var textBrush = new SolidBrush(Color.FromArgb(textAlpha, theme.TextPrimary));

            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            float dotX = rect.X + 15f * dpiScale;
            float dotY = rect.Y + (rect.Height - dotSize) * 0.5f;
            g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);

            var textRect = new RectangleF(dotX + dotSize + 8f * dpiScale, rect.Y, rect.Right - dotX - dotSize - 16f * dpiScale, rect.Height);
            g.DrawString(_message, font, textBrush, textRect, GraphicsExtensions.SfCenter);
        }

        public void Dispose()
        {
            _blurredCache?.Dispose();
            _blurredCache = null;
        }
    }
}
