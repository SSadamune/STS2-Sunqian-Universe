#nullable enable
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Powers;
using STS2RitsuLib.Models.Capabilities;

namespace Squ.Combat;

/// <summary>Shows the Vigor-scaled follow-up damage granted to any basic Strike by Chicken Foot Cheese.</summary>
public sealed class ChickenFootCheeseStrikeCapability : CardCapability, ICardDescriptionContributor
{
	public const string FollowUpDamageVarName = "ChickenFootCheeseFollowUpDamage";

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new ScriptFollowUpDamageVar(),
	];

	public IEnumerable<CardDescriptionFragment> GetDescriptionFragments(CardDescriptionContext context)
	{
		if (context.PileType is not (PileType.Hand or PileType.Play)
			|| !ScriptChickenFootCheesePower.ShouldDisplayRedirectedBasicStrike(context.Card))
		{
			yield break;
		}

		yield return new CardDescriptionFragment(
			CreateDescription(context.Card),
			CardDescriptionFragmentPlacement.AfterBase);
	}

	internal static LocString CreateDescription(CardModel card)
	{
		var description = new LocString("cards", "SUNQIAN_UNIVERSE_CHICKEN_FOOT_CHEESE_STRIKE.descriptionFragment");
		var power = card.Owner.Creature.GetPower<ScriptChickenFootCheesePower>();
		description.Add("DoubleFollowUp", power?.FollowUpCount == ScriptChickenFootCheesePower.UpgradedFollowUpCount);
		return description;
	}

	private sealed class ScriptFollowUpDamageVar()
		: DamageVar(FollowUpDamageVarName, ScriptChickenFootCheesePower.BaseFollowUpDamage, ValueProp.Move)
	{
		public override void UpdateCardPreview(
			CardModel card,
			CardPreviewMode previewMode,
			MegaCrit.Sts2.Core.Entities.Creatures.Creature? target,
			bool runGlobalHooks)
		{
			if (!ScriptChickenFootCheesePower.ShouldDisplayRedirectedBasicStrike(card))
			{
				ResetToBase();
				return;
			}

			base.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
		}
	}
}
