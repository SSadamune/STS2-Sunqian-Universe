#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Squ.Presentation;

/// <summary>Behind the creature, in the same transform as its sprite. Never touches the health bar.</summary>
internal partial class NStageAura : Node2D
{
	private const string LayerName = "SquAura";
	private static readonly Color Jade = new("71efd5");
	private static readonly Color Gold = new("ffdb82");
	private static readonly Color Red = new("ff6749");
	private static readonly Color Indigo = new("9584fb");
	private readonly Vector2[] _silk = new Vector2[4];
	private NCreature _actor = null!;
	private StageInk _ink = null!;
	private Node2D? _binding;
	private StageAura _state;
	private float _time, _accumulated;

	internal static void Refresh(NCreature actor)
	{
		if (!actor.IsNodeReady() || actor.Visuals == null) return;
		Node2D root = actor.Visuals;
		var aura = root.GetNodeOrNull<NStageAura>(LayerName);
		if (aura == null)
		{
			aura = new NStageAura { Name = LayerName, _actor = actor, ShowBehindParent = true };
			root.AddChild(aura);
		}
		aura.ReadPowers();
	}

	public override void _EnterTree()
	{
		_ink = new(this);
		var entity = _actor.Entity;
		entity.PowerRemoved += Removed;
		entity.PowerIncreased += Increased;
		entity.PowerDecreased += Decreased;
		ReadPowers();
	}

	public override void _ExitTree()
	{
		var entity = _actor.Entity;
		entity.PowerRemoved -= Removed;
		entity.PowerIncreased -= Increased;
		entity.PowerDecreased -= Decreased;
	}

	private void Removed(PowerModel power)
	{
		if (StageAura.Supports(power)) ReadPowers();
	}

	private void Increased(PowerModel power, int amount, bool silent) => Decreased(power, silent);

	private void Decreased(PowerModel power, bool silent)
	{
		if (power is Squ.Powers.BurningPower) ReadPowers();
	}

	private void ReadPowers()
	{
		_state = StageAura.Read(_actor.Entity.Powers);
		if (_state.Chained && _binding == null)
		{
			// Let the near side of the chain hang over the creature's feet. The far
			// side, fire and banners stay behind the silhouette even on wide enemies.
			_binding = new Node2D { ZIndex = 1 };
			_binding.Draw += DrawBinding;
			AddChild(_binding);
		}
		if (_binding != null)
		{
			_binding.Visible = _state.Chained;
			_binding.QueueRedraw();
		}
		bool active = !_state.Equals(default(StageAura));
		SetProcess(active);
		Visible = active && CanShow();
		QueueRedraw();
	}

	private bool CanShow() => StagePlayback.Effects && _actor.Entity.IsAlive && _actor.Body.Visible;

	public override void _Process(double delta)
	{
		// Ambient motion deliberately keeps the same relaxed cadence on fast mode.
		_accumulated += (float)delta;
		if (_accumulated < 1f / 30) return;
		_time += _accumulated;
		_accumulated = 0;
		Visible = CanShow();
		if (Visible)
		{
			QueueRedraw();
			if (_state.Chained) _binding?.QueueRedraw();
		}
	}

	public override void _Draw()
	{
		Vector2 foot = ToLocal(_actor.GetBottomOfHitbox()) + Vector2.Up * 12;
		float width = Mathf.Clamp(_actor.Visuals.Bounds.Size.X * .55f, 46, 116);
		Vector2 center = ToLocal(_actor.VfxSpawnPosition);
		if (_state.Phasing) Echo(center);
		if (_state.Universe) Stars(center + Vector2.Up * 65);
		if (_state.General != GeneralForm.None) Standard(foot, _state.General == GeneralForm.Civil);
		if (_state.Scripts > 0) ScriptSeal(foot);
		if (_state.Burning > 0) Flames(foot, width);
		if (_state.Chained) Chain(this, foot, width, false);
		if (_state.Tinder)
		{
			Vector2 wick = StagePlayback.Motion(_actor)?.TipPosition is { } tip
				? ToLocal(tip) : center + new Vector2(width, -45);
			Embers(wick, 7, 14, 46);
			_ink.Spark(wick, 17 + 4 * Mathf.Sin(_time * 6), Gold, _time);
		}
	}

