using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Audio;
using Squ.Combat;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

/// <summary>
/// 「剧本：鸡脚芝士」：剧本存续期间，基础 <see cref="CardTag.Strike"/> 牌改为随机两名敌人目标，
/// 每次追加 3 点伤害，普通剧本追加一次，升级后追加两次。
/// </summary>
[RegisterPower]
public sealed class ScriptChickenFootCheesePower : ScriptPowerTemplate
{
	private sealed class Data
	{
		public int FollowUpCount = BaseFollowUpCount;
	}

	public override PowerAssetProfile AssetProfile => new(
		IconPath: "res://images/powers/ScriptChickenFootCheesePower.png",
		BigIconPath: "res://images/powers/ScriptChickenFootCheesePowerBig.png");

	public const int RedirectRandomEnemyCount = 2;
	public const int BaseFollowUpDamage = 3;
	public const int BaseFollowUpCount = 1;
	public const int UpgradedFollowUpCount = 2;

	public int FollowUpCount => GetInternalData<Data>().FollowUpCount;

	protected override string SmartDescriptionLocKey =>
		FollowUpCount == UpgradedFollowUpCount
			? base.Id.Entry + ".smartDescriptionUpgraded"
			: base.SmartDescriptionLocKey;

	protected override object InitInternalData() => new Data();

	public static bool ShouldRedirectBasicStrike(CardModel card)
	{
		if (!card.IsMutable || card.Rarity != CardRarity.Basic)
		{
			return false;
		}

		if (card.Owner?.Creature?.GetPower<ScriptChickenFootCheesePower>() is null)
		{
			return false;
		}

		return card.Tags.Contains(CardTag.Strike);
	}

	public static bool ShouldDisplayRedirectedBasicStrike(CardModel card) =>
		ShouldRedirectBasicStrike(card)
		&& card.Pile?.Type is PileType.Hand or PileType.Play;

	public void TriggerForRedirectedStrike()
	{
		Flash();
		SquSfx.PlayRandom(CombatState?.RunState, SquSfx.ChickenFootCheeseScriptEvents);
	}

	protected override Task OnScriptApplied(Creature? applier, CardModel? cardSource)
	{
		GetInternalData<Data>().FollowUpCount = cardSource is { IsUpgraded: true }
			? UpgradedFollowUpCount
			: BaseFollowUpCount;
		SquStrikeRedirectPatches.EnsureApplied();
		if (Owner.Player is { } player)
		{
			ChickenFootCheeseStrikeSystem.EnsureCapabilities(player);
		}
		RefreshOnTable(Owner);
		return Task.CompletedTask;
	}

	public override async Task AfterRemoved(Creature oldOwner)
	{
		await base.AfterRemoved(oldOwner);
		RefreshOnTable(oldOwner);
	}

	private static void RefreshOnTable(Creature owner)
	{
		if (owner.Player?.PlayerCombatState is not { } combatState)
		{
			return;
		}

		foreach (CardModel card in combatState.AllCards.Where(card =>
			card.Rarity == CardRarity.Basic
			&& card.Tags.Contains(CardTag.Strike)
			&& card.Pile?.Type is PileType.Hand or PileType.Play))
		{
			NCard.FindOnTable(card)?.UpdateVisuals(card.Pile!.Type, CardPreviewMode.Normal);
		}
	}
}
