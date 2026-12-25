using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Audio;
using Squ.Character;
using Squ.Powers;
using Squ.Script;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "arm_injury_windmill")]
public sealed class ArmInjuryWindmill : ModCardTemplate
{
	public const int BaseDrawCount = 2;
	public const int UpgradedDrawCount = 3;
	public const int StatAmount = 3;
	public const int UpgradedStatAmount = 4;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new CardsVar(BaseDrawCount),
		new DynamicVar(nameof(StatAmount), StatAmount),
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<VigorPower>(),
		HoverTipFactory.FromPower<StretchPower>(),
		HoverTipFactory.FromCard<Wound>(),
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/ArmInjuryWindmill.png");

	public ArmInjuryWindmill()
		: base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		SquSfx.Play(SquSfx.ArmInjuryWindmillEvent);
		ICombatState combatState = CombatState
			?? throw new InvalidOperationException("ArmInjuryWindmill requires an active combat.");

		await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);

		decimal amount = DynamicVars[nameof(StatAmount)].BaseValue;
		await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
		await PowerCmd.Apply<StretchPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);

		await GeneratedCombatCards.AddToHandInCombat<Wound>(
			combatState,
			Owner,
			upgraded: false,
			Owner);
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Cards.UpgradeValueBy(UpgradedDrawCount - BaseDrawCount);
		DynamicVars[nameof(StatAmount)].UpgradeValueBy(UpgradedStatAmount - StatAmount);
	}
}
