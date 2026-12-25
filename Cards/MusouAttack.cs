using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Audio;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>
/// 无双乱舞：敏捷和拉伸分别提供 3（升级 4）倍伤害加成，打出后保留加成并消耗拉伸。
/// </summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "musou_attack")]
public sealed class MusouAttack : ModCardTemplate
{
	public const int CanonicalDamage = 15;
	public const int UpgradedDamage = 17;
	public const int CanonicalDexterityMultiplier = 3;
	public const int UpgradedDexterityMultiplier = 4;
	public const int DexterityPerExtraThinSlice = 2;
	public const float ResolutionDelaySeconds = 2.3f;
	private static readonly Color ChargeTint = new(0.62f, 0.86f, 1f);

	public const string DexterityMultVarName = "DexterityMult";

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new MusouDamageVar(CanonicalDamage),
		new DynamicVar(DexterityMultVarName, CanonicalDexterityMultiplier),
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<DexterityPower>(),
		HoverTipFactory.FromPower<StretchPower>(),
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/MusouAttack.png");

	protected override bool ShouldGlowGoldInternal => GetScaling(this).Bonus != 0m;

	public MusouAttack()
		: base(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ArgumentNullException.ThrowIfNull(CombatState, nameof(CombatState));

		DamageScaling scaling = GetScaling(this);
		int thinSliceCount = GetThinSliceCount(scaling.Dexterity + scaling.Stretch);
		SquSfx.Play(SquSfx.MusouAttackBraverThanLuBuEvent);
		AttackCommand attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue + scaling.Bonus)
			.FromCard(this, cardPlay)
			.TargetingAllOpponents(CombatState)
			.WithHitFx("vfx/vfx_giant_horizontal_slash")
			.WithWaitBeforeHit(ResolutionDelaySeconds, ResolutionDelaySeconds)
			.AfterAttackerAnim(() =>
			{
				SquHitVfx.PlayFinaleAnticipation(Owner.Creature, ResolutionDelaySeconds, ChargeTint);
				return Task.CompletedTask;
			});
		if (thinSliceCount > 0)
		{
			attack.WithHitVfxNode(NBigSlashVfx.Create);
			attack.BeforeDamage(() =>
			{
				foreach (Creature enemy in CombatState.HittableEnemies)
				{
					if (!enemy.IsAlive)
					{
						continue;
					}

					for (int slice = 0; slice < thinSliceCount; slice++)
					{
						SquHitVfx.ThinSlice(enemy);
					}
				}

				return Task.CompletedTask;
			});
		}

		await attack.Execute(choiceContext);

		CardValueRetain.TryAddBaseDamage(this, scaling.RetainedBonus);
		// 与格挡牌相同，只扣除本次打出时已有的拉伸。
		if (scaling.Stretch > 0 && Owner.Creature.GetPower<StretchPower>() is { } stretch)
		{
			await PowerCmd.ModifyAmount(choiceContext, stretch, -scaling.Stretch, null, null);
		}
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Damage.UpgradeValueBy(UpgradedDamage - CanonicalDamage);
		DynamicVars[DexterityMultVarName]
			.UpgradeValueBy(UpgradedDexterityMultiplier - CanonicalDexterityMultiplier);
	}

	private readonly record struct DamageScaling(int Dexterity, int Stretch, decimal Multiplier)
	{
		public decimal Bonus => (Dexterity + Stretch) * Multiplier;

		// 负敏捷仅影响本次伤害，不抵消应保留的拉伸加成。
		public decimal RetainedBonus => (Math.Max(0, Dexterity) + Stretch) * Multiplier;
	}

	private static DamageScaling GetScaling(CardModel card)
	{
		if (card.Owner?.Creature is not Creature owner)
		{
			return default;
		}

		return new DamageScaling(
			owner.GetPowerAmount<DexterityPower>(),
			owner.GetPowerAmount<StretchPower>(),
			card.DynamicVars[DexterityMultVarName].BaseValue);
	}

	private static int GetThinSliceCount(decimal dexterity) =>
		dexterity > 0m
			? 1 + (int)decimal.Floor(dexterity / DexterityPerExtraThinSlice)
			: 0;

	/// <summary>
	/// 卡面伤害预览包含当前敏捷和拉伸加成；<see cref="DynamicVar.BaseValue"/> 保持印面数值，
	/// 这样 <c>{Damage:diff()}</c> 才能把加成后的数字标绿。
	/// </summary>
	private sealed class MusouDamageVar : DamageVar
	{
		public MusouDamageVar(decimal baseValue)
			: base(baseValue, ValueProp.Move)
		{
		}

		public override void UpdateCardPreview(
			CardModel card,
			CardPreviewMode previewMode,
			Creature? target,
			bool runGlobalHooks)
		{
			decimal amount = BaseValue;
			if (card.Pile?.Type is PileType.Hand or PileType.Play)
			{
				amount += GetScaling(card).Bonus;
			}
			if (!runGlobalHooks || card.CombatState is not { } combatState)
			{
				PreviewValue = amount;
				return;
			}

			PreviewValue = Math.Max(
				0m,
				Hook.ModifyDamage(
					card.Owner.RunState,
					combatState,
					null, // AoE preview uses only attacker-side modifiers.
					card.Owner.Creature,
					amount,
					Props,
					card,
					null,
					ModifyDamageHookType.All,
					previewMode,
					out _));
		}
	}
}
