#nullable enable
using Godot;
using System.Collections.Generic;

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
	private static readonly Vector2 Shoulder = new(393, 585);
	private static readonly Vector2 Elbow = new(389, 662);
	private static readonly Vector2 Fist = new(400, 744);
	private readonly List<Polygon2D> _pieces = [];
	private readonly Color[] _ghostTint = new Color[1];
	private Vector2[] _ghostBody = null!, _bodyUv = null!, _ghostWeapon = null!, _weaponUv = null!;
	private Sprite2D _sprite = null!;
	private Polygon2D _torso = null!, _weapon = null!, _rear = null!, _front = null!;
	private ArmourMesh _armour = null!;
	private Node2D _shadow = null!;
	private Polygon2D _rearBoot = null!, _frontBoot = null!, _upperArm = null!, _forearm = null!, _hand = null!;
	private Node2D _lining = null!;
	private Node2D _sleeve = null!;
	private StageInk _ink = null!;
	private Color _original;
	private Gesture _move;
	private Color _light;
	private SpearPose _pose, _start;
	private float _time, _elapsed = SpearPose.Duration;
	private bool _showing;
	private float _advance = 1, _charge, _chargeTime;
	private bool _releaseOnAttack;

	internal Vector2? TipPosition => _showing ? _weapon.ToGlobal(Tip) : null;
	internal Vector2? FacePosition => _showing ? _torso.ToGlobal(_armour.Face) : null;

	internal static NLongtaoMotion Attach(Sprite2D sprite)
	{
		var motion = new NLongtaoMotion { Name = LayerName, _sprite = sprite };
		sprite.AddChild(motion);
		return motion;
	}

	public override void _Ready()
	{
		_ink = new(this);
		Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
		Position = new(-512, -512);
		_shadow = new Node2D { ShowBehindParent = true };
		AddChild(_shadow);
		_shadow.Draw += () =>
		{
			for (int i = 0; i < 8; i++)
				_shadow.DrawCircle(Vector2.Zero, 150 - i * 13, new(0, 0, 0, .085f));
		};
		// Overlap the tops of the boots under the skirt. The angled cut follows the
		// transparent gap between the cape and the lower end of the spear.
		_rear = Cut(new(399, 850), new(479, 850), new(479, 931), new(399, 931));
		_front = Cut(new(501, 850), new(573, 850), new(573, 931), new(501, 931));
		_rearBoot = Cut(new(380, 912), new(491, 912), new(491, 1024), new(380, 1024));
		_frontBoot = Cut(new(497, 912), new(615, 912), new(615, 1024), new(497, 1024));
		_sleeve = new Node2D();
		AddChild(_sleeve);
		_sleeve.Draw += DrawSleeve;
		_armour = new();
		_torso = Cut(_armour.Vertices);
		_torso.Polygons = _armour.Cells;
		// Reveal the cape and side of the cuirass as the near arm lifts. Sample the
		// adjacent folds and plates of the same texture, behind the moving elbow.
		_lining = new Node2D();
		_torso.AddChild(_lining);
		var cape = Cut(new(346, 590), new(394, 604), new(390, 797), new(342, 793));
		cape.UV = [new(333, 664), new(346, 661), new(352, 800), new(320, 796)];
		cape.Reparent(_lining, false);
		var plate = Cut(new(380, 592), new(453, 598), new(444, 787), new(365, 785));
		plate.UV = [new(448, 587), new(507, 593), new(487, 796), new(448, 792)];
		plate.Color = new(.77f, .77f, .8f);
		plate.Reparent(_lining, false);
		_upperArm = Cut(new(352, 568), new(445, 584), new(426, 660), new(385, 689), new(349, 665), new(339, 627));
		_forearm = Cut(new(349, 645), new(390, 632), new(421, 646), new(428, 722), new(371, 737));
		_weapon = Cut(new(650, 0), new(1024, 0), new(1024, 1024), new(623, 1024),
			new(623, 870), new(630, 700), new(648, 664), new(648, 634), new(668, 602), new(650, 597));
		_hand = Cut(new(365, 717), new(419, 709), new(436, 743), new(431, 767), new(407, 778),
			new(379, 773), new(366, 757));
		_ghostBody = [new(230, 0), new(650, 0), new(650, 664), new(624, 700), new(624, 990), new(230, 990)];
		_ghostWeapon = _weapon.Polygon;
		_bodyUv = System.Array.ConvertAll(_ghostBody, p => p / 1024);
		_weaponUv = System.Array.ConvertAll(_ghostWeapon, p => p / 1024);
		Visible = false;
	}

	private Polygon2D Cut(params Vector2[] polygon)
	{
		var piece = new Polygon2D { Polygon = polygon, UV = polygon };
		AddChild(piece);
		_pieces.Add(piece);
		return piece;
	}

	private void DrawSleeve()
	{
		_sleeve.DrawLine(Vector2.Zero, Vector2.Right, new("121318"), 62);
		_sleeve.DrawLine(Vector2.Zero, Vector2.Right, new("34363c"), 51);
		_sleeve.DrawLine(new(0, -13), new(1, -13), new("565960"), 5);
		for (int i = 1; i < 6; i++)
		{
			float x = .16f * i;
			_sleeve.DrawRect(new(x, -27, .036f, 54), new("1a1b20"));
			_sleeve.DrawRect(new(x + .036f, -18, .012f, 27), new("73706b"));
		}
	}

	internal void Play(Gesture move, Color light)
	{
		_charge = 0;
		_advance = 1;
		_move = move;
		_start = _pose;
		_elapsed = 0;
		_light = light;
	}

	internal void Aim(Vector2 target)
	{
		if (_move != Gesture.Dash) return;
		// Keep the head to the left of the card shown at the centre during auto-play.
		float leftEdge = GetViewportRect().GetCenter().X - 157;
		float room = (_sprite.GetGlobalTransformWithCanvas().AffineInverse() * new Vector2(leftEdge, 0)).X;
		_advance = SpearPose.DashScale(_sprite.ToLocal(target).X, room);
	}

	internal void Charge(float duration, bool releaseOnAttack)
	{
		_charge = duration;
		_chargeTime = 0;
		_releaseOnAttack = releaseOnAttack;
	}

	internal void Trigger(string trigger)
	{
		// BeforeCardPlayed also covers cards that issue no animation command.
		// Do not restart that wind-up when the vanilla AttackCommand arrives.
		if (trigger == "Hit") Play(Gesture.Recoil, new("ff9c75"));
		else if (trigger == "Revive") Play(Gesture.Rise, new("ffe6a0"));
		else if (trigger == "Attack" && _charge > 0)
		{
			if (_releaseOnAttack) Play(_move, _light);
		}
		else if (_elapsed >= SpearPose.Contact && trigger == "Attack")
		{
			bool chaining = _elapsed < SpearPose.Duration;
			Gesture next = !chaining ? Gesture.Thrust : _move switch
			{
				Gesture.Thrust or Gesture.Dash => Gesture.Sweep,
				Gesture.Sweep => Gesture.RisingCut,
				Gesture.Volley => Gesture.Volley,
				_ => Gesture.Thrust
			};
			Play(next, chaining ? _light : Motif.Spear.Tint());
		}
		else if (_elapsed >= SpearPose.Contact && trigger is "Cast" or "PowerUp") Play(Gesture.Invoke, Motif.Fan.Tint());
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
			foreach (var piece in _pieces) piece.Texture = texture;
			Modulate = _original;
			_showing = Visible = true;
		}
		_time += (float)delta;
		if (_charge > 0)
		{
			_chargeTime += (float)delta;
			var crouch = new SpearPose(new(-35, 41), .075f, new(15, -19),
				1.04f + Mathf.Sin(_time * 7) * .03f, 68);
			_pose = SpearPose.Mix(_start, crouch, Mathf.SmoothStep(0, .32f, _chargeTime));
			Apply(_pose, (float)delta);
			QueueRedraw();
			if (_chargeTime >= _charge) Play(_move, _light);
			return;
		}
		bool moving = _elapsed < SpearPose.Duration;
		_elapsed += (float)delta * StagePlayback.Speed;
		var idle = SpearPose.Idle(_time);
		_pose = moving ? Sample(_elapsed) : idle;
		Apply(_pose, (float)delta);
		if (moving) QueueRedraw();
	}

	private SpearPose Sample(float time) =>
		SpearPose.Sample(_move, time, _start, SpearPose.Idle(_time), _advance);

	private void Apply(SpearPose p, float delta)
	{
		Position = p.Travel - new Vector2(512, 512);
		_shadow.Position = new(493 + p.Step * .5f, 963 - p.Travel.Y);
		_shadow.Scale = new(1.1f + p.Step * .002f, .2f);
		_shadow.Modulate = new(Colors.White, Mathf.Clamp(1 + p.Travel.Y * .005f, .35f, 1));
		_armour.Update(p, _time, delta);
		_torso.Polygon = _armour.Vertices;
		var stride = new Vector2(p.Step, -p.Lift);
		_rear.Transform = Leg(435, p.Hip, Vector2.Zero);
		_front.Transform = Leg(538, p.Hip, stride);
		_frontBoot.Transform = Around(new(540, 923), -.005f * p.Lift, new Vector2(540, 923) + stride);
		_rearBoot.Transform = Around(new(461, 971), p.Step * .0009f, new(461, 971));
		_torso.Transform = Around(Waist, p.Lean, Waist + p.Hip);
		Vector2 wrist = _torso.Transform * Grip + p.Reach;
		_weapon.Transform = Around(Grip, p.Spear, wrist);
		Vector2 elbow = _torso.Transform * Cuff;
		_sleeve.Transform = new Transform2D(wrist - elbow, (wrist - elbow).Normalized().Orthogonal() * -1, elbow);
		GripShaft(p);
	}

	private void GripShaft(SpearPose p)
	{
		float hold = Mathf.SmoothStep(.32f, 1.03f, p.Spear);
		bool raised = hold > .001f;
		_lining.Visible = _upperArm.Visible = _forearm.Visible = _hand.Visible = raised;
		if (!raised) return;

		Vector2 baseFist = _torso.Transform * Fist;
		Vector2 shoulder = _torso.Transform * Shoulder;
		// The rear hand slides along the actual shaft. Solve the elbow outside the
		// body so the forearm folds back rather than folding through the chest.
		Vector2 shaft = _weapon.Transform * new Vector2(652, 892);
		Vector2 wrist = baseFist.Lerp(shaft, hold);
		Vector2 arm = wrist - shoulder;
		Vector2 bent = shoulder + arm * .5f - arm.Normalized().Orthogonal()
			* Mathf.Sqrt(Mathf.Max(0, 99 * 99 - arm.LengthSquared() * .25f));
		Vector2 joint = (_torso.Transform * Elbow).Lerp(bent, hold);
		_upperArm.Transform = Segment(Shoulder, Elbow, shoulder, joint);
		_forearm.Transform = Segment(Elbow, Fist, joint, wrist);
		_hand.Transform = Around(Fist, _forearm.Rotation, wrist);
	}

	private static Transform2D Segment(Vector2 a, Vector2 b, Vector2 from, Vector2 to)
	{
		Vector2 axis = b - a;
		float angle = (to - from).Angle() - Mathf.Pi / 2;
		var stretch = new Transform2D(angle, new(1, (to - from).Length() / axis.Length()), 0, Vector2.Zero)
			* new Transform2D(Mathf.Pi / 2 - axis.Angle(), Vector2.Zero);
		stretch.Origin = from - stretch * a;
		return stretch;
	}

	private static Transform2D Around(Vector2 pivot, float angle, Vector2 anchor) =>
		new(angle, anchor - pivot.Rotated(angle));

	private static Transform2D Leg(float x, Vector2 hip, Vector2 step)
	{
		Vector2 knee = new(x, 853);
		Vector2 ankle = new(x, 923);
		return Segment(knee, ankle, knee + hip * .8f + step * .2f, ankle + step);
	}

	public override void _Draw()
	{
		if (!StagePlayback.Effects) return;
		if (_charge > 0)
		{
			DrawCharge();
			return;
		}
		if (_move is Gesture.Dash or Gesture.Sweep or Gesture.RisingCut && _elapsed < SpearPose.Duration)
			DrawWake();
		if (_elapsed is < .022f or >= .32f || _move == Gesture.Recoil) return;
		float alpha = Mathf.Sin((_elapsed - .022f) * Mathf.Pi / .298f);
		Vector2 tip = _weapon.Transform * Tip;
		if (_move is Gesture.Thrust or Gesture.Sweep or Gesture.Volley or Gesture.Dash or Gesture.RisingCut)
		{
			// Draw behind the weapon. Sample the same curved tip path as the blade.
			Vector2 prev = tip;
			// At a reversal both sides meet at a point, avoiding a square cap on the arc.
			Vector2 edge = Vector2.Zero;
			Vector2 direction = Vector2.Zero;
			for (int i = 1; i <= 24; i++)
			{
				float sampleTime = Mathf.Max(0, _elapsed - i * .004f);
				var p = Sample(sampleTime);
				Vector2 point = Around(Waist, p.Lean, Waist + p.Hip) * Grip + p.Reach +
					(Tip - Grip).Rotated(p.Spear) + p.Travel - _pose.Travel;
				float fade = (1 - i / 25f) * Mathf.SmoothStep(0, .055f, sampleTime);
				Vector2 segment = point - prev;
				if (segment.LengthSquared() < .01f) continue;
				if (segment.Dot(direction) < 0) edge = Vector2.Zero;
				direction = segment;
				float speed = Mathf.SmoothStep(0, 12, segment.Length());
				Vector2 next = (Tip - Grip).Rotated(p.Spear).Normalized() * (90 * fade * speed);
				_ink.Ribbon(prev, point, edge, next, new(_light, alpha * .75f * fade));
				_ink.Ribbon(prev, point, edge * .13f, next * .13f, new(Colors.FloralWhite, alpha * fade));
				prev = point;
				edge = next;
			}
		}
		_ink.Spark(tip, 87 * alpha, new(_light, alpha), _elapsed * 4);
		_ink.Spark(tip, 55 * alpha, new(Colors.White, alpha), _elapsed * 4 + .8f);
	}

	private void DrawWake()
	{
		// Sample the animation timeline, not previous frames, so the trail has the same
		// length at 30 and 144 Hz. Draw in local space as the actor traverses the stage.
		for (int i = 3; i > 0; i--)
		{
			float sample = _elapsed - i * .026f;
			if (sample < 0) continue;
			SpearPose echo = Sample(sample);
			Vector2 offset = echo.Travel - _pose.Travel;
			float strength = Mathf.Min(1, offset.Length() / 132) * (4 - i) * .155f;
			if (strength < .035f) continue;
			_ghostTint[0] = new(_light, strength);
			var body = Around(Waist, echo.Lean, Waist + echo.Hip + offset);
			DrawSetTransformMatrix(body);
			DrawPolygon(_ghostBody, _ghostTint, _bodyUv, _torso.Texture);
			DrawSetTransformMatrix(Around(Grip, echo.Spear, body * Grip + echo.Reach));
			DrawPolygon(_ghostWeapon, _ghostTint, _weaponUv, _weapon.Texture);
		}
		DrawSetTransform(Vector2.Zero);
		float speed = (_pose.Travel.X - Sample(Mathf.Max(0, _elapsed - .042f)).Travel.X);
		if (Mathf.Abs(speed) < 18) return;
		for (int i = 0; i < 9; i++)
		{
			Vector2 end = new(515 + i % 3 * 73, 225 + i * 87);
			Vector2 start = end - new Vector2(speed * (1.3f + i % 4 * .35f), 9);
			_ink.Taper(start, end, 5 + i % 4, new(_light, Mathf.Min(.66f, Mathf.Abs(speed) / 455)));
		}
	}

	private void DrawCharge()
	{
		Vector2 tip = _weapon.Transform * Tip;
		float strength = Mathf.Clamp(_chargeTime / _charge, 0, 1);
		for (int i = 0; i < 12; i++)
		{
			float age = (_chargeTime * 1.7f + i * .37f) % 1;
			Vector2 dir = Vector2.FromAngle(i * 2.4f + _time);
			_ink.Taper(tip + dir * (380 * (1 - age)), tip + dir * (220 * (1 - age)), 8,
				new(_light, Mathf.Sin(age * Mathf.Pi)));
		}
		_ink.Spark(tip, 60 + 120 * strength, _light, _time * 3);
		_ink.Spark(tip, 35 + 55 * strength, Colors.White, -_time);
	}

	public override void _ExitTree() => Restore();

	private void Restore()
	{
		if (!_showing) return;
		_showing = Visible = false;
		_charge = 0;
		_elapsed = SpearPose.Duration;
		if (GodotObject.IsInstanceValid(_sprite)) _sprite.SelfModulate = _original;
	}
}

