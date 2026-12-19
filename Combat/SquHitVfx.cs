using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using Squ.Character;
using Squ.Presentation;
using STS2RitsuLib.Combat.CardTargeting;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// Spawns vanilla hit effects on the combat VFX layer, at the moment the calling attack reaches that beat.
/// </summary>
internal static class SquHitVfx
{
	public const string FinaleAnticipationScenePath = "scenes/vfx/vfx_grand_finale_anticipation.tscn";

	private static readonly Color FireMissileTint = new("FF8B57");
	private static readonly Color BlackTint = Colors.Black;
	private const float FinaleAnticipationHoldSeconds = 2f;

	public static void Scream(Creature target) =>
		VfxCmd.PlayOnCreatureCenter(target, VfxCmd.screamVfx);

	public static void SpookyScream(Creature target) =>
		VfxCmd.PlayOnCreatureCenter(target, VfxCmd.spookyScreamVfx);

	/// <summary>
	/// 华丽收场蓄力粒子的独立副本，播在该生物的特效生成点上。
	/// <paramref name="durationSeconds"/> 大于 0 时，把各发射器的寿命和位移按比例拉长到该时长。
	/// <paramref name="tint"/> 有值时覆盖每个发射器的颜色。
	/// </summary>
	public static void PlayFinaleAnticipation(Creature owner, float durationSeconds = 0f, Color? tint = null)
	{
		if (TestMode.IsOn)
		{
			return;
		}

		NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(owner);
		Node? container = NCombatRoom.Instance?.CombatVfxContainer;
		PackedScene? packed = ModSceneCache.Get(FinaleAnticipationScenePath);
		if (creatureNode == null || container == null || packed == null)
		{
			return;
		}

		NParticlesContainer? anticipation = packed.Instantiate<NParticlesContainer>();
		if (anticipation == null)
		{
			return;
		}

		if (durationSeconds > 0f)
		{
			StretchAnticipation(anticipation, durationSeconds);
		}

		if (tint is { } color)
		{
			TintAnticipation(anticipation, color);
		}

		container.AddChildSafely(anticipation);
		anticipation.GlobalPosition = creatureNode.VfxSpawnPosition;
		anticipation.Restart();
		float holdSeconds = durationSeconds > 0f ? durationSeconds : FinaleAnticipationHoldSeconds;
		_ = TaskHelper.RunSafely(ReleaseFinaleAnticipation(anticipation, holdSeconds));
	}

	public static void FireBurst(Creature target) =>
		Spawn(NFireBurstVfx.Create(target, 0.75f));

	public static void ThinSlice(Creature target) =>
		Spawn(NThinSliceVfx.Create(target));

	public static void HyperbeamImpact(Creature source, Creature target) =>
		Spawn(NHyperbeamImpactVfx.Create(source, target));

	public static Task BlackSmallMagicMissile(Creature target) =>
		BlackSmallMagicMissiles([target]);

	public static Task BlackSmallMagicMissiles(IEnumerable<Creature> targets) =>
		LaunchBlackSmallMagicMissiles(targets);

	/// <summary>
	/// 创建一次出牌共享的血红弹道序列：第一段低弧立即起飞，第二段高弧延迟
	/// <see cref="NChickenFootCheeseProjectileVfx.FollowUpLaunchDelaySeconds"/> 后起飞。
	/// </summary>
	public static BloodArcSequence CreateBloodArcSequence(Creature source) => new(source);

	public static Task ArrowRain(Creature target) =>
		ArrowRain([target], layersPerTarget: 1);

	public static Task ArrowRain(IEnumerable<Creature> targets) =>
		ArrowRain(targets, layersPerTarget: 1);

	public static async Task ArrowRain(IEnumerable<Creature> targets, int layersPerTarget)
	{
		Node? container = NCombatRoom.Instance?.CombatVfxContainer;
		if (container == null || layersPerTarget <= 0)
		{
			return;
		}

		bool any = false;
		foreach (Creature target in targets)
		{
			if (!target.IsAlive)
			{
				continue;
			}

			NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(target);
			if (creatureNode == null)
			{
				continue;
			}

			for (int layer = 0; layer < layersPerTarget; layer++)
			{
				container.AddChildSafely(NArrowRainVfx.Create(creatureNode.VfxSpawnPosition));
				any = true;
			}
		}

		if (any)
		{
			await Cmd.Wait(NArrowRainVfx.ImpactTimeSeconds);
		}
	}

