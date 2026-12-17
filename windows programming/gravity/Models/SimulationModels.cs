using System.Numerics;
using gravity.Theme;

namespace gravity.Models
{
    /// <summary>
    /// 重力模擬中的運動小球實體，包含物理狀態、漸變配色、彈出動畫與軌跡記錄。
    /// </summary>
    internal sealed class Particle
    {
        public const int MaxTrailPoints = 280;

        public Vector2 Position;
        public Vector2 Speed;
        public Color CurrentColor;
        public Color TargetColor;
        public float SpawnProgress;
        public readonly List<Vector2> Trail = new(MaxTrailPoints);

        public Particle(Vector2 position, Vector2 speed, Color initialColor)
        {
            Position = position;
            Speed = speed;
            CurrentColor = initialColor;
            TargetColor = initialColor;
            SpawnProgress = 0f;
            if (float.IsFinite(position.X) && float.IsFinite(position.Y))
            {
                Trail.Add(position);
            }
        }

        /// <summary>
        /// 設定新的目標色彩，後續由視覺動畫逐幀平滑過渡。
        /// </summary>
        public void SetTargetColor(Color next)
        {
            TargetColor = next;
        }

        /// <summary>
        /// 記錄目前位置至軌跡佇列，檢查數值有效性並略過過近的重疊點。
        /// </summary>
        public void RecordTrailPoint()
        {
            if (!float.IsFinite(Position.X) || !float.IsFinite(Position.Y))
            {
                return;
            }

            if (Trail.Count > 0)
            {
                Vector2 last = Trail[^1];
                if (Vector2.DistanceSquared(last, Position) < 1.2f)
                {
                    return;
                }
            }

            Trail.Add(Position);
            if (Trail.Count > MaxTrailPoints)
            {
                Trail.RemoveAt(0);
            }
        }

        public void ClearTrail()
        {
            Trail.Clear();
            if (float.IsFinite(Position.X) && float.IsFinite(Position.Y))
            {
                Trail.Add(Position);
            }
        }

        public void UpdateVisuals(float dt)
        {
            if (SpawnProgress < 1f)
            {
                SpawnProgress = Math.Min(1f, SpawnProgress + dt * 4.5f);
            }

            if (CurrentColor.ToArgb() != TargetColor.ToArgb())
            {
                float blend = Math.Min(1f, dt * 10f);
                CurrentColor = TokyoNightTheme.LerpColor(CurrentColor, TargetColor, blend);
                if (Math.Abs(CurrentColor.R - TargetColor.R) <= 2 &&
                    Math.Abs(CurrentColor.G - TargetColor.G) <= 2 &&
                    Math.Abs(CurrentColor.B - TargetColor.B) <= 2)
                {
                    CurrentColor = TargetColor;
                }
            }
        }
    }

    /// <summary>
    /// 重力源實體，具備登場展開、呼吸脈動與外圍軌道環旋轉相位。
    /// </summary>
    internal sealed class GravitySource
    {
        public Vector2 Position;
        public float SpawnProgress;
        public float PulsePhase;
        public float RingAngle;

        public GravitySource(Vector2 position, float initialPhase = 0f)
        {
            Position = position;
            SpawnProgress = 0f;
            PulsePhase = initialPhase;
            RingAngle = initialPhase * 25f;
        }

        public void UpdateVisuals(float dt)
        {
            if (SpawnProgress < 1f)
            {
                SpawnProgress = Math.Min(1f, SpawnProgress + dt * 4.0f);
            }

            PulsePhase += dt * 2.4f;
            if (PulsePhase > MathF.Tau)
            {
                PulsePhase -= MathF.Tau;
            }

            RingAngle = (RingAngle + dt * 28f) % 360f;
        }
    }

    /// <summary>
    /// 畫布點擊或觸發事件時的幾何擴散波紋動畫。
    /// </summary>
    internal sealed class RippleEffect
    {
        public Vector2 Position;
        public Color Color;
        public float Progress;
        public float MaxRadius;
        public float LineWidth;
        public float Speed;

        public bool IsFinished => Progress >= 1f;

        public RippleEffect(Vector2 position, Color color, float maxRadius = 64f, float lineWidth = 2f, float speed = 2.2f)
        {
            Position = position;
            Color = color;
            MaxRadius = maxRadius;
            LineWidth = lineWidth;
            Speed = speed;
            Progress = 0f;
        }

        public void Update(float dt)
        {
            Progress = Math.Min(1f, Progress + dt * Speed);
        }
    }

    /// <summary>
    /// 底部極簡膠囊提示訊息（自動滑入與淡出）。
    /// </summary>
    internal sealed class ToastMessage
    {
        public string Text { get; }
        public Color AccentColor { get; }
        public float Age { get; private set; }
        public float Duration { get; }

        public bool IsExpired => Age >= Duration;

        public float Opacity
        {
            get
            {
                const float fadeIn = 0.22f;
                const float fadeOut = 0.35f;
                if (Age < fadeIn)
                {
                    return TokyoNightTheme.EaseOutCubic(Age / fadeIn);
                }

                float remaining = Duration - Age;
                if (remaining < fadeOut)
                {
                    return TokyoNightTheme.Clamp01(remaining / fadeOut);
                }

                return 1f;
            }
        }

        public float YOffset
        {
            get
            {
                const float slideIn = 0.25f;
                if (Age < slideIn)
                {
                    float ease = TokyoNightTheme.EaseOutCubic(Age / slideIn);
                    return (1f - ease) * 16f;
                }

                float remaining = Duration - Age;
                if (remaining < 0.25f)
                {
                    float outT = 1f - TokyoNightTheme.Clamp01(remaining / 0.25f);
                    return outT * 8f;
                }

                return 0f;
            }
        }

        public ToastMessage(string text, Color accentColor, float duration = 2.4f)
        {
            Text = text;
            AccentColor = accentColor;
            Duration = duration;
            Age = 0f;
        }

        public void Update(float dt)
        {
            Age += dt;
        }
    }
}
