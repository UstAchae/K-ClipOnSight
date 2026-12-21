using EFT.CameraControl;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // The day scope's reticle sits behind the clip-on, so the clip-on's picture never colours, grains or blurs it. The
    // game draws it into the scope camera's picture before the image effects, and ours went over it. While a clip-on is
    // looked through the game's own drawing of it is moved behind the image effects.
    static class Reticle
    {
        const CameraEvent After = CameraEvent.AfterImageEffects;
        static readonly AccessTools.FieldRef<OpticRetrice, CommandBuffer> bufferRef = AccessTools.FieldRefAccess<OpticRetrice, CommandBuffer>("_commandBuffer");
        static CommandBuffer moved, ready;
        static OpticRetrice reticle;
        static Camera on;

        // Every frame while a clip-on is looked through.
        public static void OverPicture(Camera camera)
        {
            if (on != camera || reticle == null || bufferRef(reticle) != moved)
            {
                Restore();
                reticle = camera.GetComponent<OpticRetrice>();
                moved = reticle != null ? bufferRef(reticle) : null;
                if (moved == null) return;
                on = camera;
                if (ready == null) ready = new CommandBuffer { name = "clip-on reticle" };
                camera.RemoveCommandBuffer(reticle._cameraEvent, moved);
                camera.AddCommandBuffer(After, ready);
                camera.AddCommandBuffer(After, moved);
                PVS22Plugin.Log.LogInfo($"Reticle drawn over the clip-on's picture (was at {reticle._cameraEvent})");
            }
            // The image effects leave their own target and matrices behind.
            ready.Clear();
            ready.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            ready.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.nonJitteredProjectionMatrix);
        }

        public static void Restore()
        {
            if (on != null && moved != null)
            {
                on.RemoveCommandBuffer(After, ready);
                on.RemoveCommandBuffer(After, moved);
                if (reticle != null) on.AddCommandBuffer(reticle._cameraEvent, moved);
            }
            on = null;
            moved = null;
        }
    }
}
