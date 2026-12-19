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
	private static Shader? _shader;
	private static ShaderMaterial? _still, _moving;

	internal static ShaderMaterial Light(bool moving) => moving
		? _moving ??= MakeLight(true)
		: _still ??= MakeLight(false);

	private static ShaderMaterial MakeLight(bool moving)
	{
		var material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = GlowShader } };
		material.SetShaderParameter("moving", moving);
		material.SetShaderParameter("extent", 1f + 2f * Padding);
		return material;
	}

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
	private const string GlowShader = """
		shader_type canvas_item;
		render_mode unshaded;
		uniform bool moving;
		uniform float extent;
		varying vec4 tint;
		void vertex() { tint = COLOR; }
		float band(float d, float width) {
			return 1. - smoothstep(0., width, abs(d));
		}
		void fragment() {
			vec2 p = (UV - .5) * extent;
			vec2 uv = p + .5;
			float t = moving ? TIME : 0.;
			float pulse = .5 + .5 * sin(t * 3.6);
			float r = length(p);
			float angle = atan(p.y, p.x + .00001);
			float phase = t * 2.35 - .72;
			vec2 axis = vec2(cos(phase), sin(phase));
			float radius = .548 + .014 * pulse;
			float gap = r - radius;
			float trail = fract((phase - angle) / PI);
			float arc = 1. - smoothstep(.02, .79, trail) + smoothstep(.96, 1., trail);
			float trace = band(gap, .022) * arc;
			float echo = band(gap - .054, .011) * band(trail - .28, .20);
			vec2 delta = p - sign(dot(p, axis)) * axis * radius;
			float flare = band(length(delta), .063);
			flare += band(delta.x, .012) * band(delta.y, .142);
			flare += band(delta.y, .012) * band(delta.x, .115);

			// A narrow contour anchors the moving arcs to the actual fan of cards.
			float fill = texture(TEXTURE, clamp(uv, vec2(0.), vec2(1.))).a;
			float rim = 0.;
			for (int i = 0; i < 12; i++) {
				float a = float(i) * TAU / 12.;
				vec2 tap = uv + .034 * vec2(cos(a), sin(a));
				rim = max(rim, texture(TEXTURE, clamp(tap, vec2(0.), vec2(1.))).a);
			}

			vec3 neon = mix(vec3(.62, .21, 1.), vec3(.03, .97, 1.),
				.5 + .5 * cos(angle - phase + .45));
			float aura = band(gap + .046, .195) * (.32 + .17 * pulse + .28 * pow(.5 + .5 * cos(TAU * (trail - .12)), 2.));
			float core = trace + .76 * echo + .46 * rim + flare;
			float outside = (1. - fill) * (aura + .48 * rim + trace + echo + flare);
			float sweep = moving ? band(p.x + .52 * p.y + .95 - fract(t * .46) * 3., .125) : 0.;
			float shine = .56 * sweep * fill;
			vec3 color = mix(neon, vec3(.94, 1., 1.), clamp(.76 * core + .85 * sweep, 0., 1.));
			COLOR = vec4(color, clamp(outside + shine, 0., 1.)) * tint;
		}
		""";
}
