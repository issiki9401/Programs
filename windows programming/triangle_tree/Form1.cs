using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using triangle_tree.Animation;
using triangle_tree.Controls;

namespace triangle_tree
{
    /// <summary>
    /// 畢達哥拉斯樹主視窗：
    /// 採用全視窗雙緩衝畫布（Dock = Fill）搭配上層懸浮毛玻璃側邊欄、緊鄰自訂色按鈕旁的固定選色面板與即時同步模糊特效。
    /// </summary>
    public partial class Form1 : Form, IMessageFilter
    {
        private const int WmMouseWheel = 0x020A;
        private const float BaseSidebarWidth = 308f;
        private const float BaseSidebarMargin = 14f;
        private const float BaseColorPickerWidth = 276f;
        private const float BaseColorPickerHeight = 366f;

        private AppTheme _theme = AppTheme.Dark;
        private readonly TreeRenderSettings _settings = new() { BaseSize = 120f };
        private PalettePreset _currentPalette = PalettePresets.All[0];
        private Icon? _appIcon;

        // 動畫與幀率計時
        private readonly System.Windows.Forms.Timer _frameTimer = new() { Interval = 15 };
        private readonly Stopwatch _frameWatch = new();
        private readonly Stopwatch _fpsWatch = new();
        private readonly Stopwatch _glassSyncWatch = Stopwatch.StartNew();
        private bool _glassSyncPending;
        private int _fpsCounter;

        // 平滑補間數值
        private SmoothValue _sidebarLeftSmooth = null!;
        private SmoothValue _colorPickerLeftSmooth = null!;
        private SmoothValue _colorPickerTopSmooth = null!;
        private readonly SmoothValue _sizeSmooth = new(120f, 7.5f, 0.05f);
        private readonly SmoothValue _thetaSmooth = new(45f, 7.5f, 0.02f);
        private readonly SmoothValue _opacitySmooth = new(100f, 8.5f, 0.1f);
        private readonly SmoothValue _zoomSmooth = new(1.0f, 12f, 0.002f);
        private readonly SmoothValue _panXSmooth = new(0f, 12f, 0.2f);
        private readonly SmoothValue _panYSmooth = new(0f, 12f, 0.2f);

        private bool _sidebarExpanded = true;
        private bool _colorPickerOpen;
        private ColorSwatch? _activeSwatch;
        private bool _isGrowing;
        private bool _smoothTransitionEnabled = true;
        private bool _viewportAnimating;
        private readonly Random _random = new();

        // 上下重疊圖層元件
        private TreeCanvas _canvas = null!;
        private GlassSidebarPanel _sidebarGlass = null!;
        private GlassColorPickerPanel _colorPicker = null!;
        private GlassInfoTooltip _infoTooltip = null!;
        private BrandHeaderPanel _brandPanel = null!;
        private ModernButton _themeToggleBtn = null!;
        private ModernButton _collapseBtn = null!;
        private ModernButton _expandSidebarBtn = null!;

        private readonly List<GlassCard> _cards = [];
        private readonly List<PaletteChip> _paletteChips = [];
        private readonly List<ModernSlider> _allSliders = [];
        private readonly List<ModernButton> _allButtons = [];
        private readonly List<ToggleSwitch> _allToggles = [];
        private readonly List<ColorSwatch> _allSwatches = [];

        // 控制項參考
        private ModernSlider _depthSlider = null!;
        private ModernSlider _sizeSlider = null!;
        private ModernSlider _thetaSlider = null!;

        private ColorSwatch _trunkSwatch = null!;
        private ColorSwatch _leafSwatch = null!;
        private ColorSwatch _bgTopSwatch = null!;
        private ColorSwatch _bgBottomSwatch = null!;
        private ModernSlider _opacitySlider = null!;
        private ToggleSwitch _outlineToggle = null!;
        private ToggleSwitch _triangleToggle = null!;
        private ToggleSwitch _tileGradientToggle = null!;

        private ToggleSwitch _growToggle = null!;
        private ToggleSwitch _windToggle = null!;
        private ToggleSwitch _smoothToggle = null!;
        private ModernButton _replayBtn = null!;
        private ModernButton _randomBtn = null!;
        private ModernButton _resetAllBtn = null!;
        private ModernButton _exportBtn = null!;

        private float Dpi => GraphicsExtensions.GetDpiScale(this);
        private int S(float px) => (int)MathF.Round(px * Dpi);

        public Form1()
        {
            InitializeComponent();

            // 套用畢達哥拉斯樹視窗與工作列圖示
            _appIcon = VectorIcons.CreateAppIcon();
            Icon = _appIcon;

            // 開啟視窗級雙緩衝防閃爍
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

            ClientSize = new Size(S(1360), S(840));
            MinimumSize = new Size(S(980), S(640));

            int margin = S(BaseSidebarMargin);
            int hiddenPickerX = margin + S(BaseSidebarWidth) - S(24);
            _sidebarLeftSmooth = new SmoothValue(margin, 15f, 0.5f);
            _colorPickerLeftSmooth = new SmoothValue(hiddenPickerX, 16f, 0.5f);
            _colorPickerTopSmooth = new SmoothValue(S(240), 14f, 0.5f);

            BuildLayout();
            ApplyPalette(_currentPalette, showToast: false);
            ApplyTheme(_theme);

            Application.AddMessageFilter(this);

            _frameWatch.Start();
            _fpsWatch.Start();
            _frameTimer.Tick += FrameTimer_Tick;
            _frameTimer.Start();

            Shown += (_, _) =>
            {
                if (_growToggle.Checked)
                {
                    StartGrowAnimation();
                }
            };
        }