	public static NGrandFinaleVfx? StartGrandFinale(Creature owner)
	{
		NGrandFinaleVfx? finale = NGrandFinaleVfx.Create(owner);
		Node? container = NCombatRoom.Instance?.CombatVfxContainer;
		if (finale == null || container == null)
		{
			return null;
		}

		container.AddChildSafely(finale);
		return finale;
	}

	public static NGrandFinaleVfx? EnsureGrandFinale(Creature owner, NGrandFinaleVfx? current) =>
		IsGrandFinalePlaying(current) ? current : StartGrandFinale(owner);

	public static void StopGrandFinale(NGrandFinaleVfx? finale)
	{
		if (!IsGrandFinalePlaying(finale))
		{
			return;
		}

		finale!.QueueFreeSafely();
	}

	public static async Task LargeMagicMissile(Creature target)
	{
		NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(target);
		if (creatureNode == null)
		{
			return;
		}

		NLargeMagicMissileVfx? missile = NLargeMagicMissileVfx.Create(
			creatureNode.GetBottomOfHitbox(),
			FireMissileTint);
		Node? container = NCombatRoom.Instance?.CombatVfxContainer;
		if (missile == null || container == null)
		{
			return;
		}

		container.AddChildSafely(missile);
		await Cmd.Wait(missile.WaitTime);
	}

	private static async Task LaunchBlackSmallMagicMissiles(IEnumerable<Creature> targets)
	{
		Node? container = NCombatRoom.Instance?.CombatVfxContainer;
		if (container == null)
		{
			return;
		}

		float wait = 0f;
		bool any = false;
		foreach (Creature target in targets)
		{
			if (!target.IsAlive)
			{
				continue;
			}

			NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(target);
			if (creatureNode == null)
			{
				continue;
			}

			NSmallMagicMissileVfx? missile = NSmallMagicMissileVfx.Create(
				creatureNode.GetBottomOfHitbox(),
				BlackTint);
			if (missile == null)
			{
				continue;
			}

			container.AddChildSafely(missile);
			wait = missile.WaitTime;
			any = true;
		}

		if (any)
		{
			await Cmd.Wait(wait);
		}
	}

	/// <summary>
	/// 与 <see cref="Cmd.Wait"/> 的实际等待条件一致：Instant / NonInteractive / 战斗结束时不创建弹道，
	/// 避免伤害已经结算后节点才开始飞行。
	/// </summary>
	private static bool CanPlayBloodArc()
	{
		if (TestMode.IsOn || NonInteractiveMode.IsActive)
		{
			return false;
		}

		if (NGame.Instance == null)
		{
			return true;
		}

		return SaveManager.Instance.PrefsSave.FastMode != FastModeType.Instant
			&& !CombatManager.Instance.IsEnding;
	}

	/// <summary>
	/// 当前有没有可显示的首段低弧；重定向《打击》只在这种情况下清掉原版斩击特效，
	/// 否则保留原卡表现作为纯伤害回退。
	/// </summary>
	internal static bool CanShowBloodArc(Creature source, IEnumerable<Creature> targets)
	{
		if (!CanPlayBloodArc())
		{
			return false;
		}

		NCombatRoom? room = NCombatRoom.Instance;
		if (room == null || room.CombatVfxContainer == null || room.GetCreatureNode(source) == null)
		{
			return false;
		}

		foreach (Creature target in targets)
		{
			if (target.IsAlive && room.GetCreatureNode(target) != null)
			{
				return true;
			}
		}

		return false;
	}

