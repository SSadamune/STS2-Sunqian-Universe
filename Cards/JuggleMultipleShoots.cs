using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using Squ;
using Squ.Character;
using Squ.Combat;
using Squ.Script;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "juggle_multiple_shoots")]
public sealed class JuggleMultipleShoots : ModCardTemplate
{
	// The original character may be absent. Warm only the cross-pool icons
	// that stalled first use, without enumerating every possible discovery.
	protected override IEnumerable<string> ExtraRunAssetPaths =>
	[
		.. base.ExtraRunAssetPaths,
		ModelDb.Power<UnmovablePower>().ResolvedBigIconPath,
		ModelDb.Power<TankPower>().ResolvedBigIconPath,
		ModelDb.Power<GuardedPower>().ResolvedBigIconPath,
	];

	public const int ChoiceCount = 3;

	/// <summary>
	/// 对龙套演员几乎无用的他角能力（辉星/锻造/君王之剑/小刀/奥斯提/魂/充能球/中毒增幅等）。
	/// 明确保留：环绕轨道、熔炉、无尽刀刃、刀扇、雷暴、旋转工艺、暴涨。
	/// </summary>
	private static readonly HashSet<Type> ExcludedOtherCharacterPowers =
	[
		// 辉星
		typeof(ChildOfTheStars),
		typeof(BlackHole),
		typeof(Genesis),
		// 锻造（保留熔炉）
		typeof(SeekingEdge),
		typeof(HammerTime),
		// 君王之剑
		typeof(Parry),
		typeof(SwordSage),
		// 小刀（保留无尽刀刃、刀扇）
		typeof(Accuracy),
		typeof(PhantomBlades),
		// 奥斯提
		typeof(Calcify),
		typeof(NecroMastery),
		typeof(SentryMode),
		// 魂牌
		typeof(DevourLife),
		typeof(Haunt),
		typeof(Soulbound),
		// 充能球 / 专注（保留雷暴、旋转工艺、暴涨）
		typeof(Hailstorm),
		typeof(Coolant),
		typeof(Loop),
		typeof(Capacitor),
		typeof(Defragment),
		typeof(Thunder),
		typeof(ConsumingShadow),
		// 中毒增幅（自身不施加中毒）
		typeof(Accelerant),
		typeof(Outbreak),
		// 愚者：箭矢、瞄准、扎穿与松脱
		typeof(Archery),
		typeof(CoveringFire),
		typeof(ExplosiveArrows),
		typeof(Honing),
		typeof(Quiver),
		typeof(SerratedArrows),
		typeof(Yah),
		// 愚者：需要其他牌提供旋律
		typeof(LostLute),
		typeof(Lullaby),
		typeof(Motif),
		typeof(SongPath),
		typeof(Tune),
		typeof(ViolentChord),
		// 愚者：依赖悲伤且自身不生成（保留倦怠）
		typeof(AllIsWell),
		typeof(Ecstasy),
	];

	private static readonly LocString SelectionPrompt =
		new("cards", "SUNQIAN_UNIVERSE_CARD_JUGGLE_MULTIPLE_SHOOTS.selectionScreenPrompt");

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		SquKeywords.Wrap,
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/JuggleMultipleShoots.png");