        private void BuildLayout()
        {
            int margin = S(BaseSidebarMargin);
            int sidebarW = S(BaseSidebarWidth);
            int sidebarH = Math.Max(S(240), ClientSize.Height - margin * 2);

            // 1. 底層：主繪圖畫布佔滿整個視窗（Dock = Fill）
            _canvas = new TreeCanvas
            {
                Dock = DockStyle.Fill,
                Settings = _settings
            };
            _canvas.ViewportChangedByUser += (zoom, pan) =>
            {
                _viewportAnimating = false;
                _zoomSmooth.Snap(zoom);
                _panXSmooth.Snap(pan.X);
                _panYSmooth.Snap(pan.Y);
            };
            _canvas.ResetViewportRequested += (_, _) => ResetViewport(animate: true, showToast: true);
            _canvas.CanvasClicked += (_, _) =>
            {
                if (_colorPickerOpen) CloseColorPicker();
            };

            // 畫布重繪後主動觸發上層毛玻璃面板更新底圖
            _canvas.CanvasRedrawn += (_, _) => SyncGlassOverlays();

            // 2. 上層懸浮：左側收合後的毛玻璃展開按鈕
            _expandSidebarBtn = new ModernButton
            {
                Text = "控制面板",
                Icon = VectorIcon.ExpandMenu,
                Size = new Size(S(122), S(38)),
                Location = new Point(S(16), S(16)),
                Variant = ButtonVariant.Glass,
                CornerRadius = 11f,
                Visible = false
            };
            _expandSidebarBtn.BindGlassBackdrop(() => _canvas.BackdropBitmap);
            _expandSidebarBtn.Click += (_, _) => SetSidebarExpanded(true);

            // 3. 懸浮：緊鄰自訂顏色按鈕旁（不可移動）的毛玻璃選色面板
            int pickerW = S(BaseColorPickerWidth);
            int pickerH = S(BaseColorPickerHeight);
            _colorPicker = new GlassColorPickerPanel
            {
                Size = new Size(pickerW, pickerH),
                Location = new Point(margin + sidebarW - S(24), S(240)),
                Visible = false
            };
            _colorPicker.BindBackdrop(() => _canvas.BackdropBitmap, () => _canvas.BackdropVersion);
            _colorPicker.Closed += (_, _) => CloseColorPicker();

            // 4. 上層懸浮：左側 Glassmorphism 毛玻璃側邊欄（寬度約 308px，可收合）
            _sidebarGlass = new GlassSidebarPanel
            {
                Location = new Point(margin, margin),
                Size = new Size(sidebarW, sidebarH),
                HeaderHeight = S(58)
            };
            _sidebarGlass.BindBackdrop(() => _canvas.BackdropBitmap, () => _canvas.BackdropVersion);

            // 5. 最頂層：緊貼驚嘆號圖示旁的毛玻璃功能說明氣泡
            _infoTooltip = new GlassInfoTooltip();
            _infoTooltip.BindBackdrop(() => _canvas.BackdropBitmap);

            // 側欄頂部標題與控制按鈕
            _brandPanel = new BrandHeaderPanel
            {
                Location = new Point(S(12), S(10)),
                Size = new Size(S(172), S(38)),
                BackdropPainter = (ctrl, g) => _sidebarGlass.DrawGlassBackgroundFor(ctrl, g)
            };

            _themeToggleBtn = new ModernButton
            {
                Text = "淺色",
                Icon = VectorIcon.Sun,
                Size = new Size(S(74), S(32)),
                Location = new Point(sidebarW - S(118), S(13)),
                Variant = ButtonVariant.Secondary,
                CornerRadius = 8f,
                BackdropPainter = (ctrl, g) => _sidebarGlass.DrawGlassBackgroundFor(ctrl, g)
            };
            _themeToggleBtn.Click += (_, _) => ToggleTheme();

            _collapseBtn = new ModernButton
            {
                Text = string.Empty,
                Icon = VectorIcon.CollapseLeft,
                Size = new Size(S(32), S(32)),
                Location = new Point(sidebarW - S(40), S(13)),
                Variant = ButtonVariant.Ghost,
                CornerRadius = 8f,
                BackdropPainter = (ctrl, g) => _sidebarGlass.DrawGlassBackgroundFor(ctrl, g)
            };
            _collapseBtn.Click += (_, _) => SetSidebarExpanded(false);

            _sidebarGlass.Controls.Add(_brandPanel);
            _sidebarGlass.Controls.Add(_themeToggleBtn);
            _sidebarGlass.Controls.Add(_collapseBtn);

            BuildCardsContent(sidebarW);

            // 依圖層順序加入（_colorPicker 在 _sidebarGlass 之下，滑出時宛如從側欄背後抽屜展開）
            Controls.Add(_canvas);
            Controls.Add(_expandSidebarBtn);
            Controls.Add(_colorPicker);
            Controls.Add(_sidebarGlass);
            Controls.Add(_infoTooltip);
            _expandSidebarBtn.BringToFront();
            _colorPicker.BringToFront();
            _sidebarGlass.BringToFront();
            _infoTooltip.BringToFront();

            Resize += (_, _) =>
            {
                int m = S(BaseSidebarMargin);
                _sidebarGlass.Height = Math.Max(S(240), ClientSize.Height - m * 2);
                _sidebarGlass.InvalidateBackdrop();

                if (_colorPickerOpen && _activeSwatch != null)
                {
                    var (tx, ty) = ComputePickerPositionForSwatch(_activeSwatch);
                    _colorPickerLeftSmooth.Snap(tx);
                    _colorPickerTopSmooth.Snap(ty);
                    _colorPicker.Location = new Point(tx, ty);
                    _colorPicker.InvalidateBackdrop();
                }
            };

            _allButtons.Add(_themeToggleBtn);
            _allButtons.Add(_collapseBtn);
            _allButtons.Add(_expandSidebarBtn);
        }

