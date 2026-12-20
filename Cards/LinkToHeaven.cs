using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "link_to_heaven")]
public sealed class LinkToHeaven : ModCardTemplate
{
	public const int ScryStacksPerPlay = 3;
	public const int UpgradedScryStacksPerPlay = 5;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new ScryVar(ScryStacksPerPlay),
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/LinkToHeaven.png");

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		SquKeywords.Scry,
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
		HoverTipFactory.FromPower<VigorPower>(),
		HoverTipFactory.FromPower<StretchPower>(),
		HoverTipFactory.ForEnergy(this),
	];

	public LinkToHeaven()
		: base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		await PowerCmd.Apply<LinkToHeavenPower>(
			choiceContext,
			Owner.Creature,
			DynamicVars.Scry().IntValue,
			Owner.Creature,
			this);
	}

	protected override void OnUpgrade()
	{
		DynamicVars.Scry().UpgradeValueBy(UpgradedScryStacksPerPlay - ScryStacksPerPlay);
	}
}
