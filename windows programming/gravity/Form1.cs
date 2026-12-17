using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Numerics;
using gravity.Controls;
using gravity.Models;
using gravity.Theme;

namespace gravity
{
    public partial class Form1 : Form
    {
        // 簡報核心物理常數
        private const float default_size = 30f;
        private const float Drag = 0.999f;
        private const float SafeCoordLimit = 8000f;

        // 模擬實體集合
        private readonly List<Particle> _particles = new();
        private readonly List<GravitySource> _gravities = new();
        private readonly List<RippleEffect> _ripples = new();
        private readonly Random _rng = new();
        private readonly Stopwatch _frameWatch = Stopwatch.StartNew();

        // 滑鼠拉弓發射狀態
        private bool is_drag = false;
        private Point Destination; // MouseDown 的起點
        private Point Source;      // MouseMove / MouseUp 的目前點（放開處即生成區域）

        // 模擬與互動狀態
        private float _errorRangeN = 0f;
        private bool _showTrails = true;
        private bool _showGrid = true;
        private bool _isPaused = false;
        private bool _syncingErrorUi = false;
        private float _dragDashPhase = 0f;
        private double _lastFrameSeconds = 0d;
        private ToastMessage? _activeToast;

        // 左側側邊欄收合狀態與滑動動畫（1 = 展開, 0 = 收合）
        private bool _isSidebarCollapsed = false;
        private float _sidebarOpenT = 1f;

        // 左側懸浮側邊欄、收合膠囊與控制項
        private FloatingSidebarPanel _sidebar = null!;
        private CollapsedSidebarPill _collapsedPill = null!;
        private LinearButton _btnCollapse = null!;
        private LinearSlider _sliderErrorN = null!;
        private LinearInputBox _inputErrorN = null!;
        private LinearButton _btnApplyError = null!;
        private LinearToggle _tglChaosCompare = null!;
        private LinearButton _btnRandomColor = null!;
        private LinearToggle _tglTrails = null!;
        private LinearToggle _tglGrid = null!;
        private LinearButton _btnThreeBody = null!;
        private LinearButton _btnPause = null!;
        private LinearButton _btnClear = null!;

        public Form1()
        {
            InitializeComponent();

            // 依螢幕實際 DPI 初始化縮放比例，確保任何系統縮放率下字體與容器精準匹配
            TokyoNightTheme.UpdateScale(this.DeviceDpi > 0 ? this.DeviceDpi : 96f);
            ApplyInitialWindowSize();

            this.DoubleBuffered = true;
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            this.timer1.Enabled = true;
            this.timer1.Interval = 10;

            BuildLeftSidebar();
            SyncErrorUiControls();
            UpdateSidebarPosition();

            this.Resize += (_, _) => UpdateSidebarPosition();
            this.KeyDown += Form1_KeyDown;
        }

        private void ApplyInitialWindowSize()
        {
            Rectangle workArea = Screen.FromControl(this).WorkingArea;
            int targetW = Math.Min(TokyoNightTheme.S(1240), (int)(workArea.Width * 0.92f));
            int targetH = Math.Min(TokyoNightTheme.S(780), (int)(workArea.Height * 0.92f));
            int minW = Math.Min(TokyoNightTheme.S(960), workArea.Width);
            int minH = Math.Min(TokyoNightTheme.S(640), workArea.Height);

            this.MinimumSize = new Size(minW, minH);
            this.ClientSize = new Size(Math.Max(minW, targetW), Math.Max(minH, targetH));
            this.Location = new Point(
                workArea.Left + (workArea.Width - this.Width) / 2,
                workArea.Top + (workArea.Height - this.Height) / 2);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            TokyoNightTheme.ApplyDarkTitleBar(this.Handle);
        }

