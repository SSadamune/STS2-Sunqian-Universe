using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.addons.mega_text;
using Squ.Cards;
using Squ.Presentation;
using STS2RitsuLib.Keywords;

#nullable enable

namespace Squ.Patches;

internal static class ScriptRecordCardHighlight
{
	private static readonly FieldInfo? HighlightedCardsField =
		AccessTools.Field(typeof(NCardGrid), "_highlightedCards");

	internal static bool IsSelectionHighlighted(NCard card)
	{
		CardModel? shown = card.Model;
		NGridCardHolder? holder = null;
		for (Node? current = card.GetParent(); current != null; current = current.GetParent())
		{
			holder ??= current as NGridCardHolder;
			if (current is not NCardGrid grid)
			{
				continue;
			}

			if (HighlightedCardsField?.GetValue(grid) is not List<CardModel> selected)
			{
				return false;
			}

			if (shown is not null && selected.Contains(shown))
			{
				return true;
			}

			return holder?.CardModel is CardModel source && selected.Contains(source);
		}

		return false;
	}

	internal static void Refresh(NCard? card)
	{
		if (card?.Model is not ScriptRecordCardTemplate record || !card.IsNodeReady()) return;
		card.GetNode<TextureRect>("%Frame").Material = ScriptRecordCardInk.Wash(
			record.IsMutable && record.ShouldGlowGold, IsSelectionHighlighted(card));
	}
}

// Reassignment can replace a displayed card with its upgraded preview.
// Read selection from the original holder in that case.
[HarmonyPatch(typeof(NCardGrid), "AssignCardsToRow")]
internal static class ScriptRecordCardGridRowHighlightPatch
{
	[HarmonyPostfix]
	private static void Postfix(List<NGridCardHolder> row)
	{
		foreach (var holder in row)
			ScriptRecordCardHighlight.Refresh(holder.CardNode);
	}
}

[HarmonyPatch]
internal static class ScriptRecordCardGridHighlightPatch
{
	[HarmonyTargetMethods]
	private static IEnumerable<MethodBase> TargetMethods()
	{
		yield return AccessTools.Method(typeof(NCardGrid), nameof(NCardGrid.HighlightCard));
		yield return AccessTools.Method(typeof(NCardGrid), nameof(NCardGrid.UnhighlightCard));
	}

	[HarmonyPostfix]
	private static void Postfix(NCardGrid __instance, CardModel card)
	{
		if (card is ScriptRecordCardTemplate)
			ScriptRecordCardHighlight.Refresh(__instance.GetCardNode(card));
	}
}

/// <summary>履历牌在规则层仍按技能处理，但在卡面上显示自有类别“剧本”。</summary>
[HarmonyPatch(typeof(NCard), "UpdateTypePlaque")]
internal static class ScriptRecordCardVisualPatch
{
	internal static bool UsesScriptTypePlaque(CardModel? model) =>
		model is ScriptRecordCardTemplate;

	[HarmonyPostfix]
	private static void Postfix(NCard __instance)
	{
		if (!UsesScriptTypePlaque(__instance.Model))
		{
			return;
		}

		MegaLabel typeLabel = __instance.GetNode<MegaLabel>("%TypeLabel");
		typeLabel.SetTextAutoSize(
			ModKeywordRegistry.GetTitle(SquKeywords.ScriptId).GetFormattedText());
	}
}

/// <summary>履历牌只作为剧本集的标记卡，不显示任何能量费用元素。</summary>
[HarmonyPatch(typeof(NCard), "UpdateEnergyCostVisuals")]
internal static class ScriptRecordCardEnergyVisualPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCard __instance)
	{
		bool isScriptRecord = __instance.Model is ScriptRecordCardTemplate;
		__instance.GetNode<MegaLabel>("%EnergyLabel").Visible = !isScriptRecord;
		if (!isScriptRecord)
		{
			return;
		}

		__instance.GetNode<TextureRect>("%EnergyIcon").Visible = false;
		__instance.GetNode<TextureRect>("%UnplayableEnergyIcon").Visible = false;
	}
}

// Ink is printed into the paper. Each state has a shared, immutable material,
// so selecting one page never changes another copy of the same record.
internal static class ScriptRecordCardInk
{
	private static readonly ShaderMaterial?[] Washes = new ShaderMaterial[8];
	private static Shader? _wash;
	private static ShaderMaterial? _print;
	private static ShaderMaterial? _caption;

