using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // Evidence for the two ways the thermal picture is made (scope camera, eyepiece camera): once a second after each
    // starts to be used, what the camera drew at a few points down the picture: the game's heat as drawn and as it
    // arrived, whether the game's thermal switch was on for it, and the degrees made of it. At most a few lines a session.
    class HeatProbe
    {
        const int Side = 16, MostLines = 6;
        static readonly int drawnId = Shader.PropertyToID("_ClipOnProbeDrawn"), arrivedId = Shader.PropertyToID("_ClipOnProbeArrived");

        readonly string name;
        float startedAt = -10f, usedAt = -10f;
        bool done;
        int lines;
        RenderTexture drawn, arrived;

        public static readonly HeatProbe Scope = new HeatProbe("scope"), Eyepiece = new HeatProbe("eyepiece");

        HeatProbe(string name) { this.name = name; }

        // True for the one frame whose values are kept.
        public bool Due()
        {
            float now = Time.unscaledTime;
            if (now - usedAt > 0.5f) { startedAt = now; done = false; }
            usedAt = now;
            if (done || lines >= MostLines || now - startedAt < 1f) return false;
            done = true;
            lines++;
            if (drawn == null)
            {
                drawn = new RenderTexture(Side, Side, 0, RenderTextureFormat.ARGBFloat) { name = "clip-on probe drawn" };
                arrived = new RenderTexture(Side, Side, 0, RenderTextureFormat.ARGBFloat) { name = "clip-on probe arrived" };
            }
            return true;
        }

        public void AfterSurfaces(CommandBuffer cb, Material material) => cb.Blit(BuiltinRenderTextureType.GBuffer0, drawn, material, 4);
        public void AfterAll(CommandBuffer cb, Material material) => cb.Blit(BuiltinRenderTextureType.CameraTarget, arrived, material, 4);

        // heat: the degrees made in the same frame.
        public void Report(RenderTexture heat)
        {
            var degrees = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.RFloat);
            Graphics.Blit(heat, degrees);
            Color[] a = null, b = null;
            AsyncGPUReadback.Request(drawn, 0, TextureFormat.RGBAFloat, r => { if (!r.hasError) a = r.GetData<Color>().ToArray(); });
            AsyncGPUReadback.Request(arrived, 0, TextureFormat.RGBAFloat, r => { if (!r.hasError) b = r.GetData<Color>().ToArray(); });
            AsyncGPUReadback.Request(degrees, 0, TextureFormat.RFloat, r =>
            {
                RenderTexture.ReleaseTemporary(degrees);
                if (r.hasError || a == null || b == null) return;
                NativeArray<float> c = r.GetData<float>();
                var text = new StringBuilder("Heat probe (").Append(name).Append("): thermal switch while drawing ").Append(a[Side * Side / 2].g.ToString("F0")).Append(" ; heat drawn>arrived=degrees, left middle right, bottom row first");
                for (int y = 1; y < Side; y += 2)
                {
                    text.Append(" |");
                    for (int x = 3; x < Side; x += 5) { int i = y * Side + x; text.Append(' ').Append(a[i].r.ToString("F2")).Append('>').Append(b[i].r.ToString("F2")).Append('=').Append(c[i].ToString("F1")); }
                }
                PVS22Plugin.Log.LogInfo(text.ToString());
            });
        }
    }
}