        /// <summary>
        /// 建立類圖一風格的左側懸浮實色側邊欄（外層容器包三張獨立圓角卡片）與收合膠囊。
        /// </summary>
        private void BuildLeftSidebar()
        {
            int s(float px) => TokyoNightTheme.S(px);

            int sbWidth = s(304);
            int sbPad = s(14);
            int cardX = sbPad;
            int cardW = sbWidth - sbPad * 2;
            int innerX = cardX + s(14);
            int innerW = cardW - s(28);

            _sidebar = new FloatingSidebarPanel
            {
                Location = new Point(s(16), s(16)),
                Size = new Size(sbWidth, Math.Max(s(400), ClientSize.Height - s(32))),
                HeaderTitle = "重力模擬"
            };
            _sidebar.SyncHeaderHeight();

            _btnCollapse = new LinearButton
            {
                Location = new Point(sbWidth - s(46), s(13)),
                Size = new Size(s(32), s(32)),
                Variant = LinearButtonVariant.Secondary,
                BackSurfaceColor = TokyoNightTheme.SidebarBg,
                IsCollapseIcon = true,
                CornerRadius = 7f,
                TabStop = false
            };
            _btnCollapse.Click += (_, _) => SetSidebarCollapsed(true);
            _sidebar.Controls.Add(_btnCollapse);

            // --- 卡片一：誤差與混沌 ---
            int card1Top = s(70);
            int y1 = card1Top + s(44);
            _sliderErrorN = new LinearSlider
            {
                Location = new Point(innerX, y1),
                Size = new Size(innerW, s(54)),
                LabelText = "位置偏移 N",
                Minimum = 0f,
                Maximum = 20f,
                Value = _errorRangeN,
                DisplayBadgeText = "±0 px"
            };
            _sliderErrorN.ValueChanged += (_, _) =>
            {
                if (_syncingErrorUi) return;
                _errorRangeN = _sliderErrorN.Value;
                SyncErrorUiControls();
            };

            int y2 = y1 + s(54) + s(10);
            int applyW = s(72);
            int gap = s(8);
            _inputErrorN = new LinearInputBox
            {
                Location = new Point(innerX, y2),
                Size = new Size(innerW - applyW - gap, s(38)),
                InputText = "0"
            };
            _inputErrorN.SubmitRequested += (_, _) => ApplyErrorRangeFromInput();

            _btnApplyError = new LinearButton
            {
                Location = new Point(innerX + innerW - applyW, y2),
                Size = new Size(applyW, s(38)),
                Text = "套用",
                Variant = LinearButtonVariant.Primary
            };
            _btnApplyError.Click += (_, _) => ApplyErrorRangeFromInput();

            int y3 = y2 + s(38) + s(10);
            _tglChaosCompare = new LinearToggle
            {
                Location = new Point(innerX, y3),
                Size = new Size(innerW, s(36)),
                Text = "混沌對照 ×3",
                ActiveColor = TokyoNightTheme.Blue
            };
            _tglChaosCompare.CheckedChanged += OnChaosCompareToggled;

            int card1H = (y3 + s(36) + s(12)) - card1Top;

            // --- 卡片二：外觀與軌跡 ---
            int card2Top = card1Top + card1H + s(12);
            int y4 = card2Top + s(44);
            _btnRandomColor = new LinearButton
            {
                Location = new Point(innerX, y4),
                Size = new Size(innerW, s(38)),
                Text = "隨機小球配色",
                Variant = LinearButtonVariant.Accent,
                CustomAccent = TokyoNightTheme.Cyan,
                LeadingRainbowDot = true
            };
            _btnRandomColor.Click += (_, _) => RandomizeAllParticleColors();

            int y5 = y4 + s(38) + s(10);
            _tglTrails = new LinearToggle
            {
                Location = new Point(innerX, y5),
                Size = new Size(innerW, s(36)),
                Text = "顯示運動軌跡",
                ActiveColor = TokyoNightTheme.Blue
            };
            _tglTrails.SetCheckedSilent(_showTrails);
            _tglTrails.CheckedChanged += (_, _) =>
            {
                _showTrails = _tglTrails.Checked;
                if (!_showTrails)
                {
                    foreach (Particle p in _particles)
                    {
                        p.ClearTrail();
                    }
                }
                ShowToast(_showTrails ? "已開啟軌跡繪製" : "已關閉軌跡繪製", TokyoNightTheme.Teal);
            };

            int y6 = y5 + s(36) + s(4);
            _tglGrid = new LinearToggle
            {
                Location = new Point(innerX, y6),
                Size = new Size(innerW, s(36)),
                Text = "顯示背景點陣",
                ActiveColor = TokyoNightTheme.Blue
            };
            _tglGrid.SetCheckedSilent(_showGrid);
            _tglGrid.CheckedChanged += (_, _) =>
            {
                _showGrid = _tglGrid.Checked;
                Invalidate();
            };

            int card2H = (y6 + s(36) + s(12)) - card2Top;

            // --- 卡片三：場景與模擬 ---
            int card3Top = card2Top + card2H + s(12);
            int y7 = card3Top + s(44);
            _btnThreeBody = new LinearButton
            {
                Location = new Point(innerX, y7),
                Size = new Size(innerW, s(38)),
                Text = "載入三體混沌預設",
                Variant = LinearButtonVariant.Secondary,
                CustomAccent = TokyoNightTheme.Amber,
                LeadingDotColor = TokyoNightTheme.Amber
            };
            _btnThreeBody.Click += (_, _) => SpawnThreeBodyPreset();

            int y8 = y7 + s(38) + s(10);
            int halfW = (innerW - gap) / 2;
            _btnPause = new LinearButton
            {
                Location = new Point(innerX, y8),
                Size = new Size(halfW, s(38)),
                Text = "暫停",
                Variant = LinearButtonVariant.Secondary,
                CustomAccent = TokyoNightTheme.Amber
            };
            _btnPause.Click += (_, _) => TogglePause();

            _btnClear = new LinearButton
            {
                Location = new Point(innerX + halfW + gap, y8),
                Size = new Size(innerW - halfW - gap, s(38)),
                Text = "清除畫布",
                Variant = LinearButtonVariant.Danger
            };
            _btnClear.Click += (_, _) => ClearSimulation();

            int card3H = (y8 + s(38) + s(12)) - card3Top;

            _sidebar.SectionCards = new[]
            {
                new SectionCardDef(new Rectangle(cardX, card1Top, cardW, card1H), "誤差與混沌"),
                new SectionCardDef(new Rectangle(cardX, card2Top, cardW, card2H), "外觀與軌跡"),
                new SectionCardDef(new Rectangle(cardX, card3Top, cardW, card3H), "場景與模擬")
            };
            _sidebar.TotalContentHeight = card3Top + card3H + s(14);

            Control[] bodyControls =
            {
                _sliderErrorN,
                _inputErrorN,
                _btnApplyError,
                _tglChaosCompare,
                _btnRandomColor,
                _tglTrails,
                _tglGrid,
                _btnThreeBody,
                _btnPause,
                _btnClear
            };

            foreach (Control ctrl in bodyControls)
            {
                if (ctrl is not LinearInputBox)
                {
                    ctrl.TabStop = false;
                }
                _sidebar.Controls.Add(ctrl);
                _sidebar.RegisterScrollableChild(ctrl, ctrl.Top);
            }

            _collapsedPill = new CollapsedSidebarPill
            {
                Location = new Point(-s(180), s(16)),
                Size = new Size(s(142), s(42)),
                Visible = false,
                TabStop = false
            };
            _collapsedPill.Click += (_, _) => SetSidebarCollapsed(false);

            this.Controls.Add(_sidebar);
            this.Controls.Add(_collapsedPill);
        }

