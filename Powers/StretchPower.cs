#nullable enable
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Squ.Powers;

// 0.111 has no native Stretch. Reserve the starting stacks for a single play,
// including repeated Block gains, without spending stacks gained during it.
[RegisterPower]
public sealed class StretchPower : ModPowerTemplate
{
	private sealed class Reservation(CardPlay play, int bonus)
	{
		public CardPlay Play { get; } = play;
		public int Bonus { get; } = bonus;
		public bool Applied { get; set; }
	}

	private Reservation? _reserved;

	public override PowerType Type => PowerType.Buff;
	public override PowerStackType StackType => PowerStackType.Counter;
	public override PowerAssetProfile AssetProfile => new(
		IconPath: "res://images/powers/StretchPower.svg",
		BigIconPath: "res://images/powers/StretchPower.svg");
	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
		[HoverTipFactory.Static(StaticHoverTip.Block)];

	public override Task BeforeCardPlayed(CardPlay cardPlay)
	{
		if (cardPlay.Player.Creature == Owner && cardPlay.Card.GainsBlock)
			_reserved ??= new(cardPlay, Amount);
		return Task.CompletedTask;
	}

	public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
		CardModel? cardSource, CardPlay? cardPlay)
	{
		if (cardSource?.Owner.Creature != Owner || !props.IsPoweredCardOrMonsterMoveBlock())
			return 0;
		if (cardPlay == null)
			return _reserved == null && cardSource.GainsBlock ? Amount : 0;
		if (_reserved?.Play != cardPlay)
			return 0;

		_reserved.Applied = true;
		return _reserved.Bonus;
	}

	public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		if (_reserved?.Play != cardPlay)
			return Task.CompletedTask;

		var spent = _reserved;
		_reserved = null;
		return spent.Applied
			? PowerCmd.ModifyAmount(choiceContext, this, -spent.Bonus, null, null)
			: Task.CompletedTask;
	}
}
