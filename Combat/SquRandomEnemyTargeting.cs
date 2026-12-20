using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using Squ.Powers;
using STS2RitsuLib.Combat.CardTargeting;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// Shared helpers for picking distinct random enemy targets.
/// </summary>
public static class SquRandomEnemyTargeting
{
	private static readonly Dictionary<CardModel, Stack<(Creature Target, Creature Commander)>> RequiredTargets = [];
	internal static IDisposable RequireTarget(CardModel card, Creature target, Creature commander)
	{
		if (!RequiredTargets.TryGetValue(card, out var targets)) RequiredTargets[card] = targets = new();
		targets.Push((target, commander));
		return new RequiredTargetScope(card);
	}

	// A chosen ally can cancel or fail to play. Signal only when that exact card starts playing.
	internal static Creature? CommanderFor(CardModel card) =>
		RequiredTargets.TryGetValue(card, out var targets) ? targets.Peek().Commander : null;

	private sealed class RequiredTargetScope(CardModel card) : IDisposable
	{
		public void Dispose()
		{
			var targets = RequiredTargets[card];
			targets.Pop();
			if (targets.Count == 0) RequiredTargets.Remove(card);
		}
	}

	// Native random attacks do not consult CardPlay.Target. Guarantee the first
	// hit on the required target, then leave the remaining random hits unchanged.
	[HarmonyPatch(typeof(AttackCommand), "GetPossibleTargets")]
	private static class RequiredRandomTargetPatch
	{
		[HarmonyPostfix, HarmonyPriority(Priority.Last)]
		private static void Postfix(AttackCommand __instance, ref IReadOnlyList<Creature> __result)
		{
			if (!__instance.IsRandomlyTargeted || __instance.ModelSource is not CardModel card
				|| !RequiredTargets.TryGetValue(card, out var targets)) return;
			Creature target = targets.Peek().Target;
			if (target.IsAlive && __result.Contains(target)
				&& !__instance.Results.SelectMany(hit => hit).Any(result => result.Receiver == target))
				__result = [target];
		}
	}

	public static IEnumerable<Creature> PickRandomEnemiesUnique(
		ICombatState combatState,
		int count,
		Rng rng,
		Creature? requiredTarget = null)
	{
		if (count <= 0)
		{
			yield break;
		}

		List<Creature> alive = combatState.HittableEnemies
			.Where(creature => creature.IsAlive)
			.ToList();
		if (alive.Count == 0)
		{
			yield break;
		}

		int pickCount = Math.Min(count, alive.Count);
		Creature? includedTarget = requiredTarget != null && alive.Contains(requiredTarget)
			? requiredTarget
			: null;
		// Keep the original ordering and full shuffle: changing either also changes
		// subsequent CombatTargets RNG results, even when every enemy is selected.
		List<Creature> pool = alive;
		if (includedTarget != null)
		{
			pool.RemoveAll(creature => creature == includedTarget);
		}

		for (int i = pool.Count - 1; i > 0; i--)
		{
			int swapIndex = rng.NextInt(0, i + 1);
			(pool[i], pool[swapIndex]) = (pool[swapIndex], pool[i]);
		}

		if (includedTarget != null)
		{
			yield return includedTarget;
			pickCount--;
		}

		foreach (Creature creature in pool.Take(pickCount))
		{
			yield return creature;
		}
	}

	public static bool UsesRandomEnemiesTargeting(CardModel card) =>
		SquTargetTypes.IsRandomEnemiesTarget(card.TargetType);

	public static int GetRandomEnemyTargetCount(CardModel card)
	{
		if (!UsesRandomEnemiesTargeting(card))
		{
			return 0;
		}

		if (ScriptChickenFootCheesePower.ShouldRedirectBasicStrike(card))
		{
			return ScriptChickenFootCheesePower.RedirectRandomEnemyCount;
		}

		if (card is IRandomEnemyTargetCount provider)
		{
			return provider.GetRandomEnemyTargetCount();
		}

		return 0;
	}

