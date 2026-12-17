using System.Diagnostics;
using mandelbrot_set.Controls;
using mandelbrot_set.Core;
using mandelbrot_set.Theme;

namespace mandelbrot_set
{
    public partial class Form1 : Form
    {
        private readonly FractalCanvas _canvas;
        private readonly CollapsibleSidePanel _sidePanel;
        private readonly LinearButton _expandBtn;
        private readonly System.Windows.Forms.Timer _animTimer;
        private readonly System.Windows.Forms.Timer _resizeDebounceTimer;
        private readonly Stopwatch _animClock = new();

        private ComplexViewport _viewport;
        private bool _isDefaultView = true;
        private int _maxIterations = 500;
        private FractalPalette _palette = FractalPalette.TokyoNight;
        private Point? _lastProbePixel;

        private CancellationTokenSource? _renderCts;
        private int _renderGeneration;
        private long _lastRenderMs;

        public Form1()
        {
            InitializeComponent();
            DoubleBuffered = true;

            // 建立全滿版曼德博集合畫布
            _canvas = new FractalCanvas
            {
                Dock = DockStyle.Fill
            };
            Controls.Add(_canvas);

            // 建立左上角展開按鈕（側邊面板收納後顯示）
            _expandBtn = new LinearButton
            {
                Text = "☰ 工具列 ▸",
                Variant = LinearButtonVariant.Secondary,
                GlassBackdrop = true,
                Visible = false
            };
            _canvas.Controls.Add(_expandBtn);

            // 建立固定於左側的可收納側邊面板
            _sidePanel = new CollapsibleSidePanel();
            _canvas.Controls.Add(_sidePanel);
            _sidePanel.BringToFront();

            // 60 FPS UI 動畫驅動計時器
            _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _animTimer.Tick += AnimTimer_Tick;
            _animClock.Start();
            _animTimer.Start();

            // 視窗縮放防抖動計時器
            _resizeDebounceTimer = new System.Windows.Forms.Timer { Interval = 120 };
            _resizeDebounceTimer.Tick += ResizeDebounceTimer_Tick;

            BindEvents();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            TokyoNightTheme.ApplyDarkTitleBar(Handle);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            LayoutOverlayControls();
        }

        private void LayoutOverlayControls()
        {
            _sidePanel.SyncToParent(_canvas.Height);
            int margin = TokyoNightTheme.Scale(_canvas, 16);
            int btnW = TokyoNightTheme.Scale(_canvas, 122);
            int btnH = TokyoNightTheme.Scale(_canvas, 38);
            _expandBtn.SetBounds(margin, margin, btnW, btnH);
        }

        private void BindEvents()
        {
            Load += Form1_Load;

            _canvas.Resize += (_, _) =>
            {
                LayoutOverlayControls();
                _resizeDebounceTimer.Stop();
                _resizeDebounceTimer.Start();
            };

            _expandBtn.Click += (_, _) =>
            {
                _expandBtn.Visible = false;
                _sidePanel.Expand();
            };

            // 左鍵拖曳框選放大
            _canvas.SelectionCompleted += rect =>
            {
                if (_canvas.Width <= 1 || _canvas.Height <= 1)
                {
                    return;
                }

                _isDefaultView = false;
                _lastProbePixel = null;
                _canvas.ClearProbe();
                _canvas.StartZoomTransition(rect);

                _viewport = _viewport.ZoomToRect(rect, _canvas.Width, _canvas.Height);
                _ = RenderFractalAsync();
            };

            // 右鍵點擊檢測該點是否屬於曼德博集合（收斂）與逃逸疊代次數
            _canvas.RightClickProbed += pt => EvaluateAndDisplayProbe(pt);

            // 左側面板：最大疊代次數刷新
            _sidePanel.RefreshRequested += text =>
            {
                if (!int.TryParse(text.Trim(), out int newMax) || newMax < 10 || newMax > 20000)
                {
                    _sidePanel.TriggerInvalidIterationFeedback();
                    return;
                }

                _maxIterations = newMax;
                _sidePanel.SetIterationInput(_maxIterations);

                if (_lastProbePixel.HasValue)
                {
                    EvaluateAndDisplayProbe(_lastProbePixel.Value);
                }

                _ = RenderFractalAsync();
            };

            // 左側面板：切換配色模式
            _sidePanel.PaletteCycleRequested += () =>
            {
                _palette = _palette switch
                {
                    FractalPalette.TokyoNight => FractalPalette.Classic,
                    FractalPalette.Classic => FractalPalette.WhiteCore,
                    _ => FractalPalette.TokyoNight
                };

                _sidePanel.SetPaletteLabel(_palette switch
                {
                    FractalPalette.TokyoNight => "配色：Tokyo Night",
                    FractalPalette.Classic => "配色：經典高對比",
                    FractalPalette.WhiteCore => "配色：白色收斂核",
                    _ => "配色：Tokyo Night"
                });

                _ = RenderFractalAsync();
            };

            // 左側面板：重置視角
            _sidePanel.ResetRequested += () =>
            {
                _isDefaultView = true;
                _lastProbePixel = null;
                _canvas.ClearProbe();
                _sidePanel.ResetProbeDisplay();
                _viewport = ComplexViewport.CreateDefault(_canvas.Width, _canvas.Height);
                _ = RenderFractalAsync();
            };
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
            LayoutOverlayControls();
            _viewport = ComplexViewport.CreateDefault(_canvas.Width, _canvas.Height);
            _ = RenderFractalAsync();
        }

