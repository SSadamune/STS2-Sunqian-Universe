#nullable enable
using Godot;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using Squ.Settings;

namespace Squ.Presentation;

/// <summary>
/// Run the continuous foil on the GPU. Only a brief sweep needs per-frame updates.
/// A separate layer leaves the game's portrait shader, unseen-card blur and text intact.
/// </summary>
internal partial class NCardFoil : Node2D
{
	private const string Code = """
		shader_type canvas_item;
		render_mode unshaded, blend_add;
		uniform vec4 ink : source_color;
		uniform bool forged;
		uniform float paper_radius;
		uniform float ink_rank = 0.0;
		uniform bool prisoner;
		uniform float motif;
		uniform float seed;
		uniform float power;
		uniform float ready;
		uniform float charge;
		uniform float warning;
		uniform float sweep = 1.0;
		varying vec2 pos;

		void vertex() { pos = VERTEX; }

		float streak(float d, float width) {
			return 1.0 - smoothstep(0.0, width, abs(d));
		}

		// Reflect mostly on the illustration and the rim, leaving the text and landscape quiet.
		vec4 ink_foil(vec2 p, float t, float bevel, float path, float star) {
			float rim = streak(bevel - .9, 2.1) + .28 * streak(bevel, 8.0);
			float shine = rim * (.055 + .035 * sin(t * 1.8 - path * 5.0));
			vec3 tint = prisoner ? vec3(1.0, .49, .43) : vec3(.82, .70, 1.0);
			if (ink_rank >= 2.0) {
				tint = vec3(.89, .94, 1.0);
				float paper = 1.0 - smoothstep(.40, .48, p.y);
				float d = p.x + .54 * p.y - mix(-.36, 2.02, fract(t / 5.0));
				float band = .16 * streak(d, .22);
				if (ink_rank >= 3.0) {
					tint = vec3(.44, 1.0, .91);
					band += .14 * streak(d - .14, .024);
					shine += rim * .42 * streak(path - mix(-.2, 1.2, fract(t / 3.8)), .20);
				}
				if (ink_rank >= 4.0) {
					tint = vec3(1.0, .76, .35);
					band += .14 * streak(d + .30, .12) + .09 * streak(d + .39, .016);
					shine += .40 * star * paper * streak(d + .24, .52);
					tint = mix(tint, vec3(1.0, .96, .76), .64 * streak(d - .14, .04));
				}
				shine += band * (.05 + .95 * paper + rim);
			}
			return vec4(tint, shine * (.68 + .64 * power));
		}

		""" + NArmourFrame.Stock + """
		void fragment() {
			// Distance inside the rounded card stock.
			float x = abs(pos.x);
			vec2 extent = ink_rank > 0.0 ? vec2(150.0, 211.0) : vec2(147.0, 209.0);
			float radius = paper_radius > 0.0 ? paper_radius : 20.0;
			vec2 q = abs(pos) - extent + radius;
			float bevel = radius - length(max(q, vec2(0.0))) - min(max(q.x, q.y), 0.0);
			if (forged) bevel = stock(pos);
			float mask = smoothstep(.0, ink_rank > 0.0 ? .9 : 2.0, bevel);

			// All reflections use one continuous coordinate field on the card face.
			float metal = 1.0 - smoothstep(7.0, 26.0, bevel);
			vec2 p = pos / vec2(300.0, 422.0) + .5;
			float t = TIME + seed;
			float pulse = sin(sweep * 3.14159);
			float energy = power + pulse * .35;
			vec3 color = mix(ink.rgb, vec3(1.0, .19, .1), warning);
			float breathe = .5 + .5 * sin(t * 3.3);
			float glimmer = sin(p.x * 12.0 + p.y * 18.0 + t * 2.1);
			float light = .038 + .026 * glimmer;
			float tide = .5 + .5 * sin(p.x * 8.0 + p.y * 4.0 - t * 4.2);
			light += ready * (.025 + .06 * tide + .035 * breathe);
			light += warning * metal * (.16 + .38 * breathe);
			// A narrow white leading edge followed by the wider tinted reflection.
			float slant = .5 + pos.x / 300.0 + (pos.y + 210.0) / 540.0;
			float d = slant - mix(-.28, 2.06, sweep);
			float gleam = pulse * (.32 * streak(d, .17) + .41 * streak(d - .08, .013));
			float idle = slant + .36 - fract(t * (.147 + .17 * ready)) * 6.0;
			gleam += .23 * streak(idle, .19) + .11 * streak(idle - .15, .016);
			light += gleam * .57;

			// Split at the crown, follow both edges, then meet at the bottom.
			float path = (pos.y + 210.0 + (150.0 - x) * clamp(pos.y / 145.0, -1.0, 1.0) + 150.0) / 720.0;
			float drift = fract(t * (.19 + ready * .23));
			float chase = streak(path - mix(-.22, 1.22, drift), .21);
			chase += pulse * streak(path - mix(-.12, 1.12, sweep), .27);
			float lip = streak(bevel - 3.0, 2.2) + .46 * streak(bevel - 9.0, 8.0);
			light += lip * (.09 + .68 * chase + ready * (.21 + .16 * breathe));
			light += metal * (.14 * chase + ready * (.07 + .14 * tide));

			// Tiny flecks rise on different paths without particle nodes or gameplay RNG.
			vec2 cell = vec2(p.x * 10.0, p.y * 10.0 + t * .78);
			float k = fract(dot(floor(cell), vec2(.618034, .414214)) + seed);
			vec2 dist = fract(cell) - vec2(.21 + .58 * k, .48 + .14 * sin(t + k * 31.0));
			dist.x += .09 * sin(t * 1.7 + k * 39.0);
			float star = streak(length(dist * vec2(1.0, 1.32)), .125);
			star += streak(dist.x, .026) * streak(dist.y, .28);
			star += streak(dist.y, .018) * streak(dist.x, .32);
			star *= smoothstep(.45, .9, k) * (.55 + .45 * sin(4.0 * t + k * 120.0));
			light += .52 * star;

			if (motif == 1.0) {
				// Wavering fire along the lower rim.
				float heat = .5 + .25 * sin(30.0 * p.x - t * 5.0) + .25 * sin(42.0 * p.x + t * 7.0);
				light += .16 * streak(bevel, 7.0 + heat * 39.0);
				light += .42 * streak(pos.y - 208.0, 9.0 + heat * 42.0);
			} else if (motif == 2.0) {
				// Electric filaments spread from the lower corners as the card charges.
				float span = max(charge, ready);
				float noise = abs(fract(p.x * 8.0 + t) - .5) * 13.0 + sin(p.x * 83.0 + t * 6.0) * 2.0;
				float zig = pos.y + .53 * pos.x - 105.0 * sin(t * 1.8) - noise - 12.0 * pulse;
				float current = smoothstep(.5 - span * .5 - .055, .5 - span * .5 + .055, abs(p.x - .5));
				light += (.10 + .23 * current + .24 * pulse) * streak(zig, 2.4);
				light += current * (.22 * streak(zig, 10.0) + .21 * streak(zig - 5.0 - noise * 1.6, 1.45));
				float fork = abs(fract(path * 29.0 + t * 1.6) - .5) * 12.0 + 2.5 * sin(path * 379.0 + t * 5.0);
				float voltage = smoothstep(.92 - span, 1.12 - span, path);
				light += voltage * (.72 * streak(bevel - 7.0 - fork, 1.8) + .27 * metal);
				color = mix(color, vec3(.47, .86, 1.0), span * (.43 + glimmer * .24));
			} else if (motif == 3.0) {
				float ring = length(pos);
				light += .18 * streak(ring - 107.0 - 18.0 * sin(t * 2.0), 2.4);
			} else if (motif == 4.0) {
				float flow = sin(p.x * 7.0 + t * 2.1);
				light += .19 * streak(pos.y - flow * 7.0 - 145.0 * sin(t * .93), 1.8);
				light += .24 * streak(bevel - 10.0 - 4.0 * sin(path * 31.0 + t * 2.0), 2.1);
			}
			vec3 shine = mix(color, vec3(1.0, .97, .84), min(.92, light * .64));
			if (paper_radius > 0.0) light *= .26 + .36 * metal + .38 * max(ready, warning);
			float reflection = light * energy;
			if (ink_rank > 0.0) {
				// Preserve charge, warning and play feedback over the idle foil.
				vec4 coat = ink_foil(p, t, bevel, path, star);
				float feedback = max(max(ready, warning), max(charge, pulse));
				shine = mix(coat.rgb, shine, feedback);
				reflection = coat.a + reflection * feedback;
			}
			COLOR = vec4(shine, clamp(reflection * mask, 0.0, .67) * COLOR.a);
		}
		""";

