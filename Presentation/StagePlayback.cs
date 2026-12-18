#nullable enable
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using Godot;
using Squ.Character;
using Squ.Cards;
using Squ.Settings;
using STS2RitsuLib.Data;

namespace Squ.Presentation;

internal static class StagePlayback
{
	private static StageDetail? _detail;
	private static StageDetail Detail => _detail ??=
		ModDataStore.For(SquMod.ModId).Get<SquSettings>(SquSettings.DataKey).Presentation;

	internal static void SetDetail(StageDetail value)
	{
		_detail = value;
		if (NGame.Instance?.IsInsideTree() == true)
			NCardInlay.RefreshFoils(NGame.Instance.GetTree());
	}

	internal static bool Enabled => !TestMode.IsOn && !NonInteractiveMode.IsActive &&
		NGame.Instance != null && SaveManager.Instance.PrefsSave.FastMode != FastModeType.Instant &&
		Detail != StageDetail.Static;

	internal static bool Effects => Enabled && Detail == StageDetail.Full;

	internal static float Speed => SaveManager.Instance.PrefsSave.FastMode == FastModeType.Fast ? 2 : 1;

	internal static float HeavyDelay(CharacterModel character) =>
		character is SunqianCharacter && Enabled ? SpearPose.HeavyContact : character.AttackAnimDelay;

	internal static NLongtaoMotion? Motion(NCreature? actor) =>
		actor?.Entity.Player?.Character is SunqianCharacter
			? actor.Body?.GetNodeOrNull<NLongtaoMotion>(NLongtaoMotion.LayerName)
			: null;
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature._Ready))]
internal static class LongtaoRigPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCreature __instance)
	{
		if (__instance.Entity.Player?.Character is SunqianCharacter &&
			__instance.Body is Sprite2D sprite && StagePlayback.Motion(__instance) == null)
			NLongtaoMotion.Attach(sprite);
		foreach (var power in __instance.Entity.Powers)
		{
			if (!StageAura.Supports(power)) continue;
			NStageAura.Refresh(__instance);
			break;
		}
	}
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class LongtaoTriggerPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCreature __instance, string trigger)
	{
		if (!StagePlayback.Enabled || StagePlayback.Motion(__instance) is not { } motion) return;
		bool attackInPlay = trigger == "Attack" && __instance.Entity.Player is { PlayerCombatState: not null } player &&
			PileType.Play.GetPile(player).Cards is [.., var source] &&
			(source.Type == CardType.Attack || SpearPose.For(source) == Gesture.Volley);
		motion.Trigger(trigger, attackInPlay);
	}
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
internal static class StageCardPlayPatch
{
	[HarmonyPrefix]
	private static void Prefix(CardPlay cardPlay)
	{
		bool owned = CardMotif.Owns(cardPlay.Card);
		if ((!owned && cardPlay.Player.Character is not SunqianCharacter) || !StagePlayback.Enabled) return;
		var actor = NCombatRoom.Instance?.GetCreatureNode(cardPlay.Player.Creature);
		if (actor == null) return;
		Motif mark = owned ? CardMotif.For(cardPlay.Card) : Motif.Star;
		if (StagePlayback.Motion(actor) is { } motion)
		{
			var card = cardPlay.Card;
			var light = card switch
			{
				MusouAttack or LaserSwordAssassination => new Color("89e6ff"),
				StarryNightStrike or Blitzkrieg => new Color("dba1ff"),
				ThunderOnStillLake => new Color("74beff"),
				_ => mark.Tint()
			};
			motion.Play(SpearPose.For(card), light);
			if (card is ThunderOnStillLake) motion.Thunder();
			if (card is MusouAttack) motion.Charge(MusouAttack.ResolutionDelaySeconds, releaseOnAttack: false);
			if (card is TableFlip) motion.Charge(3, releaseOnAttack: true);
			if (cardPlay.Target is { IsEnemy: true } target &&
				NCombatRoom.Instance?.GetCreatureNode(target) is { } enemy)
				motion.Aim(enemy.VfxSpawnPosition);
		}
		if (owned && StagePlayback.Effects) StageEffects.Play(actor, cardPlay.Card, mark);
	}
}