        private void ResizeDebounceTimer_Tick(object? sender, EventArgs e)
        {
            _resizeDebounceTimer.Stop();
            if (_canvas.Width <= 0 || _canvas.Height <= 0)
            {
                return;
            }

            if (_isDefaultView)
            {
                _viewport = ComplexViewport.CreateDefault(_canvas.Width, _canvas.Height);
            }

            _ = RenderFractalAsync();
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            float dt = (float)_animClock.Elapsed.TotalSeconds;
            _animClock.Restart();
            dt = Math.Clamp(dt, 0.001f, 0.05f);

            _canvas.StepAnimation(dt);
            _sidePanel.StepAnimation(dt);

            bool showExpandBtn = _sidePanel.IsCollapsedFully;
            if (_expandBtn.Visible != showExpandBtn)
            {
                _expandBtn.Visible = showExpandBtn;
                if (showExpandBtn)
                {
                    _expandBtn.Invalidate(false);
                }
            }

            if (_expandBtn.Visible)
            {
                _expandBtn.StepAnimation(dt);
            }
        }

        private void EvaluateAndDisplayProbe(Point pt)
        {
            if (_canvas.Width <= 1 || _canvas.Height <= 1)
            {
                return;
            }

            _lastProbePixel = pt;
            _viewport.ScreenToComplex(pt.X, pt.Y, _canvas.Width, _canvas.Height, out double x0, out double y0);
            MandelbrotPointResult result = MandelbrotRenderer.EvaluatePoint(x0, y0, _maxIterations);

            _canvas.TriggerProbeRipple(pt, result.IsConvergent);
            _sidePanel.ShowProbeResult(result.Real, result.Imaginary, result.Iterations, result.MaxIterations, result.IsConvergent);
        }

        private async Task RenderFractalAsync()
        {
            int width = _canvas.Width;
            int height = _canvas.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            _renderCts?.Cancel();
            var cts = new CancellationTokenSource();
            _renderCts = cts;
            int generation = ++_renderGeneration;

            _canvas.IsRendering = true;
            var sw = Stopwatch.StartNew();

            try
            {
                Bitmap? bmp = await MandelbrotRenderer.RenderBitmapAsync(
                    width,
                    height,
                    _viewport,
                    _maxIterations,
                    _palette,
                    cts.Token);

                if (IsDisposed || cts.IsCancellationRequested || generation != _renderGeneration)
                {
                    bmp?.Dispose();
                    return;
                }

                sw.Stop();
                _lastRenderMs = sw.ElapsedMilliseconds;
                _canvas.IsRendering = false;

                if (bmp != null)
                {
                    _canvas.SetFractalBitmap(bmp);
                }

                _sidePanel.UpdateViewportMeta(_viewport, _lastRenderMs);
            }
            catch (OperationCanceledException)
            {
                // 新的渲染任務已接手，忽略取消例外
            }
            finally
            {
                if (ReferenceEquals(_renderCts, cts))
                {
                    _renderCts = null;
                }
                cts.Dispose();

                if (!IsDisposed && generation == _renderGeneration)
                {
                    _canvas.IsRendering = false;
                }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _renderCts?.Cancel();
            _animTimer.Stop();
            _animTimer.Dispose();
            _resizeDebounceTimer.Stop();
            _resizeDebounceTimer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
