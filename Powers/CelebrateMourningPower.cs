using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using Squ.Audio;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

/// <summary>
/// 闻丧贺喜：本回合你每消耗一张牌，获得 <see cref="PowerModel.Amount"/> 张悲伤；
/// 回合结束后把所有角色的悲伤变化为喜悦，然后移除自身。
/// </summary>
[RegisterPower]
public sealed class CelebrateMourningPower : ModPowerTemplate
{
	private static readonly PileType[] CombatPiles =
	[
		PileType.Hand,
		PileType.Draw,
		PileType.Discard,
		PileType.Exhaust,
		PileType.Play,
	];

	public override PowerType Type => PowerType.Buff;

	public override PowerStackType StackType => PowerStackType.Counter;

	public override Color AmountLabelColor => PowerModel._normalAmountLabelColor;

	public override PowerAssetProfile AssetProfile => new(
		IconPath: "res://images/powers/CelebrateMourningPower.png",
		BigIconPath: "res://images/powers/CelebrateMourningPowerBig.png");

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromCard<Sadness>(),
		HoverTipFactory.FromCard<Joy>(),
	];

	public override async Task AfterCardExhausted(
		PlayerChoiceContext choiceContext,
		CardModel card,
		bool causedByEthereal)
	{
		// 只响应能力拥有者自己的牌；队友消耗的牌不触发。
		int count = Amount;
		if (Owner.IsDead
			|| count <= 0
			|| card.Owner?.Creature != Owner
			|| Owner.Player is not { } player)
		{
			return;
		}

		Flash();
		List<CardModel> sadnesses = new(count);
		for (int i = 0; i < count; i++)
		{
			sadnesses.Add(CombatState.CreateCard<Sadness>(player));
		}

		// 手牌已满时，官方 AddGeneratedCardsToCombat 会把悲伤放入弃牌堆。
		var results = await CardPileCmd.AddGeneratedCardsToCombat(sadnesses, PileType.Hand, player);
		if (results.Any(result => result.success && result.cardAdded is Sadness))
		{
			SquSfx.Play(SquSfx.CelebrateMourningGrieveForLordEvent);
		}
	}

	public override async Task AfterSideTurnEnd(
		PlayerChoiceContext choiceContext,
		CombatSide side,
		IEnumerable<Creature> participants)
	{
		if (side != CombatSide.Player || !participants.Contains(Owner))
		{
			return;
		}

		// 必须在 AfterSideTurnEnd 结算：此时手牌已弃置、虚无牌已在回合末消耗，
		// 因此本回合末由虚无产生的悲伤也会被一并转化。
		await TransformAllSadnessToJoy();
		await PowerCmd.Remove(this);
	}

	private async Task TransformAllSadnessToJoy()
	{
		if (CombatManager.Instance.IsEnding)
		{
			return;
		}

		List<CardTransformation> transformations = new();
		// CombatState.Players 按联机同步的玩家/盟友顺序排列，逐人遍历保证顺序确定。
		foreach (Player player in CombatState.Players)
		{
			foreach (PileType pileType in CombatPiles)
			{
				// Transform 逐张移走原牌才还原牌堆。倒序收集可保留原索引。
				foreach (Sadness sadness in pileType.GetPile(player).Cards.OfType<Sadness>().Reverse())
				{
					if (!sadness.IsTransformable)
					{
						continue;
					}

					CardModel joy = CombatState.CreateCard<Joy>(player);
					transformations.Add(new CardTransformation(sadness, joy));
				}
			}
		}

		if (transformations.Count > 0)
		{
			var results = await CardCmd.Transform(transformations, null, CardPreviewStyle.None);
			if (results.Any(result => result.success && result.cardAdded is Joy))
			{
				SquSfx.Play(SquSfx.CelebrateMourningCongratulateLordEvent);
			}
		}
	}
}