	internal static bool LaunchBloodArcWave(
		Creature source,
		IEnumerable<Creature> targets,
		bool highArc,
		float launchDelaySeconds,
		float flightSeconds = NChickenFootCheeseProjectileVfx.TravelSeconds)
	{
		if (!CanPlayBloodArc())
		{
			return false;
		}

		NCombatRoom? room = NCombatRoom.Instance;
		Node? container = room?.CombatVfxContainer;
		NCreature? sourceNode = room?.GetCreatureNode(source);
		if (room == null || container == null || sourceNode == null)
		{
			return false;
		}

		// 龙套角色 1024×1024 的 Longtao.png 居中绘制，面部像素 (596,396) 对应 Sprite2D 本地 (84,-116)。
		// 其余角色没有逐角色面部坐标，取判定框顶部向下 18% 作为头部高度回退。
		Vector2 sourcePosition =
			source.Player?.Character is SunqianCharacter
			&& sourceNode.Body is Sprite2D sprite
				? Squ.Presentation.StagePlayback.Motion(sourceNode)?.FacePosition ?? sprite.ToGlobal(new Vector2(84f, -116f))
				: sourceNode.GetTopOfHitbox().Lerp(sourceNode.GetBottomOfHitbox(), 0.18f);
		float arcOffset = highArc
			? NChickenFootCheeseProjectileVfx.HighArcOffset
			: NChickenFootCheeseProjectileVfx.LowArcOffset;
		bool any = false;
		foreach (Creature target in targets)
		{
			if (!target.IsAlive)
			{
				continue;
			}

			NCreature? targetNode = room.GetCreatureNode(target);
			if (targetNode == null)
			{
				continue;
			}

			NChickenFootCheeseProjectileVfx arc = NChickenFootCheeseProjectileVfx.Create(
				sourcePosition,
				targetNode.VfxSpawnPosition,
				arcOffset,
				launchDelaySeconds,
				flightSeconds,
				target);
			container.AddChildSafely(arc);
			any = true;
		}

		return any;
	}

	private static void TintAnticipation(Node node, Color color)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is CanvasItem item)
			{
				item.SelfModulate = color;
			}

			TintAnticipation(child, color);
		}
	}

	private static void StretchAnticipation(Node node, float durationSeconds)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is GpuParticles2D particles)
			{
				StretchParticles(particles, durationSeconds);
			}

			StretchAnticipation(child, durationSeconds);
		}
	}

	private static void StretchParticles(GpuParticles2D particles, float durationSeconds)
	{
		float lifetime = (float)particles.Lifetime;
		if (lifetime <= 0.001f || durationSeconds <= lifetime)
		{
			return;
		}

		float scale = durationSeconds / lifetime;
		particles.Lifetime = durationSeconds;
		if (particles.ProcessMaterial is not ParticleProcessMaterial source)
		{
			return;
		}

		ParticleProcessMaterial material = (ParticleProcessMaterial)source.Duplicate();
		material.LifetimeRandomness = 0f;
		material.InitialVelocityMin /= scale;
		material.InitialVelocityMax /= scale;
		material.AngularVelocityMin /= scale;
		material.AngularVelocityMax /= scale;
		material.Gravity /= scale;
		particles.ProcessMaterial = material;
	}

	private static async Task ReleaseFinaleAnticipation(Node anticipation, float holdSeconds)
	{
		await Cmd.Wait(holdSeconds);
		if (GodotObject.IsInstanceValid(anticipation))
		{
			anticipation.QueueFreeSafely();
		}
	}

	private static bool IsGrandFinalePlaying(NGrandFinaleVfx? finale) =>
		finale != null
		&& GodotObject.IsInstanceValid(finale)
		&& !finale.IsQueuedForDeletion();

	private static void Spawn(Node2D? vfx)
	{
		if (vfx == null)
		{
			return;
		}

		NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(vfx);
	}
}

/// <summary>
/// 一次出牌共享的两段血红弹道节奏。
/// 第一段低弧在首个 beforeDamage 立即起飞；高弧节点同一时刻入树，但带固定起飞延迟，
/// 因此第二段伤害可以在第一段飞行结束前就排好队，只等待高弧命中的剩余时间。
/// Instant/TestMode/没有可视节点时不创建节点也不等待，伤害照常结算。
/// </summary>
internal sealed class BloodArcSequence
{
	private const float NormalDamageTailSeconds = 0.2f;
	private const float FastDamageTailSeconds = 0.1f;

