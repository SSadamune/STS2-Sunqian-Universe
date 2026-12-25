using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Audio;
using Squ.Character;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "close_fitting_armor")]
public sealed class CloseFittingArmor : ModCardTemplate
{
	public const int BasePlating = 3;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new ScaledPlatingVar(BasePlating),
	];

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		CardKeyword.Innate,
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<PlatingPower>(),
		HoverTipFactory.FromPower<DexterityPower>(),
		HoverTipFactory.FromPower<StretchPower>(),
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/CloseFittingArmor.png");

	public CloseFittingArmor()
		: base(0, CardType.Power, CardRarity.Rare, TargetType.Self)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		SquSfx.Play(SquSfx.CloseFittingArmorEvent);
		decimal plating = GetPlatingAmount(Owner.Creature, DynamicVars[nameof(PlatingPower)].BaseValue, out int stretch);
		await PowerCmd.Apply<PlatingPower>(
			choiceContext,
			Owner.Creature,
			plating,
			Owner.Creature,
			this);

		if (stretch > 0 && Owner.Creature.GetPower<StretchPower>() is { } power)
		{
			await PowerCmd.ModifyAmount(choiceContext, power, -stretch, null, null);
		}
	}

	protected override void OnUpgrade()
	{
		AddKeyword(CardKeyword.Retain);
	}

	private static decimal GetPlatingAmount(Creature owner, decimal baseAmount, out int stretch)
	{
		stretch = owner.GetPowerAmount<StretchPower>();
		return Math.Max(0m, baseAmount + owner.GetPowerAmount<DexterityPower>() + stretch);
	}

	/// <summary>
	/// 预览计入敏捷和拉伸，打出时才消耗拉伸。
	/// </summary>
	private sealed class ScaledPlatingVar : PowerVar<PlatingPower>
	{
		public ScaledPlatingVar(decimal baseValue)
			: base(baseValue)
		{
		}

		public override void UpdateCardPreview(
			CardModel card,
			CardPreviewMode previewMode,
			Creature? target,
			bool runGlobalHooks)
		{
			decimal amount = GetPlatingAmount(card.Owner.Creature, BaseValue, out _);
			if (!runGlobalHooks || card.CombatState is not { } combatState)
			{
				PreviewValue = amount;
				return;
			}

			PreviewValue = Hook.ModifyPowerAmountGiven(
				combatState,
				ModelDb.Power<PlatingPower>(),
				card.Owner.Creature,
				amount,
				target,
				card,
				out IEnumerable<AbstractModel> _);
		}
	}
}
