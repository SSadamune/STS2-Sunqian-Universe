#nullable enable
using Godot;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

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
		uniform float shape;
		uniform bool forged;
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

		""" + NArmourFrame.Relief + """
		void fragment() {
			// Distance inside the rounded card stock.
			float x = abs(pos.x);
			vec2 extent = vec2(147.0, 209.0);
			float radius = 20.0;
			vec2 q = abs(pos) - extent + radius;
			float bevel = radius - length(max(q, vec2(0.0))) - min(max(q.x, q.y), 0.0);
			vec4 metalMap = relief(pos,shape);
			vec3 normal = facet(metalMap.x);
			if (forged) bevel = stock(pos);
			float mask = smoothstep(.0, 2.0, bevel);

			// One reflection crosses the full sheet. Soften it on the lettering,
			// bring it back up across the painting and the narrow metal edges.
			float top = -158.0 + .00136 * x*x;
			float base = 9.0;
			if (shape == 1.0) base -= x * .30;
			if (shape == 2.0) base -= pow(max(0.0, x - 56.0), 2.0) * .017;
			float edge = min(119.0 - x, min(base - pos.y, pos.y - top));
			if (forged) {
				edge = metalMap.w;
				mask *= smoothstep(.0,1.,bevel);
				// Leave the native type text readable even during a charged strike.
				mask *= .16+.84*smoothstep(11.,21.,max(abs(pos.y-19.),x-24.));
			}
			float art = smoothstep(-6.0, 8.0, edge);
			float metal = 1.0 - smoothstep(7.0, 26.0, bevel);
			float paper = max(art, metal);
			float title = 1.0 - smoothstep(-171.0, -152.0, pos.y);
			float cost = smoothstep(24.0, 44.0, length(pos - vec2(-135.0, -198.0)));
			mask *= cost;
			vec2 p = (pos + vec2(120.0, 157.0)) / vec2(240.0, 168.0);
			float t = TIME + seed;
			float pulse = sin(sweep * 3.14159);
			float energy = power + pulse * .35;
			vec3 color = mix(ink.rgb, vec3(1.0, .19, .1), warning);
			float breathe = .5 + .5 * sin(t * 3.3);
			float rim = 1.0 - smoothstep(0.0, 32.0, edge);
			float glimmer = sin(p.x * 12.0 + p.y * 9.0 + t * 2.1);
			float light = (.12 + .08 * glimmer) * streak(edge, 23.0) * art;
			// The two passing reflections hug the painted edge when a condition is met.
			float tide = .5 + .5 * sin(p.x * 8.0 + p.y * 4.0 - t * 4.2);
			light += ready * rim * art * (.12 + .24 * tide + .15 * breathe);
			light += warning * metal * (.16 + .38 * breathe);
			// A narrow white leading edge followed by the wider tinted reflection.
			float slant = .5 + pos.x / 300.0 + (pos.y + 210.0) / 540.0;
			float d = slant - mix(-.28, 2.06, sweep);
			float gleam = pulse * (.32 * streak(d, .17) + .41 * streak(d - .08, .013));
			float idle = slant + .36 - fract(t * (.147 + .17 * ready)) * 6.0;
			gleam += .23 * streak(idle, .19) + .11 * streak(idle - .15, .016);
			light += gleam * (.14 + .72 * paper + .17 * title);

			// Split at the crown, follow both edges, then meet at the bottom.
			float path = (pos.y + 210.0 + (150.0 - x) * clamp(pos.y / 145.0, -1.0, 1.0) + 150.0) / 720.0;
			float drift = fract(t * (.19 + ready * .23));
			float chase = streak(path - mix(-.22, 1.22, drift), .21);
			chase += pulse * streak(path - mix(-.12, 1.12, sweep), .27);
			float lip = streak(bevel - 3.0, 2.2) + .46 * streak(bevel - 9.0, 8.0);
			light += lip * (.09 + .68 * chase + ready * (.21 + .16 * breathe));
			light += metal * (.14 * chase + ready * (.07 + .14 * tide));

			// Tiny flecks rise on different paths without particle nodes or gameplay RNG.
			vec2 cell = vec2(p.x * 8.0, p.y * 4.0 + t * .78);
			float k = fract(dot(floor(cell), vec2(.618034, .414214)) + seed);
			vec2 dist = fract(cell) - vec2(.21 + .58 * k, .48 + .14 * sin(t + k * 31.0));
			dist.x += .09 * sin(t * 1.7 + k * 39.0);
			float star = streak(length(dist * vec2(1.0, 1.32)), .125);
			star += streak(dist.x, .026) * streak(dist.y, .28);
			star += streak(dist.y, .018) * streak(dist.x, .32);
			light += paper * star * smoothstep(.45, .9, k) * (.55 + .45 * sin(4.0 * t + k * 120.0));

			if (motif == 1.0) {
				// Wavering fire along the lower rim.
				float heat = .5 + .25 * sin(30.0 * p.x - t * 5.0) + .25 * sin(42.0 * p.x + t * 7.0);
				light += art * .46 * streak(base - pos.y, 7.0 + heat * 39.0);
				light += .42 * streak(pos.y - 208.0, 9.0 + heat * 42.0);
			} else if (motif == 2.0) {
				// Electric filaments spread from the lower corners as the card charges.
				float span = max(charge, ready);
				float noise = abs(fract(p.x * 8.0 + t) - .5) * 13.0 + sin(p.x * 83.0 + t * 6.0) * 2.0;
				float zig = base - pos.y - 7.0 - noise - 12.0 * pulse;
				float current = smoothstep(.5 - span * .5 - .055, .5 - span * .5 + .055, abs(p.x - .5));
				light += art * (.22 + .5 * current + .53 * pulse) * streak(zig, 2.4);
				light += art * current * (.49 * streak(zig, 10.0) + .45 * streak(zig - 5.0 - noise * 1.6, 1.45));
				float fork = abs(fract(path * 29.0 + t * 1.6) - .5) * 12.0 + 2.5 * sin(path * 379.0 + t * 5.0);
				float voltage = smoothstep(.92 - span, 1.12 - span, path);
				light += voltage * (.72 * streak(bevel - 7.0 - fork, 1.8) + .27 * metal);
				color = mix(color, vec3(.47, .86, 1.0), span * (.43 + glimmer * .24));
			} else if (motif == 3.0) {
				float ring = length(pos - vec2(0.0, -62.0));
				light += .28 * paper * streak(ring - 93.0 - 8.0 * sin(t * 2.0), 2.4);
			} else if (motif == 4.0) {
				float flow = sin(p.x * 7.0 + t * 2.1);
				light += art * .37 * streak(base - pos.y - 12.0 - flow * 7.0, 1.8);
				light += .24 * streak(bevel - 10.0 - 4.0 * sin(path * 31.0 + t * 2.0), 2.1);
			}
			if (forged) {
				float trim = max(metalMap.y,metalMap.z);
				float reliefMask = smoothstep(.13,.48,metalMap.x) * (1.-art);
				float trough = smoothstep(.06,.53,metalMap.x);
				// The front of each raised facet catches the wandering light
				// before the back. Low channels receive only a weak reflection.
				vec3 lamp = normalize(vec3(cos(t*2.7), sin(t*2.7), .86));
				float spec = pow(max(dot(normal,lamp),0.), 12.);
				float rake = streak(d + .07*dot(normal.xy,vec2(.89,-.45)),.032);
				float cast = (.11+.89*trough)*(.38+.31*trim);
				light *= mix(cast,1.,art);
				light += reliefMask * (.48+.56*trim) *
					(spec*(.57+.55*chase+.47*ready) + pulse*rake*.72);
				vec3 steel = mix(vec3(.8,.75,.95), vec3(.863,.856,.94), trim);
				steel = mix(steel,vec3(1.,.86,.63),portraitThread(metalMap));
				color = mix(color,steel,reliefMask*.69);
			}
			vec3 shine = mix(color, vec3(1.0, .97, .84), min(.92, light * .64));
			COLOR = vec4(shine, clamp(light * energy * mask, 0.0, .67) * COLOR.a);
		}
		""";

	private static Shader? _shader;
	private readonly ShaderMaterial _material;
	private CardModel? _model;
	private PileType _pile;
	private bool _focused, _special, _unplayable;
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
		if (_model != card)
		{
			Reset();
			_model = card;
			float shape = NArmourFrame.Shape(card);
			_material.SetShaderParameter("forged", card.Rarity != CardRarity.Ancient);
			float motif = mark switch
			{
				Motif.Fire => 1,
				Motif.Bolt => 2,
				Motif.Moon or Motif.Star => 3,
				Motif.Scroll or Motif.Brush or Motif.Knot => 4,
				_ => 0,
			};
			_material.SetShaderParameter("shape", shape);
			_material.SetShaderParameter("motif", motif);
			_material.SetShaderParameter("ink", mark == Motif.Scroll ? new Color("e3acff") : mark.Tint());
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

	public override void _Draw() => DrawRect(new(-148, -210, 296, 420), Colors.White);
}

[HarmonyPatch(typeof(NCardHolder), "RefreshFocusState")]
internal static class CardFoilFocusPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCardHolder __instance, bool ____isFocused) =>
		NCardInlay.Foil(__instance.CardNode)?.Focus(____isFocused);
}
