using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Floppa
{
    internal class FoodChoice
    {
        public Item Item;
        public string Name;
        public int Count;
        public float Xp;
        public bool Favourite;
    }

    internal static class Feeding
    {
        public const string MoonshineId = "5d1b376e86f774252519444e";

        private static readonly HashSet<string> Banned = new HashSet<string>
        {
            "5d40407c86f774318526545a", // Vodka
            "614451b71e5874611e2c7ae5", // Bad vodka
            "5d403f9186f7743cac3f229b", // Whiskey
        };

        private static readonly HashSet<string> Tushonka = new HashSet<string>
        {
            "57347d7224597744596b4e72", // Small beef stew
            "57347da92459774491567cf5", // Large beef stew
        };

        // Which lines section he answers with
        public static string Reaction(Item item)
        {
            if (item.StringTemplateId == MoonshineId) return "moonshine";
            if (Tushonka.Contains(item.StringTemplateId)) return "tushonka";
            int price = item.Template != null ? item.Template.CreditsPrice : 0;
            return price < 15000 ? "cheap" : "fed";
        }

        public static bool CanEat(Item item) => item is FoodDrink && !Banned.Contains(item.StringTemplateId);

        // The stash owner used by the hideout
        private static InventoryController Controller()
        {
            if (!Singleton<HideoutRepresentation>.Instantiated) return null;
            return AccessTools.Field(typeof(HideoutRepresentation), "_inventoryController")
                ?.GetValue(Singleton<HideoutRepresentation>.Instance) as InventoryController;
        }

        // Food in the stash grouped by type and sorted by xp
        public static List<FoodChoice> Choices(Func<Item, float> xpFor, int max)
        {
            var stash = Controller()?.Inventory?.Stash;
            if (stash == null) return new List<FoodChoice>();
            return stash.GetAllItems()
                .Where(CanEat)
                .GroupBy(i => i.StringTemplateId)
                .Select(g => new FoodChoice
                {
                    Item = g.First(),
                    Name = g.First().ShortName.Localized(),
                    Count = g.Count(),
                    Xp = xpFor(g.First()),
                    Favourite = g.Key == MoonshineId,
                })
                .OrderByDescending(c => c.Favourite)
                .ThenByDescending(c => c.Xp)
                .Take(max)
                .ToList();
        }

        // Removes the item on the server and reports back
        public static void Eat(Item item, Action<bool> done)
        {
            var controller = Controller();
            if (controller == null || item == null) { done(false); return; }
            try
            {
                // Simulated so the server request does the actual removal
                var discard = ItemManipulator.Discard(item, controller, true);
                if (discard.Failed)
                {
                    Plugin.Log.LogWarning("Feeding failed " + discard.Error);
                    done(false);
                    return;
                }
                controller.TryRunNetworkTransaction(discard, result =>
                {
                    if (!result.Succeed) Plugin.Log.LogWarning("Feeding failed " + result.Error);
                    done(result.Succeed);
                });
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Feeding failed " + e);
                done(false);
            }
        }
    }
}
