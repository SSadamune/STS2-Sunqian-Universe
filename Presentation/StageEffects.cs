#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Squ.Cards;
using Squ.Character;

namespace Squ.Presentation;

internal enum Effect { Pierce, Crescent, Cinders, Lightning, Constellation, Clash, Ward, Scroll, Fan, Ascend }

internal static class StageEffects
{
	internal static Effect Impact(CardModel card, bool blocked) => blocked ? Effect.Clash : card switch
	{
		ThunderOnStillLake or LaserSwordAssassination => Effect.Lightning,
		StarryNightStrike or Blitzkrieg => Effect.Constellation,
		_ when SquCardTags.IsBurningCard(card) => Effect.Cinders,
		MusouAttack or RuthlessStrike or { TargetType: TargetType.AllEnemies } => Effect.Crescent,
		_ => Effect.Pierce,
	};

	internal static void Play(NCreature actor, CardModel card, Motif mark)
	{
		if (card is ScriptCardTemplate)
			Emit(actor, Effect.Scroll, mark);
		else if (card.Type == CardType.Power)
			Emit(actor, Effect.Ascend, mark);
		else if (card.Type != CardType.Attack && !card.GainsBlock)
			Emit(actor, Effect.Fan, mark);
	}

	internal static void Emit(NCreature actor, Effect effect, Motif mark, float size = 1, Vector2? source = null)
	{
		if (NCombatRoom.Instance?.CombatVfxContainer is not { } container || !container.IsInsideTree()) return;
		var layer = container.GetNodeOrNull<NStageEffects>(NStageEffects.LayerName);
		if (layer == null)
		{
			// Damage numbers and blocked text share this container. Render behind
			// the existing children, including the numbers created before this hit.
			layer = new NStageEffects { Name = NStageEffects.LayerName };
			container.AddChild(layer);
			container.MoveChild(layer, 0);
		}
		var center = layer.ToLocal(actor.VfxSpawnPosition);
		Vector2 direction = source.HasValue ? center - layer.ToLocal(source.Value) : Vector2.Zero;
		layer.Emit(effect, mark, center, direction, size);
	}
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDamageGiven))]
internal static class StageImpactPatch
{
	[HarmonyPrefix]
	private static void Prefix(Creature? dealer, DamageResult results, Creature target, CardModel? cardSource)
	{
		if (cardSource is not { Type: CardType.Attack } ||
			!StagePlayback.Enabled || dealer == null || dealer.Side == target.Side ||
			NCombatRoom.Instance is not { } room) return;

		bool owned = CardMotif.Owns(cardSource);
		if (SpearPose.VanillaAttack(cardSource) is { } opener)
		{
			StagePlayback.Motion(room.GetCreatureNode(dealer))?.ContactOnImpact(opener);
			return;
		}
		bool bloodArcs = SpearPose.UsesBloodArcs(cardSource);
		if (!owned && !bloodArcs) return;
		var actor = room.GetCreatureNode(dealer);
		var motion = StagePlayback.Motion(actor);
		if (cardSource is MusouAttack)
			motion?.ContactOnImpact(Gesture.Sweep);
		else if (cardSource is TransparentHole)
			motion?.ContactOnImpact(Gesture.DashFlurry);
		else if (cardSource is ThunderOnStillLake or TableFlip or LoyaltyOverKin || bloodArcs)
			motion?.ContactOnImpact(Gesture.Slam);
		if (!owned || !StagePlayback.Effects || results.TotalDamage <= 0 ||
			room.GetCreatureNodeIncludingDying(target) is not { } victim)
			return;

		Effect effect = StageEffects.Impact(cardSource, results.WasFullyBlocked);
		float size = results.WasTargetKilled ? 1.24f : results.WasBlockBroken ? 1.12f : 1;
		// Keep the dedicated projectile and cinematic hit scenes in the foreground.
		if (cardSource is SalvoStrike or ChickenFootCheeseScript or FireMeteorShower or MusouAttack or TableFlip)
			size *= .65f;
		Vector2? from = motion?.TipPosition ?? actor?.VfxSpawnPosition;
		StageEffects.Emit(victim, effect, CardMotif.For(cardSource), size, from);
	}
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterBlockGained))]
internal static class StageWardPatch
{
	[HarmonyPrefix]
	private static void Prefix(Creature creature, decimal amount, CardModel? cardSource)
	{
		if (amount <= 0 || !StagePlayback.Effects ||
			(!CardMotif.Owns(cardSource) && creature.Player?.Character is not SunqianCharacter) ||
			NCombatRoom.Instance?.GetCreatureNode(creature) is not { } actor) return;

		StageEffects.Emit(actor, Effect.Ward, Motif.Guard, Mathf.Clamp(.85f + (float)amount / 35, .9f, 1.25f));
	}
}