        private void SyncErrorUiControls()
        {
            _syncingErrorUi = true;
            try
            {
                string formatted = _errorRangeN.ToString("0.###", CultureInfo.InvariantCulture);
                _sliderErrorN.Value = Math.Clamp(_errorRangeN, _sliderErrorN.Minimum, _sliderErrorN.Maximum);
                _sliderErrorN.DisplayBadgeText = $"±{formatted} px";
                _inputErrorN.InputText = formatted;
            }
            finally
            {
                _syncingErrorUi = false;
            }
        }

        private void SetSidebarCollapsed(bool collapsed)
        {
            if (_isSidebarCollapsed == collapsed) return;
            _isSidebarCollapsed = collapsed;
            if (collapsed)
            {
                _inputErrorN.BlurInput();
                this.ActiveControl = null;
                this.Focus();
            }
        }

        private void UpdateSidebarPosition()
        {
            if (_sidebar == null || _collapsedPill == null) return;

            int margin = TokyoNightTheme.S(16);
            int targetH = Math.Max(TokyoNightTheme.S(260), ClientSize.Height - margin * 2);
            if (_sidebar.Height != targetH)
            {
                _sidebar.Height = targetH;
            }

            float eased = TokyoNightTheme.EaseOutCubic(_sidebarOpenT);
            int sidebarX = (int)MathF.Round(TokyoNightTheme.Lerp(-_sidebar.Width - TokyoNightTheme.S(24), margin, eased));
            _sidebar.Location = new Point(sidebarX, margin);
            _sidebar.Visible = _sidebarOpenT > 0.01f;

            float pillT = TokyoNightTheme.EaseOutCubic(TokyoNightTheme.Clamp01((0.55f - _sidebarOpenT) / 0.55f));
            int pillX = (int)MathF.Round(TokyoNightTheme.Lerp(-_collapsedPill.Width - TokyoNightTheme.S(20), margin, pillT));
            _collapsedPill.Location = new Point(pillX, margin);
            _collapsedPill.Visible = _sidebarOpenT < 0.6f;
        }

        private PointF GetPlayfieldCenter()
        {
            float margin = TokyoNightTheme.Sf(16f);
            float leftMargin = _isSidebarCollapsed ? margin : margin + _sidebar.Width + margin;
            float usableW = Math.Max(260f, ClientSize.Width - leftMargin - margin);
            float cx = leftMargin + usableW * 0.5f;
            float cy = ClientSize.Height * 0.48f;
            return new PointF(cx, cy);
        }

        private void ShowToast(string message, Color accentColor)
        {
            _activeToast = new ToastMessage(message, accentColor);
        }

        /// <summary>
        /// 解析並套用使用者輸入的浮點數誤差範圍 ±N。
        /// </summary>
        private void ApplyErrorRangeFromInput()
        {
            string raw = _inputErrorN.InputText.Trim();
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
                float.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                if (float.IsFinite(parsed) && parsed >= 0f)
                {
                    _errorRangeN = parsed;
                    SyncErrorUiControls();
                    _inputErrorN.TriggerConfirmFlash();
                    _inputErrorN.BlurInput();
                    ShowToast($"已套用位置隨機偏移 ±{_inputErrorN.InputText} px", TokyoNightTheme.Green);
                    return;
                }
            }

            _inputErrorN.TriggerErrorShake();
            ShowToast("請輸入大於或等於 0 的有效浮點數 N", TokyoNightTheme.Red);
        }

        private void OnChaosCompareToggled(object? sender, EventArgs e)
        {
            if (_tglChaosCompare.Checked)
            {
                if (_errorRangeN <= 0f)
                {
                    _errorRangeN = 1.5f;
                    SyncErrorUiControls();
                    _inputErrorN.TriggerConfirmFlash();
                    ShowToast("已開啟混沌 ×3 對照模式（自動設定 ±1.5 px 誤差）", TokyoNightTheme.Purple);
                }
                else
                {
                    ShowToast($"已開啟混沌 ×3 對照模式（±{_errorRangeN:0.###} px）", TokyoNightTheme.Purple);
                }
            }
            else
            {
                ShowToast("已切回單球發射模式", TokyoNightTheme.TextSecondary);
            }
        }

        /// <summary>
        /// 為場上所有現有小球重新隨機配色，並觸發色彩平滑過渡與擴散光環。
        /// </summary>
        private void RandomizeAllParticleColors()
        {
            if (_particles.Count == 0)
            {
                ShowToast("畫布尚無小球（新增小球時亦會自動隨機配色）", TokyoNightTheme.Cyan);
                return;
            }

            foreach (Particle p in _particles)
            {
                Color next = TokyoNightTheme.PickRandomParticleColor(_rng, p.TargetColor);
                p.SetTargetColor(next);
                _ripples.Add(new RippleEffect(p.Position, next, 44f, 1.8f, 2.8f));
            }

            ShowToast($"已為 {_particles.Count} 顆小球重新隨機配色", TokyoNightTheme.Cyan);
        }

