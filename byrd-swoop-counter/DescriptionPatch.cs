using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;

namespace ByrdSwoopCounter;

/// <summary>
/// Appends "(X/6 played)" to Byrd Swoop's description while its owner's Byrdpip still needs more Swoops to evolve.
/// </summary>
[HarmonyPatch]
internal static class DescriptionPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
            [typeof(PileType), typeof(Creature)]);
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview));
    }

    private static void Postfix(CardModel __instance, ref string __result)
    {
        // Canonical cards (card library, rewards before pickup) have no owner, and Owner asserts on them.
        if (__instance is not ByrdSwoop || !__instance.IsMutable
            || __instance.Owner?.GetRelic<Byrdpip>() is not { } byrdpip
            || byrdpip.SwoopsPlayed >= Byrdpip.playsToEvolve)
        {
            return;
        }

        __result += $"\n({byrdpip.SwoopsPlayed}/{Byrdpip.playsToEvolve} played)";
    }
}