        private void BuildCardsContent(int sidebarW)
        {
            int cardMarginX = S(10);
            int stripReserve = S(12);
            int cardWidth = sidebarW - cardMarginX * 2 - stripReserve;
            int innerPad = S(12);
            int innerWidth = cardWidth - innerPad * 2;
            int y = S(10);

            // === 卡片 1：基礎幾何 ===
            var geomCard = CreateCard("基礎幾何", cardMarginX, y, cardWidth);
            int cy = S(38);

            _depthSlider = CreateSlider(geomCard, "遞迴深度", string.Empty, 1, 14, 10, defaultVal: 10, showReset: true, isInteger: true, x: innerPad, y: cy, width: innerWidth);
            _depthSlider.ValueChanged += (_, _) =>
            {
                int newDepth = (int)MathF.Round(_depthSlider.Value);
                _settings.Depth = newDepth;
                if (!_isGrowing)
                {
                    _settings.GrowProgress = newDepth;
                }
                _canvas.MarkCacheDirty();
            };
            cy += S(62);

            _sizeSlider = CreateSlider(geomCard, "樹幹大小", " px", 30, 220, 120, defaultVal: 120, showReset: true, isInteger: true, x: innerPad, y: cy, width: innerWidth);
            _sizeSlider.ValueChanged += (_, _) =>
            {
                _sizeSmooth.Target = _sizeSlider.Value;
                if (!_smoothTransitionEnabled)
                {
                    _sizeSmooth.Snap(_sizeSlider.Value);
                    _settings.BaseSize = _sizeSlider.Value;
                    _canvas.MarkCacheDirty();
                }
            };
            cy += S(62);

            _thetaSlider = CreateSlider(geomCard, "分支 theta 角", "°", 10, 80, 45, defaultVal: 45, showReset: true, isInteger: true, x: innerPad, y: cy, width: innerWidth);
            _thetaSlider.ValueChanged += (_, _) =>
            {
                _thetaSmooth.Target = _thetaSlider.Value;
                if (!_smoothTransitionEnabled)
                {
                    _thetaSmooth.Snap(_thetaSlider.Value);
                    _settings.ThetaDegrees = _thetaSlider.Value;
                    _canvas.MarkCacheDirty();
                }
            };
            cy += S(64);

            geomCard.Height = cy + S(6);
            y += geomCard.Height + S(10);

            // === 卡片 2：色彩與漸層 ===
            var colorCard = CreateCard("色彩與漸層", cardMarginX, y, cardWidth);
            cy = S(40);

            int chipGap = S(6);
            int chipW = (innerWidth - chipGap) / 2;
            int chipH = S(38);
            for (int i = 0; i < PalettePresets.All.Count; i++)
            {
                PalettePreset preset = PalettePresets.All[i];
                int col = i % 2;
                int row = i / 2;
                var chip = new PaletteChip
                {
                    Preset = preset,
                    IsSelected = i == 0,
                    Location = new Point(innerPad + col * (chipW + chipGap), cy + row * (chipH + chipGap)),
                    Size = new Size(chipW, chipH),
                    BackdropPainter = (ctrl, g) => colorCard.DrawCardBackdropFor(ctrl, g)
                };
                chip.Click += (_, _) => SelectPalettePreset(preset, showToast: true);
                colorCard.Controls.Add(chip);
                _paletteChips.Add(chip);
            }
            int paletteRows = (PalettePresets.All.Count + 1) / 2;
            cy += paletteRows * chipH + (paletteRows - 1) * chipGap + S(10);

            int swatchW = (innerWidth - chipGap) / 2;
            int swatchH = S(42);

            _trunkSwatch = CreateSwatch(colorCard, "樹幹色", _settings.TrunkColor, innerPad, cy, swatchW, swatchH);
            _trunkSwatch.PickerRequested += (_, _) => OpenColorPickerForSwatch(_trunkSwatch, c =>
            {
                _trunkSwatch.SetColorSilent(c);
                _settings.TrunkColor = c;
                _settings.IsRainbow = false;
                ClearPaletteSelection();
                _canvas.MarkCacheDirty();
            });

            _leafSwatch = CreateSwatch(colorCard, "樹葉色", _settings.LeafColor, innerPad + swatchW + chipGap, cy, swatchW, swatchH);
            _leafSwatch.PickerRequested += (_, _) => OpenColorPickerForSwatch(_leafSwatch, c =>
            {
                _leafSwatch.SetColorSilent(c);
                _settings.LeafColor = c;
                _settings.IsRainbow = false;
                ClearPaletteSelection();
                _canvas.MarkCacheDirty();
            });
            cy += swatchH + chipGap;

            _bgTopSwatch = CreateSwatch(colorCard, "背景上色", _settings.BgTopColor, innerPad, cy, swatchW, swatchH);
            _bgTopSwatch.PickerRequested += (_, _) => OpenColorPickerForSwatch(_bgTopSwatch, c =>
            {
                _bgTopSwatch.SetColorSilent(c);
                _settings.BgTopColor = c;
                _canvas.MarkCacheDirty();
            });

            _bgBottomSwatch = CreateSwatch(colorCard, "背景下色", _settings.BgBottomColor, innerPad + swatchW + chipGap, cy, swatchW, swatchH);
            _bgBottomSwatch.PickerRequested += (_, _) => OpenColorPickerForSwatch(_bgBottomSwatch, c =>
            {
                _bgBottomSwatch.SetColorSilent(c);
                _settings.BgBottomColor = c;
                _canvas.MarkCacheDirty();
            });
            cy += swatchH + S(10);

            _opacitySlider = CreateSlider(colorCard, "不透明度", "%", 20, 100, 100, defaultVal: 100, showReset: false, isInteger: true, x: innerPad, y: cy, width: innerWidth);
            _opacitySlider.ValueChanged += (_, _) =>
            {
                _opacitySmooth.Target = _opacitySlider.Value;
                if (!_smoothTransitionEnabled)
                {
                    _opacitySmooth.Snap(_opacitySlider.Value);
                    _settings.Opacity = _opacitySlider.Value / 100f;
                    _canvas.MarkCacheDirty();
                }
            };
            cy += S(62);

            _outlineToggle = CreateToggle(colorCard, "顯示外框線", true, innerPad, cy, innerWidth);
            _outlineToggle.CheckedChanged += (_, _) =>
            {
                _settings.ShowOutline = _outlineToggle.Checked;
                _canvas.MarkCacheDirty();
            };
            cy += S(35);

            _triangleToggle = CreateToggle(colorCard, "直角三角形填色", true, innerPad, cy, innerWidth);
            _triangleToggle.CheckedChanged += (_, _) =>
            {
                _settings.ShowTriangles = _triangleToggle.Checked;
                _canvas.MarkCacheDirty();
            };
            cy += S(35);

            _tileGradientToggle = CreateToggle(colorCard, "方塊立體漸層", true, innerPad, cy, innerWidth);
            _tileGradientToggle.CheckedChanged += (_, _) =>
            {
                _settings.EnableTileGradient = _tileGradientToggle.Checked;
                _canvas.MarkCacheDirty();
            };
            cy += S(36);

            colorCard.Height = cy + S(6);
            y += colorCard.Height + S(10);

            // === 卡片 3：動畫與互動 ===
            var animCard = CreateCard("動畫與互動", cardMarginX, y, cardWidth);
            cy = S(38);

            _growToggle = CreateToggle(animCard, "自動生長動畫", true, innerPad, cy, innerWidth);
            _growToggle.CheckedChanged += (_, _) =>
            {
                if (_growToggle.Checked)
                {
                    StartGrowAnimation();
                    _canvas.ShowToast("已開啟自動生長動畫");
                }
                else
                {
                    _isGrowing = false;
                    _settings.GrowProgress = _settings.Depth;
                    _canvas.MarkCacheDirty();
                    _canvas.ShowToast("已關閉自動生長動畫");
                }
            };
            cy += S(35);

            _windToggle = CreateToggle(animCard, "微風搖擺效果", false, innerPad, cy, innerWidth);
            _windToggle.CheckedChanged += (_, _) =>
            {
                _settings.WindEnabled = _windToggle.Checked;
                _canvas.MarkCacheDirty();
                _canvas.ShowToast(_windToggle.Checked ? "已開啟微風搖擺" : "已關閉微風搖擺");
            };
            cy += S(35);

            _smoothToggle = CreateToggle(animCard, "參數平滑過渡", true, innerPad, cy, innerWidth);
            _smoothToggle.InfoTooltipText = "開啟後，調整樹幹大小、分支角度、不透明度或點擊隨機／重設時，樹形會以柔和補間動畫平滑過渡；關閉則立即跳轉無延遲。";
            _smoothToggle.CheckedChanged += (_, _) =>
            {
                _smoothTransitionEnabled = _smoothToggle.Checked;
            };
            _smoothToggle.InfoHoverChanged += (toggle, hovered) =>
            {
                if (hovered && !string.IsNullOrEmpty(toggle.InfoTooltipText))
                {
                    Point formPt = PointToClient(toggle.GetInfoIconScreenCenter());
                    _infoTooltip.ShowAt(toggle.InfoTooltipText, formPt, ClientSize);
                }
                else
                {
                    _infoTooltip.HideTooltip();
                }
            };
            cy += S(40);

            int btnW = (innerWidth - chipGap) / 2;
            int btnH = S(38);
            _replayBtn = CreateButton(animCard, "重播生長", VectorIcon.Play, innerPad, cy, btnW, btnH, ButtonVariant.Primary);
            _replayBtn.Click += (_, _) => StartGrowAnimation();

            _randomBtn = CreateButton(animCard, "隨機風格", VectorIcon.Shuffle, innerPad + btnW + chipGap, cy, btnW, btnH, ButtonVariant.Secondary);
            _randomBtn.Click += (_, _) => RandomizeTree();
            cy += btnH + chipGap;

            _resetAllBtn = CreateButton(animCard, "重設全部", VectorIcon.Reset, innerPad, cy, btnW, btnH, ButtonVariant.Secondary);
            _resetAllBtn.Click += (_, _) => ResetAll();

            _exportBtn = CreateButton(animCard, "匯出 PNG", VectorIcon.Download, innerPad + btnW + chipGap, cy, btnW, btnH, ButtonVariant.Secondary);
            _exportBtn.Click += (_, _) => ExportCurrentPng();
            cy += btnH + S(10);

            animCard.Height = cy;
            y += animCard.Height + S(12);

            _sidebarGlass.SetContentHeight(y);
        }