	private IHoverTip CreateAnnotationHoverTip()
	{
		LocString description = new("cards", "SUNQIAN_UNIVERSE_CARD_JUGGLE_MULTIPLE_SHOOTS.annotation");
		description.Add("energyPrefix", EnergyIconHelper.GetPrefix(this));
		return new HoverTip(SquCommonL10n.AnnotationTitle(), description);
	}

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.ForEnergy(this),
		CreateAnnotationHoverTip(),
		HoverTipFactory.FromKeyword(SquKeywords.Script),
	];

	public JuggleMultipleShoots()
		: base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
	{
	}

	protected override bool ShouldGlowGoldInternal =>
		SquKeywords.ShouldGlowForWrap(this);

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		bool wrap = await ScriptSystem.TryConsumeWrapAsync(choiceContext, Owner.Creature);

		int remainingEnergy = Owner.PlayerCombatState?.Energy ?? 0;
		int energyBudget = remainingEnergy + (wrap ? 1 : 0);
		List<CardModel> choices = BuildPowerChoices(energyBudget);
		if (choices.Count == 0)
		{
			return;
		}

		if (IsUpgraded)
		{
			foreach (CardModel choice in choices)
			{
				choice.UpgradeInternal();
				choice.FinalizeUpgradeInternal();
			}
		}

		if (wrap)
		{
			foreach (CardModel choice in choices)
			{
				ReduceCostThisCombat(choice);
			}
		}

		CardModel? selected = await CardSelectCmd.FromChooseACardScreen(
			choiceContext,
			choices,
			Owner,
			canSkip: true);

		if (selected is not null)
		{
			await CardPileCmd.AddGeneratedCardToCombat(selected, PileType.Hand, Owner);
		}
	}

	private static void ReduceCostThisCombat(CardModel card)
	{
		if (card.EnergyCost.CostsX)
		{
			return;
		}

		card.EnergyCost.AddThisCombat(-1);
		card.InvokeEnergyCostChanged();
	}

	private List<CardModel> BuildPowerChoices(int remainingEnergy)
	{
		List<CardModel> pool = GetOtherCharacterPowersAtMostCost(ClampUpperBound(remainingEnergy)).ToList();
		if (pool.Count == 0)
		{
			return [];
		}

		Rng rng = Owner.RunState.Rng.CombatCardGeneration;
		List<CardModel> canonicalChoices = BuildSlottedCanonicalChoices(pool, remainingEnergy, rng);
		return CreateCombatCopies(canonicalChoices);
	}

	private List<CardModel> BuildSlottedCanonicalChoices(
		List<CardModel> pool,
		int remainingEnergy,
		Rng rng)
	{
		var picked = new List<CardModel>();

		for (int slot = 0; slot < ChoiceCount; slot++)
		{
			(int lower, int upper) = GetSlotCostBounds(slot, remainingEnergy);
			TryPickInto(
				pool,
				picked,
				card =>
				{
					int cost = GetCanonicalEnergyCost(card);
					return cost >= lower && cost <= upper;
				},
				rng);
		}

		while (picked.Count < ChoiceCount)
		{
			List<CardModel> remaining = pool.Where(card => !ContainsCanonical(picked, card)).ToList();
			if (remaining.Count == 0)
			{
				break;
			}

			CardModel? filler = rng.NextItem(remaining);
			if (filler is not null)
			{
				picked.Add(filler);
			}
		}

		return picked.Take(ChoiceCount).ToList();
	}

	private static (int Lower, int Upper) GetSlotCostBounds(int slotIndex, int remainingEnergy)
	{
		int lower = slotIndex switch
		{
			0 => Math.Min(remainingEnergy, 3),
			1 => Math.Min(remainingEnergy - 1, 2),
			2 => 0,
			_ => throw new ArgumentOutOfRangeException(nameof(slotIndex)),
		};

		return (lower, ClampUpperBound(remainingEnergy));
	}

	private static int ClampUpperBound(int rawUpper) =>
		rawUpper <= 0 ? 1 : rawUpper;

	private List<CardModel> CreateCombatCopies(IEnumerable<CardModel> canonicalCards)
	{
		ICombatState? combatState = Owner.Creature.CombatState;
		if (combatState == null)
		{
			return [];
		}

		return canonicalCards
			.Select(card => combatState.CreateCard(card, Owner))
			.ToList();
	}

	private static void TryPickInto(
		List<CardModel> pool,
		List<CardModel> picked,
		Func<CardModel, bool> predicate,
		Rng rng)
	{
		if (picked.Count >= ChoiceCount)
		{
			return;
		}

		List<CardModel> matches = pool
			.Where(card => predicate(card) && !ContainsCanonical(picked, card))
			.ToList();
		if (matches.Count == 0)
		{
			return;
		}

		CardModel? pick = rng.NextItem(matches);
		if (pick is not null)
		{
			picked.Add(pick);
		}
	}

	private static bool ContainsCanonical(IReadOnlyList<CardModel> picked, CardModel candidate) =>
		picked.Any(card => card.Id == candidate.Id);

	private IEnumerable<CardModel> GetOtherCharacterPowersAtMostCost(int maxCost)
	{
		IEnumerable<CardModel> cards = CharacterCardPoolMembership.GetUnlockedCards(
			Owner,
			CharacterCardPoolMembership.GetOtherCharacterPools(Owner));
		return CardFactory.FilterForCombat(cards)
			.Where(card => IsEligiblePower(card, maxCost));
	}

	internal static bool IsEligiblePower(CardModel card, int maxCost) =>
		card.Type == CardType.Power
		&& !card.EnergyCost.CostsX
		// 龙套演员没有常规辉星来源；能量预算也不包含辉星费用。
		&& !card.HasStarCostX
		&& card.CanonicalStarCost <= 0
		&& GetCanonicalEnergyCost(card) <= maxCost
		&& !SquCardTags.IsCharacterMechanicBound(card)
		&& !ExcludedOtherCharacterPowers.Contains(card.GetType());

	private static int GetCanonicalEnergyCost(CardModel card) => card.EnergyCost.Canonical;
}
