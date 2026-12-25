using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Squ;
using Squ.Cards;
using STS2RitsuLib.Keywords;

#nullable enable

namespace Squ.Patches;

/// <summary>
/// Keeps adjacent automatic keyword declarations on opted-in cards on the same
/// visual row. Native and RitsuLib keywords are grouped according to their
/// normal placement without moving them across the card's rules text.
/// </summary>
[HarmonyPatch]
internal static class RowKeywordsCardPatch
{
	private static MethodBase TargetMethod() =>
		AccessTools.GetDeclaredMethods(typeof(CardModel)).Single(method =>
			method.Name == "GetDescriptionForPile"
			&& method.GetParameters().Length == 3);

	[HarmonyFinalizer]
	private static Exception? Finalizer(
		CardModel __instance,
		ref string __result,
		Exception? __exception)
	{
		if (__exception is not null || string.IsNullOrEmpty(__result))
		{
			return __exception;
		}

		// The preview body already supplies the green Retain line. Suppress the
		// automatic gold line without mutating the card or firing KeywordsChanged.
		if (__instance is LaserSwordAssassination { HighlightRetain: true })
		{
			string marker = GetKeywordMarker(CardKeyword.Retain);
			if (marker.Length > 0)
			{
				__result = string.Join('\n', __result.Split('\n')
					.Where(line => !line.StartsWith(marker, StringComparison.Ordinal)));
			}
			return null;
		}

		if (__instance is not IRowKeywordsCard { MergeKeywordRows: true } row || !__result.Contains('\n'))
		{
			return null;
		}

		List<string> lines = __result.Split('\n').ToList();
		// Cache only within this render: keywords, temporary Retain and language
		// can all change between previews of the same card.
		var keywords = __instance.Keywords;
		HashSet<string> belowRules = GetKeywordMarkers(__instance, keywords, row.KeywordsBelowRules);
		HashSet<string> trailing = GetTrailingKeywordMarkers(keywords);
		MoveKeywordsBelowRules(keywords, lines, belowRules, trailing);
		MergeLeadingKeywords(__instance, keywords, lines);
		MergeTrailingKeywords(__instance, lines, belowRules, trailing);
		__result = string.Join("\n", lines);
		return null;
	}

	private static void MoveKeywordsBelowRules(
		IReadOnlySet<CardKeyword> keywords, List<string> lines, HashSet<string> markers, HashSet<string> trailing)
	{
		if (markers.Count == 0)
		{
			return;
		}

		var moved = new List<string>();
		for (int i = 0; i < lines.Count;)
		{
			if (!StartsWithKeyword(lines[i], markers))
			{
				i++;
				continue;
			}

			moved.Add(lines[i]);
			lines.RemoveAt(i);
		}

		if (moved.Count == 0)
		{
			return;
		}

		// 蓄能整句写在正文里，但仍是后缀块。移下来的关键词接在这一行前面，
		// 这样「保留」位于正文之后、蓄能之前，并与「蓄能」二字同一行。
		int chargeLine = IndexOfChargeLine(keywords, lines);
		int insertAt = chargeLine >= 0
			? chargeLine
			: lines.Count - CountTrailingKeywordLines(lines, trailing);
		lines.InsertRange(insertAt, moved);
		MergeRange(lines, insertAt, moved.Count + (chargeLine >= 0 ? 1 : 0));
	}

	private static int IndexOfChargeLine(IReadOnlySet<CardKeyword> keywords, List<string> lines)
	{
		if (!keywords.Contains(SquKeywords.Charge))
		{
			return -1;
		}

		string marker = GetKeywordMarker(SquKeywords.Charge);
		return marker.Length == 0
			? -1
			: lines.FindIndex(line => line.StartsWith(marker, StringComparison.Ordinal));
	}

	private static void MergeLeadingKeywords(CardModel card, IReadOnlySet<CardKeyword> keywords, List<string> lines)
	{
		HashSet<string> keywordMarkers = GetModKeywordMarkers(
			keywords,
			ModKeywordCardDescriptionPlacement.BeforeCardDescription);

		foreach (CardKeyword keyword in CardKeywordOrder.beforeDescription)
		{
			if (ShouldRenderBeforeDescription(card, keywords, keyword))
			{
				keywordMarkers.Add(GetKeywordMarker(keyword));
			}
		}

		if (card.DynamicVars.ContainsKey(ForgeVar.defaultName)
			&& HoverTipFactory.Static(StaticHoverTip.Forge) is HoverTip forgeTip
			&& !string.IsNullOrEmpty(forgeTip.Title))
		{
			keywordMarkers.Add($"[gold]{forgeTip.Title}[/gold]");
		}

		int count = 0;
		while (count < lines.Count && StartsWithKeyword(lines[count], keywordMarkers))
		{
			count++;
		}

		MergeRange(lines, 0, count);
	}