        private GlassCard CreateCard(string title, int x, int y, int width)
        {
            var card = new GlassCard
            {
                Title = title,
                Location = new Point(x, y),
                Size = new Size(width, 180)
            };
            card.BindSidebar(_sidebarGlass);
            _sidebarGlass.ContentContainer.Controls.Add(card);
            _cards.Add(card);
            return card;
        }

        private ModernSlider CreateSlider(GlassCard card, string title, string unit, float min, float max, float val, float defaultVal, bool showReset, bool isInteger, int x, int y, int width)
        {
            var slider = new ModernSlider
            {
                Title = title,
                Unit = unit,
                Minimum = min,
                Maximum = max,
                DefaultValue = defaultVal,
                ShowResetButton = showReset,
                IsInteger = isInteger,
                Location = new Point(x, y),
                Size = new Size(width, S(60)),
                BackdropPainter = (ctrl, g) => card.DrawCardBackdropFor(ctrl, g)
            };
            slider.SetValueSilent(val);
            card.Controls.Add(slider);
            _allSliders.Add(slider);
            return slider;
        }

        private ToggleSwitch CreateToggle(GlassCard card, string label, bool isChecked, int x, int y, int width)
        {
            var toggle = new ToggleSwitch
            {
                Label = label,
                Location = new Point(x, y),
                Size = new Size(width, S(34)),
                BackdropPainter = (ctrl, g) => card.DrawCardBackdropFor(ctrl, g)
            };
            toggle.SetCheckedSilent(isChecked);
            card.Controls.Add(toggle);
            _allToggles.Add(toggle);
            return toggle;
        }

