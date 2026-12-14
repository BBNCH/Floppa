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
            var discard = ItemManipulator.Discard(item, controller, false);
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
    }
}
