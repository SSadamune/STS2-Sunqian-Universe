#nullable enable
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Runs;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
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
using Squ.Combat;
using Squ.Settings;
using STS2RitsuLib.Data;
using Vanilla = MegaCrit.Sts2.Core.Models.Cards;

namespace Squ.Presentation;

// Only an active run owns the warmup. Browsing the character list never starts it.
internal static class StageWarmup
{
	private static CancellationTokenSource? _run;

	internal static void Request(RunState run)
	{
		if (_run != null || !run.Players.Any(p => p.Character is SunqianCharacter)
			|| !StagePlayback.Enabled || NGame.Instance?.IsInsideTree() != true) return;
		_run = new CancellationTokenSource();
		TaskHelper.RunSafely(Prepare(NGame.Instance.GetTree(), StagePlayback.Effects, _run.Token));
	}

	internal static void Release()
	{
		_run?.Cancel();
		_run?.Dispose();
		_run = null;
		// Also release anything loaded on demand before the warmup could run.
		SoldierStage.ReleaseArt();
		ModSceneCache.Release();
		ScriptHalo.ReleaseShader();
	}

	private static async Task Prepare(SceneTree tree, bool effects, CancellationToken token)
	{
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		if (token.IsCancellationRequested) return;
		var art = SoldierStage.PrepareArt(tree, token);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		var scenes = PrepareScenes(tree, token);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		if (effects && !token.IsCancellationRequested) await PrepareMaterials(tree, token);
		await Task.WhenAll(new[] { art, scenes });
	}

	private static async Task PrepareScenes(SceneTree tree, CancellationToken token)
	{
		await ModSceneCache.Prepare(NPartTimeGeneralFinaleVfx.SceneName, tree, token);
		await ModSceneCache.Prepare(SquHitVfx.FinaleAnticipationScenePath, tree, token);
	}

	private static async Task PrepareMaterials(SceneTree tree, CancellationToken token)
	{
		// Submit the actual shaders once off screen, without touching the player's hand.
		var viewport = new SubViewport
		{
			Disable3D = true, Size = new(16, 16), RenderTargetUpdateMode = SubViewport.UpdateMode.Once
		};
		try
		{
			var scroll = new NStageEffects { Position = new(-93, 32) };
			viewport.AddChild(scroll);
			tree.Root.AddChild(viewport);
			scroll.Emit(Effect.Scroll, Motif.Scroll, Vector2.Zero, Vector2.Zero, 1);
			_ = new ScriptHalo(scroll, new(HaloLine.Orbit, Colors.Aqua, Colors.White));
			scroll.SetProcess(false);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			if (token.IsCancellationRequested) return;
			scroll.Visible = false;
			viewport.AddChild(new NCardFoil());
			viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			if (token.IsCancellationRequested) return;
			viewport.AddChild(new ColorRect { Size = new(16, 16), Material = Patches.ScriptRecordCardInk.Foil(true) });
			viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		}
		finally
		{
			viewport.QueueFree();
		}
	}
}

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

	// One volley hits several enemies simultaneously. Re-evaluate the remaining
	// waves before each thrust because the previous hit may have killed a target.
	internal static int CascadeBeats(int limit, int living, int hitCount) =>
		Mathf.Min(hitCount, Mathf.Max(1, limit - living + 1));

	// A separate command can follow an exhaust, buff or projectile long after recovery.
	// Start its motion only after the command finds a live target, just before the vanilla trigger.
	internal static AttackCommand WithFollowUpMotion(this AttackCommand attack, CardPlay play, Gesture move)
	{
		if (play.Player.Character is not SunqianCharacter || !Enabled) return attack;
		if (move == Gesture.Slam)
			attack.WithAttackerAnim("Attack", HeavyDelay(play.Player.Character));
		return attack.WithAttackerFx(() =>
		{
			if (Enabled)
				Motion(NCombatRoom.Instance?.GetCreatureNode(play.Player.Creature))?.Play(move, CardMotif.For(play.Card).Tint());
			return null;
		});
	}

	internal static NLongtaoMotion? Motion(NCreature? actor) =>
		actor?.Entity.Player?.Character is SunqianCharacter
			? actor.Body?.GetNodeOrNull<NLongtaoMotion>(NLongtaoMotion.LayerName)
			: null;
}