	private readonly Creature _source;
	private Task? _followUpWait;
	private bool _firstStarted;
	private bool _followUpStarted;

	public BloodArcSequence(Creature source)
	{
		_source = source;
	}

	private static bool IsFastMode() =>
		NGame.Instance != null
		&& SaveManager.Instance.PrefsSave.FastMode == FastModeType.Fast;

	private static float DamageTailSeconds() =>
		IsFastMode() ? FastDamageTailSeconds : NormalDamageTailSeconds;

	private static float FollowUpAnimationSeconds(Creature source)
	{
		float delay = source.Player is { } player ? StagePlayback.HeavyDelay(player.Character) : 0f;
		return IsFastMode() ? Mathf.Min(delay * 0.5f, 0.25f) : delay;
	}

	/// <summary>第一段 beforeDamage：发射低弧并预约高弧的命中时刻，等低弧飞到后放行第一段伤害。</summary>
	public async Task BeforeFirst(IEnumerable<Creature> targets)
	{
		if (_firstStarted)
		{
			return;
		}

		_firstStarted = true;
		if (!SquHitVfx.LaunchBloodArcWave(
			_source,
			targets,
			highArc: false,
			launchDelaySeconds: 0f))
		{
			return;
		}

		// 0.114 的 CreatureCmd.Damage 在扣血后固定 CustomScaledWait(0.1f, 0.2f)。
		// 高弧到达时间包含追击的攻击动画等待，快速模式按原版规则缩短。
		float minFollowUpArrival =
			NChickenFootCheeseProjectileVfx.TravelSeconds
			+ DamageTailSeconds()
			+ FollowUpAnimationSeconds(_source);
		float followUpFlightSeconds = Mathf.Max(
			NChickenFootCheeseProjectileVfx.TravelSeconds,
			minFollowUpArrival - NChickenFootCheeseProjectileVfx.FollowUpLaunchDelaySeconds);

		if (SquHitVfx.LaunchBloodArcWave(
			_source,
			targets,
			highArc: true,
			launchDelaySeconds: NChickenFootCheeseProjectileVfx.FollowUpLaunchDelaySeconds,
			flightSeconds: followUpFlightSeconds))
		{
			// 从同一个发射起点先挂完整计时；追加段稍后只等这个任务的剩余时间。
			_followUpWait = Cmd.Wait(
				NChickenFootCheeseProjectileVfx.FollowUpLaunchDelaySeconds
				+ followUpFlightSeconds);
		}

		await Cmd.Wait(NChickenFootCheeseProjectileVfx.TravelSeconds);
	}

	// The script and redirected basic strikes share the exact same second attack.
	internal async Task ExecuteFollowUp(CardPlay play, PlayerChoiceContext context,
		IReadOnlyCollection<Creature> targets, decimal damage)
	{
		if (play.Card.CombatState is not { } combat || targets.Count == 0) return;
		var attack = DamageCmd.Attack(damage)
			.FromCard(play.Card, play)
			.TargetingAllOpponents(combat)
			.TargetingFiltered(targets)
			.WithFollowUpMotion(play, Gesture.Slam)
			.BeforeDamage(() => BeforeFollowUp(targets.Where(target => target.IsAlive)));
		await attack.Execute(context);
	}

	/// <summary>
	/// 追加段 beforeDamage：若首段已预约高弧，只等它命中的剩余时间；
	/// 若没有可视首段，则从这里单独发射高弧并等待整段飞行。
	/// </summary>
	private async Task BeforeFollowUp(IEnumerable<Creature> targets)
	{
		if (_followUpStarted)
		{
			return;
		}

		_followUpStarted = true;
		if (_followUpWait is { } scheduled)
		{
			_followUpWait = null;
			await scheduled;
			return;
		}

		if (!SquHitVfx.LaunchBloodArcWave(
			_source,
			targets,
			highArc: true,
			launchDelaySeconds: 0f))
		{
			return;
		}

		await Cmd.Wait(NChickenFootCheeseProjectileVfx.TravelSeconds);
	}
}
