using UnityEngine;

namespace UstAchae.PVS22
{
    // The clip-ons' image-intensifier picture on an optic camera, replacing the game's night vision when a
    // night-vision clip-on sits in front of the scope or is itself the sight. The shader (UstAchae/PVS22/Tube,
    // model in PVS22Tube.cginc) ships in each clip-on bundle on the hidden "pvs22_tube" renderer.
    class TubeEffect : MonoBehaviour
    {
        const string CarrierNode = "pvs22_tube";
        static readonly int paramsId = Shader.PropertyToID("_PVS22TubeParams");
        static readonly int tintId = Shader.PropertyToID("_PVS22TubeTint");
        static readonly int spectralId = Shader.PropertyToID("_PVS22TubeSpectral");
        // Gen 3 photocathodes respond mostly to red and near infrared, which the scene's red and green stand in for.
        internal static readonly Vector4 Spectral = new Vector4(0.45f, 0.45f, 0.10f, 0f);

        Material material;
        ImageProfile profile;
        float over, power;

        // Turns the effect on for this camera with the clip-on's picture; clipOn supplies the shader.
        public static void Show(Camera camera, Transform clipOn, ImageProfile profile, float over)
        {
            var effect = camera.GetComponent<TubeEffect>();
            if (effect == null)
            {
                Shader shader = ShaderOf(clipOn);
                if (shader == null) return;
                // Image effects run in component order and the magnification blur must come after the tube.
                MagnificationBlur.Remove(camera);
                effect = camera.gameObject.AddComponent<TubeEffect>();
                effect.material = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            effect.profile = profile;
            effect.over = over;
            effect.power = ImageProfile.Magnification(camera.fieldOfView);
            if (!effect.enabled) effect.enabled = true;
        }

        public static void Hide(Camera camera)
        {
            var effect = camera != null ? camera.GetComponent<TubeEffect>() : null;
            if (effect != null && effect.enabled) effect.enabled = false;
        }

        // The tube's gain, noise scale and grain for a clip-on, dimmer and noisier past its rated day-scope power.
        // The noise is the few photons' own, amplified with them: with the shader's square root of the signal, a share
        // s of the full gain leaves sqrt(s) of it, so a bright scene is clean and a dark one, at full gain, grainy.
        // blur is the radius in pixels the clip-on's resolution spreads the picture by afterwards: the tube's grains
        // are nearly that large, and much finer ones would be smoothed away.
        public static void Settings(ImageProfile profile, RenderTexture scene, float over, float blur, out float gain, out float noise, out float grain)
        {
            float full = PVS22Plugin.Gain * profile.Gain;
            TubeGain.Meter(scene, full);
            float share = TubeGain.Share;
            gain = full * share / Mathf.Pow(over, 0.7f);
            noise = PVS22Plugin.Noise * profile.Noise * Mathf.Pow(over, 1.2f) * Mathf.Sqrt(share);
            grain = Mathf.Max(1.5f * profile.Grain, 0.75f * blur);
        }

        public static void SetGlobals(float gain, float noise, float grain, Color phosphor)
        {
            Shader.SetGlobalVector(paramsId, new Vector4(gain, noise, grain, Time.time));
            Shader.SetGlobalVector(tintId, phosphor);
            Shader.SetGlobalVector(spectralId, Spectral);
        }

        internal static Shader ShaderOf(Transform clipOn)
        {
            Transform node = clipOn != null ? clipOn.Find(CarrierNode) : null;
            Renderer carrier = node != null ? node.GetComponent<Renderer>() : null;
            return carrier != null && carrier.sharedMaterial != null ? carrier.sharedMaterial.shader : null;
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            float blur = MagnificationBlur.RadiusFor(profile, power / profile.RatedPower) * source.height / 1080f;
            Settings(profile, source, over, blur, out float gain, out float noise, out float grain);
            SetGlobals(gain, noise, grain, profile.Phosphor);
            Graphics.Blit(source, destination, material);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