/// <summary>A continuous UV grid keeps the neck and cape attached while the helmet tracks the target.</summary>
internal sealed class ArmourMesh
{
	private readonly Vector2[] _rest;
	internal readonly Vector2[] Vertices;
	internal readonly Godot.Collections.Array Cells = new();
	internal Vector2 Face { get; private set; }
	private float _previous, _drag;

	internal ArmourMesh()
	{
		int[] columns = [0, 278, 330, 384, 492, 590, 650];
		int[] rows = [0, 171, 332, 440, 488, 574, 664, 700, 795, 872, 884];
		// The final row stops at the slit between the legs.
		int stride = columns.Length;
		_rest = new Vector2[(rows.Length - 1) * stride + 5];
		for (int i = 0; i < _rest.Length; i++)
		{
			int x = columns[i % stride], y = rows[i / stride];
			_rest[i] = new(y >= 700 ? Mathf.Min(630, x) : x, y);
			if (i >= stride && i % stride != 0)
				Cells.Add(new int[] { i - stride - 1, i - stride, i, i - 1 });
		}
		Vertices = (Vector2[])_rest.Clone();
	}

	internal void Update(SpearPose pose, float time, float delta)
	{
		float x = pose.Travel.X + pose.Hip.X + pose.Lean * 360;
		float wind = Mathf.Clamp((x - _previous) / Mathf.Max(.001f, delta) * .022f, -34, 76);
		_previous = x;
		_drag = Mathf.Lerp(_drag, wind, 1 - Mathf.Exp(-delta * 17));
		float nod = -.42f * pose.Lean + .009f * Mathf.Sin(time * 2.4f - 1.2f);
		Vector2 neck = new(498, 467);
		var tilt = new Transform2D(nod, neck - neck.Rotated(nod));
		Face = tilt * new Vector2(596, 396);
		for (int i = 0; i < Vertices.Length; i++)
		{
			var v = _rest[i];
			var point = v.Lerp(tilt * v, 1 - Mathf.SmoothStep(431, 521, v.Y));
			if (v.X < 384)
			{
				float cloth = Mathf.SmoothStep(632, 884, v.Y);
				float hair = Mathf.SmoothStep(154, 551, v.Y) * (1 - Mathf.SmoothStep(574, 663, v.Y));
				float weight = (cloth + hair * .65f) * (1 - Mathf.SmoothStep(278, 384, v.X));
				point.X -= weight * (_drag + 9 * Mathf.Sin(time * 3.3f - v.Y * .013f));
				point.Y -= weight * Mathf.Abs(_drag) * .46f;
			}
			Vertices[i] = point;
		}
	}
}
