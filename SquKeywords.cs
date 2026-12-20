using MegaCrit.Sts2.Core.Entities.Cards;
using Squ.Interop;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Content;
using STS2RitsuLib.Keywords;

#nullable enable

namespace Squ;

/// <summary>
/// Mod 悬停关键词「剧本」的 id 常量（注册见 SquMod.ModLoaded）。
/// </summary>
public static class SquKeywords
{
	public static IHoverTip CreateSelfHarmHoverTip(DynamicVar amount)
	{
		LocString title = new("card_keywords", "SUNQIAN_UNIVERSE_SELF_HARM.title");
		LocString description = new("card_keywords", "SUNQIAN_UNIVERSE_SELF_HARM.description");
		title.AddObj("SelfHarm", amount);
		description.AddObj("SelfHarm", amount);
		return new HoverTip(title, description);
	}

	public static IHoverTip CreateRighteousnessHoverTip(DynamicVar amount)
	{
		LocString title = new("card_keywords", "SUNQIAN_UNIVERSE_KEYWORD_RIGHTEOUSNESS.dynamicTitle");
		title.Add(amount);
		LocString description = new("card_keywords", "SUNQIAN_UNIVERSE_KEYWORD_RIGHTEOUSNESS.cardHover");
		description.Add(amount);
		return new HoverTip(title, description);
	}

