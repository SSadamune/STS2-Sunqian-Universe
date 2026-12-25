using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Squ;
using Squ.Audio;
using Squ.Combat;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

/// <summary>
/// 剧本：行刑指挥官。场上仅有一名敌人时，持有者打出的群体目标攻击牌伤害提高
/// <see cref="Amount"/>%（初始 50%，素材复用每级增加 25%）。
/// </summary>
[RegisterPower]
public sealed class ScriptExecutionCommanderPower : ScriptPowerTemplate
{
	public override PowerAssetProfile AssetProfile => new(
		IconPath: "res://images/powers/ScriptExecutionCommanderPower.png",
		BigIconPath: "res://images/powers/ScriptExecutionCommanderPowerBig.png");

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromKeyword(SquKeywords.MultiTarget),
	];

	protected override object InitInternalData() => new HashSet<CardModel>();

	public override decimal ModifyDamageMultiplicative(
		Creature? target,
		decimal amount,
		ValueProp props,
		Creature? dealer,
		CardModel? card,
		CardPlay? cardPlay)
	{
		if (amount <= 0m || Amount <= 0m || !ShouldBoost(card, dealer) || !props.IsPoweredAttack())
		{
			return 1m;
		}

		return 1m + Amount / 100m;
	}

	// 只有实际结算的伤害才会回调。多段命中和额外打出共用一次语音。
	public override Task AfterModifyingDamageAmount(CardModel? cardSource)
	{
		if (cardSource != null && GetInternalData<HashSet<CardModel>>().Add(cardSource))
		{
			SquSfx.Play(SquSfx.ExecutionerLooseArrowsEvent);
		}

		return Task.CompletedTask;
	}

	public override Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		if (cardPlay.IsLastInSeries)
		{
			GetInternalData<HashSet<CardModel>>().Remove(cardPlay.Card);
		}

		return Task.CompletedTask;
	}

	private bool ShouldBoost(CardModel? card, Creature? dealer)
	{
		if (dealer != Owner || card is null || card.Type != CardType.Attack)
		{
			return false;
		}

		if (!MultiTargetCardIntent.HasMultiTargetIntent(card))
		{
			return false;
		}

		ICombatState? combatState = CombatState;
		return combatState != null && combatState.HittableEnemies.Count == 1;
	}
}
