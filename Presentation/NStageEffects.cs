using System.Collections.Generic;
using Godot;

namespace Squ.Presentation;

/// <summary>One bounded, room-owned canvas, even for repeated hits and large enemy groups.</summary>
internal partial class NStageEffects : Node2D
{
	internal const string LayerName = "SquStageEffects";
	internal const int Capacity = 18;
	private readonly record struct Pulse(Effect Kind, Motif Mark, Vector2 Center, Vector2 Direction,
		float Size, float Phase, float Start, float Duration);
	private readonly List<Pulse> _pulses = new(Capacity);
	private StageInk _ink;
	private float _time;
	private int _sequence;
	internal int Count => _pulses.Count;

	public override void _Ready()
	{
		_ink = new(this);
		SetProcess(false);
	}

	internal void Emit(Effect effect, Motif mark, Vector2 center, Vector2 direction, float size)
	{
		if (_pulses.Count == Capacity) _pulses.RemoveAt(0);
		float duration = effect switch
		{
			Effect.Scroll or Effect.Ascend => .64f,
			Effect.Fan or Effect.Ward => .48f,
			Effect.Clash => .24f,
			_ => .34f
		};
		// Golden-angle rotation separates simultaneous hits without consuming game RNG.
		_pulses.Add(new(effect, mark, center, direction, size, (++_sequence % 144) * 2.4f, _time, duration));
		SetProcess(true);
		QueueRedraw();
	}

