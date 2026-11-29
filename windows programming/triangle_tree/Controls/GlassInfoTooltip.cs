using System.Drawing.Drawing2D;
using triangle_tree.Animation;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 緊貼驚嘆號圖示右側的頂層毛玻璃說明氣泡：
    /// 使用 HTTRANSPARENT 完全穿透滑鼠事件不干擾懸停判斷，並具備 1/4 StackBlur 背景模糊與平滑淡入淡出。
    /// </summary>
    public sealed class GlassInfoTooltip : Control
    {
        private const int WmNcHitTest = 0x0084;
        private static readonly IntPtr HtTransparent = new(-1);

        private AppTheme _theme = AppTheme.Dark;
        private string _text = string.Empty;
        private Func<Bitmap?>? _backdropProvider;
        private Bitmap? _blurredCache;
        private readonly SmoothValue _opacityAnim = new(0f, 16f, 0.01f);

        public GlassInfoTooltip()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Visible = false;
            TabStop = false;
        }

        public void BindBackdrop(Func<Bitmap?> backdropProvider)
        {
            _backdropProvider = backdropProvider;
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate();
        }

        /// <summary>
        /// 緊貼指定視窗座標（驚嘆號中心）右側顯示說明氣泡。
        /// </summary>
        public void ShowAt(string text, Point anchorInForm, Size formClientSize)
        {
            _text = text;
            float dpi = GraphicsExtensions.GetDpiScale(this);
            int maxTextW = (int)MathF.Round(244f * dpi);
            int padX = (int)MathF.Round(14f * dpi);
            int padY = (int)MathF.Round(10f * dpi);

            Size measuredSize;
            Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11.8f, dpi, FontStyle.Regular);
            using (Graphics g = CreateGraphics())
            {
                SizeF sz = g.MeasureString(text, font, maxTextW);
                measuredSize = new Size(
                    Math.Max(120, (int)MathF.Ceiling(sz.Width) + padX * 2),
                    Math.Max(36, (int)MathF.Ceiling(sz.Height) + padY * 2));
            }

            Size = measuredSize;

            int margin = (int)MathF.Round(14f * dpi);
            int x = Math.Clamp(anchorInForm.X + (int)MathF.Round(14f * dpi), margin, Math.Max(margin, formClientSize.Width - Width - margin));
            int y = Math.Clamp(anchorInForm.Y - Height / 2, margin, Math.Max(margin, formClientSize.Height - Height - margin));
            Location = new Point(x, y);

            UpdateRoundedRegion(dpi);

            _opacityAnim.Target = 1f;
            Visible = true;
            BringToFront();
            Invalidate();
        }

        public void HideTooltip()
        {
            _opacityAnim.Target = 0f;
        }

        public bool StepAnimation(float dt)
        {
            if (!Visible && _opacityAnim.Current <= 0.01f) return false;

            bool changed = _opacityAnim.Update(dt);
            if (_opacityAnim.Target == 0f && _opacityAnim.Current <= 0.02f)
            {
                Visible = false;
                _opacityAnim.Snap(0f);
                return true;
            }

            if (changed) Invalidate();
            return changed;
        }

        private void UpdateRoundedRegion(float dpi)
        {
            if (Width <= 0 || Height <= 0) return;
            using var path = GraphicsExtensions.CreateRoundedRectPath(new RectangleF(0f, 0f, Width, Height), 10f * dpi);
            Region?.Dispose();
            Region = new Region(path);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmNcHitTest)
            {
                // 滑鼠事件穿透至底層控制項，避免游標靠近時閃爍
                m.Result = HtTransparent;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Bitmap? source = _backdropProvider?.Invoke();
            if (source != null)
            {
                var srcBounds = new Rectangle(0, 0, source.Width, source.Height);
                var intersect = Rectangle.Intersect(srcBounds, Bounds);
                e.Graphics.Clear(_theme.WindowBg);
                if (intersect.Width > 0 && intersect.Height > 0)
                {
                    var dest = new Rectangle(intersect.X - Left, intersect.Y - Top, intersect.Width, intersect.Height);
                    e.Graphics.DrawImage(source, dest, intersect, GraphicsUnit.Pixel);
                }
                return;
            }
            e.Graphics.Clear(_theme.WindowBg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float alphaFactor = Math.Clamp(_opacityAnim.Current, 0f, 1f);
            if (alphaFactor <= 0.02f || string.IsNullOrEmpty(_text)) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float dpi = GraphicsExtensions.GetDpiScale(this);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, 10f * dpi);

            Bitmap? source = _backdropProvider?.Invoke();
            if (source != null && alphaFactor > 0.2f)
            {
                StackBlur.UpdateBlurredRegion(source, Bounds, ref _blurredCache, blurRadius: 5, downscale: 0.18f);
                if (_blurredCache != null)
                {
                    GraphicsState state = g.Save();
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(_blurredCache, new RectangleF(0f, 0f, Width, Height), new RectangleF(0f, 0f, _blurredCache.Width, _blurredCache.Height), GraphicsUnit.Pixel);
                    g.Restore(state);
                }
            }

            int tintAlpha = Math.Clamp((int)(205 * alphaFactor), 0, 255);
            int borderAlpha = Math.Clamp((int)(145 * alphaFactor), 0, 255);
            int textAlpha = Math.Clamp((int)(255 * alphaFactor), 0, 255);

            using var bgBrush = new SolidBrush(Color.FromArgb(tintAlpha, _theme.ToastBg));
            using var borderPen = new Pen(Color.FromArgb(borderAlpha, _theme.Accent), 1f);
            using var textBrush = new SolidBrush(Color.FromArgb(textAlpha, _theme.TextPrimary));

            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            float padX = 14f * dpi;
            float padY = 10f * dpi;
            Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11.8f, dpi, FontStyle.Regular);
            g.DrawString(_text, font, textBrush, new RectangleF(padX, padY, Math.Max(20f, Width - padX * 2f), Math.Max(16f, Height - padY * 2f)));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _blurredCache?.Dispose();
                _blurredCache = null;
            }
            base.Dispose(disposing);
        }
    }
}
