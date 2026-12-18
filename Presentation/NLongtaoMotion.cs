#nullable enable
using Godot;

namespace Squ.Presentation;

/// <summary>
/// Ritsu still owns the sprite, its texture cues and death pose. Reuse the living texture
/// as a set of articulated cutouts. No movement of the hitbox, status icons or intent anchors.
/// </summary>
internal partial class NLongtaoMotion : Node2D
{
	internal const string LayerName = "SquMotion";
	private static readonly Vector2 Grip = new(684, 638);
	private static readonly Vector2 Waist = new(500, 838);
	private static readonly Vector2 Cuff = new(634, 637);
	private static readonly Vector2 Tip = new(762, 16);
	private Sprite2D _sprite = null!;
	private Polygon2D _torso = null!, _weapon = null!, _rear = null!, _front = null!;
	private Node2D _sleeve = null!;
	private StageInk _ink = null!;
	private Color _original;
	private Gesture _move;
	private Color _light;
	private SpearPose _pose, _start;
	private float _time, _elapsed = SpearPose.Duration;
	private bool _showing;

	internal Vector2? TipPosition => _showing ? _weapon.ToGlobal(Tip) : null;

	internal static NLongtaoMotion Attach(Sprite2D sprite)
	{
		var motion = new NLongtaoMotion { Name = LayerName, _sprite = sprite };
		sprite.AddChild(motion);
		return motion;
	}

	public override void _Ready()
	{
		_ink = new(this);
		Position = new(-512, -512);
		// Overlap the tops of the boots under the skirt. The angled cut follows the
		// transparent gap between the cape and the lower end of the spear.
		_rear = Cut(new(380, 810), new(491, 810), new(491, 1024), new(380, 1024));
		_front = Cut(new(491, 810), new(615, 810), new(615, 1024), new(491, 1024));
		_sleeve = new Node2D();
		AddChild(_sleeve);
		_sleeve.Draw += DrawSleeve;
		_torso = Cut(new(0, 0), new(650, 0), new(650, 664), new(630, 700), new(630, 872),
			new(493, 872), new(492, 884), new(0, 884));
		_weapon = Cut(new(650, 0), new(1024, 0), new(1024, 1024), new(623, 1024),
			new(623, 870), new(630, 700), new(648, 664));
		Visible = false;
	}

	private Polygon2D Cut(params Vector2[] polygon)
	{
		var piece = new Polygon2D { Polygon = polygon, UV = polygon };
		AddChild(piece);
		return piece;
	}

	private void DrawSleeve()
	{
		_sleeve.DrawLine(Vector2.Zero, Vector2.Right, new("121318"), 58);
		_sleeve.DrawLine(Vector2.Zero, Vector2.Right, new("33353b"), 44);
		_sleeve.DrawLine(new(0, -12), new(1, -12), new("575859"), 5);
	}

	internal void Play(Gesture move, Color light)
	{
		_move = move;
		_start = _pose;
		_elapsed = 0;
		_light = light;
	}

	internal void Trigger(string trigger)
	{
		// BeforeCardPlayed also covers cards that issue no animation command.
		// Do not restart that wind-up when the vanilla AttackCommand arrives.
		if (trigger == "Hit") Play(Gesture.Recoil, new("ff9c75"));
		else if (trigger == "Revive") Play(Gesture.Rise, new("ffe6a0"));
		else if (_elapsed > .18f && trigger == "Attack") Play(Gesture.Thrust, Motif.Spear.Tint());
		else if (_elapsed > .18f && trigger is "Cast" or "PowerUp") Play(Gesture.Invoke, Motif.Fan.Tint());
	}

	public override void _Process(double delta)
	{
		if (!StagePlayback.Enabled || _sprite.Texture is not { } texture ||
			!texture.ResourcePath.EndsWith("/Longtao.png") || _sprite.FlipH || _sprite.FlipV)
		{
			Restore();
			return;
		}
		if (!_showing)
		{
			_original = _sprite.SelfModulate;
			_sprite.SelfModulate = new(_original, 0);
			_torso.Texture = _weapon.Texture = _front.Texture = _rear.Texture = texture;
			Modulate = _original;
			_showing = Visible = true;
		}
		_time += (float)delta;
		bool moving = _elapsed < SpearPose.Duration;
		_elapsed += (float)delta * StagePlayback.Speed;
		var idle = SpearPose.Idle(_time);
		_pose = moving ? SpearPose.Sample(_move, _elapsed, _start, idle) : idle;
		Apply(_pose);
		if (moving) QueueRedraw();
	}

	private void Apply(SpearPose p)
	{
		_rear.Transform = Leg(p.Hip, 0);
		_front.Transform = Leg(p.Hip, p.Step);
		_torso.Transform = Around(Waist, p.Lean, Waist + p.Hip);
		Vector2 wrist = _torso.Transform * Grip + p.Reach;
		_weapon.Transform = Around(Grip, p.Spear, wrist);
		Vector2 elbow = _torso.Transform * Cuff;
		_sleeve.Transform = new Transform2D(wrist - elbow, (wrist - elbow).Normalized().Orthogonal() * -1, elbow);
	}

	private static Transform2D Around(Vector2 pivot, float angle, Vector2 anchor) =>
		new(angle, anchor - pivot.Rotated(angle));

	private static Transform2D Leg(Vector2 hip, float step)
	{
		const float foot = 974;
		Vector2 slope = new Vector2(step - hip.X, -hip.Y) / (foot - Waist.Y);
		return new(Vector2.Right, Vector2.Down + slope, new Vector2(step, 0) - slope * foot);
	}

	public override void _Draw()
	{
		if (_elapsed is < .045f or >= .27f || _move == Gesture.Recoil) return;
		float alpha = Mathf.Sin((_elapsed - .045f) * Mathf.Pi / .225f);
		Vector2 tip = _weapon.Transform * Tip;
		if (_move is Gesture.Thrust or Gesture.Sweep or Gesture.Volley)
		{
			// Draw behind the weapon. Sample the same curved tip path as the blade.
			Vector2 prev = tip;
			Vector2 edge = (Tip - Grip).Rotated(_pose.Spear).Normalized() * 90;
			for (int i = 1; i <= 20; i++)
			{
				var p = SpearPose.Sample(_move, Mathf.Max(.045f, _elapsed - i * .005f), _start, default);
				Vector2 point = Around(Waist, p.Lean, Waist + p.Hip) * Grip + p.Reach + (Tip - Grip).Rotated(p.Spear);
				float fade = 1 - i / 21f;
				Vector2 next = (Tip - Grip).Rotated(p.Spear).Normalized() * 90 * fade;
				if (point.DistanceSquaredTo(prev) < .01f) break;
				_ink.Ribbon(prev, point, edge, next, new(_light, alpha * .75f * fade));
				_ink.Ribbon(prev, point, edge * .13f, next * .13f, new(Colors.FloralWhite, alpha * fade));
				prev = point;
				edge = next;
			}
		}
		_ink.Spark(tip, 87 * alpha, new(_light, alpha), _elapsed * 4);
		_ink.Spark(tip, 55 * alpha, new(Colors.White, alpha), _elapsed * 4 + .8f);
	}

	public override void _ExitTree() => Restore();

	private void Restore()
	{
		if (!_showing) return;
		_showing = Visible = false;
		_elapsed = SpearPose.Duration;
		if (GodotObject.IsInstanceValid(_sprite)) _sprite.SelfModulate = _original;
	}
}
