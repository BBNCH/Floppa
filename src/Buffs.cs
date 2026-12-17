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

        public static BuffType Active;
        public static float Strength;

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

        public static string Unit(BuffType b)
        {
            switch (b)
            {
                case BuffType.Healing: return "HP";
                case BuffType.Hydration: return "hydration";
                case BuffType.Energy: return "energy";
                default: return "";
            }
        }

        private static readonly EBodyPart[] Parts =
        {
            EBodyPart.Head, EBodyPart.Chest, EBodyPart.Stomach,
            EBodyPart.LeftArm, EBodyPart.RightArm, EBodyPart.LeftLeg, EBodyPart.RightLeg,
        };

        public static float Restored;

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
                        Restored += health.GetBodyPartHealth(part, false).Current - hp.Current;
                    }
                    break;
                case BuffType.Hydration:
                    var h = health.Hydration;
                    if (h.AtMaximum) break;
                    health.ChangeHydration(Math.Min(0.03f * mult, h.Maximum - h.Current));
                    Restored += health.Hydration.Current - h.Current;
                    break;
                case BuffType.Energy:
                    var e = health.Energy;
                    if (e.AtMaximum) break;
                    health.ChangeEnergy(Math.Min(0.025f * mult, e.Maximum - e.Current));
                    Restored += health.Energy.Current - e.Current;
                    break;
            }
        }

        private static readonly List<WeakReference> Controllers = new List<WeakReference>();

        internal static void Track(OfflineHealthController c)
        {
            Controllers.RemoveAll(w => !w.IsAlive);
            Controllers.Add(new WeakReference(c));
        }

        public static void Recalculate()
        {
            foreach (var w in Controllers.ToList())
            {
                try { (w.Target as OfflineHealthController)?.RecalculateRegeneration(); }
                catch (Exception e) { Plugin.Log.LogWarning("Regen refresh failed " + e.Message); }
            }
        }
    }

    // Out of raid regen
    [HarmonyPatch(typeof(OfflineHealthController), "CalculateBonus")]
    internal static class OfflineRegenPatch
    {
        private static void Postfix(EBonusType bonusType, ref float __result)
        {
            if (__result <= 0f) return;
            if ((Buffs.Active == BuffType.Healing && bonusType == EBonusType.HealthRegeneration) ||
                (Buffs.Active == BuffType.Hydration && bonusType == EBonusType.HydrationRegeneration) ||
                (Buffs.Active == BuffType.Energy && bonusType == EBonusType.EnergyRegeneration))
                __result *= 1f + Buffs.OutOfRaidBonus;
        }
    }

    [HarmonyPatch]
    internal static class OfflineHealthTrackPatch
    {
        private static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredConstructors(typeof(OfflineHealthController)).Cast<MethodBase>();

        private static void Postfix(OfflineHealthController __instance) => Buffs.Track(__instance);
    }
}