	public static readonly string MaterialReuseId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "material_reuse");
	public static readonly CardKeyword MaterialReuse = MaterialReuseId.GetModCardKeyword();

	public static readonly string ScriptId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "script");

	public static readonly CardKeyword Script = ScriptId.GetModCardKeyword();

	public static readonly string ScriptCollectionId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "script_collection");

	public static readonly CardKeyword ScriptCollection = ScriptCollectionId.GetModCardKeyword();

	public static readonly string DoomKillThresholdId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "doom_kill_threshold");

	public static readonly CardKeyword DoomKillThreshold = DoomKillThresholdId.GetModCardKeyword();

	public static readonly string MultiTargetId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "multi_target");

	public static readonly CardKeyword MultiTarget = MultiTargetId.GetModCardKeyword();

	public static readonly string EnvironmentalId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "environmental");

	public static readonly CardKeyword Environmental = EnvironmentalId.GetModCardKeyword();

	public static readonly string PiercingDamageId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "piercing_damage");

	public static readonly CardKeyword PiercingDamage = PiercingDamageId.GetModCardKeyword();

	public static readonly string ScryId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "scry");

	public static readonly CardKeyword Scry = ScryId.GetModCardKeyword();

	public static readonly string FitId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "fit");

	public static readonly CardKeyword Fit = FitId.GetModCardKeyword();

	public static readonly string CountsAsPlayedId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "counts_as_played");

	public static readonly CardKeyword CountsAsPlayed = CountsAsPlayedId.GetModCardKeyword();

	public static readonly string VariousStrikeCardsId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "various_strike_cards");

	public static readonly CardKeyword VariousStrikeCards = VariousStrikeCardsId.GetModCardKeyword();

	public static readonly string VariousDefendCardsId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "various_defend_cards");

	public static readonly CardKeyword VariousDefendCards = VariousDefendCardsId.GetModCardKeyword();

	public static readonly string CompanionSkillId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "companion_skill");

	public static readonly CardKeyword CompanionSkill = CompanionSkillId.GetModCardKeyword();

	public static readonly string EunuchMessageId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "eunuch_message");

	public static readonly CardKeyword EunuchMessage = EunuchMessageId.GetModCardKeyword();

	public static readonly string WarFeedsWarId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "war_feeds_war");

	public static readonly CardKeyword WarFeedsWar = WarFeedsWarId.GetModCardKeyword();

	public static readonly string ChargeId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "charge");

	public static readonly CardKeyword Charge = ChargeId.GetModCardKeyword();

	public static readonly string FamilyId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "family");

	public static readonly CardKeyword Family = FamilyId.GetModCardKeyword();

	public static readonly string EnthralledId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "enthralled");

	public static readonly CardKeyword Enthralled = EnthralledId.GetModCardKeyword();

	public static readonly string WrapId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "wrap");

	public static readonly CardKeyword Wrap = WrapId.GetModCardKeyword();

	public static readonly string StrongMonsterEncounterId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "strong_monster_encounter");

	public static readonly CardKeyword StrongMonsterEncounter =
		StrongMonsterEncounterId.GetModCardKeyword();

	public static readonly string SlightRevisionId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "slight_revision");

	public static readonly CardKeyword SlightRevision = SlightRevisionId.GetModCardKeyword();

	public static readonly string SupremeGeneralId = ModContentRegistry
		.GetQualifiedKeywordId(SquMod.ModId, "supreme_general");

	public static readonly CardKeyword SupremeGeneral = SupremeGeneralId.GetModCardKeyword();

	public static IHoverTip CreateMaterialReuseHoverTip(string scriptName, string sourceCardTitle)
	{
		LocString description = new("card_keywords", "SUNQIAN_UNIVERSE_KEYWORD_MATERIAL_REUSE.cardHover");
		description.Add("ScriptName", scriptName);
		description.Add("SourceCardName", sourceCardTitle);
		return new HoverTip(ModKeywordRegistry.GetTitle(MaterialReuseId), description, icon: null);
	}

	public static IHoverTip CreateWarFeedsWarHoverTip(CardModel card)
	{
		LocString title = ModKeywordRegistry.GetTitle(WarFeedsWarId);
		LocString description = new("card_keywords", "SUNQIAN_UNIVERSE_KEYWORD_WAR_FEEDS_WAR.cardHover");
		description.Add("CardName", card.Title);
		return new HoverTip(title, description, icon: null);
	}

	public static IHoverTip CreateEunuchMessageHoverTip(CardModel card)
	{
		CardKeyword displayedKeyword = card.Owner?.Creature
			.GetPower<global::Squ.Powers.ScriptEunuchPower>() is not null
			? CardKeyword.Retain
			: CardKeyword.Ethereal;
		HoverTip displayedKeywordTip = (HoverTip)HoverTipFactory.FromKeyword(displayedKeyword);
		LocString description = new(
			"card_keywords",
			"SUNQIAN_UNIVERSE_KEYWORD_EUNUCH_MESSAGE.cardHover");
		description.Add("DisplayedKeyword", displayedKeywordTip.Title ?? string.Empty);

		// 0.113 derives the read-only ID from the title and cardHover localization keys.
		HoverTip result = new(
			ModKeywordRegistry.GetTitle(EunuchMessageId),
			description,
			icon: null);
		return result;
	}

	/// <summary>
	/// <see cref="LocString.Add(string, LocString)"/> 会立刻格式化子串，蓄能效果中的
	/// <c>{IfUpgraded}</c> 会赶在卡面注入升级预览状态之前被算死。用 <see cref="LocString.AddObj"/>
	/// 挂上延迟展开，等父级 <c>IfUpgraded</c> 到位后再格式化，锻造预览才能把差分标绿。
	/// </summary>
	public static void AddNestedLoc(LocString parent, string name, LocString child)
	{
		parent.AddObj(name, new DeferredLocText(parent, child));
	}

	public static LocString FormatChargeCardText(CardModel card, string effectLocKey)
	{
		LocString effect = new("cards", effectLocKey);
		effect.Add("energyPrefix", EnergyIconHelper.GetPrefix(card));
		NewsanguoDrunkenMightEffect.AddOrText(effect);
		effect.Add(new IfUpgradedVar(card.IsUpgraded ? UpgradeDisplay.Upgraded : UpgradeDisplay.Normal));

		LocString wrapper = new("card_keywords", "SUNQIAN_UNIVERSE_KEYWORD_CHARGE.cardDescription");
		wrapper.Add("Title", ModKeywordRegistry.GetTitle(ChargeId));
		AddNestedLoc(wrapper, "Effect", effect);
		return wrapper;
	}

	private sealed class DeferredLocText
	{
		private readonly LocString _parent;
		private readonly LocString _child;

		public DeferredLocText(LocString parent, LocString child)
		{
			_parent = parent;
			_child = child;
		}

		public override string ToString()
		{
			_child.AddVariablesFrom(_parent);
			return _child.GetFormattedText();
		}
	}

	/// <summary>名字/关键词中带有[gold]预见[/gold]的牌。</summary>
	public static bool IsScry(this CardModel card) => card.Keywords.Contains(Scry);

	public static bool HasEunuchMessage(this CardModel card) => card.Keywords.Contains(EunuchMessage);

	public static bool HasEnthralled(this CardModel card) => card.Keywords.Contains(Enthralled);

	public static bool HasFamily(this CardModel card) => card.Keywords.Contains(Family);

	public static bool HasWrap(this CardModel card) => card.Keywords.Contains(Wrap);

	/// <summary>
	/// 手牌中带「卸妆」的牌：当前有剧本时金色高光。
	/// </summary>
	public static bool ShouldGlowForWrap(CardModel card) =>
		card.Pile?.Type == PileType.Hand
		&& card.HasWrap()
		&& card.Owner?.Creature is { } creature
		&& global::Squ.Script.ScriptSystem.HasActiveScript(creature);
}
