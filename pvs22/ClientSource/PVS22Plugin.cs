using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BSG.CameraEffects;
using EFT.CameraControl;
using HarmonyLib;
using UnityEngine;

namespace UstAchae.PVS22
{
    // Clip-on sights (AN/PVS-22, PVS-27, PVS-30, UTC XII): when a clip-on sits in line in front of the optic
    // being looked through, the optic camera renders night vision (or thermal, for clip-ons with a
    // "clipon_thermal" marker), and its near plane moves past the clip-on so the housing itself does not fill
    // the scope picture.
    public class PVS22Plugin : MonoBehaviour
    {
        internal const string Guid = "com.ustachae.cliponsight";
        // Started by the trader Justachae's client plugin, the one plugin BepInEx sees (the user's, 2026-12-22: "Justachae 是一个
        // 模组，只应该看到 Justachae"): its log, and this part's own old config file, read once for settings saved there
        // before they moved under Justachae.
        private ManualLogSource Logger { get { return _logger ?? (_logger = BepInEx.Logging.Logger.CreateLogSource("Justachae")); } }
        private ManualLogSource _logger;
        internal ConfigFile Config { get { return _config ?? (_config = new ConfigFile(System.IO.Path.Combine(BepInEx.Paths.ConfigPath, Guid + ".cfg"), false)); } }
        private ConfigFile _config;
        const string FrontMarker = "pvs22_front";
        const string RearMarker = "pvs22_rear";
        const string ThermalMarker = "clipon_thermal";
        // The rear boot slips over the objective bell, so it may start slightly behind the optic camera.
        const float RearBehindTolerance = 0.06f;
        // How far the clip-on axis may sit off the optic axis and still count as in line.
        const float AxisTolerance = 0.045f;

        static ConfigEntry<float> gain;
        static ConfigEntry<float> noise;
        static ConfigEntry<KeyboardShortcut> gainUp, gainDown, polarity, polarityOther;
        static ConfigEntry<bool> blackHot;

        internal static float Gain => gain.Value;
        internal static bool BlackHot { get => blackHot.Value; set => blackHot.Value = value; }
        internal static float Noise => noise.Value;

        static readonly AccessTools.FieldRef<OpticComponentUpdater, OpticSight> sightRef = AccessTools.FieldRefAccess<OpticComponentUpdater, OpticSight>("_opticSight");
        static readonly AccessTools.FieldRef<OpticComponentUpdater, Camera> cameraRef = AccessTools.FieldRefAccess<OpticComponentUpdater, Camera>("opticCamera");
        static readonly AccessTools.FieldRef<OpticComponentUpdater, NightVision> nightVisionRef = AccessTools.FieldRefAccess<OpticComponentUpdater, NightVision>("nightVision");
        static readonly AccessTools.FieldRef<OpticComponentUpdater, ThermalVision> thermalVisionRef = AccessTools.FieldRefAccess<OpticComponentUpdater, ThermalVision>("thermalVision");
        static readonly AccessTools.FieldRef<OpticComponentUpdater, int> cachedOpticRef = AccessTools.FieldRefAccess<OpticComponentUpdater, int>("cachedOpticId");

        static OpticComponentUpdater applied;
        static bool appliedThermal;
        // The optic the settings were applied for. When the optic behind the clip-on is swapped (or removed and
        // mounted again) the game rebuilds the optic camera for it and turns our thermal off, so apply again.
        static OpticSight appliedSight;
        static OpticSight searchedSight;
        static float searchedAt;
        static Transform front, rear;
        static ScopeThermalVisionData clipOnThermal;  // the found clip-on's thermal data, null for night vision

        internal static BepInEx.Logging.ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            JustachaeSettings.Label = "夹式瞄具";
            // New section and keys: the old "PVS-22" values were for the game's own night-vision effect.
            gain = JustachaeSettings.Bind(Config, "Night vision", "Gain", 30f, new ConfigDescription("Image tube gain of the night-vision clip-ons at full knob (the base; the PVS-27 and PVS-30 scale it by their own published figures).", new AcceptableValueRange<float>(1f, 200f)));
            noise = JustachaeSettings.Bind(Config, "Night vision", "Noise", 1f, new ConfigDescription("Scale of the tube noise: grain, scintillation and fixed pattern. 0 turns it off.", new AcceptableValueRange<float>(0f, 3f)));
            gainUp = JustachaeSettings.Bind(Config, "Night vision", "Gain knob up", new KeyboardShortcut(KeyCode.UpArrow), "Turns the clip-on's gain up while aiming through it: tap or hold.");
            gainDown = JustachaeSettings.Bind(Config, "Night vision", "Gain knob down", new KeyboardShortcut(KeyCode.DownArrow), "Turns the clip-on's gain down while aiming through it: tap or hold.");
            blackHot = JustachaeSettings.Bind(Config, "Thermal", "Black hot", false, "The thermal clip-on's picture: hot things black on a light scene, instead of white on a dark one.");
            polarity = JustachaeSettings.Bind(Config, "Thermal", "White hot / black hot", new KeyboardShortcut(KeyCode.LeftArrow), "Changes between white hot and black hot while aiming through the thermal clip-on.");
            polarityOther = JustachaeSettings.Bind(Config, "Thermal", "White hot / black hot (second key)", new KeyboardShortcut(KeyCode.RightArrow), "The same.");
            var harmony = new Harmony("com.ustachae.pvs22");
            harmony.Patch(AccessTools.Method(typeof(OpticComponentUpdater), "LateUpdate"),
                postfix: new HarmonyMethod(typeof(PVS22Plugin), nameof(AfterOpticLateUpdate)));
            ClipOnPlacement.Patch(harmony);
            IrSeen.Install(harmony);
        }

