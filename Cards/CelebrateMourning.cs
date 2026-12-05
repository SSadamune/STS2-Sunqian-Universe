using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Cards;
using Squ.Audio;
using Squ.Character;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>
/// 闻丧贺喜：本回合你每消耗一张牌，获得一张悲伤；回合结束后把所有角色的悲伤变化为喜悦。
/// </summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "celebrate_mourning")]
public sealed class CelebrateMourning : ModCardTemplate
{
	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/CelebrateMourning.png");

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromCard<Sadness>(),
		HoverTipFactory.FromCard<Joy>(),
	];

	public CelebrateMourning()
		: base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		SquSfx.Play(SquSfx.CelebrateMourningCongratulateLordEvent);
		await PowerCmd.Apply<CelebrateMourningPower>(
			choiceContext,
			Owner.Creature,
			1m,
			Owner.Creature,
			this);
	}

	protected override void OnUpgrade()
	{
		AddKeyword(CardKeyword.Retain);
	}
}
