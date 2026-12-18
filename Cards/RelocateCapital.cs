using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Audio;
using Squ.Character;
using Squ.Combat;
using Squ.Interop;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>迁都：攻击一名敌人，按本次消耗的活力获得等量格挡和火种。</summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "relocate_capital")]
public sealed class RelocateCapital : SlightRevisionCardTemplate<BurnCity>
{
	public const int DamageAmount = 9;
	public const int UpgradedDamageAmount = 12;
	public const int HighVigorThreshold = 10;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DamageVar(DamageAmount, ValueProp.Move),
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips
	{
		get
		{
			foreach (IHoverTip tip in base.AdditionalHoverTips)
			{
				yield return tip;
			}

			yield return HoverTipFactory.FromPower<VigorPower>();
			yield return HoverTipFactory.Static(StaticHoverTip.Block);
			foreach (IHoverTip tip in HoverTipFactory.FromPowerWithPowerHoverTips<TinderPower>())
			{
				yield return tip;
			}

			foreach (IHoverTip tip in NewsanguoDrunkenMightEffect.HoverTips())
			{
				yield return tip;
			}
		}
	}

	public override bool GainsBlock => true;

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/RelocateCapital.png");

	protected override bool ShouldGlowGoldInternal =>
		Owner?.Creature is Creature owner
		&& (SquVigorSnapshot.GetAmount(owner) > 0
			|| SquVigorSnapshot.GetEnchantmentAmount(this) > 0
			|| NewsanguoDrunkenMightEffect.ConsumedByAttack(owner) > 0);

	public RelocateCapital()
		: base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
		Creature owner = Owner.Creature;
		int vigorBefore = SquVigorSnapshot.GetAmount(owner);
		int enchantmentVigor = SquVigorSnapshot.GetEnchantmentAmount(this);
		SquSfx.Play(vigorBefore + enchantmentVigor >= HighVigorThreshold
			? SquSfx.RelocateCapitalHighVigorEvent
			: SquSfx.RelocateCapitalEvent);

		await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
			.FromCard(this, cardPlay)
			.Targeting(cardPlay.Target)
			.WithHitFx("vfx/vfx_bloody_impact")
			.BeforeDamage(() =>
			{
				VfxCmd.PlayOnCreatureCenter(cardPlay.Target, "vfx/vfx_attack_blunt");
				return Task.CompletedTask;
			})
			.Execute(choiceContext);

		int spent = Math.Max(0, vigorBefore - SquVigorSnapshot.GetAmount(owner)) + enchantmentVigor
			+ NewsanguoDrunkenMightEffect.ConsumedByAttack(owner);
		if (spent <= 0)
		{
			return;
		}

		await CreatureCmd.GainBlock(owner, spent, ValueProp.Move, cardPlay);
		await PowerCmd.Apply<TinderPower>(
			choiceContext,
			owner,
			spent,
			owner,
			this);
	}

	protected override void AddExtraArgsToDescription(LocString description)
	{
		base.AddExtraArgsToDescription(description);
		NewsanguoDrunkenMightEffect.AddOrText(description);
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Damage.UpgradeValueBy(UpgradedDamageAmount - DamageAmount);
	}
}