        void Update()
        {
            TubeGain.Keys(gainUp.Value.MainKey, gainDown.Value.MainKey);
            ThermalPicture.Keys(polarity.Value.MainKey, polarityOther.Value.MainKey);
            BodyHeat.Track();
        }

        static void AfterOpticLateUpdate(OpticComponentUpdater __instance)
        {
            OpticSight sight = sightRef(__instance);
            Camera camera = cameraRef(__instance);
            if (sight == null || camera == null) return;

            Transform cam = camera.transform;
            // A clip-on is not a sight itself (the user's choice), so the optic here is always another one.
            bool active = FindClipOn(sight) && InLine(cam);
            if (active)
            {
                if (sight != appliedSight) { applied = null; appliedSight = sight; }
                NightVision nightVision = nightVisionRef(__instance);
                ImageProfile profile = ImageProfile.For(front.parent);
                float over = profile.Overmagnification(camera.fieldOfView);
                if (clipOnThermal != null)
                {
                    TubeEffect.Hide(camera);
                    bool own = ThermalPicture.Ready;
                    ThermalVision game = thermalVisionRef(__instance);
                    ApplyThermal(__instance, game, nightVision, own ? 1f : over);
                    if (own)
                    {
                        // The game's own finish is not shown: none of its extras either.
                        game.IsGlitch = game.IsPixelated = game.IsNoisy = game.IsMotionBlurred = game.IsFpsStuck = false;
                        ThermalPicture.Show(camera, game);
                    }
                }
                else
                {
                    // The game's own night-vision picture not drawn (the tube's is), but On: the game lights IR lights
                    // for the optic camera by it, and K-3PS-C reads it as a sight seen with night vision (IrSeen.cs).
                    nightVision.enabled = false;
                    nightVision.On = true;
                    IrSeen.TubeOn(camera);
                    ThermalPicture.Hide(camera);
                    // A thermal clip-on changed for this one while the scope was not looked through left the scope
                    // camera's thermal on: the game sets that up anew only for another optic.
                    ThermalVision left = thermalVisionRef(__instance);
                    if (left.enabled)
                    {
                        left.On = false;
                        left.enabled = false;
                        Log.LogInfo("Scope camera's thermal, left on by the clip-on before, switched off for the image tube");
                    }
                    TubeEffect.Show(camera, front.parent, profile, over);
                    applied = __instance;  // so the optic's own settings come back when the clip-on is gone
                    appliedThermal = false;
                }
                // (our thermal picture has its sensor's own pixels, which is all the detail there is)
                bool sensor = clipOnThermal != null && ThermalPicture.Ready;
                MagnificationBlur.Set(camera, front.parent, sensor ? 0f : MagnificationBlur.RadiusFor(profile, profile.RatingFraction(camera.fieldOfView)));
                Reticle.OverPicture(camera);
                // Clip past whichever end of the clip-on is farther down the optic axis.
                float clear = Mathf.Max(Vector3.Dot(front.position - cam.position, cam.forward),
                    Vector3.Dot(rear.position - cam.position, cam.forward)) + 0.01f;
                camera.nearClipPlane = Mathf.Max(sight.CameraData.NearClipPlane, clear);
            }
            else if (applied == __instance)
            {
                // Let the game rebuild the optic's own settings (its own night vision, near plane, effects).
                MagnificationBlur.Set(camera, null, 0f);
                TubeEffect.Hide(camera);
                ThermalPicture.Hide(camera);
                Reticle.Restore();
                applied = null;
                cachedOpticRef(__instance) = 0;
                __instance.CopyComponentFromOptic(sight);
                // (the game sets On only for a sight with night vision of its own: left on by us, IR would show in it)
                NightVision nightVision = nightVisionRef(__instance);
                if (nightVision != null && !nightVision.enabled) nightVision.On = false;
            }
        }

