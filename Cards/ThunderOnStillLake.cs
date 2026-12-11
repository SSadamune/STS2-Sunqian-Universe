using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ;
using Squ.Audio;
using Squ.Character;
using Squ.Interop;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>
/// 平湖惊雷：保留。对所有敌人造成伤害两次（未升级 5 费 1，升级后 4 费 5）。
/// 蓄能：被攻击时降费；消耗活力后增加等量伤害。打出后解除。
/// </summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "thunder_on_still_lake")]
public sealed class ThunderOnStillLake : ChargeCardTemplate, IRowKeywordsCard
{
	public const int CanonicalDamage = 1;

	public const int UpgradedDamage = 5;

	public const int CanonicalHits = 2;

	public const int CanonicalCost = 5;

	public const int UpgradedCost = 4;

	public const int EnergyReductionPerAttack = 1;

	public const int ChopYourHeadDamage = 30;

	public const int AsLongAsIBreatheDamage = 10;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new ChargedDamageVar(
			CanonicalDamage,
			ValueProp.Move | ValueProp.IsAoe,
			card => card.IsUpgraded ? UpgradedDamage : CanonicalDamage),
		new RepeatVar(CanonicalHits),
	];

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		CardKeyword.Retain,
		.. base.CanonicalKeywords,
	];

	IEnumerable<CardKeyword> IRowKeywordsCard.KeywordsBelowRules => [CardKeyword.Retain];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<VigorPower>(),
		..NewsanguoDrunkenMightEffect.HoverTips(),
	];

	protected override string ChargeEffectLocKey => Id.Entry + ".chargeEffect";

	protected override ChargeHooks Charge => new(
		OnRetained: null,
		OnPowerAmountChanged: GainDamageFromSpentVigor,
		Clear: ResetDamageUntilPlayed,
		OnAttacked: ReduceCostUntilPlayed);

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/ThunderOnStillLake.png");

	public ThunderOnStillLake()
		: base(CanonicalCost, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ArgumentNullException.ThrowIfNull(CombatState, nameof(CombatState));

		PlayOnPlaySfx();
		await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
			.FromCard(this, cardPlay)
			.TargetingAllOpponents(CombatState)
			.WithHitCount(DynamicVars.Repeat.IntValue)
			.WithHitFx("vfx/vfx_attack_lightning")
			.SpawningHitVfxOnEachCreature()
			.Execute(choiceContext);
	}

	private void PlayOnPlaySfx()
	{
		decimal damage = DynamicVars.Damage.BaseValue;
		if (damage >= ChopYourHeadDamage)
		{
			SquSfx.Play(SquSfx.ThunderOnStillLakeChopYourHeadEvent);
			return;
		}

		if (damage >= AsLongAsIBreatheDamage && EnergyCost.GetResolved() == 0)
		{
			SquSfx.Play(SquSfx.ThunderOnStillLakeAsLongAsIBreatheEvent);
		}
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Damage.UpgradeValueBy(UpgradedDamage - CanonicalDamage);
		EnergyCost.UpgradeBy(UpgradedCost - CanonicalCost);
	}

	private Task ReduceCostUntilPlayed(PlayerChoiceContext choiceContext)
	{
		EnergyCost.AddUntilPlayed(-EnergyReductionPerAttack);
		SquSfx.Play(SquSfx.ThunderOnStillLakeCostReductionEvent);
		InvokeEnergyCostChanged();
		RefreshCardVisuals();
		return Task.CompletedTask;
	}

	private Task GainDamageFromSpentVigor(
		PlayerChoiceContext choiceContext,
		PowerModel power,
		decimal amount,
		Creature? applier,
		CardModel? cardSource)
	{
		if (!NewsanguoDrunkenMightEffect.IsEffectResource(power, Owner.Creature) || amount >= 0m)
		{
			return Task.CompletedTask;
		}

		DynamicVars.Damage.BaseValue += -amount;
		SquSfx.Play(SquSfx.ThunderOnStillLakeVigorChargeEvent);
		RefreshCardVisuals();
		return Task.CompletedTask;
	}

	private void ResetDamageUntilPlayed()
	{
		DynamicVars.Damage.BaseValue = PrintedDamage;
		RefreshCardVisuals();
	}

	private decimal PrintedDamage => IsUpgraded ? UpgradedDamage : CanonicalDamage;
}
