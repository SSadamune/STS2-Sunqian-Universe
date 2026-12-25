using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Squ.Cards;

[RegisterCard(typeof(StatusCardPool), StableEntryStem = "sadness")]
public sealed class Sadness : ModCardTemplate
{
	public Sadness() : base(-1, CardType.Status, CardRarity.Status, TargetType.None, showInCardLibrary: false) { }

	public override CardAssetProfile AssetProfile => new(PortraitPath: "res://images/cards/TheGrievingPrevail.png");
	public override bool CanBeGeneratedInCombat => false;
	public override int MaxUpgradeLevel => 0;
	public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Unplayable];
}

[RegisterCard(typeof(TokenCardPool), StableEntryStem = "joy")]
public sealed class Joy : ModCardTemplate
{
	public Joy() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

	public override CardAssetProfile AssetProfile => new(PortraitPath: "res://images/cards/CelebrateMourning.png");
	protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new EnergyVar(1)];
	public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
	protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.ForEnergy(this)];

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
		await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
	}

	protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1);
}
