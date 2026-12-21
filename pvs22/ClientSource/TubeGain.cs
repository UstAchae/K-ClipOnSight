using Comfort.Common;
using EFT;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // The image tube's gain, as on the real clip-ons: the shooter turns it down and up by a knob, and the tube's own
    // power supply holds the screen's mean brightness under a limit in strong light. The limit only ever takes gain
    // away: in the dark the tube stays at its full gain. One clip-on is looked through at a time, so one state.
    public static class TubeGain
    {
        // The published range of the PVS-27's gain is 1,000 to 75,000: the knob's travel, in equal ratios.
        const float KnobRange = 75f;
        const float FullTravel = 2.5f;      // seconds from one end to the other with an arrow held
        const float Tap = 0.03f;
        const float ScreenLimit = 0.30f;    // mean brightness of the screen (linear, 1 = the phosphor's full) the supply allows
        const float Fall = 0.08f, Rise = 0.45f;  // seconds: quick to protect, slower to come back
        const float Period = 0.08f;         // seconds between readings
        const int Size = 256, Level = 4, Cells = Size >> Level;

        static float knob = 1f;
        static float limit = 1f, wanted = 1f;  // the supply's share of the full gain: now, and by the last reading
        static float fullGain = 1f;
        static float usedAt = -10f, readAt = -10f, startedAt, movedAt = -10f;
        static int steppedFrame = -1;
        static bool fresh, waiting, noted;
        static RenderTexture small;
        static readonly float[] light = new float[Cells * Cells];
        static readonly System.Action<AsyncGPUReadbackRequest> onRead = Read;

        // The arrow keys are the knob's: aiming, with a night-vision clip-on looked through. Our other mods with
        // something on the arrows (ENVG-B, F-PANO, T-7) leave them alone meanwhile; they read this by name.
        public static bool TakesArrows => Time.unscaledTime - usedAt < 0.1f && Aiming();

        // The other pair, left and right: the thermal clip-on's white hot and black hot.
        public static bool TakesModeArrows => ThermalPicture.InScope && Aiming();

        // The share of the full gain the tube works at now.
        public static float Share => limit * Mathf.Pow(KnobRange, knob - 1f);

        // Called with the lit scene before the tube draws it; full is the tube's gain with the knob at its end.
        public static void Meter(RenderTexture scene, float full)
        {
            float now = Time.unscaledTime;
            if (now - usedAt > 0.5f) { fresh = true; noted = false; startedAt = now; }
            usedAt = now;
            fullGain = full;
            if (steppedFrame != Time.frameCount)
            {
                steppedFrame = Time.frameCount;
                limit = Mathf.Lerp(limit, wanted, 1f - Mathf.Exp(-Time.unscaledDeltaTime / (wanted < limit ? Fall : Rise)));
            }
            if (!noted && now - startedAt > 1.5f) { noted = true; Note("looked through"); }
            if (waiting && now - readAt < 1f || now - readAt < Period) return;
            if (small == null)
                small = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf) { name = "clip-on light meter", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Bilinear };
            Graphics.Blit(scene, small);
            small.GenerateMips();
            AsyncGPUReadback.Request(small, Level, TextureFormat.RGBAFloat, onRead);
            waiting = true;
            readAt = now;
        }

        static void Read(AsyncGPUReadbackRequest request)
        {
            waiting = false;
            if (request.hasError) return;
            NativeArray<Color> cells = request.GetData<Color>();
            if (cells.Length < light.Length) return;
            // The round field only.
            int count = 0;
            float half = Cells * 0.5f;
            for (int y = 0; y < Cells; y++)
                for (int x = 0; x < Cells; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    if (dx * dx + dy * dy > half * half) continue;
                    Color c = cells[y * Cells + x];
                    float lum = Mathf.Max(c.r, 0f) * TubeEffect.Spectral.x + Mathf.Max(c.g, 0f) * TubeEffect.Spectral.y + Mathf.Max(c.b, 0f) * TubeEffect.Spectral.z;
                    light[count++] = float.IsNaN(lum) ? 0f : lum;
                }
            // The screen's brightness is what the shader makes of the light, saturation included, so a lamp in the
            // field counts as one white spot and does not black out the rest.
            float share = 1f;
            if (Screen(count, 1f) > ScreenLimit)
            {
                float lo = 0f, hi = 1f;
                for (int i = 0; i < 12; i++)
                {
                    share = (lo + hi) * 0.5f;
                    if (Screen(count, share) > ScreenLimit) hi = share; else lo = share;
                }
            }
            wanted = Mathf.Max(share, 0.002f);
            if (fresh) { fresh = false; limit = wanted; }
        }

        static float Screen(int count, float share)
        {
            float sum = 0f, gain = fullGain * share;
            for (int i = 0; i < count; i++) sum += 1f - Mathf.Exp(-light[i] * gain);
            return sum / Mathf.Max(count, 1);
        }

        // The knob: only while the shooter aims and looks through a night-vision clip-on. The keys are read directly:
        // BepInEx's own test fails while another key (breath, lean) is held.
        public static void Keys(KeyCode up, KeyCode down)
        {
            bool more = Input.GetKey(up), less = Input.GetKey(down);
            if (more != less && TakesArrows)
            {
                float step = Input.GetKeyDown(up) || Input.GetKeyDown(down) ? Tap : Time.unscaledDeltaTime / FullTravel;
                knob = Mathf.Clamp01(knob + (more ? step : -step));
                movedAt = Time.unscaledTime;
            }
            else if (movedAt > 0f && !more && !less) { movedAt = -10f; Note("knob set"); }
        }

        static bool Aiming()
        {
            GameWorld world = Singleton<GameWorld>.Instance;
            Player player = world != null ? world.MainPlayer : null;
            return player != null && player.ProceduralWeaponAnimation != null && player.ProceduralWeaponAnimation.IsAiming;
        }

        static void Note(string why) => PVS22Plugin.Log.LogInfo($"Tube gain ({why}): full {fullGain:F0}, brightness limit x{limit:F3}, knob {knob * 100f:F0} %, working at {fullGain * Share:F1}");
    }
}
