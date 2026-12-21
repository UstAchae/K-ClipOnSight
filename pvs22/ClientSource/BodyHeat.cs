using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UstAchae.PVS22
{
    // The people's warmth for the thermal clip-on, as in our fusion goggles: the game's own method leaves most clothes
    // and gear at the temperature of their colour, so a man in dark gear was a dark hole in a white-hot picture. Each
    // one's body and gear are drawn again over the frame's depth, as warm as that part shows in a real thermal picture.
    static class BodyHeat
    {
        const double Cooling = 150.0 * 60.0;  // seconds of the game's clock for a corpse to lose most of its warmth
        static readonly int partId = Shader.PropertyToID("_ClipOnBodyPart"), palmLId = Shader.PropertyToID("_ClipOnPalmL"),
            palmRId = Shader.PropertyToID("_ClipOnPalmR"), coolId = Shader.PropertyToID("_ClipOnBodyCool");
        static readonly EquipmentSlot[] gear =
        {
            EquipmentSlot.TacticalVest, EquipmentSlot.ArmorVest, EquipmentSlot.Backpack, EquipmentSlot.Headwear,
            EquipmentSlot.Earpiece, EquipmentSlot.FaceCover, EquipmentSlot.Eyewear,
        };

        struct Part
        {
            public Renderer Renderer;
            public int Submeshes;
            public float Warm;   // 0 the air, 1 bare skin
            public bool Own;     // the body's own mesh, which holds the hands
        }

        static readonly Dictionary<Player, Part[]> dressed = new Dictionary<Player, Part[]>();
        static readonly Dictionary<Player, int> stamps = new Dictionary<Player, int>();
        static readonly Dictionary<Player, double> corpses = new Dictionary<Player, double>();
        static readonly HashSet<Player> alive = new HashSet<Player>();
        static readonly List<Player> scratch = new List<Player>();
        static GameWorld seenWorld;
        static float trackedAt;
        static bool noted;

        // The deaths are followed all the time, once a second: a corpse is warm whenever it is looked at.
        public static void Track()
        {
            if (Time.unscaledTime - trackedAt < 1f) return;
            trackedAt = Time.unscaledTime;
            GameWorld world = Singleton<GameWorld>.Instance;
            if (world != seenWorld)
            {
                seenWorld = world;
                alive.Clear(); corpses.Clear(); dressed.Clear(); stamps.Clear();
            }
            List<Player> living = world != null ? world.AllAlivePlayersList : null;
            if (living == null) return;
            foreach (Player player in living)
                if (player != null && !player.IsYourPlayer) alive.Add(player);
            scratch.Clear();
            foreach (Player known in alive)
                if (known == null || known.HealthController == null || !known.HealthController.IsAlive) scratch.Add(known);
            foreach (Player gone in scratch)
            {
                alive.Remove(gone);
                if (gone != null && gone.PlayerBody != null) corpses[gone] = GameSeconds(world);
            }
            scratch.Clear();
            foreach (KeyValuePair<Player, double> corpse in corpses)
                if (corpse.Key == null || corpse.Key.PlayerBody == null) scratch.Add(corpse.Key);
            foreach (Player gone in scratch) { corpses.Remove(gone); dressed.Remove(gone); stamps.Remove(gone); }
        }

        static double GameSeconds(GameWorld world) => world != null && world.GameDateTime != null ? world.GameDateTime.Calculate().Ticks / 1e7 : Time.time;

        // Into the current target, over the frame's depth.
        public static void Draw(CommandBuffer cb, Material material)
        {
            GameWorld world = Singleton<GameWorld>.Instance;
            if (world == null || world.AllAlivePlayersList == null) return;
            int drawn = 0;
            cb.SetGlobalFloat(coolId, 0f);
            foreach (Player player in world.AllAlivePlayersList)
                if (player != null && !player.IsYourPlayer) drawn += DrawOne(cb, material, player);
            if (corpses.Count > 0)
            {
                double now = GameSeconds(world);
                foreach (KeyValuePair<Player, double> corpse in corpses)
                {
                    if (corpse.Key == null) continue;
                    float left = Mathf.Exp(-(float)(System.Math.Max(now - corpse.Value, 0.0) / Cooling));
                    if (left < 0.02f) continue;
                    cb.SetGlobalFloat(coolId, 1f - left);
                    drawn += DrawOne(cb, material, corpse.Key);
                }
                cb.SetGlobalFloat(coolId, 0f);
            }
            if (!noted && drawn > 0)
            {
                noted = true;
                PVS22Plugin.Log.LogInfo($"Thermal clip-on: {drawn} parts of people drawn warm");
            }
        }

        static int DrawOne(CommandBuffer cb, Material material, Player owner)
        {
            if (owner.PlayerBody == null) return 0;
            int stamp = Stamp(owner.PlayerBody);
            if (!dressed.TryGetValue(owner, out Part[] parts) || !stamps.TryGetValue(owner, out int before) || before != stamp || Changed(parts))
            {
                dressed[owner] = parts = Dress(owner.PlayerBody);
                stamps[owner] = stamp;
            }
            Transform body = owner.PlayerBody.transform;
            bool palms = false;
            int drawn = 0;
            for (int k = 0; k < parts.Length; k++)
            {
                Renderer renderer = parts[k].Renderer;
                if (!renderer.enabled || !renderer.isVisible || !renderer.gameObject.activeInHierarchy) continue;
                // Taken off its owner (looted): the game may put the same model on whoever wears it next.
                if (!renderer.transform.IsChildOf(body)) { dressed.Remove(owner); continue; }
                if (!palms)
                {
                    palms = true;
                    PlayerBones bones = owner.PlayerBones;
                    cb.SetGlobalVector(palmLId, Palm(bones != null ? bones.LeftPalm : null));
                    cb.SetGlobalVector(palmRId, Palm(bones != null ? bones.RightPalm : null));
                }
                cb.SetGlobalVector(partId, new Vector4(parts[k].Warm, parts[k].Own ? 1f : 0f, 0f, 0f));
                for (int sub = 0; sub < parts[k].Submeshes; sub++) cb.DrawRenderer(renderer, material, sub, 0);
                drawn++;
            }
            return drawn;
        }

        // What someone wears now, by its models: the game brings them one by one after the person is there, and again
        // when something is put on or taken off.
        static int Stamp(PlayerBody body)
        {
            int stamp = 17;
            foreach (EquipmentSlot slot in gear)
                stamp = stamp * 31 + (body.SlotViews.TryGetByKey(slot, out PlayerBody.SlotView view) && view != null && view.Model != null ? view.Model.GetInstanceID() : 0);
            return stamp;
        }

        static Vector4 Palm(Transform palm) => palm != null ? new Vector4(palm.position.x, palm.position.y, palm.position.z, 1f) : Vector4.zero;

        static bool Changed(Part[] parts)
        {
            foreach (Part part in parts) if (part.Renderer == null) return true;
            return false;
        }

        // What a thermal picture shows of a person: face and hands bright, trousers about half way to the air, the
        // jacket less, plates and helmet less again, glasses a dark band over the face, the rifle the air's own.
        static Part[] Dress(PlayerBody body)
        {
            var parts = new List<Part>();
            var at = new Dictionary<Renderer, int>();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                at[r] = parts.Count;
                parts.Add(new Part { Renderer = r, Submeshes = r.sharedMaterials.Length, Warm = 0.08f });
            }
            foreach (KeyValuePair<EBodyModelPart, EFT.Visual.LoddedSkin> skin in body.BodySkins)
            {
                if (skin.Value == null) continue;
                float warm = skin.Key == EBodyModelPart.Head ? 1f : skin.Key == EBodyModelPart.Feet ? 0.55f : 0.45f;
                foreach (Renderer r in skin.Value.GetRenderers())
                    if (r != null && at.TryGetValue(r, out int i))
                    {
                        Part part = parts[i];
                        part.Warm = warm;
                        part.Own = skin.Key == EBodyModelPart.Body || skin.Key == EBodyModelPart.Hands;
                        parts[i] = part;
                    }
            }
            foreach (EquipmentSlot slot in gear)
            {
                if (!body.SlotViews.TryGetByKey(slot, out PlayerBody.SlotView view) || view == null) continue;
                Transform model = view.Model != null ? view.Model.transform : null;
                float warm = slot == EquipmentSlot.FaceCover ? 0.6f : slot == EquipmentSlot.Eyewear ? 0.25f : slot == EquipmentSlot.Backpack ? 0.15f : 0.22f;
                for (int i = 0; i < parts.Count; i++)
                {
                    Part part = parts[i];
                    if ((model == null || !part.Renderer.transform.IsChildOf(model)) && (view.Renderers == null || System.Array.IndexOf(view.Renderers, part.Renderer) < 0)) continue;
                    part.Warm = warm;
                    parts[i] = part;
                }
            }
            // The warm ones first: a glasses' lens leaves no depth, and drawn before the face the face would cover it.
            parts.Sort((a, b) => b.Warm.CompareTo(a.Warm));
            return parts.ToArray();
        }
    }
}