	private static Shader? _shader;
	private readonly ShaderMaterial _material;
	private CardModel? _model;
	private PileType _pile;
	private bool _focused, _special, _unplayable, _forged;
	private float _paperRadius;
	private int _inkRank;
	private HandLight _light;
	private float _sweep = 1;
	private float _intensity;

	public NCardFoil()
	{
		_shader ??= new Shader { Code = Code };
		Material = _material = new ShaderMaterial { Shader = _shader };
		_material.SetShaderParameter("seed", GetInstanceId() % 127 * .043f);
		SetProcess(false);
	}

	internal void Bind(CardModel card, PileType pile, Motif mark, HandLight light)
	{
		// A frame toggle can change the edge mask without changing the card.
		var style = NCardInlay.Style;
		bool forged = style == CardFrameStyle.Amethyst && card.Rarity != CardRarity.Ancient;
		var rarity = style is CardFrameStyle.Refraction or CardFrameStyle.Ink or CardFrameStyle.Astrolabe
			? NArmourFrame.FrameRarity(card) : null;
		float radius = rarity is not (null or CardRarity.Ancient) ? CardFaceLayout.Radius(style) : 0f;
		int rank = style == CardFrameStyle.Ink ? rarity switch
		{
			CardRarity.Basic => 1,
			CardRarity.Common => 2,
			CardRarity.Uncommon => 3,
			CardRarity.Rare => 4,
			_ => 0,
		} : 0;
		if (_inkRank != rank)
		{
			if (_inkRank == 0 || rank == 0) QueueRedraw();
			_inkRank = rank;
			_material.SetShaderParameter("ink_rank", (float)rank);
		}
		if (_paperRadius != radius)
		{
			_paperRadius = radius;
			_material.SetShaderParameter("paper_radius", radius);
		}
		if (_forged != forged)
		{
			_forged = forged;
			_material.SetShaderParameter("forged", forged);
		}
		if (_model != card)
		{
			Reset();
			_model = card;
			float motif = mark switch
			{
				Motif.Fire => 1,
				Motif.Bolt => 2,
				Motif.Moon or Motif.Star => 3,
				Motif.Scroll or Motif.Brush or Motif.Knot => 4,
				_ => 0,
			};
			_material.SetShaderParameter("motif", motif);
			bool prisoner = NArmourFrame.IsPrisoner(card);
			_material.SetShaderParameter("prisoner", prisoner);
			var tint = mark == Motif.Scroll ? new Color("e3acff") : mark.Tint();
			_material.SetShaderParameter("ink", prisoner ? tint.Lerp(new Color("ff5364"), .6f) : tint);
		}
		bool playing = _pile != pile && pile == PileType.Play;
		_pile = pile;
		_unplayable = pile != PileType.Play && card.Keywords.Contains(CardKeyword.Unplayable);
		_special = card.IsUpgraded || card.Rarity is CardRarity.Rare or CardRarity.Ancient;
		SetLight(light);
		if (playing) Flash();
	}