	private void ScriptSeal(Vector2 foot)
	{
		Color ink = _state.General == GeneralForm.Martial ? Red : Jade;
		DrawSetTransform(foot, 0, new(1, .17f));
		DrawCircle(Vector2.Zero, 96, new(ink, .085f));
		DrawArc(Vector2.Zero, 91, 0, Mathf.Tau, 72, new(ink, .67f), 3, true);
		DrawArc(Vector2.Zero, 102, 0, Mathf.Tau, 72, new(Gold, .52f), 2, true);
		for (int i = 0; i < 12; i++)
		{
			float a = _time * .25f + i * Mathf.Tau / 12;
			DrawArc(Vector2.Zero, 81, a, a + .35f, 7, new(ink, .55f), 6, true);
		}
		DrawSetTransform(Vector2.Zero);
		int lights = Mathf.Min(_state.Scripts, 8);
		for (int i = 0; i < lights; i++)
		{
			float a = _time + i * Mathf.Tau / lights;
			Vector2 point = foot + new Vector2(104 * Mathf.Cos(a), 12 * Mathf.Sin(a) - 5);
			_ink.Spark(point, 14, Gold, a);
		}
	}

	private void Standard(Vector2 foot, bool civil)
	{
		Vector2 top = foot + new Vector2(-92, -238);
		var cloth = civil ? new Color("155e60") : new Color("952831");
		DrawLine(foot + new Vector2(-25, -5), top, new("37232b"), 6, true);
		DrawLine(foot + new Vector2(-25, -5), top, Gold, 2, true);
		Vector2 edge = top + Vector2.Down * 8;
		for (int i = 0; i < 10; i++)
		{
			float wave = Mathf.Sin(_time * 3 - i * .47f);
			Vector2 next = top + new Vector2(-8 * (i + 1), 8 + (i + 1) * (1 + wave * .73f));
			_silk[0] = edge;
			_silk[1] = next;
			_silk[2] = next + new Vector2(13, 69 - i * 2);
			_silk[3] = edge + new Vector2(13, 71 - i * 2);
			DrawColoredPolygon(_silk, cloth.Lightened((wave + 1) * .052f));
			DrawLine(edge, next, Gold, 1.7f, true);
			DrawLine(_silk[2], _silk[3], Gold, 1.7f, true);
			edge = next;
		}
		_ink.Spark(top, 13, Gold);
		DrawSetTransform(top + new Vector2(-33, 44 + 3 * Mathf.Sin(_time * 3 - 2)), -.15f, Vector2.One * 1.6f);
		this.DrawGlyph(civil ? Motif.Scroll : Motif.Spear, Gold);
		DrawSetTransform(Vector2.Zero);
	}

	private void Stars(Vector2 center)
	{
		DrawCircle(center, 118, new(Indigo, .1f));
		DrawArc(center, 117, 0, Mathf.Tau, 80, new(Indigo, .53f), 1.7f, true);
		for (int i = 0; i < 7; i++)
		{
			float a = i * Mathf.Tau / 7 + _time * .15f;
			_ink.Arc(center, 124, a, .68f, 3, new(Indigo, .76f));
			Vector2 star = center + Vector2.FromAngle(a) * 117;
			_ink.Spark(star, 10 + 4 * Mathf.Sin(i * 4 + _time * 2), Gold, a);
		}
	}

	private void Echo(Vector2 center)
	{
		float drift = Mathf.Sin(_time * 2.3f);
		if (_actor.Body is Sprite2D sprite && StagePlayback.Motion(_actor) != null && sprite.Texture != null)
		{
			Vector2 pos = sprite.Position - sprite.Texture.GetSize() * sprite.Scale * .5f;
			for (int i = -1; i <= 1; i += 2)
			{
				Vector2 offset = new(i * (23 + drift * 12), -4 - i * drift * 5);
				DrawTextureRect(sprite.Texture, new(pos + offset, sprite.Texture.GetSize() * sprite.Scale),
					false, new(.56f, .76f, 1, .25f));
			}
		}
		_ink.Arc(center + Vector2.Up * 48, 106 + 9 * drift, 2.57f, 1.35f, 9, new(Indigo, .72f));
		_ink.Arc(center + Vector2.Up * 48, 106 - 9 * drift, -.84f, 1.35f, 9, new(Jade, .65f));
	}