	public override void _Process(double delta)
	{
		if (!StagePlayback.Effects) _pulses.Clear();
		_time += (float)delta * StagePlayback.Speed;
		for (int i = _pulses.Count - 1; i >= 0; i--)
		{
			if (_time >= _pulses[i].Start + _pulses[i].Duration) _pulses.RemoveAt(i);
		}
		if (_pulses.Count == 0)
		{
			_time = 0;
			SetProcess(false);
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		foreach (Pulse p in _pulses)
		{
			float t = (_time - p.Start) / p.Duration;
			float spread = 1 - (1 - t) * (1 - t) * (1 - t);
			float fade = 1 - Mathf.SmoothStep(.18f, 1f, t);
			Color tint = p.Kind switch
			{
				Effect.Clash or Effect.Ward => Motif.Guard.Tint(),
				Effect.Lightning => new("84f8ff"),
				Effect.Cinders => Motif.Fire.Tint(),
				Effect.Constellation => new("bfadff"),
				_ => p.Mark.Tint(),
			};
			DrawSetTransform(p.Center, 0, Vector2.One * p.Size);
			switch (p.Kind)
			{
				case Effect.Scroll:
				case Effect.Ascend:
				case Effect.Fan:
					Cast(p, t, spread, fade, tint);
					break;
				case Effect.Ward:
					Ward(spread, fade, tint);
					break;
				default:
					Hit(p, t, spread, fade, tint);
					break;
			}
		}
	}

	private void Hit(Pulse p, float t, float spread, float fade, Color tint)
	{
		Color light = new(tint.Lerp(Colors.White, .6f), fade);
		switch (p.Kind)
		{
			case Effect.Pierce:
				var direction = p.Direction.Normalized();
				float length = Mathf.Min(285, p.Direction.Length() / p.Size);
				var tail = -direction * length * (1 - spread);
				var head = direction * (22 + spread * 48);
				_ink.Taper(tail, head, 12 * fade, new(tint, fade * .65f), .67f);
				_ink.Taper(tail, head, 2.5f, light, .67f);
				break;
			case Effect.Crescent:
				Vector2 pivot = new(20, 128);
				_ink.Arc(pivot, 147, -2.52f + .5f * spread, 1.28f + t * .38f, 22 * fade, new(tint, fade));
				_ink.Arc(pivot, 151, -2.52f + .5f * spread, 1.25f + t * .38f, 4 * fade, light);
				break;
			case Effect.Lightning:
				Vector2 prev = Vector2.Zero;
				for (int i = 1; i <= 8; i++)
				{
					float offset = Mathf.Sin(p.Phase + i * 13.9f) * 21;
					Vector2 next = new(offset + i * 4, -i * 24);
					_ink.Ribbon(prev, next, Vector2.Right * ((18 - i) * fade),
						Vector2.Right * ((17 - i) * fade), new(tint, fade * .8f));
					DrawLine(prev, next, light, 2.4f * fade, true);
					if (i % 3 == 0)
						_ink.Stroke(next, next + new Vector2(offset * 3, -31), 3, 0, light);
					prev = next;
				}
				break;
			case Effect.Cinders:
				for (int i = -2; i <= 2; i++)
				{
					Vector2 start = new(i * 13, 22 - spread * 14);
					Vector2 end = new(i * 24 + Mathf.Sin(p.Phase + i) * 23, (-105 + 12 * i * i) * spread);
					_ink.Taper(start, end, 26 * fade, new(tint, fade), .31f);
					_ink.Taper(start, end.Lerp(start, .48f), 11 * fade, light);
				}
				break;
			case Effect.Constellation:
				Vector2 last = Vector2.Zero;
				for (int i = 0; i < 6; i++)
				{
					Vector2 star = Vector2.FromAngle(p.Phase + i * 2.51327f + t) * (33 + spread * 39);
					if (i > 0) DrawLine(last, star, new(tint, fade * .76f), 1.8f, true);
					_ink.Spark(star, 13 * fade, light, t);
					last = star;
				}
				break;
			case Effect.Clash:
				_ink.Arc(new(12, 0), 38 + 21 * spread, 2.1f, 2.1f, 13 * fade, light);
				break;
		}

		_ink.Spark(Vector2.Zero, 46 * (1 - t), light, p.Phase);
		for (int i = 0; i < 9; i++)
		{
			Vector2 dir = Vector2.FromAngle(p.Phase + i * 2.4f);
			Vector2 end = dir * (24 + (41 + 14 * (i % 4)) * spread) + Vector2.Down * (32 * t * t);
			_ink.Taper(end - dir * (26 * fade), end, 3 * fade, i % 3 == 0 ? light : new(tint, fade), .75f);
		}
	}

	private void Ward(float spread, float fade, Color tint)
	{
		Vector2 origin = new(-13, -39);
		float radius = 93 + spread * 41;
		_ink.Arc(origin, radius, -1.18f, 2.01f, 22 * fade, new(tint, .7f * fade));
		_ink.Arc(origin, radius + 1, -1.13f, 1.96f, 3, new(Colors.White, fade));
		for (int i = -2; i <= 2; i++)
		{
			float angle = -.16f + i * .29f;
			Vector2 dir = Vector2.FromAngle(angle);
			_ink.Arc(origin, radius + 8, angle - .134f, .268f, 5, new(tint, fade));
			_ink.Spark(origin + dir * radius, i == 0 ? 22 : 10, new(Colors.White, fade), angle);
		}
	}

	private void Cast(Pulse p, float t, float spread, float fade, Color tint)
	{
		Vector2 focus = new(93, -32 - 66 * spread);
		Color ink = new(tint, fade);
		if (p.Kind == Effect.Fan)
		{
			for (int i = -3; i <= 3; i++)
			{
				float angle = -.84f + i * .28f * spread;
				Vector2 dir = Vector2.FromAngle(angle);
				_ink.Stroke(new(34, -16), new Vector2(34, -16) + dir * 119, 1, 14 * fade, new(tint, .43f * fade));
				_ink.Spark(new Vector2(34, -16) + dir * 117, 9, ink, angle);
			}
		}
		else if (p.Kind == Effect.Scroll)
		{
			float w = 15 + 34 * spread;
			var gold = new Color(new Color("ffd991"), fade);
			DrawRect(new(focus.X - w, focus.Y - 30, w * 2, 60), new(new Color("142939"), fade * .92f));
			DrawRect(new(focus.X - w, focus.Y - 27, w * 2, 54), new(tint, fade * .68f), false, 1.5f);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector2 roll = focus + Vector2.Right * w * side;
				DrawLine(roll + Vector2.Up * 38, roll + Vector2.Down * 38, gold, 6, true);
				DrawLine(roll + Vector2.Up * 30, roll + Vector2.Down * 30, new(new Color("995d3c"), fade), 3);
				for (int j = -2; j <= 2; j++)
				{
					Vector2 point = roll + new Vector2(-side * 7, j * 6);
					DrawLine(point, point - Vector2.Right * side * (w - 25 - Mathf.Abs(j) * 3), new(tint, fade * .5f), 1);
				}
				_ink.Spark(roll + Vector2.Up * 36 * side, 18, ink, t);
			}
		}
		else
		{
			for (int i = 0; i < 8; i++)
			{
				Vector2 basePoint = new(-110 + i * 30, 53);
				Vector2 peak = basePoint + Vector2.Up * ((102 + i % 3 * 48) * spread);
				_ink.Stroke(basePoint, peak, 8, 0, new(tint, fade * .45f));
				_ink.Spark(peak, 10 + i % 3 * 4, ink, t);
			}
		}
		DrawSetTransform(p.Center + focus * p.Size, 0, Vector2.One * (p.Size * (1 + .48f * spread)));
		if (p.Kind != Effect.Scroll)
		{
			DrawCircle(Vector2.Zero, 15, new(new Color("241937"), fade * .8f));
			DrawArc(Vector2.Zero, 17, 0, Mathf.Tau, 28, ink, 1.5f, true);
		}
		this.DrawGlyph(p.Mark, new(tint.Lerp(Colors.White, .41f), fade));
	}
}
