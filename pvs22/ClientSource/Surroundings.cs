using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // How light it is around the shooter: the mean of the lit scene the main camera has drawn, before its image effects
    // (so no goggles' picture in it), averaged on the graphics card and read there by the thermal picture's shader.
    static class Surroundings
    {
        const CameraEvent When = CameraEvent.BeforeImageEffects;
        const int Size = 256;  // its smallest mip (8) is the mean
        static readonly int meanId = Shader.PropertyToID("_ClipOnAround");
        static CommandBuffer take;
        static Camera on;
        static RenderTexture mean;

        // Every frame while it is needed.
        public static void Watch(Material material, int pass)
        {
            Camera camera = Camera.main;
            if (mean == null)
            {
                mean = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf) { name = "clip-on surroundings", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                mean.Create();
                RenderTexture before = RenderTexture.active;
                RenderTexture.active = mean;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = before;
                mean.GenerateMips();
            }
            material.SetTexture(meanId, mean);
            if (camera == on) return;
            Stop();
            if (camera == null) return;
            take = new CommandBuffer { name = "clip-on surroundings" };
            take.Blit(BuiltinRenderTextureType.CameraTarget, mean, material, pass);
            take.GenerateMips(mean);
            // (the camera's own target back for what comes after)
            take.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            camera.AddCommandBuffer(When, take);
            on = camera;
        }

        public static void Stop()
        {
            if (on != null && take != null) on.RemoveCommandBuffer(When, take);
            if (take != null) take.Release();
            take = null;
            on = null;
        }
    }
}