	internal static ShaderMaterial Print => _print ??= MakePrint(false);
	internal static ShaderMaterial Caption => _caption ??= MakePrint(true);

	private static ShaderMaterial MakePrint(bool caption)
	{
		var ink = new ShaderMaterial { Shader = new Shader { Code = PrintShader } };
		ink.SetShaderParameter("caption", caption);
		return ink;
	}

	// Preserve the game's text, inline icons and dynamic color changes.
	// Only tint the glyphs. Remove the dark stock's outline and drop shadow.
	private const string PrintShader = """
		shader_type canvas_item;
		render_mode unshaded;
		uniform bool caption = false;
		varying vec3 dye;
		void vertex() { dye = COLOR.rgb; }
		void fragment() {
			// The energy cup is an untinted inline image. One local ink stroke
			// surrounds its transparent silhouette even when the grid is scaled.
			vec2 dx = dFdx(UV);
			vec2 dy = dFdy(UV);
			if (caption) {
				COLOR.rgb = vec3(.49, .12, .055);
			} else if (max(dye.r, max(dye.g, dye.b)) < .46) {
				COLOR.a = 0.0;
			} else if (dye.g > dye.r * 1.12) {
				COLOR.rgb = vec3(.035, .29, .19);
			} else if (dye.r > dye.b * 1.5) {
				COLOR.rgb = vec3(.57, .105, .026);
			} else if (dye.b > dye.r * 1.15) {
				COLOR.rgb = vec3(.06, .22, .36);
			} else if (min(dye.r, min(dye.g, dye.b)) < .997) {
				COLOR.rgb = vec3(.145, .072, .038);
			} else {
				float rim = 0.;
				for (int i = 0; i < 8; i++) {
					float angle = float(i) * .78539816;
					vec2 tap = UV + 1.45 * (cos(angle) * dx + sin(angle) * dy);
					rim = max(rim, texture(TEXTURE, tap).a);
				}
				COLOR.rgb = mix(vec3(.17,.063,.026), COLOR.rgb, COLOR.a);
				COLOR.a = max(COLOR.a, rim);
			}
		}
		""";

	internal static ShaderMaterial? Wash(bool active, bool selected)
	{
		if (!active && !selected) return null;
		bool animated = StagePlayback.Effects;
		int key = (active ? 1 : 0) | (selected ? 2 : 0) | (animated ? 4 : 0);
		if (Washes[key] is { } cached) return cached;
		var material = new ShaderMaterial { Shader = _wash ??= new Shader { Code = WashShader } };
		material.SetShaderParameter("activated", active);
		material.SetShaderParameter("selected", selected);
		material.SetShaderParameter("moving", animated);
		return Washes[key] = material;
	}

	// Normal alpha blending keeps the original torn silhouette and fibres.
	// Warm pigment soaks inward, while selection stains only the deckle.
	private const string WashShader = """
		shader_type canvas_item;
		render_mode unshaded;
		uniform bool activated;
		uniform bool selected;
		uniform bool moving;
		void fragment() {
			vec2 p = (UV - .5) * vec2(300.0, 422.0);
			vec2 margin = vec2(142., 201.) - abs(p);
			float d = min(margin.x, margin.y);
			float grain = dot(COLOR.rgb, vec3(.3,.5,.2)) - .61;
			float pulse = moving ? sin(TIME * 2.2 + p.y * .014 + p.x * .01) : 0.0;
			float feather = d + grain * 13. + 1.5 * sin(.11*p.y + .07*p.x);
			if (activated) {
				float blot = 1.0 - smoothstep(21.0, 46.0 + pulse*4., feather);
				vec3 terra = vec3(.87,.255,.055) + grain * .79;
				vec3 honey = vec3(1.,.72,.26) + grain * .64;
				COLOR.rgb = mix(COLOR.rgb, mix(honey, terra, smoothstep(4.,16.,d)),
					blot * (.83 + .055 * pulse));
			}
			if (selected) {
				float blot = 1.0 - smoothstep(15., 26. + pulse*2., feather);
				vec3 indigo = vec3(.04,.34,.37) + grain * .56;
				vec3 celadon = vec3(.55,.93,.85) + grain * .55;
				COLOR.rgb = mix(COLOR.rgb, mix(celadon, indigo, smoothstep(1.,9.,d)), blot);
			}
		}
		""";
}
