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
	private static readonly Vector2 Waist = new(500, 838);
	private static readonly Vector2 Shoulder = new(402, 553);
	private static readonly Vector2 Elbow = new(389, 662);
	private static readonly Vector2 Fist = new(400, 744);
	private readonly List<Polygon2D> _pieces = [];
	private readonly Color[] _ghostTint = new Color[1];
	private Vector2[] _ghostBody = null!, _bodyUv = null!, _ghostWeapon = null!, _weaponUv = null!;
	private Sprite2D _sprite = null!;
	private Polygon2D _torso = null!, _rear = null!, _front = null!;
	private ArmourMesh _armour = null!;
	private Node2D _shadow = null!;
	private Polygon2D _thigh = null!;
	private Polygon2D _rearBoot = null!, _frontBoot = null!, _upperArm = null!, _forearm = null!, _hand = null!;
	private Node2D _lining = null!;
	private Polygon2D _leftUpper = null!, _leftFore = null!, _grip = null!, _secondGrip = null!;
	private Polygon2D _shaft = null!, _tail = null!, _blade = null!;
	private Node2D _cloak = null!, _palm = null!, _frontLight = null!;
	private readonly Vector2[] _quad = new Vector2[4];
	private Vector2 _castingHand;
	private float _strikeRate = 1, _chainAt, _grace;
	private int _thunderHit;
	private StageInk _ink = null!;
	private Color _original;
	private Gesture _move;
	private Color _light;
	private SpearPose _pose, _start;
	private float _time, _elapsed = SpearPose.Duration;
	private bool _showing;
	private float _advance = 1, _charge, _chargeTime;
	private bool _releaseOnAttack;

	internal Vector2? TipPosition => _showing ? ToGlobal(_pose.Tip) : null;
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
		_thigh = Cut(new(393, 821), new(485, 821), new(480, 864), new(458, 883), new(422, 882), new(394, 864));
		_front = Cut(new(501, 850), new(573, 850), new(573, 931), new(501, 931));
		_rearBoot = Cut(new(380, 912), new(491, 912), new(491, 1024), new(380, 1024));
		_frontBoot = Cut(new(497, 912), new(615, 912), new(615, 1024), new(497, 1024));
		_leftUpper = UpperArm();
		_leftFore = Forearm();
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
		_cloak = new Node2D();
		_torso.AddChild(_cloak);
		_cloak.Draw += DrawCloak;
		_upperArm = UpperArm();
		_forearm = Forearm();
		// Sample a clean section of the wooden shaft. The source fist belongs
		// to the hand rig, so it never turns into a third hand on a pass.
		_shaft = Strip(-248, 365, 14, 285, 588);
		_tail = Strip(-346, -242, 25, 878, 981);
		_blade = Strip(350, 632, 41, 11, 292);
		_grip = GrippingHand();
		_secondGrip = GrippingHand();
		_hand = Cut(new(365, 717), new(419, 709), new(436, 743), new(431, 767), new(407, 778),
			new(379, 773), new(366, 757));
		_ghostBody = [new(230, 0), new(650, 0), new(650, 664), new(624, 700), new(624, 990), new(230, 990)];
		_ghostWeapon = [new(650, 0), new(810, 0), new(725, 603), new(667, 603)];
		_palm = new Node2D();
		AddChild(_palm);
		_palm.Draw += DrawPalm;
		_frontLight = new Node2D { Material = Material };
		AddChild(_frontLight);
		_frontLight.Draw += DrawForeground;
		_frontInk = new(_frontLight);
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

	private Polygon2D UpperArm() => Cut(new(352, 568), new(391, 490), new(445, 492), new(472, 519),
		new(446, 593), new(421, 670), new(385, 689), new(349, 665), new(339, 627));

	private Polygon2D Forearm() => Cut(new(349, 645), new(390, 632), new(421, 646), new(428, 722), new(371, 737));

	private Polygon2D GrippingHand() => Cut(new(651, 634), new(662, 615), new(675, 604), new(688, 604),
		new(695, 615), new(711, 610), new(721, 624), new(716, 659), new(705, 676), new(682, 676), new(657, 666));

	private static Vector2 PoleUv(float y, float offset) => new(684 - (y - 638) * .125f + offset, y);
	private Polygon2D Strip(float from, float to, float halfWidth, float top, float bottom)
	{
		var part = Cut(PoleUv(bottom, -halfWidth), PoleUv(top, -halfWidth), PoleUv(top, halfWidth), PoleUv(bottom, halfWidth));
		Project(part, default, from, to, halfWidth);
		return part;
	}

	private void Project(Polygon2D part, SpearPose p, float from, float to, float width)
	{
		Vector2 a = p.Shaft(from), b = p.Shaft(to);
		Vector2 normal = (b - a).Normalized().Orthogonal() * width;
		_quad[0] = a + normal * p.Perspective(from);
		_quad[1] = b + normal * p.Perspective(to);
		_quad[2] = b - normal * p.Perspective(to);
		_quad[3] = a - normal * p.Perspective(from);
		part.Polygon = _quad;
	}

	internal void Play(Gesture move, Color light)
	{
		_charge = _chainAt = _grace = 0;
		_thunderHit = 0;
		_strikeRate = move == Gesture.Slam ? SpearPose.Contact / SpearPose.HeavyContact : 1;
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

	internal void Thunder()
	{
		_thunderHit = 1;
		_strikeRate = SpearPose.Contact / SpearPose.HeavyContact;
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
			if (_releaseOnAttack) Play(Gesture.Slam, _light);
			else _charge = _chargeTime + _charge + (SpearPose.Contact - SpearPose.HeavyContact) / StagePlayback.Speed;
		}
		else if (trigger == "Attack" && _thunderHit > 0)
		{
			if (_thunderHit == 1)
			{
				_thunderHit = 2;
				return;
			}
			// The first hit meets the centre of the arc. Finish sweeping towards
			// the viewer during the opening part of the second attack's delay.
			_thunderHit = 0;
			_chainAt = Mathf.Clamp(SpearPose.Follow - _elapsed, 0, SpearPose.Follow - SpearPose.Contact);
			if (_chainAt <= 0) Play(Gesture.Slam, _light);
			else _strikeRate = SpearPose.Contact / (SpearPose.HeavyContact - _chainAt);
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
			var crouch = SpearPose.Charge with { Spear = 1.12f + Mathf.Sin(_time * 7) * .03f };
			_pose = SpearPose.Mix(_start, crouch, Mathf.SmoothStep(0, .32f, _chargeTime));
			Apply(_pose, (float)delta);
			QueueRedraw();
			if (_chargeTime >= _charge + (_releaseOnAttack ? .5f : 0)) Play(Gesture.Slam, _light);
			return;
		}
		bool moving = _elapsed < SpearPose.Duration;
		float step = (float)delta * StagePlayback.Speed;
		if (_chainAt > 0)
		{
			float sweep = Mathf.Min(step, _chainAt);
			_elapsed += sweep;
			_chainAt -= sweep;
			step -= sweep;
			if (_chainAt <= 0)
			{
				float rate = _strikeRate;
				_pose = Sample(SpearPose.Follow);
				Play(Gesture.Slam, _light);
				_strikeRate = rate;
			}
		}
		if (_elapsed < SpearPose.Contact)
		{
			float wind = Mathf.Min(step, (SpearPose.Contact - _elapsed) / _strikeRate);
			_elapsed += wind * _strikeRate;
			step -= wind;
		}
		_elapsed += step;
		// One damage command can wait for a separate hit reaction on each enemy.
		// Hold at the end of the sweep briefly rather than rewinding on hit two.
		if (_thunderHit == 2 && _elapsed > SpearPose.Follow && _grace < .18f)
		{
			_grace += _elapsed - SpearPose.Follow;
			_elapsed = SpearPose.Follow;
		}
		if (_elapsed >= SpearPose.Duration) _thunderHit = 0;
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
		_shadow.Position = new(493 + (p.Step + p.RearStep) * .5f, 963 - p.Travel.Y);
		_shadow.Scale = new(1.1f + (p.Step + p.RearStep) * .0016f, .2f);
		_shadow.Modulate = new(Colors.White, Mathf.Clamp(1 + p.Travel.Y * .003f, .35f, 1));
		_armour.Update(p, _time, delta);
		_torso.Polygon = _armour.Vertices;
		var stride = new Vector2(p.Step, -p.Lift);
		var rearStride = new Vector2(p.RearStep, -p.RearLift);
		// In a passing step the knee leads the ankle. Keep a short shin under
		// the knee and extend the folded trousers from underneath the skirt.
		float passing = Mathf.SmoothStep(32, 242, p.RearStep);
		Vector2 ankle = new Vector2(435, 923) + rearStride;
		Vector2 knee = (new Vector2(435, 853) + p.Hip * .8f + rearStride * .2f)
			.Lerp(ankle + new Vector2(-17, -83), passing);
		_rear.Transform = Segment(new(435, 853), new(435, 923), knee, ankle);
		_thigh.Visible = passing > .01f;
		if (_thigh.Visible)
			_thigh.Transform = Segment(new(439, 821), new(439, 866), new Vector2(494, 796) + p.Hip, knee);
		_front.Transform = Leg(538, p.Hip, stride);
		_frontBoot.Transform = Around(new(540, 923), -.005f * p.Lift, new Vector2(540, 923) + stride);
		_rearBoot.Transform = Around(new(448, 923), p.Step * .0009f - p.RearLift * .005f, new Vector2(448, 923) + rearStride);
		_torso.Transform = Around(Waist, p.Lean, Waist + p.Hip);
		Project(_shaft, p, -248, 365, 14);
		Project(_tail, p, -346, -242, 25);
		Project(_blade, p, 350, 632, 41);
		_blade.ShowBehindParent = p.Yaw < -.6f;
		_tail.ShowBehindParent = p.Yaw > .6f;
		_cloak.Visible = p.Turn > .025f;
		if (_cloak.Visible) _cloak.QueueRedraw();
		GripShaft(p);
		if (p.Palm > 0 || _elapsed < SpearPose.Duration || _frontLight.Visible)
		{
			_frontLight.Visible = StagePlayback.Effects && _elapsed < SpearPose.Duration &&
				(p.Palm > 0 || _move == Gesture.Slam || _move == Gesture.Sweep);
			_frontLight.QueueRedraw();
		}
	}

	private void GripShaft(SpearPose p)
	{
		var body = _torso.Transform;
		Vector2 left = p.Wrist.Lerp(body * new Vector2(320, 675), Mathf.SmoothStep(.12f, 1, p.Pass));
		Vector2 leftShoulder = body * new Vector2(560 - 135 * p.Turn, 551);
		Vector2 elbow = Bend(leftShoulder, left, 106);
		_leftUpper.Transform = Segment(Shoulder, Elbow, leftShoulder, elbow);
		_leftFore.Transform = Segment(Elbow, Fist, elbow, left);
		float angle = Mathf.Clamp(p.Spear, -.25f, 1.56f);
		_grip.Transform = Around(new(684, 638), angle * (1 - p.Pass), left);
		_grip.Visible = p.Pass < .52f;

		float reach = Mathf.Max(p.Hold, p.Palm);
		_lining.Visible = _upperArm.Visible = _forearm.Visible = reach > .001f;
		_hand.Visible = (reach > .001f && p.Hold < .6f && p.Palm < .58f) || p.Pass >= .52f;
		_secondGrip.Visible = p.Hold >= .6f;
		_palm.Visible = p.Palm >= .58f;
		if (reach <= .001f) return;

		Vector2 shoulder = body * (Shoulder + new Vector2(p.Turn * 182, 6 * reach));
		Vector2 rest = body * Fist;
		_castingHand = rest.Lerp(body * new Vector2(215, 404), p.Palm) + new Vector2(-52, 4) * Mathf.Sin(p.Palm * Mathf.Pi);
		Vector2 wrist = _castingHand.Lerp(p.RearGrip, p.Hold);
		Vector2 joint = (body * Elbow).Lerp(Bend(shoulder, wrist, 116), reach);
		_upperArm.Transform = Segment(Shoulder, Elbow, shoulder, joint);
		_forearm.Transform = Segment(Elbow, Fist, joint, wrist);
		_hand.Transform = p.Pass >= .52f ? Around(Fist, .52f, left) : Around(Fist, _forearm.Rotation, wrist);
		_hand.ShowBehindParent = p.Pass >= .52f;
		_secondGrip.Transform = Around(new(684, 638), angle - .19f, wrist);
		_secondGrip.Scale *= p.Perspective(-206 * (1 - p.Pass));
		_secondGrip.Position += wrist - _secondGrip.Transform * new Vector2(684, 638);
		if (_palm.Visible) _palm.Position = wrist;
	}

	private static Vector2 Bend(Vector2 shoulder, Vector2 wrist, float length)
	{
		Vector2 arm = wrist - shoulder;
		return shoulder + arm * .5f - arm.Normalized().Orthogonal()
			* Mathf.Sqrt(Mathf.Max(0, length * length - arm.LengthSquared() * .25f));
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
		if (_move == Gesture.Dash && _elapsed < SpearPose.Duration)
			DrawWake();
		if (_elapsed is < .022f or >= .32f || _move == Gesture.Recoil) return;
		float alpha = Mathf.Sin((_elapsed - .022f) * Mathf.Pi / .298f);
		Vector2 tip = _pose.Tip;
		if (_move is Gesture.Invoke or Gesture.Brace or Gesture.Sweep) return;
		if (_move is Gesture.Thrust or Gesture.RisingCut && _elapsed < SpearPose.WindUp) return;
		if (_move == Gesture.Thrust && _elapsed is > .13f and < .255f)
		{
			var tail = _pose.Shaft(85);
			float speed = Mathf.SmoothStep(0, 145, tip.X - Sample(_elapsed - .055f).Tip.X);
			_ink.Taper(tail, tip, 21 * speed, new(_light, speed * .86f), .68f);
			_ink.Taper(tail + new Vector2(-65, 21), tip, 6 * speed, new(Colors.White, speed * .7f));
		}
		if (_move is Gesture.Thrust or Gesture.Slam or Gesture.Volley or Gesture.Dash or Gesture.RisingCut)
		{
			// Draw behind the weapon. Sample the same curved tip path as the blade.
			Vector2 prev = tip;
			// At a reversal both sides meet at a point, avoiding a square cap on the arc.
			Vector2 edge = Vector2.Zero;
			Vector2 direction = Vector2.Zero;
			for (int i = 1; i <= 24; i++)
			{
				float sampleTime = Mathf.Max(0, _elapsed - i * .004f);
				if (sampleTime < SpearPose.WindUp && _move is Gesture.Thrust or Gesture.RisingCut) break;
				var p = Sample(sampleTime);
				Vector2 point = p.Tip + p.Travel - _pose.Travel;
				float fade = (1 - i / 25f) * Mathf.SmoothStep(0, .055f, sampleTime);
				Vector2 segment = point - prev;
				if (segment.LengthSquared() < .01f) continue;
				if (segment.Dot(direction) < 0) edge = Vector2.Zero;
				direction = segment;
				float speed = Mathf.SmoothStep(0, 12, segment.Length());
				Vector2 next = (p.Tip - p.Wrist).Normalized() * (90 * fade * speed);
				_ink.Ribbon(prev, point, edge, next, new(_light, alpha * .75f * fade));
				_ink.Ribbon(prev, point, edge * .13f, next * .13f, new(Colors.FloralWhite, alpha * fade));
				prev = point;
				edge = next;
			}
		}
		_ink.Spark(tip, 87 * alpha, new(_light, alpha), _elapsed * 4);
		_ink.Spark(tip, 55 * alpha, new(Colors.White, alpha), _elapsed * 4 + .8f);
	}

	private StageInk _frontInk = null!;
	private readonly Vector2[] _fold = new Vector2[4];
	private readonly Color[] _foldColor = new Color[4];

	private void DrawCloak()
	{
		float turn = _pose.Turn;
		// One continuous fan of shaded fabric. Pin the collar to the pauldrons,
		// let the heavy outer edge follow the recovering shoulder.
		Vector2 lastTop = default, lastHem = default;
		Color previous = default;
		for (int i = 0; i <= 36; i++)
		{
			float t = i / 36f;
			float fold = Mathf.Cos(26 * t + 1.9f * Mathf.Sin(t * 7));
			float lift = (1 - t) * (146 + 24 * Mathf.Sin(_time * 8)) * turn;
			Vector2 collar = new(357 + 239 * t * turn, 468 + 44 * Mathf.Sin(Mathf.Pi * t));
			Vector2 hem = new(297 - lift + t * 344 * turn, 844 - lift * .52f - 67 * t * turn - turn * (11 * fold + 28 * Mathf.Sin(5.7f * t)) + 22 * t);
			var shade = new Color(.082f, .087f, .105f).Lightened(.067f * fold + .031f * Mathf.Sin(t * 12));
			if (i > 0)
			{
				_fold[0] = lastTop; _fold[1] = collar; _fold[2] = hem; _fold[3] = lastHem;
				_foldColor[0] = previous.Lightened(.084f); _foldColor[1] = shade.Lightened(.084f);
				_foldColor[2] = shade; _foldColor[3] = previous;
				_cloak.DrawPrimitive(_fold, _foldColor, System.Array.Empty<Vector2>());
				_cloak.DrawLine(lastHem, hem, new("100f15"), 5, true);
				_cloak.DrawLine(lastHem.Lerp(lastTop, .048f), hem.Lerp(collar, .048f), new("797068"), 2, true);
			}
			lastTop = collar; lastHem = hem; previous = shade;
		}
	}

	private void DrawPalm()
	{
		// Splayed fingertips, palm up. Outline neighbours together at the knuckles.
		Vector2[] tips = [new(-43, -43), new(-30, -62), new(-12, -74), new(10, -70), new(48, -46)];
		for (int layer = 0; layer < 2; layer++)
		{
			Color flesh = layer == 0 ? new("221814") : new("b2734d");
			_palm.DrawCircle(new(0, -13), layer == 0 ? 37 : 32, flesh);
			for (int i = 0; i < tips.Length; i++)
			{
				Vector2 root = new((i - 2) * 12, -22);
				Vector2 joint = root.Lerp(tips[i], .57f) + new Vector2((i - 2) * 4, 0);
				float radius = (layer == 0 ? 11 : 8) + (i == 4 ? 2 : 0);
				_palm.DrawLine(root, joint, flesh, 2 * radius, true);
				_palm.DrawCircle(joint, radius, flesh);
				_palm.DrawLine(joint, tips[i], flesh, 2 * radius, true);
				_palm.DrawCircle(tips[i], radius, flesh);
				if (layer == 1)
				{
					_palm.DrawLine(root, joint, new("dda075"), radius * 1.25f, true);
					_palm.DrawLine(joint, tips[i], new("efb88c"), radius * 1.35f, true);
					_palm.DrawLine(joint + new Vector2(-5, 0), joint + new Vector2(4, 1), new("945439"), 2, true);
				}
			}
		}
		_palm.DrawCircle(new(2, -21), 25, new("d79466"));
		_palm.DrawCircle(new(17, -16), 14, new("e4aa7b"));
		_palm.DrawArc(new(-10, -42), 29, .29f, 1.83f, 8, new("824c37"), 4, true);
		_palm.DrawArc(new(30, -9), 29, 2.74f, 3.85f, 7, new("92543c"), 3, true);
		for (int i = 0; i < tips.Length; i++) _palm.DrawCircle(tips[i] + new Vector2(-2, -1), 5, new("ffd2a2"));
	}

	private void DrawForeground()
	{
		if (!StagePlayback.Effects) return;
		if (_pose.Palm > .55f)
		{
			float strength = Mathf.SmoothStep(.55f, 1, _pose.Palm);
			Vector2 center = _castingHand + new Vector2(-15, -139);
			_frontInk.Spark(center, 106 * strength, new(_light, strength), _time * 3);
			_frontInk.Spark(center, 48 * strength, new(Colors.White, strength), -_time * 3);
			for (int i = 0; i < 3; i++)
				_frontInk.Arc(center, 68 * strength, _time * 6 + i * 2.094f, 1.71f, 7, new(_light, strength));
		}
		if (_move == Gesture.Sweep && _elapsed >= SpearPose.WindUp && _elapsed < SpearPose.Follow + .09f)
		{
			// A ribbon swept out by a radial interval of the blade in the XZ plane.
			float end = Mathf.Min(_elapsed, SpearPose.Follow);
			float start = Mathf.Max(SpearPose.WindUp, _elapsed - .112f);
			var prior = Sample(start);
			for (int i = 1; i <= 32; i++)
			{
				float t = i / 32f;
				var next = Sample(Mathf.Lerp(start, end, t));
				float fade = t * (1 - Mathf.SmoothStep(SpearPose.Follow, SpearPose.Follow + .09f, _elapsed));
				Vector2 a = prior.Tip + prior.Travel - _pose.Travel;
				Vector2 b = next.Tip + next.Travel - _pose.Travel;
				Vector2 edgeA = (prior.Tip - prior.Shaft(455)) * t;
				Vector2 edgeB = (next.Tip - next.Shaft(455)) * t;
				_frontInk.Ribbon(a, b, edgeA, edgeB, new(_light, .55f * fade));
				_frontInk.Ribbon(a, b, edgeA * .13f, edgeB * .13f, new(Colors.White, fade));
				_frontInk.Stroke(a - edgeA * .67f, b - edgeB * .67f, 3, 3, new(_light, fade));
				prior = next;
			}
		}
		if (_move != Gesture.Slam || _elapsed < SpearPose.Contact) return;
		float age = (_elapsed - SpearPose.Contact) / .27f;
		if (age >= 1) return;
		Vector2 contact = Sample(SpearPose.Contact).Tip;
		_frontLight.DrawSetTransform(contact, 0, new(1, .14f));
		_frontInk.Arc(Vector2.Zero, 80 + 410 * Mathf.Sqrt(age), 0, Mathf.Tau, 39, new(_light, 1 - age));
		_frontLight.DrawSetTransform(Vector2.Zero);
		for (int i = 0; i < 15; i++)
		{
			Vector2 dir = Vector2.FromAngle(-.1f - i * .205f);
			Vector2 point = contact + dir * ((210 + i % 4 * 80) * Mathf.Sqrt(age)) + Vector2.Down * (age * age * 119);
			_frontInk.Taper(point - dir * 85 * (1 - age), point, 12 * (1 - age), new(_light, 1 - age));
		}
		_frontInk.Spark(contact, 185 * (1 - age), new(Colors.White, 1 - age), 0);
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
			DrawSetTransformMatrix(Around(new(684, 638), echo.Spear, echo.Wrist + offset));
			DrawPolygon(_ghostWeapon, _ghostTint, _weaponUv, _blade.Texture);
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
		Vector2 tip = _pose.Tip;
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
		_charge = _chainAt = 0;
		_thunderHit = 0;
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
		int[] columns = [0, 278, 330, 384, 450, 495, 542, 590, 650];
		int[] rows = [0, 171, 332, 440, 488, 574, 664, 700, 795, 872, 884];
		// The final row stops at the slit between the legs.
		int stride = columns.Length;
		_rest = new Vector2[(rows.Length - 1) * stride + 7];
		for (int i = 0; i < _rest.Length; i++)
		{
			int x = columns[i % stride], y = rows[i / stride];
			_rest[i] = new(y is >= 574 and <= 664 && x == 650 ? 598 : y >= 700 ? Mathf.Min(630, x) : x, y);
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
		Face = tilt * new Vector2(596 + 37 * pose.Turn, 396);
		for (int i = 0; i < Vertices.Length; i++)
		{
			var v = _rest[i];
			var point = v.Lerp(tilt * v, 1 - Mathf.SmoothStep(431, 521, v.Y));
			// The helmet rotates less than the shoulders: eyes stay on the target.
			float skull = 1 - Mathf.SmoothStep(419, 488, v.Y);
			float cheek = 1 - Mathf.Abs(v.X - 450) / 228;
			float wrap = 26 + 67 * Mathf.SmoothStep(120, 350, v.Y);
			point.X += pose.Turn * skull * wrap * Mathf.Max(0, cheek);
			if (v.X <= 330)
			{
				float plume = Mathf.SmoothStep(138, 552, v.Y) * (1 - Mathf.SmoothStep(555, 648, v.Y));
				point.X -= pose.Turn * plume * 87;
				point.Y -= pose.Turn * plume * 54;
			}
			point.X -= 36 * pose.Turn * Mathf.SmoothStep(465, 575, v.Y) * Mathf.SmoothStep(450, 610, v.X);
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
