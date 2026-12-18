#nullable enable
using Godot;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using Squ.Cards;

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

		void fragment() {
			// The ribbon curves over the top. Allow for the pointed attack frame,
			// rounded power corners, and shorter script record portrait.
			float x = abs(pos.x);
			float top = shape == 3.0 ? -134.0 : -158.0 + .00136 * x*x;
			float base = 9.0;
			if (shape == 1.0) base -= x * .30;
			if (shape == 2.0) base -= pow(max(0.0, x - 56.0), 2.0) * .017;
			float edge = min(119.0 - x, min(base - pos.y, pos.y - top));
			float mask = smoothstep(0.0, 5.0, edge);
			vec2 p = (pos + vec2(120.0, 157.0)) / vec2(240.0, 168.0);
			float t = TIME + seed;
			float pulse = sin(sweep * 3.14159);
			float energy = power + pulse * .35;
			vec3 color = mix(ink.rgb, vec3(1.0, .19, .1), warning);
			float breathe = .5 + .5 * sin(t * 3.3);
			float rim = 1.0 - smoothstep(0.0, 32.0, edge);
			float glimmer = sin(p.x * 12.0 + p.y * 9.0 + t * 2.1);
			float light = (.12 + .08 * glimmer) * streak(edge, 23.0);
			// The two passing reflections hug the painted edge when a condition is met.
			float tide = .5 + .5 * sin(p.x * 8.0 + p.y * 4.0 - t * 4.2);
			light += ready * rim * (.19 + .35 * tide + .22 * breathe);
			light += ready * streak(edge - 5.0 - tide * 8.0, 2.7) * (.21 + .18 * breathe);
			light += warning * rim * (.16 + .38 * breathe);
			// A narrow white leading edge followed by the wider tinted reflection.
			float slant = p.x + p.y * .43;
			float d = slant - mix(-.32, 1.75, sweep);
			light += pulse * (.28 * streak(d, .18) + .38 * streak(d - .09, .017));
			float idle = slant + .36 - fract(t * (.147 + .17 * ready)) * 6.0;
			light += .23 * streak(idle, .19) + .11 * streak(idle - .15, .016);

			// Tiny flecks rise on different paths without particle nodes or gameplay RNG.
			vec2 cell = vec2(p.x * 8.0, p.y * 4.0 + t * .78);
			float k = fract(dot(floor(cell), vec2(.618034, .414214)) + seed);
			vec2 dist = fract(cell) - vec2(.21 + .58 * k, .48 + .14 * sin(t + k * 31.0));
			dist.x += .09 * sin(t * 1.7 + k * 39.0);
			float star = streak(length(dist * vec2(1.0, 1.32)), .125);
			star += streak(dist.x, .026) * streak(dist.y, .28);
			star += streak(dist.y, .018) * streak(dist.x, .32);
			light += star * smoothstep(.45, .9, k) * (.55 + .45 * sin(4.0 * t + k * 120.0));

			if (motif == 1.0) {
				// Wavering fire along the lower rim.
				float heat = .5 + .25 * sin(30.0 * p.x - t * 5.0) + .25 * sin(42.0 * p.x + t * 7.0);
				light += .46 * streak(base - pos.y, 7.0 + heat * 39.0);
			} else if (motif == 2.0) {
				// Electric filaments spread from the lower corners as the card charges.
				float span = max(charge, ready);
				float noise = abs(fract(p.x * 8.0 + t) - .5) * 13.0 + sin(p.x * 83.0 + t * 6.0) * 2.0;
				float zig = base - pos.y - 7.0 - noise - 12.0 * pulse;
				float current = smoothstep(.5 - span * .5 - .055, .5 - span * .5 + .055, abs(p.x - .5));
				light += (.22 + .5 * current + .53 * pulse) * streak(zig, 2.4);
				light += current * (.49 * streak(zig, 10.0) + .45 * streak(zig - 5.0 - noise * 1.6, 1.45));
				light += span * rim * (.26 + .22 * sin(t * 5.0 + p.x * 9.0));
				color = mix(color, vec3(.47, .86, 1.0), span * (.43 + glimmer * .24));
			} else if (motif == 3.0) {
				float ring = length(pos - vec2(0.0, -62.0));
				light += .28 * streak(ring - 93.0 - 8.0 * sin(t * 2.0), 2.4);
			} else if (motif == 4.0) {
				float flow = sin(p.x * 7.0 + t * 2.1);
				light += .37 * streak(base - pos.y - 12.0 - flow * 7.0, 1.8);
				light += .18 * streak(base - pos.y - 16.0 - flow * 6.0, 3.0);
			}
			vec3 shine = mix(color, vec3(1.0, .97, .84), min(.92, light * .64));
			COLOR = vec4(shine, clamp(light * energy * mask, 0.0, .67) * COLOR.a);
		}
		""";

	private static Shader? _shader;
	private readonly ShaderMaterial _material;
	private CardModel? _model;
	private PileType _pile;
	private bool _focused, _active, _special, _unplayable;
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

	internal void Bind(CardModel card, PileType pile, Motif mark, bool active, HandLight light)
	{
		if (_model != card)
		{
			Reset();
			_model = card;
			float shape = card switch
			{
				ScriptRecordCardTemplate => 3,
				{ Rarity: CardRarity.Ancient } => 0,
				{ Type: CardType.Attack } => 1,
				{ Type: CardType.Power } => 2,
				_ => 0,
			};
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
			_material.SetShaderParameter("ink", mark.Tint());
		}
		bool playing = _pile != pile && pile == PileType.Play;
		_pile = pile;
		_unplayable = pile != PileType.Play && card.Keywords.Contains(CardKeyword.Unplayable);
		_active = active;
		_special = card.IsUpgraded || card.Rarity is CardRarity.Rare or CardRarity.Ancient;
		SetLight(light);
		if (playing) Flash();
	}

	internal void Reset()
	{
		_model = null;
		_pile = PileType.None;
		_active = _special = _focused = Visible = false;
		_sweep = 1;
		_material.SetShaderParameter("sweep", 1f);
		SetProcess(false);
	}

	internal void SetLight(HandLight light)
	{
		if (_model == null) return;
		if (_active) light = new(HandSignal.Ready, 0);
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
		float intensity = _pile == PileType.Hand || _active ? _light.Intensity(_focused, _special)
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

	public override void _Draw() => DrawRect(new(-120, -159, 240, 170), Colors.White);
}

[HarmonyPatch(typeof(NCardHolder), "RefreshFocusState")]
internal static class CardFoilFocusPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCardHolder __instance, bool ____isFocused) =>
		NCardInlay.Foil(__instance.CardNode)?.Focus(____isFocused);
}
