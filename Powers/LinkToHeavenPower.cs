using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Combat;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

/// <summary>
/// 「天意连接」的持续能力：每回合抽牌前[gold]预见[/gold] <see cref="Amount"/>（层数即预见张数，
/// 每次打出「天意连接」增加[blue]3[/blue]层），未被保留的牌改为[gold]消耗[/gold]；
/// 每因此消耗一张[gold]攻击[/gold]/[gold]技能[/gold]/[gold]能力[/gold]牌，
/// 分别获得[gold]活力[/gold]、[gold]拉伸[/gold]或能量
/// （此三项数值不受层数影响）。
/// 挂在 <see cref="BeforeHandDrawLate"/>（而非 <see cref="BeforeSideTurnStart"/>）上，
/// 确保预见流程在回合开始的正常抽牌之前完成，被消耗的牌不会被抽到手上。
/// </summary>
[RegisterPower]
public sealed class LinkToHeavenPower : ModPowerTemplate
{
	private const decimal VigorGain = 3m;
	private const decimal StretchGain = 2m;
	private const int EnergyGain = 1;

	public override PowerType Type => PowerType.Buff;

	public override PowerStackType StackType => PowerStackType.Counter;

	public override PowerAssetProfile AssetProfile => new(
		IconPath: "res://images/powers/LinkToHeavenPower.png",
		BigIconPath: "res://images/powers/LinkToHeavenPowerBig.png");

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromKeyword(SquKeywords.Scry),
		HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
		HoverTipFactory.FromPower<VigorPower>(),
		HoverTipFactory.FromPower<StretchPower>(),
		HoverTipFactory.ForEnergy(this),
	];

	public override async Task BeforeHandDrawLate(
		Player player,
		PlayerChoiceContext choiceContext,
		ICombatState combatState)
	{
		if (player != Owner.Player || Owner.IsDead)
		{
			return;
		}

		Flash();
		await ScryCmd.Execute(
			choiceContext,
			player,
			(int)Amount,
			HandleChosenCard,
			source: Title);
	}

	private async Task HandleChosenCard(PlayerChoiceContext choiceContext, CardModel card)
	{
		Creature owner = card.Owner.Creature;

		await CardCmd.Exhaust(choiceContext, card);

		switch (card.Type)
		{
			case CardType.Attack:
				await PowerCmd.Apply<VigorPower>(choiceContext, owner, VigorGain, owner, null);
				break;
			case CardType.Skill:
				await PowerCmd.Apply<StretchPower>(choiceContext, owner, StretchGain, owner, null);
				break;
			case CardType.Power:
				await PlayerCmd.GainEnergy(EnergyGain, card.Owner);
				break;
		}
	}
}
