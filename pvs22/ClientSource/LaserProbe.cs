using HarmonyLib;
using UnityEngine;

namespace UstAchae.PVS22
{
    // Evidence only (0.3.13): visible lasers were not seen through the clip-ons (the user's, 2026-12-22, a scope behind
    // the clip-on; the same scope without one shows them, as the game has it). Every 2 s while the tube's picture is on,
    // what each laser did when it last ran: how often it ran this frame, what its ray hit (the object and how far), its
    // intensity, and the scope camera's near plane. Changes nothing.
    static class LaserProbe
    {
        static int calls, callsFrame = -1, lastCalls;
        static float nextLog;
        static LaserBeam last;
        static int logged;

        internal static void Install(Harmony harmony)
        {
            var lateUpdate = AccessTools.Method(typeof(LaserBeam), nameof(LaserBeam.LateUpdate));
            if (lateUpdate != null) harmony.Patch(lateUpdate, postfix: new HarmonyMethod(typeof(LaserProbe), nameof(After)) { priority = Priority.Last });
        }

        static void After(LaserBeam __instance)
        {
            if (callsFrame != Time.frameCount) { lastCalls = calls; calls = 0; callsFrame = Time.frameCount; }
            calls++;
            if (__instance != null && __instance.BeamMaterial != null && __instance.BeamMaterial.name != "LaserBeamIk") last = __instance;
        }

        // From the optic updater's LateUpdate while the image tube is on.
        internal static void Tick(Camera optic)
        {
            if (logged >= 30 || Time.unscaledTime < nextLog) return;
            nextLog = Time.unscaledTime + 2f;
            logged++;
            if (last == null || !last.isActiveAndEnabled)
            {
                PVS22Plugin.Log.LogInfo($"Laser probe: no visible laser on (laser runs last frame {lastCalls}); near plane {optic.nearClipPlane:F3}");
                return;
            }
            Transform t = last.transform;
            Vector3 forward = t.forward;
            string hit = "nothing";
            if (Physics.Raycast(t.position + forward * last.RayStart, forward, out RaycastHit h, last.MaxDistance, last.Mask))
                hit = $"{h.collider.name} (layer {h.collider.gameObject.layer}) at {h.distance:F2} m, {(h.point - optic.transform.position).magnitude:F2} m from the scope camera";
            float toEmitter = Vector3.Dot(t.position - optic.transform.position, optic.transform.forward);
            bool inView = (optic.cullingMask & (1 << LayerMask.NameToLayer("Default"))) != 0;
            PVS22Plugin.Log.LogInfo($"Laser probe: {last.name} intensity {last.IntensityFactor:F2}, ray hits {hit}; emitter {toEmitter:F2} m ahead of the scope camera, "
                + $"near plane {optic.nearClipPlane:F3}, Default layer drawn {inView}, laser runs last frame {lastCalls}, _NightVisionOn {Shader.GetGlobalFloat("_NightVisionOn"):F0}");
        }
    }
}