        /// <summary>
        /// 於右側可用畫布中央建立對稱三重力源佈局，並同時釋放 3 顆極微位置差異的彩色小球。
        /// </summary>
        private void SpawnThreeBodyPreset()
        {
            _particles.Clear();
            _gravities.Clear();
            _ripples.Clear();
            is_drag = false;

            PointF center = GetPlayfieldCenter();
            float cx = center.X;
            float cy = center.Y;
            float radius = TokyoNightTheme.Sf(150f);

            for (int i = 0; i < 3; i++)
            {
                float angle = -MathF.PI * 0.5f + i * (MathF.Tau / 3f);
                Vector2 gPos = new Vector2(cx + MathF.Cos(angle) * radius, cy + MathF.Sin(angle) * radius);
                _gravities.Add(new GravitySource(gPos, i * 1.1f));
                _ripples.Add(new RippleEffect(gPos, TokyoNightTheme.Blue, 72f, 2f, 2.1f));
            }

            if (_errorRangeN <= 0f)
            {
                _errorRangeN = 1.5f;
                SyncErrorUiControls();
                _inputErrorN.TriggerConfirmFlash();
            }

            Vector2 baseLaunch = new Vector2(cx - TokyoNightTheme.Sf(195f), cy - TokyoNightTheme.Sf(30f));
            Vector2 baseSpeed = new Vector2(2.6f, 2.9f);
            SpawnParticlesWithJitter(baseLaunch, baseSpeed, 3);

            if (_isPaused)
            {
                _isPaused = false;
                _btnPause.Text = "暫停";
                _btnPause.IsActive = false;
            }

            ShowToast($"已載入三體混沌預設（初始誤差 ±{_errorRangeN:0.###} px）", TokyoNightTheme.Amber);
        }

        private void TogglePause()
        {
            _isPaused = !_isPaused;
            _btnPause.Text = _isPaused ? "繼續" : "暫停";
            _btnPause.IsActive = _isPaused;
            ShowToast(_isPaused ? "模擬已暫停" : "模擬繼續執行", TokyoNightTheme.Amber);
        }

        private void ClearSimulation()
        {
            _particles.Clear();
            _gravities.Clear();
            _ripples.Clear();
            is_drag = false;
            ShowToast("已清除所有小球與重力源", TokyoNightTheme.Red);
        }

        /// <summary>
        /// 在指定位置加上 ±N 隨機浮點偏移並生成指定數量的小球。
        /// </summary>
        private void SpawnParticlesWithJitter(Vector2 basePosition, Vector2 speed, int count)
        {
            Color? lastColor = null;
            for (int i = 0; i < count; i++)
            {
                float offsetX = NextRandomOffset(_errorRangeN);
                float offsetY = NextRandomOffset(_errorRangeN);
                Vector2 finalPos = new Vector2(basePosition.X + offsetX, basePosition.Y + offsetY);

                Color color = TokyoNightTheme.PickRandomParticleColor(_rng, lastColor);
                lastColor = color;

                _particles.Add(new Particle(finalPos, speed, color));
                _ripples.Add(new RippleEffect(finalPos, color, 46f, 1.8f, 2.6f));
            }
        }