	private static void MergeTrailingKeywords(
		CardModel card, List<string> lines, HashSet<string> belowRules, HashSet<string> keywordMarkers)
	{
		int count = CountTrailingKeywordLines(lines, keywordMarkers);
		if (count > 0 && count < lines.Count
			&& card is IRowKeywordsCard { MergeTrailingKeywordsWithLastRule: true }
			&& !StartsWithKeyword(lines[^(count + 1)], belowRules))
		{
			count++;
		}
		MergeRange(lines, lines.Count - count, count);
	}

	private static int CountTrailingKeywordLines(
		List<string> lines,
		HashSet<string> keywordMarkers)
	{
		int count = 0;
		while (count < lines.Count && StartsWithKeyword(lines[^(count + 1)], keywordMarkers))
		{
			count++;
		}

		return count;
	}

	private static HashSet<string> GetTrailingKeywordMarkers(IReadOnlySet<CardKeyword> keywords)
	{
		HashSet<string> keywordMarkers = GetModKeywordMarkers(
			keywords,
			ModKeywordCardDescriptionPlacement.AfterCardDescription);
		foreach (CardKeyword keyword in CardKeywordOrder.afterDescription.Where(keywords.Contains))
		{
			keywordMarkers.Add(GetKeywordMarker(keyword));
		}

		return keywordMarkers;
	}

	private static HashSet<string> GetKeywordMarkers(
		CardModel card, IReadOnlySet<CardKeyword> active, IEnumerable<CardKeyword> keywords)
	{
		var markers = new HashSet<string>(StringComparer.Ordinal);
		foreach (CardKeyword keyword in keywords)
		{
			if (!active.Contains(keyword) && !ShouldRenderBeforeDescription(card, active, keyword))
			{
				continue;
			}

			string marker = GetKeywordMarker(keyword);
			if (marker.Length > 0)
			{
				markers.Add(marker);
			}
		}

		return markers;
	}

	private static HashSet<string> GetModKeywordMarkers(
		IReadOnlySet<CardKeyword> keywords,
		ModKeywordCardDescriptionPlacement placement)
	{
		var markers = new HashSet<string>(StringComparer.Ordinal);
		foreach (CardKeyword keyword in keywords)
		{
			if (ModKeywordRegistry.TryGetByCardKeyword(keyword, out ModKeywordDefinition definition)
				&& definition.CardDescriptionPlacement == placement)
			{
				markers.Add(GetKeywordMarker(keyword));
			}
		}

		return markers;
	}

	private static bool ShouldRenderBeforeDescription(CardModel card, IReadOnlySet<CardKeyword> keywords, CardKeyword keyword) =>
		keyword switch
		{
			CardKeyword.Sly => card.IsSlyThisTurn,
			CardKeyword.Retain => card.ShouldRetainThisTurn,
			_ => keywords.Contains(keyword),
		};

	private static string GetKeywordMarker(CardKeyword keyword)
	{
		if (ModKeywordRegistry.TryGetByCardKeyword(keyword, out _))
		{
			return $"[gold]{ModKeywordRegistry.GetTitle(keyword).GetFormattedText()}[/gold]";
		}

		IHoverTip hoverTip = HoverTipFactory.FromKeyword(keyword);
		return hoverTip is HoverTip keywordTip
			? $"[gold]{keywordTip.Title}[/gold]"
			: string.Empty;
	}

	private static bool StartsWithKeyword(string line, HashSet<string> keywordMarkers) =>
		keywordMarkers.Any(marker =>
			marker.Length > 0 && line.StartsWith(marker, StringComparison.Ordinal));

	private static void MergeRange(List<string> lines, int start, int count)
	{
		if (count <= 1)
		{
			return;
		}

		string merged = string.Join("", lines.Skip(start).Take(count));
		lines.RemoveRange(start, count);
		lines.Insert(start, merged);
	}
}