        private ColorSwatch CreateSwatch(GlassCard card, string label, Color color, int x, int y, int width, int height)
        {
            var swatch = new ColorSwatch
            {
                Label = label,
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackdropPainter = (ctrl, g) => card.DrawCardBackdropFor(ctrl, g)
            };
            swatch.SetColorSilent(color);
            card.Controls.Add(swatch);
            _allSwatches.Add(swatch);
            return swatch;
        }

        private ModernButton CreateButton(GlassCard card, string text, VectorIcon icon, int x, int y, int width, int height, ButtonVariant variant)
        {
            var btn = new ModernButton
            {
                Text = text,
                Icon = icon,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Variant = variant,
                CornerRadius = 9f,
                BackdropPainter = (ctrl, g) => card.DrawCardBackdropFor(ctrl, g)
            };
            card.Controls.Add(btn);
            _allButtons.Add(btn);
            return btn;
        }

        private (int Left, int Top) ComputePickerPositionForSwatch(ColorSwatch swatch)
        {
            int margin = S(BaseSidebarMargin);
            int targetLeft = Math.Min(
                _sidebarGlass.Right + S(12),
                Math.Max(margin, ClientSize.Width - _colorPicker.Width - margin));

            Point swatchInForm = PointToClient(swatch.PointToScreen(Point.Empty));
            int targetTop = Math.Clamp(
                swatchInForm.Y - S(24),
                margin,
                Math.Max(margin, ClientSize.Height - _colorPicker.Height - margin));

            return (targetLeft, targetTop);
        }

        private void OpenColorPickerForSwatch(ColorSwatch swatch, Action<Color> onColorChanged)
        {
            if (_activeSwatch == swatch && _colorPickerOpen)
            {
                CloseColorPicker();
                return;
            }

            if (_activeSwatch != null)
            {
                _activeSwatch.IsActive = false;
            }
            _activeSwatch = swatch;
            _activeSwatch.IsActive = true;

            var (targetLeft, targetTop) = ComputePickerPositionForSwatch(swatch);

            bool wasClosed = !_colorPickerOpen;
            _colorPickerOpen = true;

            if (wasClosed)
            {
                int startLeft = Math.Max(S(BaseSidebarMargin), _sidebarGlass.Right - S(18));
                _colorPickerLeftSmooth.Snap(startLeft);
                _colorPickerTopSmooth.Snap(targetTop);
                _colorPicker.Location = new Point(startLeft, targetTop);
            }

            _colorPicker.Visible = true;
            _colorPicker.OpenFor(swatch.Label, swatch.SelectedColor, onColorChanged);
            _colorPickerLeftSmooth.Target = targetLeft;
            _colorPickerTopSmooth.Target = targetTop;

            // 維持 _sidebarGlass 與 _infoTooltip 在最上方，選色面板從側欄右側滑出
            _colorPicker.BringToFront();
            _sidebarGlass.BringToFront();
            _infoTooltip.BringToFront();
            _colorPicker.InvalidateBackdrop();
        }

        private void CloseColorPicker()
        {
            _colorPickerOpen = false;
            if (_activeSwatch != null)
            {
                _activeSwatch.IsActive = false;
                _activeSwatch = null;
            }
            _colorPickerLeftSmooth.Target = Math.Max(0, _sidebarGlass.Right - _colorPicker.Width);
        }

        /// <summary>
        /// 畫布重繪後主動觸發上層毛玻璃面板更新底圖；連續動畫期間節流至約 120ms，避免拖曳或搖擺時拖垮主幀率。
        /// </summary>
        private void SyncGlassOverlays()
        {
            if (_glassSyncWatch.ElapsedMilliseconds >= 120)
            {
                ForceSyncGlassOverlays();
            }
            else
            {
                _glassSyncPending = true;
            }
        }

        private void ForceSyncGlassOverlays()
        {
            if (_sidebarGlass.Visible)
            {
                _sidebarGlass.InvalidateBackdrop();
            }
            if (_colorPicker.Visible)
            {
                _colorPicker.InvalidateBackdrop();
            }
            if (_expandSidebarBtn.Visible)
            {
                _expandSidebarBtn.Invalidate();
            }
            if (_infoTooltip.Visible)
            {
                _infoTooltip.Invalidate();
            }
            _glassSyncPending = false;
            _glassSyncWatch.Restart();
        }

        private void SelectPalettePreset(PalettePreset preset, bool showToast)
        {
            for (int i = 0; i < _paletteChips.Count; i++)
            {
                _paletteChips[i].IsSelected = ReferenceEquals(_paletteChips[i].Preset, preset);
            }
            ApplyPalette(preset, showToast);
        }

