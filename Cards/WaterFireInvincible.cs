using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using Squ;
using Squ.Audio;
using Squ.Character;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>
/// 水火无敌：伤害结算后按实际造成伤害施加灼烧，再按实际施加的灼烧获得格挡。
/// </summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "water_fire_invincible")]
public sealed class WaterFireInvincible : ModCardTemplate
{
	private const string HitFx = "vfx/vfx_molten_fist";

	protected override IEnumerable<string> ExtraRunAssetPaths =>
		[.. base.ExtraRunAssetPaths, SceneHelper.GetScenePath(HitFx)];

	public const int BaseDamage = 7;

	public const int UpgradedDamage = 11;

	public override bool GainsBlock => true;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DamageVar(BaseDamage, ValueProp.Move),
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<BurningPower>(),
		HoverTipFactory.Static(StaticHoverTip.Block),
		new HoverTip(SquCommonL10n.AnnotationTitle(), new LocString("cards", Id.Entry + ".annotation")),
	];

	protected override HashSet<CardTag> CanonicalTags => [SquCardTags.Burning];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/WaterFireInvincible.png");

	public WaterFireInvincible()
		: base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

		SquSfx.Play(SquSfx.WaterFireInvincibleEvent);

		AttackCommand attackCommand = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
			.FromCard(this, cardPlay)
			.Targeting(cardPlay.Target)
			.WithHitFx(HitFx)
			.BeforeDamage(() =>
			{
				VfxCmd.PlayOnCreature(cardPlay.Target, "vfx/vfx_heavy_blunt");
				return Task.CompletedTask;
			})
			.Execute(choiceContext);

		int damageDealt = attackCommand.Results
			.SelectMany(results => results)
			.Sum(result => result.TotalDamage);
		if (damageDealt <= 0)
		{
			return;
		}

		Creature target = cardPlay.Target;
		int burningBefore = target.GetPowerAmount<BurningPower>();

		await PowerCmd.Apply<BurningPower>(
			choiceContext,
			target,
			damageDealt,
			Owner.Creature,
			this);

		int burningApplied = target.GetPowerAmount<BurningPower>() - burningBefore;
		int blockAmount = burningApplied > 0 ? burningApplied : damageDealt;
		await CreatureCmd.GainBlock(Owner.Creature, blockAmount, ValueProp.Move, cardPlay);
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Damage.UpgradeValueBy(UpgradedDamage - BaseDamage);
	}
}