// The hit count is final here, including modifiers. The attacker callback runs
// once per live volley immediately before the engine reads its animation delay.
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyAttackHitCount))]
internal static class LongtaoFlurryPatch
{
	[HarmonyPostfix]
	private static void Postfix(ICombatState combatState, AttackCommand attackCommand, int originalHitCount, decimal __result)
	{
		if (attackCommand.ModelSource is not (TransparentHole or Vanilla.Peck) ||
			attackCommand.Attacker?.Player?.Character is not SunqianCharacter ||
			!StagePlayback.Enabled || __result <= 0) return;

		int index = 0;
		int count = (int)decimal.Ceiling(__result);
		bool cascade = attackCommand.ModelSource is TransparentHole;
		attackCommand.WithAttackerFx(() =>
		{
			var room = NCombatRoom.Instance;
			if (StagePlayback.Enabled && StagePlayback.Motion(room?.GetCreatureNode(attackCommand.Attacker)) is { } motion)
			{
				int beats = cascade ? StagePlayback.CascadeBeats(originalHitCount,
					combatState.HittableEnemies.Count(c => c.IsAlive), count) : count;
				var beat = new FlurryBeat(index++, beats);
				var target = attackCommand.CardPlay?.Target;
				motion.PlayFlurry(beat, attackCommand, (cascade ? Motif.Spear : Motif.Star).Tint(),
					target == null ? null : room?.GetCreatureNode(target)?.VfxSpawnPosition);
				attackCommand.WithAttackerAnim("Attack", beat.Delay);
			}
			return null;
		});
	}
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterAttack))]
internal static class LongtaoFlurryEndPatch
{
	private static void Prefix(AttackCommand command)
	{
		if (command.ModelSource is (TransparentHole or Vanilla.Peck) &&
			command.Attacker?.Player?.Character is SunqianCharacter)
			StagePlayback.Motion(NCombatRoom.Instance?.GetCreatureNode(command.Attacker))?.FinishFlurry(command);
	}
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

// Preserve the vanilla cues and align their waits with Longtao's pointing gesture and overhead slam.
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeAttack))]
internal static class LongtaoAttackTimingPatch
{
	[HarmonyPrefix]
	private static void Prefix(AttackCommand command)
	{
		if (command.ModelSource is not CardModel card ||
			command.Attacker?.Player?.Character is not SunqianCharacter || !StagePlayback.Enabled) return;
		if (card is Vanilla.SovereignBlade)
			command.WithAttackerAnim("Cast", SpearPose.Contact);
		else if (SpearPose.VanillaAttack(card) == Gesture.Slam)
			command.WithAttackerAnim("Attack", SpearPose.HeavyContact);
	}
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class LongtaoTriggerPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCreature __instance, string trigger)
	{
		if (!StagePlayback.Enabled || StagePlayback.Motion(__instance) is not { } motion) return;
		CardModel? source = trigger is "Attack" or "Cast" &&
			__instance.Entity.Player is { PlayerCombatState: not null } player &&
			PileType.Play.GetPile(player).Cards is [.., var card] ? card : null;
		// Non-Regent characters receive a Cast cue for each Sovereign Blade hit.
		if (trigger == "Cast" && source is Vanilla.SovereignBlade) trigger = "Attack";
		motion.Trigger(trigger, source?.Type == CardType.Attack ? source : null);
	}
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
internal static class StageCardPlayPatch
{
	[HarmonyPrefix]
	private static void Prefix(CardPlay cardPlay)
	{
		if (!StagePlayback.Enabled) return;
		// The commander and the ally may be different characters. Leave the ally's own motion intact.
		if (cardPlay.IsAutoPlay && SquRandomEnemyTargeting.CommanderFor(cardPlay.Card) is { } commander)
			StagePlayback.Motion(NCombatRoom.Instance?.GetCreatureNode(commander))?.Play(Gesture.Volley, Motif.Spear.Tint());

		bool owned = CardMotif.Owns(cardPlay.Card);
		if (!owned && cardPlay.Player.Character is not SunqianCharacter) return;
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
			var move = SpearPose.For(card);
			// A zero-energy play can have no attacks at all.
			if (move == Gesture.DashFlurry) return;
			motion.Play(move, light, quickOrder: SpearPose.QuickOrder(card));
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