        private void ClearPaletteSelection()
        {
            for (int i = 0; i < _paletteChips.Count; i++)
            {
                _paletteChips[i].IsSelected = false;
            }
        }

        private void ApplyPalette(PalettePreset preset, bool showToast)
        {
            _currentPalette = preset;
            _settings.TrunkColor = preset.TrunkColor;
            _settings.LeafColor = preset.LeafColor;
            _settings.IsRainbow = preset.IsRainbow;
            ApplyThemeCanvasColors(preset);

            _trunkSwatch?.SetColorSilent(preset.TrunkColor);
            _leafSwatch?.SetColorSilent(preset.LeafColor);
            _bgTopSwatch?.SetColorSilent(_settings.BgTopColor);
            _bgBottomSwatch?.SetColorSilent(_settings.BgBottomColor);

            _canvas?.MarkCacheDirty();
            if (showToast)
            {
                _canvas?.ShowToast($"已套用調色盤：{preset.Name}");
            }
        }

        private void ApplyThemeCanvasColors(PalettePreset preset)
        {
            if (_theme.Mode == ThemeMode.Dark)
            {
                _settings.BgTopColor = preset.DarkBgTop;
                _settings.BgBottomColor = preset.DarkBgBottom;
            }
            else
            {
                _settings.BgTopColor = preset.LightBgTop;
                _settings.BgBottomColor = preset.LightBgBottom;
            }
            _settings.OutlineColor = _theme.OutlineColor;
        }

        private void ToggleTheme()
        {
            AppTheme next = _theme.Mode == ThemeMode.Dark ? AppTheme.Light : AppTheme.Dark;
            ApplyTheme(next);
            _canvas.ShowToast(next.Mode == ThemeMode.Dark ? "已切換為深色 Zinc 毛玻璃" : "已切換為淺色磨砂主題");
        }

        private void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            bool isDark = theme.Mode == ThemeMode.Dark;

            BackColor = theme.WindowBg;
            _brandPanel.ApplyTheme(theme);

            _themeToggleBtn.Text = isDark ? "淺色" : "深色";
            _themeToggleBtn.Icon = isDark ? VectorIcon.Sun : VectorIcon.Moon;

            foreach (var card in _cards) card.ApplyTheme(theme);
            foreach (var chip in _paletteChips) chip.ApplyTheme(theme);
            foreach (var s in _allSliders) s.ApplyTheme(theme);
            foreach (var b in _allButtons) b.ApplyTheme(theme);
            foreach (var t in _allToggles) t.ApplyTheme(theme);
            foreach (var sw in _allSwatches) sw.ApplyTheme(theme);

            ApplyThemeCanvasColors(_currentPalette);
            _bgTopSwatch.SetColorSilent(_settings.BgTopColor);
            _bgBottomSwatch.SetColorSilent(_settings.BgBottomColor);

            _sidebarGlass.ApplyTheme(theme);
            _colorPicker.ApplyTheme(theme);
            _infoTooltip.ApplyTheme(theme);
            _canvas.ApplyTheme(theme);

            AppTheme.ApplyTitleBarTheme(Handle, isDark);
        }

        private void SetSidebarExpanded(bool expanded)
        {
            _sidebarExpanded = expanded;
            int expandedLeft = S(BaseSidebarMargin);
            int collapsedLeft = -S(BaseSidebarWidth + 24);
            _sidebarLeftSmooth.Target = expanded ? expandedLeft : collapsedLeft;

            if (expanded)
            {
                _expandSidebarBtn.Visible = false;
                _sidebarGlass.Visible = true;
                _sidebarGlass.BringToFront();
                _infoTooltip.BringToFront();
                _sidebarGlass.InvalidateBackdrop();
            }
            else
            {
                if (_colorPickerOpen) CloseColorPicker();
                _infoTooltip.HideTooltip();
                _expandSidebarBtn.Visible = true;
                _expandSidebarBtn.BringToFront();
                _expandSidebarBtn.Invalidate();
            }
        }

        /// <summary>
        /// 播放一次生長動畫；絕不擅自改變「自動生長動畫」開關的狀態。
        /// </summary>
        private void StartGrowAnimation()
        {
            _isGrowing = true;
            _settings.GrowProgress = 0.05f;
            _canvas.MarkCacheDirty();
        }

        private void ResetViewport(bool animate, bool showToast)
        {
            if (animate)
            {
                _viewportAnimating = true;
                _zoomSmooth.Target = 1.0f;
                _panXSmooth.Target = 0f;
                _panYSmooth.Target = 0f;
            }
            else
            {
                _viewportAnimating = false;
                _zoomSmooth.Snap(1.0f);
                _panXSmooth.Snap(0f);
                _panYSmooth.Snap(0f);
                _canvas.Zoom = 1.0f;
                _canvas.PanOffset = PointF.Empty;
            }
            if (showToast)
            {
                _canvas.ShowToast("已重設畫布視角");
            }
        }

