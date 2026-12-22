using System.Collections.Generic;
using EFT.Visual;
using HarmonyLib;
using UnityEngine;

namespace UstAchae.PVS22
{
    // IR through the image-tube clip-ons. The game shows IR only to a camera whose night vision is on: IkLight lights an
    // IR light for the optic camera while that camera's NightVision is On, and the IR lasers' shader draws them while the
    // global _NightVisionOn is 1 (each NightVision component sets it in its own pre-cull). The clip-on's tube takes the
    // place of the optic camera's night-vision component, which was switched off, so IR lights and lasers were dark in
    // it (and in the eyepiece picture, a camera of our own the game knows nothing of). Now the component is left On but
    // not enabled (its picture not drawn), and the global is 1 while either camera of ours renders, as it was before.
    static class IrSeen
    {
        static readonly int nightVisionOnId = Shader.PropertyToID("_NightVisionOn");
        static readonly AccessTools.FieldRef<IkLight, float> ownIntensity = AccessTools.FieldRefAccess<IkLight, float>("_prevIntensity");

        struct Lit { public Light Light; public float Was; }
        static readonly List<Lit> lit = new List<Lit>();
        static Camera tubeCamera, eyepiece;
        static int tubeFrame = -10;
        static bool held;
        static float was;

        internal static void Install(Harmony harmony)
        {
            Camera.onPreCull += PreCull;
            Camera.onPostRender += PostRender;
            var preCull = AccessTools.Method(typeof(IkLight), nameof(IkLight.OnPreCullLight));
            if (preCull != null) harmony.Patch(preCull, postfix: new HarmonyMethod(typeof(IrSeen), nameof(IkLightPostfix)));
            else PVS22Plugin.Log.LogWarning("IkLight.OnPreCullLight not found: IR lights stay dark in the clip-on's eyepiece picture");
        }

        // The optic camera shows the tube's picture this frame (from the optic updater's LateUpdate, before it renders).
        internal static void TubeOn(Camera optic)
        {
            tubeCamera = optic;
            tubeFrame = Time.frameCount;
        }

        static void PreCull(Camera camera)
        {
            if (camera != null && camera == tubeCamera && Time.frameCount - tubeFrame <= 1) Hold();
        }

        static void PostRender(Camera camera)
        {
            if (camera != null && camera == tubeCamera) Release();
        }

        // Around the eyepiece picture's render (inside the main camera's culling): IR lights lit for it, and as they
        // were after, for the main camera.
        internal static void BeginEyepiece(Camera camera)
        {
            eyepiece = camera;
            Hold();
        }

        internal static void EndEyepiece()
        {
            eyepiece = null;
            foreach (Lit l in lit)
                if (l.Light != null) l.Light.intensity = l.Was;
            lit.Clear();
            Release();
        }

        static void IkLightPostfix(IkLight __instance, Camera cam)
        {
            if (eyepiece == null || cam != eyepiece || __instance == null) return;
            Light light = __instance.Light;
            if (light == null) return;
            lit.Add(new Lit { Light = light, Was = light.intensity });
            light.intensity = ownIntensity(__instance);
        }

        static void Hold()
        {
            if (held) return;
            was = Shader.GetGlobalFloat(nightVisionOnId);
            Shader.SetGlobalFloat(nightVisionOnId, 1f);
            held = true;
        }

        static void Release()
        {
            if (!held) return;
            held = false;
            Shader.SetGlobalFloat(nightVisionOnId, was);
        }
    }
}
