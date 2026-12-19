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
	internal const string GlowName = "ScriptSelectionGlow";
	private static readonly ScriptEdgeLight Selection = new(GlowShader);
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
		var frame = card.GetNode<TextureRect>("%Frame");
		bool active = record.IsMutable && record.ShouldGlowGold;
		frame.Material = active ? ScriptRecordCardInk.SilverPaper : null;
		NCardInlay.Find(card)?.SetScriptFoil(frame, active ? ScriptRecordCardInk.Foil(StagePlayback.Effects) : null);
		SetGlow(frame, IsSelectionHighlighted(card));
	}

	internal static void SetGlow(TextureRect frame, bool selected)
	{
		var glow = frame.GetNodeOrNull<ColorRect>(GlowName);
		if (glow == null && selected)
		{
			glow = new ColorRect
			{
				Name = GlowName,
				MouseFilter = Control.MouseFilterEnum.Ignore,
				ShowBehindParent = true,
			};
			frame.AddChild(glow);
			glow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		}
		if (glow == null) return;
		if (selected) glow.Material = Selection.Material(StagePlayback.Effects);
		glow.Visible = selected;
	}

	// Follow the 300 x 422 sheet at constant speed, including the four turns.
	// The glow sits behind the paper and fades before the translucent art.
	private const string GlowShader = """
		shader_type canvas_item;
		render_mode unshaded;
		const float spread = 32.0;
		const vec2 corner = vec2(130., 191.);
		const float unit = 172.;
		""" + ScriptEdgeLight.Functions + """
		void vertex() {
			VERTEX += (UV * 2.0 - 1.0) * spread;
		}
		void fragment() {
			vec2 p = (UV - .5) * (vec2(300., 422.) + 2. * spread);
			vec2 q = abs(p) - corner;
			float t = moving ? TIME : 0.;
			float radius = 18. + 2. * light_pulse(t);
			float gap = length(max(q, vec2(0.))) + min(max(q.x, q.y), 0.) - radius;

			// Measure clockwise from the right midpoint, then mirror the quadrant.
			float turn = .5 * PI * radius;
			float quarter = corner.y + turn + corner.x;
			float distance_on_edge = min(abs(p.y), corner.y)
				+ radius * atan(max(q.y, 0.), max(q.x, 0.) + .0001) + max(-q.x, 0.);
			float angle = distance_on_edge * (.5 * PI / quarter);
			if (p.x < 0.) angle = PI - angle;
			if (p.y < 0.) angle = -angle;

			// Invert the same path for the star centres so the flares stay upright.
			float along = mod(light_phase(t), PI) * (2. * quarter / PI);
			float s = min(along, 2. * quarter - along);
			float theta = clamp((s - corner.y) / radius, 0., .5 * PI);
			vec2 head = vec2(corner.x - max(s - corner.y - turn, 0.), min(s, corner.y))
				+ radius * vec2(cos(theta), sin(theta));
			if (along > quarter) head.x = -head.x;
			vec2 delta = p - (dot(p, head) > 0. ? head : -head);
			float rim = band(gap + 6., 6.);
			vec4 glow = edge_light(t, angle, gap / unit, delta / unit, rim, 0., 0.);
			glow.a *= smoothstep(-17., -9., gap);
			COLOR = glow * COLOR;
		}
		""";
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
	private static ShaderMaterial? _stillFoil, _movingFoil;
	private static Shader? _foil;
	private static ShaderMaterial? _print;
	private static ShaderMaterial? _caption;
	private static ShaderMaterial? _silverPaper;

	// Neutral stock keeps the kraft colour from turning the blue reflections green.
	internal static ShaderMaterial SilverPaper => _silverPaper ??= new ShaderMaterial
	{
		Shader = new Shader { Code = """
			shader_type canvas_item;
			render_mode unshaded;
			void fragment() {
				float value = dot(COLOR.rgb, vec3(.3, .5, .2));
				COLOR.rgb = vec3(value + .09);
			}
			""" },
	};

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

	internal static ShaderMaterial Foil(bool animated) => animated
		? _movingFoil ??= MakeFoil(true)
		: _stillFoil ??= MakeFoil(false);

	private static ShaderMaterial MakeFoil(bool animated)
	{
		var material = new ShaderMaterial { Shader = _foil ??= new Shader { Code = FoilShader } };
		material.SetShaderParameter("moving", animated);
		return material;
	}

	// The frame supplies only the torn silhouette. Its translucent interior
	// must not punch a second window through the reflection.
	private const string FoilShader = """
		shader_type canvas_item;
		render_mode unshaded;
		uniform bool moving;
		varying vec4 tint;
		void vertex() { tint = COLOR; }

		float grain(vec2 p) {
			vec3 v = fract(p.xyx * vec3(.1031, .1030, .0973));
			v += dot(v, v.yzx + 33.33);
			return fract((v.x + v.y) * v.z);
		}

		void fragment() {
			vec2 p = (UV - .5) * vec2(300.0, 422.0);
			float t = moving ? TIME * (TAU / 6.0) : 0.0;
			float grit = grain(floor(p * .8)) - .5;
			float inset = min(150. - abs(p.x), 211. - abs(p.y));
			float silhouette = mix(texture(TEXTURE, UV).a, 1., smoothstep(21., 28., inset));
			float edge = 1.0 - smoothstep(15., 57., inset);

			// Broad interference colours and a softer, crossing wave of reflected light.
			float slant = dot(p, vec2(.017, .012));
			float bend = .81 * sin(p.y * .018 - t) + .43 * cos(p.x * .024 + t);
			float phase = slant + bend - t + .21 * grit;
			vec3 prism = cos(phase + vec3(.25, 2.35, 4.10));
			float ripple = cos(slant * 1.55 - bend * .6 - 2.0 * t);
			float sweep = smoothstep(.32, 1., ripple + .07 * grit);
			float dust = smoothstep(.43, .50, grit) * sweep;

			vec3 coat = vec3(.57, .57, .66) + .42 * prism;
			coat += .23 * grit + .24 * sweep + .29 * dust;
			float strength = .24 + .34 * edge + .085 * sweep + .13 * dust;
			COLOR = vec4(coat, strength * silhouette) * tint;
		}
		""";
}
