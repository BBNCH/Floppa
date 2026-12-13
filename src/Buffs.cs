using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using HarmonyLib;

namespace Floppa
{
    public enum BuffType
    {
        None,
        Healing,
        Hydration,
        Energy,
    }

    internal static class Buffs
    {
        public static readonly BuffType[] Choices = { BuffType.Healing, BuffType.Hydration, BuffType.Energy };

        // Set by the plugin
        public static BuffType Active;
        public static float Strength;

        // Extra out of raid regen as a fraction of the normal rate
        public static float OutOfRaidBonus => 0.25f * Strength;

        public static string Title(BuffType b)
        {
            switch (b)
            {
                case BuffType.Healing: return "Slow health regen";
                case BuffType.Hydration: return "Slow thirst regen";
                case BuffType.Energy: return "Slow hunger regen";
                default: return "None";
            }
        }

        private static readonly EBodyPart[] Parts =
        {
            EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach,
            EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg,
        };

        // One second of the blessing in raid
        public static void ApplySecond(Player player)
        {
            var health = player.ActiveHealthController;
            if (health == null || !health.IsAlive) return;
            float mult = Strength;

            switch (Active)
            {
                case BuffType.Healing:
                    foreach (var part in Parts)
                    {
                        var hp = health.GetBodyPartHealth(part, false);
                        if (hp.Current <= hp.Minimum + 0.01f || hp.AtMaximum) continue;
                        health.ChangeHealth(part, Math.Min(0.05f * mult, hp.Maximum - hp.Current), default);
                    }
                    break;
                case BuffType.Hydration:
                    var h = health.Hydration;
                    if (!h.AtMaximum) health.ChangeHydration(Math.Min(0.03f * mult, h.Maximum - h.Current));
                    break;
                case BuffType.Energy:
                    var e = health.Energy;
                    if (!e.AtMaximum) health.ChangeEnergy(Math.Min(0.025f * mult, e.Maximum - e.Current));
                    break;
            }
        }

        // Live out of raid health controllers
        private static readonly List<WeakReference> Controllers = new List<WeakReference>();

        internal static void Track(OfflineHealthController c)
        {
            Controllers.RemoveAll(w => !w.IsAlive);
            Controllers.Add(new WeakReference(c));
        }

        // Makes the menu and hideout pick up a changed blessing right away
        public static void Recalculate()
        {
            foreach (var w in Controllers.ToList())
            {
                try { (w.Target as OfflineHealthController)?.RecalculateRegeneration(); }
                catch (Exception e) { Plugin.Log.LogWarning("Regen refresh failed " + e.Message); }
            }
        }
    }

    // Out of raid regen in the menu and hideout
    [HarmonyPatch(typeof(OfflineHealthController), nameof(OfflineHealthController.CalculateRegenRatesPerSecond))]
    internal static class OfflineRegenPatch
    {
        private static void Postfix(ref float health, ref float energy, ref float hydration)
        {
            float bonus = 1f + Buffs.OutOfRaidBonus;
            switch (Buffs.Active)
            {
                case BuffType.Healing: health *= bonus; break;
                case BuffType.Hydration: hydration *= bonus; break;
                case BuffType.Energy: energy *= bonus; break;
            }
        }
    }

    [HarmonyPatch]
    internal static class OfflineHealthTrackPatch
    {
        private static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredConstructors(typeof(OfflineHealthController)).Cast<MethodBase>();

        private static void Postfix(OfflineHealthController __instance) => Buffs.Track(__instance);
    }
}
