#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Squ.Patches;

internal static class CompanionStatRetention
{
    private sealed record Snapshot(ICombatState Combat, int Strength, int Vigor);
    private static readonly ConditionalWeakTable<Creature, Snapshot> Saved = new();

    internal static void Capture(Creature creature)
    {
        if (creature.PetOwner == null) return;
        Saved.Remove(creature);
        if (creature.CombatState is not { } combat) return;
        Saved.Add(creature, new Snapshot(combat,
            Math.Max(0, creature.GetPowerAmount<StrengthPower>()),
            Math.Max(0, creature.GetPowerAmount<VigorPower>())));
    }

    internal static async Task Restore(Task healing, Creature creature, bool wasDead)
    {
        await healing;
        if (!wasDead || !creature.IsAlive || !Saved.TryGetValue(creature, out var saved)) return;
        Saved.Remove(creature);
        if (!ReferenceEquals(saved.Combat, creature.CombatState)) return;
        var context = new BlockingPlayerChoiceContext();
        if (saved.Strength > 0)
            await PowerCmd.Apply<StrengthPower>(context, creature, saved.Strength, creature, null);
        if (saved.Vigor > 0)
            await PowerCmd.Apply<VigorPower>(context, creature, saved.Vigor, creature, null);
    }
}

[HarmonyPatch(typeof(Creature), nameof(Creature.RemoveAllPowersAfterDeath))]
internal static class CompanionCaptureDeathStatsPatch
{
    private static void Prefix(Creature __instance) => CompanionStatRetention.Capture(__instance);
}

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Heal))]
internal static class CompanionRestoreDeathStatsPatch
{
    private static void Prefix(Creature creature, out bool __state) => __state = creature.IsDead;
    private static void Postfix(Creature creature, bool __state, ref Task __result) =>
        __result = CompanionStatRetention.Restore(__result, creature, __state);
}