        private float NextRandomOffset(float rangeN)
        {
            if (rangeN <= 0f) return 0f;
            return (float)(_rng.NextDouble() * 2d - 1d) * rangeN;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Tab)
            {
                SetSidebarCollapsed(!_isSidebarCollapsed);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void Form1_KeyDown(object? sender, KeyEventArgs e)
        {
            if (_inputErrorN.IsInputFocused) return;

            if (e.KeyCode == Keys.Space)
            {
                TogglePause();
                _btnPause.TriggerClickFlash();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.R)
            {
                RandomizeAllParticleColors();
                _btnRandomColor.TriggerClickFlash();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.T)
            {
                _tglTrails.Checked = !_tglTrails.Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape && is_drag)
            {
                is_drag = false;
                Invalidate();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void Form1_MouseDown(object? sender, MouseEventArgs e)
        {
            _inputErrorN.BlurInput();
            this.ActiveControl = null;
            this.Focus();

            if (e.Button == MouseButtons.Left)
            {
                Destination = e.Location;
                Source = e.Location;
                is_drag = true;
            }
            else if (e.Button == MouseButtons.Right)
            {
                Vector2 gPos = new Vector2(e.X, e.Y);
                _gravities.Add(new GravitySource(gPos));
                _ripples.Add(new RippleEffect(gPos, TokyoNightTheme.Blue, 68f, 2f, 2.2f));
            }
        }

        private void Form1_MouseMove(object? sender, MouseEventArgs e)
        {
            Source = e.Location;
            if (is_drag)
            {
                Invalidate();
            }
        }

        private void Form1_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && is_drag)
            {
                is_drag = false;
                Source = e.Location;

                const float factor = 0.1f; // 簡報初速係數
                Vector2 speed_vect = new Vector2(Destination.X - Source.X, Destination.Y - Source.Y) * factor;
                Vector2 basePos = new Vector2(Source.X, Source.Y);

                int spawnCount = _tglChaosCompare.Checked ? 3 : 1;
                SpawnParticlesWithJitter(basePos, speed_vect, spawnCount);
                Invalidate();
            }
        }

        private void timer1_Tick(object? sender, EventArgs e)
        {
            double now = _frameWatch.Elapsed.TotalSeconds;
            float dt = _lastFrameSeconds <= 0d
                ? 0.016f
                : (float)Math.Clamp(now - _lastFrameSeconds, 0.001d, 0.05d);
            _lastFrameSeconds = now;

            // 1. 推進左側側邊欄展開／收合滑動動畫
            float targetOpen = _isSidebarCollapsed ? 0f : 1f;
            if (Math.Abs(_sidebarOpenT - targetOpen) > 0.001f)
            {
                float step = dt * 5.8f;
                _sidebarOpenT = Math.Abs(targetOpen - _sidebarOpenT) <= step
                    ? targetOpen
                    : _sidebarOpenT + Math.Sign(targetOpen - _sidebarOpenT) * step;
                UpdateSidebarPosition();
            }

            // 2. 推進工具欄與控制項微互動動畫
            _sidebar.StepAnimation(dt);
            if (_collapsedPill.Visible)
            {
                _collapsedPill.StepAnimation(dt);
            }
            foreach (Control ctrl in _sidebar.Controls)
            {
                if (ctrl is IAnimatableControl animatable)
                {
                    animatable.StepAnimation(dt);
                }
            }

            // 3. 推進畫布視覺特效與實體動畫
            if (is_drag)
            {
                _dragDashPhase = (_dragDashPhase + dt * 24f) % 12f;
            }

            if (_activeToast != null)
            {
                _activeToast.Update(dt);
                if (_activeToast.IsExpired)
                {
                    _activeToast = null;
                }
            }

            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                _ripples[i].Update(dt);
                if (_ripples[i].IsFinished)
                {
                    _ripples.RemoveAt(i);
                }
            }

            foreach (GravitySource gSource in _gravities)
            {
                gSource.UpdateVisuals(dt);
            }

            foreach (Particle p in _particles)
            {
                p.UpdateVisuals(dt);
            }

            // 4. 執行簡報核心重力物理運算（未暫停時）
            if (!_isPaused)
            {
                int count = _particles.Count;
                for (int i = 0; i < count; i++)
                {
                    Particle p = _particles[i];
                    Vector2 get_acc = Vector2.Zero;

                    foreach (GravitySource gravitySource in _gravities)
                    {
                        Vector2 diff = gravitySource.Position - p.Position;
                        float length = diff.Length();
                        if (length > 0.01f)
                        {
                            diff = Vector2.Normalize(diff) / (length * length);
                            diff *= 1000f;
                            get_acc += diff;
                        }
                    }

                    if (get_acc.Length() > 1f)
                    {
                        get_acc = Vector2.Normalize(get_acc) * 1f;
                    }

                    p.Speed *= Drag;
                    p.Speed += get_acc;
                    p.Position += p.Speed;

                    if (_showTrails)
                    {
                        p.RecordTrailPoint();
                    }
                }
            }

            this.Invalidate();
        }

        private void Form1_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // 純淨實色深邃背景（移除大面積徑向漸層，徹底杜絕 8-bit 同心圓條帶）
            g.Clear(TokyoNightTheme.CanvasBg);

            if (_showGrid)
            {
                DrawBackgroundDotGrid(g);
            }

            DrawSidebarDropShadow(g);

            if (_particles.Count == 0 && _gravities.Count == 0 && !is_drag)
            {
                DrawEmptyCanvasGuide(g);
            }

            DrawRipples(g);

            if (_showTrails)
            {
                DrawTrails(g);
            }

            DrawGravitySources(g);
            DrawParticles(g);

            if (is_drag)
            {
                DrawLaunchAimAssist(g);
            }

