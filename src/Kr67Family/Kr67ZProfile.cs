#if KR67Z_LAB
using System;

namespace Japensou.NuclearOption.Kr67Family
{
    // Fictional game balance, independent of the shared world atmosphere.
    internal static class Kr67ZProfile
    {
        internal const float Ceiling = 58000f;
        internal const float Rating = 2f;
        // Match the endpoints of the previous game speed fade for both channels.
        internal const float FadeStart = 2000f;
        internal const float FadeEnd = 2400f;
        private static float Ramp(float a, float b, float x)
        {
            float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a)));
            return t * t * (3f - 2f * t);
        }

        internal static float Output(float altitude, float speed)
        {
            if (float.IsNaN(altitude) || float.IsInfinity(altitude) ||
                float.IsNaN(speed) || float.IsInfinity(speed) || altitude >= Ceiling ||
                speed >= FadeEnd || speed < 0f) return 0f;
            float cruise = Ramp(480f, 900f, speed);
            float baseMode = 1f - Ramp(9000f, 30000f, altitude);
            float combined = baseMode + (1f - baseMode) * cruise;
            return combined * Ramp(0f, 4000f, Ceiling - altitude) *
                Ramp(0f, FadeEnd - FadeStart, FadeEnd - speed);
        }

        // Never delay the cutoff. Ease power back in after a coast or a change of mode.
        internal static float Recover(float last, float target, float dt)
        {
            if (last < 0f || target <= last) return target;
            if (!(dt > 0f)) return last;
            float gap = (target - last) * (float)Math.Exp(-dt / .35f);
            return gap < .00001f ? target : target - gap;
        }
    }
}
#endif