	internal void Reset()
	{
		_model = null;
		_pile = PileType.None;
		_special = _focused = Visible = false;
		_sweep = 1;
		_material.SetShaderParameter("sweep", 1f);
		SetProcess(false);
	}

	internal void SetLight(HandLight light)
	{
		if (_model == null) return;
		bool newlyReady = light.Signal == HandSignal.Ready && _light.Signal != HandSignal.Ready;
		if (_light != light)
		{
			_material.SetShaderParameter("ready", light.Signal == HandSignal.Ready ? 1f : 0f);
			_material.SetShaderParameter("warning", light.Signal == HandSignal.Warning ? 1f : 0f);
			_material.SetShaderParameter("charge", light.Charge);
			_light = light;
		}
		UpdateIntensity();
		if (newlyReady) Flash();
	}

	private void UpdateIntensity()
	{
		float intensity = _pile == PileType.Hand ? _light.Intensity(_focused, _special)
			: _focused ? .79f : _special ? .47f : .17f;
		if (_intensity != intensity)
		{
			_intensity = intensity;
			_material.SetShaderParameter("power", intensity);
		}
		Visible = _model != null && !_unplayable && intensity > 0 && StagePlayback.Effects;
		if (!Visible && _sweep < 1)
		{
			_sweep = 1;
			_material.SetShaderParameter("sweep", 1f);
			SetProcess(false);
		}
	}

	internal void Flash()
	{
		if (!Visible || !StagePlayback.Effects || _model == null) return;
		_sweep = 0;
		_material.SetShaderParameter("sweep", _sweep);
		SetProcess(true);
	}

	internal void Focus(bool focused)
	{
		if (_focused == focused) return;
		_focused = focused;
		UpdateIntensity();
		if (focused) Flash();
	}

	public override void _Process(double delta)
	{
		_sweep = Mathf.Min(1, _sweep + (float)delta * 1.9f);
		_material.SetShaderParameter("sweep", _sweep);
		if (_sweep >= 1) SetProcess(false);
	}

	public override void _Draw() => DrawRect(_inkRank > 0
		? new Rect2(-150, -211, 300, 422) : new Rect2(-148, -210, 296, 420), Colors.White);
}

[HarmonyPatch(typeof(NCardHolder), "RefreshFocusState")]
internal static class CardFoilFocusPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCardHolder __instance, bool ____isFocused) =>
		NCardInlay.Foil(__instance.CardNode)?.Focus(____isFocused);
}