        // Thermal clip-on in front of a magnified optic: the optic camera's own ThermalVision, set up from the
        // clip-on's thermal data the same way OpticComponentUpdater.CopyComponentFromOptic does for thermal scopes.
        static void ApplyThermal(OpticComponentUpdater updater, ThermalVision thermalVision, NightVision nightVision, float over = 1f)
        {
            // Every frame, like the night-vision path: the game may switch these back for the optic's own settings.
            nightVision.enabled = false;
            nightVision.On = false;
            thermalVision.enabled = true;
            thermalVision.On = true;
            Overmagnify(thermalVision, over);
            if (applied == updater && appliedThermal) return;
            ScopeThermalVisionData data = clipOnThermal;
            thermalVision.IsGlitch = data.ThermalVisionIsGlitch;
            thermalVision.IsPixelated = data.ThermalVisionIsPixelated;
            thermalVision.IsNoisy = data.ThermalVisionIsNoisy;
            thermalVision.IsMotionBlurred = data.ThermalVisionIsMotionBlurred;
            thermalVision.IsFpsStuck = data.ThermalVisionIsFpsStuck;
            thermalVision.ThermalVisionUtilities = data.ThermalVisionUtilities;
            thermalVision.StuckFpsUtilities = data.StuckFPSUtilities;
            thermalVision.MotionBlurUtilities = data.MotionBlurUtilities;
            thermalVision.GlitchUtilities = data.GlitchUtilities;
            thermalVision.PixelationUtilities = data.PixelationUtilities;
            thermalVision.ChromaticAberrationThermalShift = data.ChromaticAberrationThermalShift;
            thermalVision.UnsharpBias = data.UnsharpBias;
            thermalVision.UnsharpRadiusBlur = data.UnsharpRadiusBlur;
            applied = updater;
            appliedThermal = true;
            thermalOver = -1f;
            Overmagnify(thermalVision, over);
        }

        // Thermal past its rating: the 640x480 sensor's pixel grid shows (pixelation blocks grow with the extra
        // magnification and blend in) and the noise rises. Works on copies, so the clip-on's data stays intact.
        static float thermalOver = -1f;
        static readonly System.Func<object, object> clone = o => AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(o, null);

        static void Overmagnify(ThermalVision thermalVision, float over)
        {
            over = Mathf.Round(over * 20f) / 20f;
            ScopeThermalVisionData data = clipOnThermal;
            if (data == null || over == thermalOver) return;
            thermalOver = over;
            var pixels = (PixelationUtilities)clone(data.PixelationUtilities);
            pixels.BlockCount = data.PixelationUtilities.BlockCount / over;
            pixels.Alpha = Mathf.Clamp01(data.PixelationUtilities.Alpha + (over - 1f) * 1.5f);
            thermalVision.PixelationUtilities = pixels;
            thermalVision.IsPixelated = data.ThermalVisionIsPixelated || over > 1f;
            var utilities = (ThermalVisionUtilities)clone(data.ThermalVisionUtilities);
            utilities.NoiseParameters = (Noise)clone(data.ThermalVisionUtilities.NoiseParameters);
            utilities.NoiseParameters.NoiseIntensity = data.ThermalVisionUtilities.NoiseParameters.NoiseIntensity * Mathf.Pow(over, 1.2f);
            thermalVision.ThermalVisionUtilities = utilities;
        }


        // The clip-on rides on the same weapon as the optic; look for its markers there.
        static bool FindClipOn(OpticSight sight)
        {
            if (sight != searchedSight || Time.unscaledTime - searchedAt > 0.5f)
            {
                searchedSight = sight;
                searchedAt = Time.unscaledTime;
                front = rear = null;
                clipOnThermal = null;
                Transform root = sight.GetComponentInParent<WeaponPrefab>()?.transform ?? sight.transform.root;
                foreach (Transform t in root.GetComponentsInChildren<Transform>())
                {
                    if (t.name != FrontMarker) continue;
                    Transform r = t.parent.Find(RearMarker);
                    if (r == null) continue;
                    front = t;
                    rear = r;
                    if (t.parent.Find(ThermalMarker) != null)
                        clipOnThermal = t.parent.GetComponentInChildren<ScopeThermalVisionData>(true);
                    break;
                }
            }
            return front != null && front.gameObject.activeInHierarchy;
        }

        static bool InLine(Transform cam)
        {
            Vector3 toFront = front.position - cam.position, toRear = rear.position - cam.position;
            float a = Vector3.Dot(toFront, cam.forward), b = Vector3.Dot(toRear, cam.forward);
            // The near end may overlap the objective bell a little; the far end must be ahead of the optic.
            if (Mathf.Min(a, b) < -RearBehindTolerance || Mathf.Max(a, b) <= 0f) return false;
            return Vector3.ProjectOnPlane(toFront, cam.forward).magnitude < AxisTolerance
                && Vector3.ProjectOnPlane(toRear, cam.forward).magnitude < AxisTolerance;
        }
    }
}
