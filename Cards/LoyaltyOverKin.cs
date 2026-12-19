using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Audio;
using Squ.Character;
using Squ.Combat;
using Squ.Presentation;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

/// <summary>
/// 大义灭亲：消耗抽牌堆中稀有度最高的两张牌；每消耗一张获得力量并追加伤害。
/// </summary>
[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "loyalty_over_kin")]
public sealed class LoyaltyOverKin : ModCardTemplate
{
	public const int DamageAmount = 7;

	public const int BaseStrength = 2;

	public const int UpgradedStrength = 3;

	public const int ExhaustCount = 2;


	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new DamageVar(DamageAmount, ValueProp.Move),
		new PowerVar<StrengthPower>(BaseStrength),
	];

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		CardKeyword.Ethereal,
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips
	{
		get
		{
			List<IHoverTip> tips =
			[
				HoverTipFactory.FromPower<StrengthPower>(),
			];
			bool inCombat = TryGetDescriptionPreviewTargets(out List<CardModel> previewTargets);
			tips.Add(CreateTargetCardsHoverTip(previewTargets, inCombat));
			for (int index = 0; index < previewTargets.Count; index++)
			{
				tips.Add(new TargetCardHoverTip(previewTargets[index], index));
			}

			return tips;
		}
	}

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/LoyaltyOverKin.png");

	public LoyaltyOverKin()
		: base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));

		SquSfx.Play(SquSfx.LoyaltyOverKinEvent);
		List<CardModel> selected = SelectTargets();

		Creature target = cardPlay.Target;
		decimal strengthAmount = DynamicVars[nameof(StrengthPower)].BaseValue;
		SquVigorSnapshot.AttackSequence vigorSequence = SquVigorSnapshot.BeginAttackSequence(Owner.Creature, this);

		AttackCommand Strike(decimal damage) =>
			DamageCmd.Attack(damage)
				.FromCard(this, cardPlay)
				.Targeting(target)
				.WithHitFx("vfx/vfx_bloody_impact")
				.BeforeDamage(() =>
				{
					VfxCmd.PlayOnCreatureCenter(target, "vfx/vfx_flying_slash");
					return Task.CompletedTask;
				});

		Gesture move = SpearPose.For(this);
		await Strike(vigorSequence.ResolveNextAttackDamage()).Execute(choiceContext);

		foreach (CardModel card in selected)
		{
			// 打出时已选定，其他效果可能在消耗之前将它移到手牌或弃牌堆。
			if (card.Pile?.Type is not (PileType.Draw or PileType.Hand or PileType.Discard))
			{
				continue;
			}

			await CardCmd.Exhaust(choiceContext, card);

			await PowerCmd.Apply<StrengthPower>(
				choiceContext,
				Owner.Creature,
				strengthAmount,
				Owner.Creature,
				this);

			if (target.IsAlive)
			{
				move = SpearPose.NextAttack(move, this);
				await Strike(vigorSequence.ResolveNextAttackDamage())
					.WithFollowUpMotion(cardPlay, move)
					.Execute(choiceContext);
			}
		}
	}

	protected override void OnUpgrade()
	{
		DynamicVars[nameof(StrengthPower)].UpgradeValueBy(UpgradedStrength - BaseStrength);
	}

	private IHoverTip CreateTargetCardsHoverTip(IReadOnlyList<CardModel> previewTargets, bool inCombat)
	{
		LocString priority = new("cards", Id.Entry + ".exhaustPriority");
		if (!inCombat)
		{
			return new HoverTip(SquCommonL10n.AnnotationTitle(), priority);
		}

		string entrySuffix = previewTargets.Count switch
		{
			0 => ".targetCardsNone",
			1 => ".targetCardsInsufficient",
			_ => ".targetCards",
		};
		LocString description = new("cards", Id.Entry + entrySuffix);
		SquKeywords.AddNestedLoc(description, "Priority", priority);
		if (previewTargets.Count > 0)
		{
			description.Add("Cards", FormatCardList(previewTargets));
		}

		return new HoverTip(SquCommonL10n.AnnotationTitle(), description);
	}

	private bool TryGetDescriptionPreviewTargets(out List<CardModel> previewTargets)
	{
		// 图鉴规范卡不可变，访问 Owner 会 AssertMutable；仅战斗中的可变实例才预览消耗目标。
		if (!IsMutable || RunState is null || !CombatManager.Instance.IsInProgress || Owner?.PlayerCombatState == null)
		{
			previewTargets = [];
			return false;
		}

		previewTargets = SelectTargets();
		return true;
	}

	private List<CardModel> SelectTargets() =>
		PileType.Draw.GetPile(Owner).Cards
			.OrderByDescending(card => GetExhaustPriority(card.Rarity))
			.Take(ExhaustCount)
			.ToList();

	private static int GetExhaustPriority(CardRarity rarity) => rarity switch
	{
		CardRarity.Quest => 6,
		CardRarity.Ancient => 5,
		CardRarity.Rare => 4,
		CardRarity.Event => 3,
		CardRarity.Uncommon => 2,
		CardRarity.Common => 1,
		_ => 0,
	};

	private string FormatCardList(IReadOnlyList<CardModel> cards)
	{
		string separator = new LocString("cards", Id.Entry + ".cardSeparator").GetFormattedText()
			?? ", ";
		return string.Join(separator, cards.Select(card => $"[gold]{card.Title}[/gold]"));
	}

	/// <summary>
	/// 只展示将被消耗的卡面。编号按本次预览序号区分，避免同名牌被去重；
	/// 不附带这些牌自己的悬停说明。
	/// </summary>
	private sealed class TargetCardHoverTip : CardHoverTip, IHoverTip
	{
		private readonly string _id;

		public TargetCardHoverTip(CardModel card, int index)
			: base(card)
		{
			_id = $"{card.Id.Entry}:{index}";
		}

		string IHoverTip.Id => _id;
	}
}
