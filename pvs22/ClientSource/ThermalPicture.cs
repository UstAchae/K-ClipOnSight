using System.IO;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // The Trijicon UTC XII's own picture in the day scope: 640 x 480 pixels over 6 x 4.5 degrees (its data sheet), white
    // hot or black hot, spread over the display by the unit's gain control. The heat is the game's; but the game's thermal sights
    // show it by fixed numbers (the REAP-IR's lift everything into the top third, so walls and men came out one white),
    // and the scope camera laid its own effects over that. Here the heat is taken before those effects and the finished
    // picture put in after them.
    class ThermalPicture : MonoBehaviour
    {
        const float PixelsPerDegree = 480f / 4.5f, FieldWidth = 6f, FieldHeight = 4.5f;
        // The back of the housing in the day scope's view: black paint (5 % against a scene's usual 20 %), half in its
        // own shade, before 60 % of the objective.
        const float Haze = 0.05f / 0.20f * 0.5f * 0.6f;
        const float LagSeconds = 0.010f;     // an uncooled sensor's own
        const float NoiseDegrees = 0.04f;
        const float LeastSpan = 1.2f, MostSpan = 3f;  // degrees the display's range for the scene is spread over
        // People are left out of the levelling: the unit levels by its whole field, of which a day scope at high power
        // shows a small part, and a man who fills that part must not become the scene. The game's surroundings stay
        // under this (degrees over the air).
        const float SceneTop = 3.5f;
        const float Follow = 0.35f, Period = 0.1f;
        const int Samples = 64;
        const float SkyBelow = -3f;           // (the sky is left out of the levelling too)

        static readonly int bodyId = Shader.PropertyToID("_ClipOnBody"), beforeId = Shader.PropertyToID("_ClipOnBefore"),
            sensorId = Shader.PropertyToID("_ClipOnSensor"), levelId = Shader.PropertyToID("_ClipOnLevel"), fieldId = Shader.PropertyToID("_ClipOnField");
        static readonly int normalsId = Shader.PropertyToID("_ClipOnNormals"), specularId = Shader.PropertyToID("_ClipOnSpecular"),
            toWorldId = Shader.PropertyToID("_ClipOnToWorld"), eyeId = Shader.PropertyToID("_ClipOnEye");
        static readonly AccessTools.FieldRef<ThermalVision, CommandBuffer> gamePictureRef = AccessTools.FieldRefAccess<ThermalVision, CommandBuffer>("_thermalVisionCB");

        static Shader heatShader, bodyShader;
        static Material heatMaterial, bodyMaterial;
        static bool loaded;
        // The gain control, one for the clip-on in use.
        static float middle, span = LeastSpan, middleWanted, spanWanted = LeastSpan, readAt = -10f, usedAt = -10f;
        static bool waiting, fresh, noted;
        static RenderTexture meter;
        static readonly float[] sorted = new float[Samples * Samples];
        static readonly System.Action<AsyncGPUReadbackRequest> onRead = Read;

        // White hot or black hot, turned over by either key while aiming through the clip-on (the unit has both),
        // with a magnified scope behind it or a holographic sight, a red dot or nothing (the eyepiece, drawn every
        // other frame).
        static float shownAt = -10f;
        public static bool InView => Time.unscaledTime - shownAt < 0.25f;

        public static void Keys(KeyCode one, KeyCode other)
        {
            if (!Input.GetKeyDown(one) && !Input.GetKeyDown(other) || !TubeGain.TakesModeArrows) return;
            PVS22Plugin.BlackHot = !PVS22Plugin.BlackHot;
            PVS22Plugin.Log.LogInfo("Thermal clip-on: " + (PVS22Plugin.BlackHot ? "black hot" : "white hot"));
        }

        Camera scope;
        ThermalVision game;
        CommandBuffer surfaces, take;
        RenderTexture heat, sensor;
        bool probed;

        public static bool Ready
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    string path = Path.Combine(Path.GetDirectoryName(typeof(ThermalPicture).Assembly.Location), "clipon_effects.bundle");
                    AssetBundle bundle = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
                    if (bundle != null)
                    {
                        foreach (Shader shader in bundle.LoadAllAssets<Shader>())
                        {
                            if (!shader.isSupported) continue;
                            if (shader.name == "UstAchae/ClipOn/Thermal") heatShader = shader;
                            else if (shader.name == "UstAchae/ClipOn/Body") bodyShader = shader;
                        }
                        bundle.Unload(false);
                    }
                    if (heatShader == null || bodyShader == null) PVS22Plugin.Log.LogError("clipon_effects.bundle is missing or its shaders do not run: the thermal clip-on keeps the game's own picture");
                }
                if (heatShader == null || bodyShader == null) return false;
                if (heatMaterial == null) heatMaterial = new Material(heatShader) { hideFlags = HideFlags.DontSave };
                if (bodyMaterial == null) bodyMaterial = new Material(bodyShader) { hideFlags = HideFlags.DontSave };
                return true;
            }
        }

        public static void Show(Camera camera, ThermalVision thermalVision)
        {
            var picture = camera.GetComponent<ThermalPicture>();
            if (picture == null) picture = camera.gameObject.AddComponent<ThermalPicture>();
            picture.scope = camera;
            picture.game = thermalVision;
            if (!picture.enabled || picture.take == null) { picture.enabled = true; picture.Begin(); }
        }

        public static void Hide(Camera camera)
        {
            var picture = camera != null ? camera.GetComponent<ThermalPicture>() : null;
            if (picture != null && picture.enabled) picture.enabled = false;
        }

        // The game's switch stays on for what it does to the scene (heat instead of colours, no shadows or volumetric
        // light); only its own finish is taken off the camera and ours put there.
        void Begin()
        {
            take = new CommandBuffer { name = "clip-on thermal" };
            surfaces = new CommandBuffer { name = "clip-on surfaces" };
            scope.AddCommandBuffer(CameraEvent.AfterGBuffer, surfaces);
            CommandBuffer own = gamePictureRef(game);
            if (own != null) scope.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, own);
            scope.AddCommandBuffer(CameraEvent.AfterForwardAlpha, take);
        }

        void OnDisable()
        {
            if (take == null || scope == null) return;
            scope.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, take);
            scope.RemoveCommandBuffer(CameraEvent.AfterGBuffer, surfaces);
            surfaces.Release();
            surfaces = null;
            CommandBuffer own = game != null ? gamePictureRef(game) : null;
            if (own != null)
            {
                scope.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, own);
                scope.AddCommandBuffer(CameraEvent.AfterForwardAlpha, own);
            }
            take.Release();
            take = null;
            Surroundings.Stop();
            Free(ref heat);
            Free(ref sensor);
        }

        void OnDestroy()
        {
            Free(ref heat);
            Free(ref sensor);
        }

        static void Free(ref RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        static void Ensure(ref RenderTexture texture, int width, int height, string name)
        {
            if (texture != null && texture.width == width && texture.height == height) return;
            Free(ref texture);
            texture = new RenderTexture(width, height, 0, RenderTextureFormat.RHalf) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.Create();
        }

        void OnPreRender()
        {
            if (take == null) return;
            probed = HeatProbe.Scope.Due();
            TakeHeat(scope, surfaces, take, ref heat, scope.pixelWidth, scope.pixelHeight, probed ? HeatProbe.Scope : null);
        }

        // The degrees over the air of every point the camera sees, into heat. surfaces runs right after the G-buffer is
        // drawn and keeps its normals and gloss (before the game's own decals are painted into it), cb once all is drawn.
        public static void TakeHeat(Camera camera, CommandBuffer surfaces, CommandBuffer cb, ref RenderTexture heat, int width, int height, HeatProbe probe)
        {
            Ensure(ref heat, width, height, "clip-on heat");
            surfaces.Clear();
            surfaces.GetTemporaryRT(normalsId, width, height, 0, FilterMode.Point, RenderTextureFormat.ARGB2101010, RenderTextureReadWrite.Linear);
            surfaces.GetTemporaryRT(specularId, width, height, 0, FilterMode.Point, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            surfaces.Blit(BuiltinRenderTextureType.GBuffer2, normalsId);
            surfaces.Blit(BuiltinRenderTextureType.GBuffer1, specularId);
            probe?.AfterSurfaces(surfaces, heatMaterial);
            cb.Clear();
            cb.SetGlobalMatrix(toWorldId, (GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix).inverse);
            cb.SetGlobalVector(eyeId, camera.transform.position);
            cb.GetTemporaryRT(bodyId, width, height, 0, FilterMode.Bilinear, RenderTextureFormat.RG16, RenderTextureReadWrite.Linear);
            cb.SetRenderTarget(bodyId, BuiltinRenderTextureType.CameraTarget);
            cb.ClearRenderTarget(false, true, Color.clear);
            BodyHeat.Draw(cb, bodyMaterial);
            cb.Blit(BuiltinRenderTextureType.CameraTarget, heat, heatMaterial, 0);
            probe?.AfterAll(cb, heatMaterial);
            cb.ReleaseTemporaryRT(bodyId);
            cb.ReleaseTemporaryRT(normalsId);
            cb.ReleaseTemporaryRT(specularId);
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (heat == null) { Graphics.Blit(source, destination); return; }
            if (probed) { probed = false; HeatProbe.Scope.Report(heat); }
            float fov = Mathf.Max(scope.fieldOfView, 0.1f);
            Surroundings.Watch(heatMaterial, 3);
            Finish(heat, ref sensor, destination, fov, Field(fov, scope.aspect), Haze);
        }

        // Half the sensor's field as a share of a picture fov degrees high.
        public static Vector2 Field(float fov, float aspect) => new Vector2(FieldWidth / (fov * aspect), FieldHeight / fov) * 0.5f;

        // field: half the sensor's field as a share of the picture.
        public static void Finish(RenderTexture heat, ref RenderTexture sensor, RenderTexture destination, float fov, Vector2 field, float haze = 0f, bool lag = true)
        {
            shownAt = Time.unscaledTime;
            // The sensor's own pixels, however far the day scope enlarges them (in steps, for a zoom being turned).
            int rows = Mathf.Clamp(Mathf.RoundToInt(PixelsPerDegree * fov / 4f) * 4, 16, 1024);
            int columns = Mathf.Clamp(rows * heat.width / heat.height, 16, 2048);
            bool anew = sensor == null || sensor.width != columns || sensor.height != rows;
            Ensure(ref sensor, columns, rows, "clip-on sensor");
            RenderTexture now = RenderTexture.GetTemporary(columns, rows, 0, RenderTextureFormat.RHalf);
            heatMaterial.SetTexture(beforeId, sensor);
            heatMaterial.SetVector(sensorId, new Vector4(0f, anew || !lag ? 0f : Mathf.Exp(-Time.unscaledDeltaTime / LagSeconds), 1f / columns, 1f / rows));
            Graphics.Blit(heat, now, heatMaterial, 1);
            Graphics.CopyTexture(now, sensor);
            RenderTexture.ReleaseTemporary(now);
            Meter(sensor, field);
            heatMaterial.SetVector(levelId, new Vector4(middle, 1f / span, Time.time % 1000f, NoiseDegrees));
            heatMaterial.SetVector(fieldId, new Vector4(field.x, field.y, PVS22Plugin.BlackHot ? 1f : 0f, haze));
            Graphics.Blit(sensor, destination, heatMaterial, 2);
        }

        static void Meter(RenderTexture sensor, Vector2 field)
        {
            float time = Time.unscaledTime;
            if (time - usedAt > 0.5f) { fresh = true; noted = false; }
            usedAt = time;
            float follow = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Follow);
            middle = Mathf.Lerp(middle, middleWanted, follow);
            span = Mathf.Lerp(span, spanWanted, follow);
            if (waiting && time - readAt < 1f || time - readAt < Period) return;
            readAt = time;
            waiting = true;
            Ensure(ref meter, Samples, Samples, "clip-on thermal meter");
            // Only what the sensor sees.
            Vector2 share = Vector2.Min(field * 2f, Vector2.one);
            Graphics.Blit(sensor, meter, share, (Vector2.one - share) * 0.5f);
            AsyncGPUReadback.Request(meter, 0, TextureFormat.RFloat, onRead);
        }

        static int Below(float degrees)
        {
            int at = System.Array.BinarySearch(sorted, degrees);
            return at < 0 ? ~at : at;
        }

        static void Read(AsyncGPUReadbackRequest request)
        {
            waiting = false;
            if (request.hasError) return;
            NativeArray<float> seen = request.GetData<float>();
            if (seen.Length < sorted.Length) return;
            for (int i = 0; i < sorted.Length; i++) sorted[i] = float.IsNaN(seen[i]) ? 0f : seen[i];
            System.Array.Sort(sorted);
            int from = Below(SkyBelow), scene = Below(SceneTop) - from;
            if (scene >= sorted.Length / 25)
            {
                middleWanted = sorted[from + scene / 2];
                spanWanted = Mathf.Clamp((sorted[from + scene * 95 / 100] - sorted[from + scene * 5 / 100]) * 1.15f, LeastSpan, MostSpan);
            }
            if (fresh) { fresh = false; middle = middleWanted; span = spanWanted; }
            if (noted) return;
            noted = true;
            PVS22Plugin.Log.LogInfo($"Thermal clip-on: seen from {sorted[0]:F1} to {sorted[sorted.Length - 1]:F1} degrees over the air ; the scene's middle {middleWanted:F1}, spread over {spanWanted:F1}");
        }
    }
}