	public static List<Creature> GetTargets(CardModel card, Creature? selectedTarget)
	{
		if (!UsesRandomEnemiesTargeting(card))
		{
			return CardModelTargetingExtensions.GetTargets(card, selectedTarget);
		}

		return SelectRandomEnemies(card, GetRandomEnemyTargetCount(card), selectedTarget);
	}

	/// <summary>
	/// 为一项随机多目标效果选择一次目标集合。调用方必须在该效果的后续结算中复用返回的集合。
	/// </summary>
	public static List<Creature> SelectRandomEnemies(
		CardModel card,
		int requestedTargetCount,
		Creature? requiredTarget = null)
	{
		ICombatState? combatState = card.CombatState;
		if (combatState == null || requestedTargetCount <= 0)
		{
			return [];
		}

		return PickRandomEnemiesUnique(
			combatState,
			requestedTargetCount,
			card.Owner.RunState.Rng.CombatTargets,
			requiredTarget).ToList();
	}

	/// <summary>
	/// 用一条 <see cref="AttackCommand"/> 对一次选定的随机目标集合造成伤害。
	/// 同一条命令的所有命中都复用该集合；再次调用此方法才会选择新的集合。
	/// </summary>
	public static async Task<int> ExecuteDistinctRandomEnemyDamage(
		CardModel card,
		PlayerChoiceContext choiceContext,
		int requestedTargetCount,
		decimal? damagePerHit = null,
		int hitCountPerTarget = 1,
		string? hitFx = "vfx/vfx_attack_slash",
		CardPlay? cardPlay = null,
		Func<Creature, Node2D?>? hitVfxNode = null,
		bool spawnHitVfxOnEachCreature = false,
		Func<IEnumerable<Creature>, Task>? beforeHit = null)
	{
		if (card.CombatState == null || requestedTargetCount <= 0 || hitCountPerTarget <= 0)
		{
			return 0;
		}

		List<Creature> targets = SelectRandomEnemies(
			card,
			requestedTargetCount,
			cardPlay?.Target);
		await ExecuteDamageAgainstTargets(
			card,
			choiceContext,
			targets,
			damagePerHit,
			hitCountPerTarget,
			hitFx,
			cardPlay,
			hitVfxNode,
			spawnHitVfxOnEachCreature,
			beforeHit);

		return targets.Count;
	}

	/// <summary>
	/// Uses a previously selected target set so multiple attack commands from one effect
	/// resolve against the same random enemies.
	/// </summary>
	public static async Task ExecuteDamageAgainstTargets(
		CardModel card,
		PlayerChoiceContext choiceContext,
		IReadOnlyCollection<Creature> targets,
		decimal? damagePerHit = null,
		int hitCountPerTarget = 1,
		string? hitFx = "vfx/vfx_attack_slash",
		CardPlay? cardPlay = null,
		Func<Creature, Node2D?>? hitVfxNode = null,
		bool spawnHitVfxOnEachCreature = false,
		Func<IEnumerable<Creature>, Task>? beforeHit = null)
	{
		ICombatState? combatState = card.CombatState;
		if (combatState == null || targets.Count == 0 || hitCountPerTarget <= 0)
		{
			return;
		}

		AttackCommand attack = DamageCmd.Attack(damagePerHit ?? card.DynamicVars.Damage.BaseValue)
			.FromCard(card, cardPlay)
			.TargetingAllOpponents(combatState)
			.TargetingFiltered(targets)
			.WithHitCount(hitCountPerTarget);
		if (hitFx != null)
		{
			attack.WithHitFx(hitFx);
		}

		if (spawnHitVfxOnEachCreature)
		{
			attack.SpawningHitVfxOnEachCreature();
		}

		if (hitVfxNode != null)
		{
			attack.WithHitVfxNode(hitVfxNode);
		}

		if (beforeHit != null)
		{
			attack.BeforeDamage(() => beforeHit(targets.Where(target => target.IsAlive)));
		}

		await attack.Execute(choiceContext);
	}
}