            DrawBottomHudCard(g);
            DrawToast(g);
        }

        private static bool IsSafePoint(Vector2 v)
        {
            return float.IsFinite(v.X) &&
                   float.IsFinite(v.Y) &&
                   MathF.Abs(v.X) <= SafeCoordLimit &&
                   MathF.Abs(v.Y) <= SafeCoordLimit;
        }

        private static void DrawRadialGlow(Graphics g, PointF center, float radius, Color centerColor)
        {
            if (radius <= 2f || centerColor.A <= 0) return;

            RectangleF rect = new RectangleF(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterPoint = center;
                    pgb.CenterColor = centerColor;
                    pgb.SurroundColors = new[] { Color.FromArgb(0, centerColor) };
                    g.FillEllipse(pgb, rect);
                }
            }
        }

        private void DrawBackgroundDotGrid(Graphics g)
        {
            int step = TokyoNightTheme.S(32);
            float dotSize = TokyoNightTheme.Sf(1.6f);
            using (SolidBrush dotBrush = new SolidBrush(TokyoNightTheme.GridDot))
            {
                for (int x = step; x < ClientSize.Width; x += step)
                {
                    for (int y = step; y < ClientSize.Height; y += step)
                    {
                        g.FillRectangle(dotBrush, x, y, dotSize, dotSize);
                    }
                }
            }
        }

        private void DrawSidebarDropShadow(Graphics g)
        {
            if (_sidebar.Visible)
            {
                RectangleF baseRect = new RectangleF(_sidebar.Left, _sidebar.Top + 2f, _sidebar.Width, _sidebar.Height);
                DrawPanelShadowLayers(g, baseRect, TokyoNightTheme.Sf(14f), _sidebarOpenT);
            }

            if (_collapsedPill.Visible)
            {
                float pillAlphaT = TokyoNightTheme.Clamp01((0.55f - _sidebarOpenT) / 0.55f);
                RectangleF pillRect = new RectangleF(_collapsedPill.Left, _collapsedPill.Top + 2f, _collapsedPill.Width, _collapsedPill.Height);
                DrawPanelShadowLayers(g, pillRect, TokyoNightTheme.Sf(12f), pillAlphaT);
            }
        }

        private static void DrawPanelShadowLayers(Graphics g, RectangleF baseRect, float radius, float intensity)
        {
            if (intensity <= 0.02f) return;
            for (int layer = 3; layer >= 1; layer--)
            {
                RectangleF shadowRect = new RectangleF(
                    baseRect.X - layer * 1.5f,
                    baseRect.Y + layer * 1.8f,
                    baseRect.Width + layer * 3f,
                    baseRect.Height + layer * 2.2f);
                int alpha = (int)((24 / layer) * intensity);
                if (alpha <= 1) continue;

                using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(shadowRect, radius + layer))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(alpha, 5, 6, 10)))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        private void DrawEmptyCanvasGuide(Graphics g)
        {
            PointF center = GetPlayfieldCenter();
            float ringR = TokyoNightTheme.Sf(130f);

            using (Pen ringPen = new Pen(Color.FromArgb(34, TokyoNightTheme.Blue), 1.2f))
            {
                ringPen.DashPattern = new[] { 6f, 6f };
                g.DrawEllipse(ringPen, center.X - ringR, center.Y - ringR, ringR * 2f, ringR * 2f);
            }

            const string title = "建立你的重力實驗場";
            const string line1 = "滑鼠右鍵點擊放置重力源  ·  左鍵拖曳拉弓發射小球";
            const string line2 = "或點擊左側「載入三體混沌預設」立即觀察微小誤差發散";

            using (Font titleFont = new Font("Microsoft JhengHei UI", TokyoNightTheme.Sf(18f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font bodyFont = TokyoNightTheme.CreateControlFont(false))
            using (SolidBrush titleBrush = new SolidBrush(Color.FromArgb(165, TokyoNightTheme.TextPrimary)))
            using (SolidBrush bodyBrush = new SolidBrush(Color.FromArgb(145, TokyoNightTheme.TextSecondary)))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(title, titleFont, titleBrush, center.X, center.Y - TokyoNightTheme.Sf(28f), sf);
                g.DrawString(line1, bodyFont, bodyBrush, center.X, center.Y + TokyoNightTheme.Sf(6f), sf);
                g.DrawString(line2, bodyFont, bodyBrush, center.X, center.Y + TokyoNightTheme.Sf(30f), sf);
            }
        }

        private void DrawRipples(Graphics g)
        {
            foreach (RippleEffect ripple in _ripples)
            {
                if (!IsSafePoint(ripple.Position)) continue;

                float eased = TokyoNightTheme.EaseOutCubic(ripple.Progress);
                float radius = 6f + eased * ripple.MaxRadius;
                int alpha = (int)((1f - eased) * 170f);
                if (alpha <= 2) continue;

                using (Pen pen = new Pen(Color.FromArgb(alpha, ripple.Color), ripple.LineWidth * (1f - eased * 0.45f)))
                {
                    g.DrawEllipse(pen, ripple.Position.X - radius, ripple.Position.Y - radius, radius * 2f, radius * 2f);
                }
            }
        }

        private void DrawTrails(Graphics g)
        {
            foreach (Particle p in _particles)
            {
                if (p.Trail.Count < 2) continue;

                List<PointF> pts = new(p.Trail.Count + 1);
                for (int i = 0; i < p.Trail.Count; i++)
                {
                    Vector2 v = p.Trail[i];
                    if (IsSafePoint(v))
                    {
                        pts.Add(new PointF(v.X, v.Y));
                    }
                }

                if (IsSafePoint(p.Position) && pts.Count > 0)
                {
                    PointF last = pts[^1];
                    if (MathF.Abs(last.X - p.Position.X) > 0.1f || MathF.Abs(last.Y - p.Position.Y) > 0.1f)
                    {
                        pts.Add(new PointF(p.Position.X, p.Position.Y));
                    }
                }

                int total = pts.Count;
                if (total < 2) continue;

                int step = Math.Max(1, (total - 1) / 28);
                for (int start = 0; start < total - 1; start += step)
                {
                    int end = Math.Min(total - 1, start + step);
                    if (end <= start) continue;

                    float progress = (float)end / (total - 1);
                    int alpha = (int)(progress * progress * 195f);
                    if (alpha < 4) continue;

                    float width = 1.2f + progress * 2.2f;
                    int segCount = end - start + 1;
                    PointF[] segPts = new PointF[segCount];
                    for (int k = 0; k < segCount; k++)
                    {
                        segPts[k] = pts[start + k];
                    }

                    using (Pen trailPen = new Pen(Color.FromArgb(alpha, p.CurrentColor), width))
                    {
                        trailPen.StartCap = LineCap.Flat;
                        trailPen.EndCap = LineCap.Flat;
                        trailPen.LineJoin = LineJoin.Round;
                        g.DrawLines(trailPen, segPts);
                    }
                }
            }
        }

        private void DrawGravitySources(Graphics g)
        {
            foreach (GravitySource source in _gravities)
            {
                if (!IsSafePoint(source.Position)) continue;

                float scale = TokyoNightTheme.EaseOutBack(source.SpawnProgress);
                float size = default_size * scale;
                if (size <= 2f) continue;

                float pulse = (MathF.Sin(source.PulsePhase) + 1f) * 0.5f;
                float cx = source.Position.X;
                float cy = source.Position.Y;

                float glowR = size * (1.25f + pulse * 0.22f);
                DrawRadialGlow(g, new PointF(cx, cy), glowR, Color.FromArgb((int)(56 + pulse * 26), TokyoNightTheme.Blue));

                float orbitR = size * (0.95f + pulse * 0.14f);
                RectangleF orbitRect = new RectangleF(cx - orbitR, cy - orbitR, orbitR * 2f, orbitR * 2f);
                using (Pen orbitPen = new Pen(Color.FromArgb((int)(58 + pulse * 48), TokyoNightTheme.Cyan), 1.2f))
                {
                    orbitPen.DashPattern = new[] { 4f, 4f };
                    g.DrawArc(orbitPen, orbitRect, source.RingAngle, 145f);
                    g.DrawArc(orbitPen, orbitRect, source.RingAngle + 180f, 145f);
                }

                RectangleF coreRect = new RectangleF(cx - size * 0.5f, cy - size * 0.5f, size, size);
                using (GraphicsPath corePath = TokyoNightTheme.CreateRoundedRectPath(coreRect, 7f))
                using (LinearGradientBrush coreFill = new LinearGradientBrush(
                    coreRect,
                    Color.FromArgb(235, TokyoNightTheme.Blue),
                    Color.FromArgb(235, TokyoNightTheme.Purple),
                    45f))
                using (Pen coreBorder = new Pen(TokyoNightTheme.Cyan, 1.5f))
                {
                    g.FillPath(coreFill, corePath);
                    g.DrawPath(coreBorder, corePath);
                }

                float innerSize = Math.Max(3f, size * 0.24f);
                using (SolidBrush innerDot = new SolidBrush(TokyoNightTheme.TextPrimary))
                {
                    g.FillEllipse(innerDot, cx - innerSize * 0.5f, cy - innerSize * 0.5f, innerSize, innerSize);
                }
            }
        }

        private void DrawParticles(Graphics g)
        {
            foreach (Particle p in _particles)
            {
                if (!IsSafePoint(p.Position)) continue;

                float scale = TokyoNightTheme.EaseOutBack(p.SpawnProgress);
                float diameter = default_size * scale;
                if (diameter <= 2f) continue;

                float r = diameter * 0.5f;
                float cx = p.Position.X;
                float cy = p.Position.Y;

                DrawRadialGlow(g, new PointF(cx, cy), r * 1.75f, Color.FromArgb(72, p.CurrentColor));

                using (SolidBrush bodyBrush = new SolidBrush(p.CurrentColor))
                using (Pen rimPen = new Pen(Color.FromArgb(145, 255, 255, 255), 1.1f))
                {
                    g.FillEllipse(bodyBrush, cx - r, cy - r, diameter, diameter);
                    g.DrawEllipse(rimPen, cx - r, cy - r, diameter, diameter);
                }

                float specSize = Math.Max(3f, diameter * 0.25f);
                using (SolidBrush specBrush = new SolidBrush(Color.FromArgb(135, 255, 255, 255)))
                {
                    g.FillEllipse(specBrush, cx - r * 0.48f, cy - r * 0.48f, specSize, specSize);
                }
            }
        }

        private void DrawLaunchAimAssist(Graphics g)
        {
            if (_errorRangeN > 0f)
            {
                float boxSize = _errorRangeN * 2f;
                RectangleF jitterRect = new RectangleF(Source.X - _errorRangeN, Source.Y - _errorRangeN, boxSize, boxSize);
                using (Pen jitterPen = new Pen(Color.FromArgb(165, TokyoNightTheme.Purple), 1.3f))
                {
                    jitterPen.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(jitterPen, jitterRect.X, jitterRect.Y, jitterRect.Width, jitterRect.Height);
                }

                float previewR = Math.Max(6f, _errorRangeN);
                using (Pen circlePen = new Pen(Color.FromArgb(85, TokyoNightTheme.Purple), 1f))
                {
                    g.DrawEllipse(circlePen, Source.X - previewR, Source.Y - previewR, previewR * 2f, previewR * 2f);
                }
            }

            float half = default_size * 0.5f;
            using (Pen originPen = new Pen(Color.FromArgb(150, TokyoNightTheme.Cyan), 1.6f))
            {
                g.DrawEllipse(originPen, Source.X - half, Source.Y - half, default_size, default_size);
            }

            using (AdjustableArrowCap arrowCap = new AdjustableArrowCap(4.5f, 5.5f, true))
            using (Pen aimPen = new Pen(Color.FromArgb(225, TokyoNightTheme.TextPrimary), 2f))
            {
                aimPen.DashPattern = new[] { 5f, 3.5f };
                aimPen.DashOffset = -_dragDashPhase;
                aimPen.CustomEndCap = arrowCap;
                g.DrawLine(aimPen, Source, Destination);
            }

            float dx = (Destination.X - Source.X) * 0.1f;
            float dy = (Destination.Y - Source.Y) * 0.1f;
            float speedMag = MathF.Sqrt(dx * dx + dy * dy);
            string label = _errorRangeN > 0f
                ? $"v = {speedMag:0.0}  ·  ±{_errorRangeN:0.##} px"
                : $"v = {speedMag:0.0}";

            using (Font labelFont = TokyoNightTheme.CreateBadgeFont())
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                SizeF textSize = g.MeasureString(label, labelFont);
                float pillW = textSize.Width + TokyoNightTheme.Sf(18f);
                float pillH = textSize.Height + TokyoNightTheme.Sf(10f);
                float pad = TokyoNightTheme.Sf(16f);

                float rawX = Source.X + TokyoNightTheme.Sf(20f);
                if (rawX + pillW > ClientSize.Width - pad)
                {
                    rawX = Source.X - pillW - TokyoNightTheme.Sf(20f);
                }
                float pillX = Math.Clamp(rawX, pad, Math.Max(pad, ClientSize.Width - pillW - pad));

                float rawY = Source.Y - pillH - TokyoNightTheme.Sf(12f);
                if (rawY < pad)
                {
                    rawY = Source.Y + TokyoNightTheme.Sf(20f);
                }
                float pillY = Math.Clamp(rawY, pad, Math.Max(pad, ClientSize.Height - pillH - pad));

                RectangleF pillRect = new RectangleF(pillX, pillY, pillW, pillH);
                using (GraphicsPath pillPath = TokyoNightTheme.CreateRoundedRectPath(pillRect, TokyoNightTheme.Sf(7f)))
                using (SolidBrush pillBg = new SolidBrush(TokyoNightTheme.SidebarBg))
                using (Pen pillBorder = new Pen(TokyoNightTheme.BorderHover, 1f))
                using (SolidBrush textBrush = new SolidBrush(TokyoNightTheme.Cyan))
                {
                    g.FillPath(pillBg, pillPath);
                    g.DrawPath(pillBorder, pillPath);
                    g.DrawString(label, labelFont, textBrush, pillRect, sf);
                }
            }
        }

        /// <summary>
        /// 繪製致敬圖一右下角的雙行實色圓角狀態與快捷鍵卡片。
        /// </summary>
        private void DrawBottomHudCard(Graphics g)
        {
            string statusLine = $"小球 {_particles.Count}  ·  重力源 {_gravities.Count}  ·  誤差 ±{_errorRangeN:0.###} px  ·  {(_isPaused ? "已暫停" : "運行中")}";
            const string hintLine = "左鍵拖曳 發射  |  右鍵 重力源  |  Space 暫停  |  R 配色  |  T 軌跡  |  Tab 收合";

            using (Font titleFont = TokyoNightTheme.CreateHudTitleFont())
            using (Font subFont = TokyoNightTheme.CreateHudSubFont())
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                SizeF s1 = g.MeasureString(statusLine, titleFont);
                SizeF s2 = g.MeasureString(hintLine, subFont);

                float padX = TokyoNightTheme.Sf(18f);
                float padY = TokyoNightTheme.Sf(10f);
                float lineGap = TokyoNightTheme.Sf(4f);
                float cardW = Math.Max(s1.Width, s2.Width) + padX * 2f;
                float cardH = s1.Height + s2.Height + lineGap + padY * 2f;

                float margin = TokyoNightTheme.Sf(16f);
                float x = Math.Max(margin, ClientSize.Width - cardW - margin);
                float y = Math.Max(margin, ClientSize.Height - cardH - margin);

                RectangleF rect = new RectangleF(x, y, cardW, cardH);
                using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(rect, TokyoNightTheme.Sf(10f)))
                using (SolidBrush bg = new SolidBrush(TokyoNightTheme.SidebarBg))
                using (Pen border = new Pen(TokyoNightTheme.Border, 1f))
                using (SolidBrush titleBrush = new SolidBrush(TokyoNightTheme.TextPrimary))
                using (SolidBrush subBrush = new SolidBrush(TokyoNightTheme.TextMuted))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                    g.DrawString(statusLine, titleFont, titleBrush, new RectangleF(x, y + padY, cardW, s1.Height), sf);
                    g.DrawString(hintLine, subFont, subBrush, new RectangleF(x, y + padY + s1.Height + lineGap, cardW, s2.Height), sf);
                }
            }
        }

        private void DrawToast(Graphics g)
        {
            if (_activeToast == null) return;

            float opacity = _activeToast.Opacity;
            if (opacity <= 0.01f) return;

            using (Font toastFont = TokyoNightTheme.CreateToastFont())
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                SizeF textSize = g.MeasureString(_activeToast.Text, toastFont);
                float pillW = textSize.Width + TokyoNightTheme.Sf(44f);
                float pillH = TokyoNightTheme.Sf(38f);
                float margin = TokyoNightTheme.Sf(16f);

                PointF center = GetPlayfieldCenter();
                float pillX = Math.Clamp(center.X - pillW * 0.5f, margin, Math.Max(margin, ClientSize.Width - pillW - margin));
                float pillY = ClientSize.Height - TokyoNightTheme.Sf(122f) + _activeToast.YOffset;

                RectangleF rect = new RectangleF(pillX, pillY, pillW, pillH);
                int bgAlpha = (int)(242 * opacity);
                int fgAlpha = (int)(255 * opacity);

                using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(rect, TokyoNightTheme.Sf(9f)))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(bgAlpha, TokyoNightTheme.SidebarBg)))
                using (Pen border = new Pen(Color.FromArgb((int)(185 * opacity), _activeToast.AccentColor), 1.2f))
                using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(fgAlpha, _activeToast.AccentColor)))
                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(fgAlpha, TokyoNightTheme.TextPrimary)))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                    float dotD = TokyoNightTheme.Sf(8f);
                    g.FillEllipse(dotBrush, pillX + TokyoNightTheme.Sf(14f), pillY + (pillH - dotD) * 0.5f, dotD, dotD);
                    g.DrawString(
                        _activeToast.Text,
                        toastFont,
                        textBrush,
                        new RectangleF(pillX + TokyoNightTheme.Sf(28f), pillY, pillW - TokyoNightTheme.Sf(36f), pillH),
                        sf);
                }
            }
        }
    }
}