        /// <summary>
        /// 重設基礎幾何、色彩與漸層、動畫與互動及畫布視角（保留目前深色／淺色模式），並為滑桿呈現歸位動畫。
        /// </summary>
        private void ResetAll()
        {
            CloseColorPicker();

            // 1. 重設動畫與互動開關
            _smoothTransitionEnabled = true;
            _smoothToggle.SetCheckedSilent(true);

            _windToggle.SetCheckedSilent(false);
            _settings.WindEnabled = false;
            _settings.WindTime = 0f;

            _growToggle.SetCheckedSilent(true);

            // 2. 重設基礎幾何（帶搖桿平滑歸位動畫）
            _depthSlider.AnimateToValueSilent(10);
            _settings.Depth = 10;

            _sizeSlider.AnimateToValueSilent(120);
            _sizeSmooth.Target = 120f;

            _thetaSlider.AnimateToValueSilent(45);
            _thetaSmooth.Target = 45f;

            // 3. 重設色彩與漸層（保留深／淺色模式）
            SelectPalettePreset(PalettePresets.All[0], showToast: false);

            _opacitySlider.AnimateToValueSilent(100);
            _opacitySmooth.Target = 100f;

            _outlineToggle.SetCheckedSilent(true);
            _settings.ShowOutline = true;

            _triangleToggle.SetCheckedSilent(true);
            _settings.ShowTriangles = true;

            _tileGradientToggle.SetCheckedSilent(true);
            _settings.EnableTileGradient = true;

            // 4. 重設視角並播放生長動畫
            ResetViewport(animate: true, showToast: false);
            StartGrowAnimation();
            _canvas.ShowToast("已重設全部參數與視角");
        }

        private void RandomizeTree()
        {
            CloseColorPicker();

            int presetIdx = _random.Next(PalettePresets.All.Count);
            PalettePreset preset = PalettePresets.All[presetIdx];
            SelectPalettePreset(preset, showToast: false);

            int depth = _random.Next(8, 13);
            int size = _random.Next(95, 145);
            int theta = _random.Next(26, 65);

            _depthSlider.Value = depth;
            _sizeSlider.Value = size;
            _thetaSlider.Value = theta;

            if (_growToggle.Checked)
            {
                StartGrowAnimation();
            }
            else
            {
                _isGrowing = false;
                _settings.GrowProgress = _settings.Depth;
                _canvas.MarkCacheDirty();
            }

            _canvas.ShowToast($"隨機風格：{preset.Name}（θ = {theta}°）");
        }

        private void ExportCurrentPng()
        {
            using var dlg = new SaveFileDialog
            {
                Title = "匯出畢達哥拉斯樹 PNG 圖片",
                Filter = "PNG 圖片 (*.png)|*.png",
                FileName = $"pythagoras_tree_{DateTime.Now:yyyyMMdd_HHmmss}.png"
            };

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    _canvas.ExportPng(dlg.FileName);
                    _canvas.ShowToast("PNG 圖片匯出成功！");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"匯出失敗：{ex.Message}", "匯出錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void FrameTimer_Tick(object? sender, EventArgs e)
        {
            float dt = Math.Clamp((float)_frameWatch.Elapsed.TotalSeconds, 0.001f, 0.05f);
            _frameWatch.Restart();

            bool treeDirty = false;

            // 1. 懸浮毛玻璃側欄平滑滑動收合／展開
            if (_sidebarLeftSmooth.Update(dt))
            {
                int left = (int)MathF.Round(_sidebarLeftSmooth.Current);
                if (_sidebarGlass.Left != left)
                {
                    _sidebarGlass.Left = left;
                    _sidebarGlass.InvalidateBackdrop();
                }

                if (!_sidebarExpanded && _sidebarLeftSmooth.IsSettled)
                {
                    _sidebarGlass.Visible = false;
                }
            }

            // 2. 自訂選色面板從側欄旁滑出／滑回及切換色塊時平滑對齊高度
            bool pickerMoved = _colorPickerLeftSmooth.Update(dt);
            pickerMoved |= _colorPickerTopSmooth.Update(dt);
            if (pickerMoved && _colorPicker.Visible)
            {
                int px = (int)MathF.Round(_colorPickerLeftSmooth.Current);
                int py = (int)MathF.Round(_colorPickerTopSmooth.Current);
                if (_colorPicker.Left != px || _colorPicker.Top != py)
                {
                    _colorPicker.Location = new Point(px, py);
                    _colorPicker.InvalidateBackdrop();
                }

                if (!_colorPickerOpen && _colorPickerLeftSmooth.IsSettled)
                {
                    _colorPicker.Visible = false;
                }
            }
            else if (!_colorPickerOpen && _colorPicker.Visible && _colorPickerLeftSmooth.IsSettled)
            {
                _colorPicker.Visible = false;
            }

            // 3. 側欄極細滾輪捲軸、選色面板與說明氣泡動畫
            if (_sidebarGlass.Visible)
            {
                _sidebarGlass.StepAnimation(dt);
                if (_colorPickerOpen && _activeSwatch != null)
                {
                    var (_, targetTop) = ComputePickerPositionForSwatch(_activeSwatch);
                    _colorPickerTopSmooth.Target = targetTop;
                }
            }
            if (_colorPicker.Visible)
            {
                _colorPicker.StepAnimation(dt);
            }
            _infoTooltip.StepAnimation(dt);

            // 4. 參數平滑補間
            if (_sizeSmooth.Update(dt))
            {
                _settings.BaseSize = _sizeSmooth.Current;
                treeDirty = true;
            }
            if (_thetaSmooth.Update(dt))
            {
                _settings.ThetaDegrees = _thetaSmooth.Current;
                treeDirty = true;
            }
            if (_opacitySmooth.Update(dt))
            {
                _settings.Opacity = _opacitySmooth.Current / 100f;
                treeDirty = true;
            }

            // 5. 視角重設平滑補間
            if (_viewportAnimating)
            {
                bool moved = _zoomSmooth.Update(dt);
                moved |= _panXSmooth.Update(dt);
                moved |= _panYSmooth.Update(dt);
                if (moved)
                {
                    _canvas.Zoom = _zoomSmooth.Current;
                    _canvas.PanOffset = new PointF(_panXSmooth.Current, _panYSmooth.Current);
                }
                if (_zoomSmooth.IsSettled && _panXSmooth.IsSettled && _panYSmooth.IsSettled)
                {
                    _viewportAnimating = false;
                }
            }

            // 6. 生長動畫
            if (_isGrowing)
            {
                float speed = Math.Max(2.2f, _settings.Depth * 0.68f);
                _settings.GrowProgress += dt * speed;
                if (_settings.GrowProgress >= _settings.Depth)
                {
                    _settings.GrowProgress = _settings.Depth;
                    _isGrowing = false;
                }
                treeDirty = true;
            }

            // 7. 微風搖擺動畫
            if (_settings.WindEnabled)
            {
                _settings.WindTime = (_settings.WindTime + dt) % (MathF.PI * 200f);
                treeDirty = true;
            }

            // 8. 自訂控制項彈簧與微動畫
            for (int i = 0; i < _allSliders.Count; i++) _allSliders[i].StepAnimation(dt);
            for (int i = 0; i < _allButtons.Count; i++) _allButtons[i].StepAnimation(dt);
            for (int i = 0; i < _allToggles.Count; i++) _allToggles[i].StepAnimation(dt);
            for (int i = 0; i < _allSwatches.Count; i++) _allSwatches[i].StepAnimation(dt);
            for (int i = 0; i < _paletteChips.Count; i++) _paletteChips[i].StepAnimation(dt);
            _canvas.StepOverlays(dt);

            if (treeDirty)
            {
                _canvas.MarkCacheDirty();
            }
            else if (_glassSyncPending)
            {
                // 動畫停止時立即補算最後一幀精準的毛玻璃與 HUD
                ForceSyncGlassOverlays();
                _canvas.FlushGlassBlur();
            }

            // 9. FPS 統計（每 0.5 秒更新）
            _fpsCounter++;
            if (_fpsWatch.ElapsedMilliseconds >= 500)
            {
                int fps = (int)MathF.Round(_fpsCounter * 1000f / Math.Max(1L, _fpsWatch.ElapsedMilliseconds));
                _canvas.Fps = fps;
                _fpsCounter = 0;
                _fpsWatch.Restart();
            }
        }

        /// <summary>
        /// 攔截滑鼠在毛玻璃側邊欄內的滾輪訊息，統一轉交側邊欄進行慣性捲動並防止穿透至畫布縮放。
        /// </summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == WmMouseWheel && ActiveForm == this && _sidebarGlass.Visible)
            {
                if (_sidebarGlass.ContainsScreenPoint(Cursor.Position))
                {
                    int delta = (short)((long)m.WParam >> 16);
                    _sidebarGlass.ScrollByWheel(delta);
                    return true;
                }
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && _colorPickerOpen)
            {
                CloseColorPicker();
                return true;
            }
            if (keyData == Keys.Space)
            {
                StartGrowAnimation();
                return true;
            }
            if (keyData == Keys.R)
            {
                RandomizeTree();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S))
            {
                ExportCurrentPng();
                return true;
            }
            if (keyData == Keys.Tab)
            {
                SetSidebarExpanded(!_sidebarExpanded);
                return true;
            }
            if (keyData == Keys.D0 || keyData == Keys.NumPad0)
            {
                ResetViewport(animate: true, showToast: true);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AppTheme.ApplyTitleBarTheme(Handle, _theme.Mode == ThemeMode.Dark);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Application.RemoveMessageFilter(this);
            _frameTimer.Stop();
            _frameTimer.Dispose();
            _appIcon?.Dispose();
            _appIcon = null;
            base.OnFormClosing(e);
        }

