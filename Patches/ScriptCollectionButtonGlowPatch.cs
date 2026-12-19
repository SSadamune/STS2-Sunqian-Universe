using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using Squ.Presentation;
using Squ.Relics;
using Squ.Script;
using STS2RitsuLib.CardPiles.Nodes;

#nullable enable

namespace Squ.Patches;

/// <summary>Follow the actual reactivation availability without changing button input.</summary>
[HarmonyPatch(typeof(NModCardPileButton), nameof(NModCardPileButton._Process))]
internal static class ScriptCollectionButtonGlowPatch
{
	internal const string GlowNodeName = "ScriptCollectionReactivationGlow";
	private const float Padding = .24f;
	private static readonly ScriptEdgeLight Lights = new(GlowShader);

	internal static ShaderMaterial Light(bool moving) => Lights.Material(moving);

	[HarmonyPostfix]
	private static void Postfix(NModCardPileButton __instance, Player? ____player, Control ____icon)
	{
		if (__instance.Definition?.PileType != ScriptSystem.ScriptCollectionPile || ____icon is not TextureRect icon)
			return;

		var glow = icon.GetNodeOrNull<TextureRect>(GlowNodeName);
		if (glow is null)
		{
			glow = new TextureRect
			{
				Name = GlowNodeName,
				Texture = icon.Texture,
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = icon.StretchMode,
				MouseFilter = Control.MouseFilterEnum.Ignore,
				AnchorLeft = -Padding,
				AnchorTop = -Padding,
				AnchorRight = 1f + Padding,
				AnchorBottom = 1f + Padding,
			};
			icon.AddChild(glow);
		}

		glow.Visible = ____player?.GetRelic<BoxLunchRelic>()?.CanReselectFromScriptCollection() == true;
		if (!glow.Visible) return;
		var material = Light(StagePlayback.Effects);
		if (glow.Material != material) glow.Material = material;
	}

	// Two counterbalanced comet heads trace the pile. Only the glint crosses
	// the original icon, so the scroll and the card count stay easy to read.
	private static string GlowShader => System.FormattableString.Invariant($$"""
		shader_type canvas_item;
		render_mode unshaded;
		const float extent = {{1f + 2f * Padding}};
		varying vec4 tint;
		void vertex() { tint = COLOR; }
		{{ScriptEdgeLight.Functions}}
		void fragment() {
			vec2 p = (UV - .5) * extent;
			vec2 uv = p + .5;
			float t = moving ? TIME : 0.;
			float r = length(p);
			float angle = atan(p.y, p.x + .00001);
			float phase = light_phase(t);
			vec2 axis = vec2(cos(phase), sin(phase));
			float radius = .548 + .014 * light_pulse(t);
			float gap = r - radius;
			vec2 delta = p - sign(dot(p, axis)) * axis * radius;

			// A narrow contour anchors the moving arcs to the actual fan of cards.
			float fill = texture(TEXTURE, clamp(uv, vec2(0.), vec2(1.))).a;
			float rim = 0.;
			for (int i = 0; i < 12; i++) {
				float a = float(i) * TAU / 12.;
				vec2 tap = uv + .034 * vec2(cos(a), sin(a));
				rim = max(rim, texture(TEXTURE, clamp(tap, vec2(0.), vec2(1.))).a);
			}

			float sweep = moving ? band(p.x + .52 * p.y + .95 - fract(t * .46) * 3., .125) : 0.;
			COLOR = edge_light(t, angle, gap, delta, rim, fill, sweep) * tint;
		}
		""");
}
