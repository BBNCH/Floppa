using System.Reflection;
using EFT;
using EFT.UI;
using HarmonyLib;

namespace Floppa
{
    // Adds the floppa menu to the F interaction list
    [HarmonyPatch]
    internal static class InteractionPatch
    {
        private static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(InteractionContextHelper), nameof(InteractionContextHelper.GetAvailableActions),
                new[] { typeof(GamePlayerOwner), typeof(IInteractive) });

        private static bool Prefix(GamePlayerOwner owner, IInteractive interactive, ref AvailableInteractionState __result)
        {
            if (!(interactive is FloppaInteractable) || Plugin.Instance == null) return true;
            __result = Plugin.Instance.BuildActions(owner);
            return false;
        }
    }
}