        /// <summary>
        /// 側欄頂部極簡標題區塊：以毛玻璃底圖繪製 Indigo 徽章、向量樹 Logo 與標題。
        /// </summary>
        private sealed class BrandHeaderPanel : Control
        {
            private AppTheme _theme = AppTheme.Dark;

            public BrandHeaderPanel()
            {
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
            }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Action<Control, Graphics>? BackdropPainter { get; set; }

            public void ApplyTheme(AppTheme theme)
            {
                _theme = theme;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (BackdropPainter != null)
                {
                    BackdropPainter(this, e.Graphics);
                }
                else
                {
                    e.Graphics.Clear(_theme.SidebarBg);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                float dpi = GraphicsExtensions.GetDpiScale(this);
                float badgeSize = 28f * dpi;
                float badgeY = (Height - badgeSize) * 0.5f;
                var badgeRect = new RectangleF(2f * dpi, badgeY, badgeSize, badgeSize);

                using (var badgePath = GraphicsExtensions.CreateRoundedRectPath(badgeRect, 8f * dpi))
                using (var badgeBrush = new SolidBrush(_theme.AccentSoftStrong))
                {
                    g.FillPath(badgeBrush, badgePath);
                }

                var iconRect = new RectangleF(badgeRect.X + 4.5f * dpi, badgeRect.Y + 4.5f * dpi, badgeSize - 9f * dpi, badgeSize - 9f * dpi);
                VectorIcons.Draw(g, VectorIcon.TreeLogo, iconRect, _theme.Accent, 1.8f * dpi);

                Font titleFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 14.5f, dpi, FontStyle.Bold);
                using var titleBrush = new SolidBrush(_theme.TextPrimary);
                var textRect = new RectangleF(badgeRect.Right + 9f * dpi, 0f, Math.Max(20f, Width - badgeRect.Right - 9f * dpi), Height);
                g.DrawString("畢達哥拉斯樹", titleFont, titleBrush, textRect, GraphicsExtensions.SfLeftCenter);
            }
        }
    }
}
