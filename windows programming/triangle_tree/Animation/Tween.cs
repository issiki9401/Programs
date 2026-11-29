namespace triangle_tree.Animation
{
    /// <summary>
    /// 常用緩動函式集合，讓 UI 與幾何動畫具備自然的加減速曲線。
    /// </summary>
    public static class Easing
    {
        public static float Clamp01(float t) => Math.Clamp(t, 0f, 1f);

        public static float EaseOutQuad(float t)
        {
            t = Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        public static float EaseOutCubic(float t)
        {
            t = Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float EaseInOutCubic(float t)
        {
            t = Clamp01(t);
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;
        }

        public static float EaseOutBack(float t)
        {
            t = Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }

    /// <summary>
    /// 指數阻尼平滑數值補間器，用於滑桿軌道、視角縮放與側欄收合動畫。
    /// </summary>
    public sealed class SmoothValue
    {
        public float Current { get; private set; }
        public float Target { get; set; }
        public float Speed { get; set; }
        public float Threshold { get; set; }

        public SmoothValue(float initialValue, float speed = 12f, float threshold = 0.01f)
        {
            Current = initialValue;
            Target = initialValue;
            Speed = speed;
            Threshold = threshold;
        }

        /// <summary>
        /// 是否已經收斂至目標值。
        /// </summary>
        public bool IsSettled => MathF.Abs(Target - Current) <= Threshold;

        /// <summary>
        /// 立即同步目前值與目標值（跳過動畫）。
        /// </summary>
        public void Snap(float value)
        {
            Current = value;
            Target = value;
        }

        /// <summary>
        /// 以時間增量 dt（秒）推進補間，回傳數值是否有變動。
        /// </summary>
        public bool Update(float dt)
        {
            if (IsSettled)
            {
                if (Current != Target)
                {
                    Current = Target;
                    return true;
                }
                return false;
            }

            float factor = 1f - MathF.Exp(-Speed * dt);
            Current += (Target - Current) * factor;

            if (MathF.Abs(Target - Current) <= Threshold)
            {
                Current = Target;
            }

            return true;
        }
    }

    /// <summary>
    /// 阻尼彈簧物理補間器，賦予按鈕、開關與滑桿拇指活潑自然的回彈手感。
    /// </summary>
    public sealed class SpringValue
    {
        public float Current { get; private set; }
        public float Target { get; set; }
        public float Velocity { get; private set; }
        public float Stiffness { get; set; }
        public float Damping { get; set; }
        public float Threshold { get; set; }

        public SpringValue(float initialValue, float stiffness = 320f, float damping = 22f, float threshold = 0.004f)
        {
            Current = initialValue;
            Target = initialValue;
            Stiffness = stiffness;
            Damping = damping;
            Threshold = threshold;
        }

        /// <summary>
        /// 是否已穩定停在目標值。
        /// </summary>
        public bool IsSettled =>
            MathF.Abs(Target - Current) <= Threshold &&
            MathF.Abs(Velocity) <= Threshold * 4f;

        /// <summary>
        /// 立即貼齊指定數值並清除速度。
        /// </summary>
        public void Snap(float value)
        {
            Current = value;
            Target = value;
            Velocity = 0f;
        }

        /// <summary>
        /// 施加瞬間物理推力，製造微彈跳回饋。
        /// </summary>
        public void Impulse(float velocityDelta)
        {
            Velocity += velocityDelta;
        }

        /// <summary>
        /// 採用子步進推進彈簧模擬，確保在各種幀率下都穩定不發散。
        /// </summary>
        public bool Update(float dt)
        {
            if (IsSettled)
            {
                if (Current != Target || Velocity != 0f)
                {
                    Current = Target;
                    Velocity = 0f;
                    return true;
                }
                return false;
            }

            float remaining = Math.Clamp(dt, 0.0005f, 0.05f);
            while (remaining > 0f)
            {
                float step = MathF.Min(remaining, 0.016f);
                float force = (Target - Current) * Stiffness;
                float accel = force - Velocity * Damping;
                Velocity += accel * step;
                Current += Velocity * step;
                remaining -= step;
            }

            if (IsSettled)
            {
                Current = Target;
                Velocity = 0f;
            }

            return true;
        }
    }
}