	private void Flames(Vector2 foot, float width)
	{
		float height = 46 + Mathf.Min(58, _state.Burning * 3f);
		DrawSetTransform(foot, 0, new(1, .12f));
		for (int i = 0; i < 4; i++) DrawCircle(Vector2.Zero, width + 23 - i * 9, new(Red, .13f));
		DrawSetTransform(Vector2.Zero);
		for (int i = -5; i <= 5; i++)
		{
			float phase = _time * 6 + i * 4;
			float h = height * (.78f + Mathf.Sin(phase) * .22f);
			Vector2 root = foot + new Vector2((width + 4) * .2f * i, 2);
			Vector2 point = root;
			float radius = 19;
			for (int j = 1; j <= 5; j++)
			{
				float t = j * .2f;
				float curl = Mathf.Sin(phase - t * 5) * 16 + i * 2;
				Vector2 next = root + new Vector2(curl * t, -h * t);
				float r = (1 - t) * (23 + 8 * Mathf.Sin(t * 6));
				_ink.Ribbon(point, next, Vector2.Right * radius, Vector2.Right * r, new(Red, .92f - t * .43f));
				if (j <= 3)
					_ink.Ribbon(point, next, Vector2.Right * (4 - j) * 4, Vector2.Right * (3 - j) * 4, new(Gold, .93f));
				point = next;
				radius = r;
			}
		}
		Embers(foot, 16, width + 14, height + 52);
	}

	private void Embers(Vector2 center, int count, float width, float height)
	{
		for (int i = 0; i < count; i++)
		{
			float age = (_time * (.67f + .09f * (i % 5)) + i * .38197f) % 1;
			Vector2 point = center + new Vector2(width * Mathf.Cos(i * 7 + age * 1.7f), -height * age);
			_ink.Taper(point, point + new Vector2(3, -9), 3, new(Gold, Mathf.Sin(age * Mathf.Pi)));
		}
	}

	private void DrawBinding()
	{
		if (_binding == null) return;
		Vector2 foot = ToLocal(_actor.GetBottomOfHitbox()) + Vector2.Up * 12;
		float width = Mathf.Clamp(_actor.Visuals.Bounds.Size.X * .55f, 46, 116);
		Chain(_binding, foot, width, true);
	}

	private void Chain(Node2D layer, Vector2 foot, float width, bool front)
	{
		int links = Mathf.CeilToInt((width + 15) / 10);
		for (int i = -links; i <= links; i++)
		{
			float u = (float)i / links;
			float lift = front ? 18 : -31;
			Vector2 pos = foot + new Vector2((width + 15) * u, -15 + (1 - u * u) * lift);
			layer.DrawSetTransform(pos, -u * lift * .02f, new(1, i % 2 == 0 ? .67f : .36f));
			layer.DrawArc(Vector2.Zero, 7, 0, Mathf.Tau, 12, new("1d1b2a"), 6, true);
			layer.DrawArc(Vector2.Zero, 7, 0, Mathf.Tau, 12, front ? new("d2c8b8") : new("8b8088"), 2.5f, true);
			if (front)
				layer.DrawArc(Vector2.Zero, 7, 3.6f, 5.5f, 5, new(Gold, .5f + .5f * Mathf.Cos(_time * 3 - i)), 1.8f);
		}
		layer.DrawSetTransform(Vector2.Zero);
	}
}

// Existing powers are restored on room entry, while newly applied powers arrive via NCreature.
[HarmonyPatch(typeof(NCreature), "OnPowerApplied")]
internal static class StagePowerPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCreature __instance, PowerModel power)
	{
		if (StageAura.Supports(power)) NStageAura.Refresh(__instance);
	}
}
