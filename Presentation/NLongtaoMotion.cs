#nullable enable
using Godot;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;

namespace Squ.Presentation;

/// <summary>Render the fighter within the original sprite's local coordinates.
/// Ritsu keeps ownership of the sprite, death frames and hitbox.</summary>
internal partial class NLongtaoMotion : Node2D
{
	internal const string LayerName = "SquMotion";
	private Sprite2D _sprite = null!;
	private Node2D _shadow = null!, _frontLight = null!;
	private StageInk _ink = null!, _frontInk = null!;
	private SoldierStage? _stage;
	private Vector2 _castingHand, _foot;
	private float _strikeRate = 1, _chainAt, _grace;
	private int _thunderHit;
	private Color _original;
	private Gesture _move;
	private FlurryBeat _beat;
	private AttackCommand? _flurry;
	private SpearPose? _lastJab;
	private Color _light;
	private SpearPose _pose, _start;
	private float _time, _elapsed = SpearPose.Duration;
	private bool _showing;
	private float _advance = 1, _charge, _chargeTime;
	private bool _releaseOnAttack;

	internal Vector2? TipPosition => _showing ? ToGlobal(_pose.Tip) : null;

	internal Vector2? FacePosition => _showing ? ToGlobal(_face) : null;
	internal (Vector2 Knees, Vector2 Neck)? HaloAnchors =>
		_showing ? (ToGlobal(_knees), ToGlobal(_neck)) : null;
	// The helmet tucks between the shoulders on an overhead swing. The neck
	// joint stays high, so keep the upper orbit below the visible chin.
	internal static Vector2 HaloCollar(in SoldierPose body) =>
		SoldierStage.Project(body.Neck with { Y = Mathf.Min(body.Neck.Y, body.Head.Y - 156) });
	private Vector2 _face, _knees, _neck;
	internal Sprite2D? Figure => _showing ? _stage?.Illustration : null;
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

		Visible = false;
	}

	private void CreateStage(Texture2D texture)
	{
		_stage = new SoldierStage(this, texture);
		_frontLight = new Node2D { Material = Material };
		AddChild(_frontLight);
		_frontLight.Draw += DrawForeground;
		_frontInk = new(_frontLight);
	}

	internal void Play(Gesture move, Color light, bool quickOrder = false)
	{
		_flurry = null;
		_lastJab = null;
		_charge = _chainAt = _grace = 0;
		_thunderHit = 0;
		_strikeRate = move is Gesture.Slam or Gesture.Flourish || move == Gesture.Volley && !quickOrder && !_pose.CanRepeatOrder
			? SpearPose.Contact / SpearPose.HeavyContact : 1;
		_advance = 1;
		_move = move;
		_start = _pose;
		_elapsed = 0;
		_light = light;
	}

	internal void PlayFlurry(FlurryBeat beat, AttackCommand command, Color light, Vector2? target)
	{
		float advance = _advance;
		SpearPose? previous = !beat.First && _move == Gesture.DashFlurry ? Sample(SpearPose.Contact) : null;
		Play(Gesture.DashFlurry, light);
		_lastJab = previous;
		_flurry = command;
		_beat = beat;
		_strikeRate = SpearPose.Contact / beat.Delay;
		if (beat.First) Aim(target);
		else _advance = advance;
	}

	internal void FinishFlurry(AttackCommand command)
	{
		if (_flurry == command) _flurry = null;
	}

	internal void Aim(Vector2? target)
	{
		if (_move is not (Gesture.Dash or Gesture.DashFlurry)) return;
		// Keep the head to the left of the card shown at the centre during auto-play.
		float leftEdge = GetViewportRect().GetCenter().X - 157;
		float room = (_sprite.GetGlobalTransformWithCanvas().AffineInverse() * new Vector2(leftEdge, 0)).X;
		float distance = target.HasValue ? _sprite.ToLocal(target.Value).X : 1020 + 544;
		_advance = SpearPose.DashScale(distance, room);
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

	internal void Trigger(string trigger, CardModel? attackInPlay)
	{
		// BeforeCardPlayed also covers cards that issue no animation command.
		// Do not restart that wind-up when the vanilla AttackCommand arrives.
		if (trigger == "Hit") Play(Gesture.Recoil, new("ff9c75"));
		else if (trigger == "Revive") Play(Gesture.Rise, new("ffe6a0"));
		else if (trigger == "Attack" && _charge > 0)
		{
			if (_releaseOnAttack) Play(_move, _light);
			// Musou's sweep takes the same time as the attack animation before its fixed wait.
			else _charge += _chargeTime;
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
			// Exhausting a card or waiting for a projectile can outlast the
			// recovery. BeforeCardPlayed starts fresh for each new card.
			bool chaining = attackInPlay != null || _move != Gesture.Volley && _elapsed < SpearPose.Duration;
			Gesture next = chaining ? SpearPose.NextAttack(_move, attackInPlay) : Gesture.Thrust;
			Play(next, chaining ? _light : Motif.Spear.Tint(), quickOrder: SpearPose.QuickOrder(attackInPlay));
		}
		else if (_elapsed >= SpearPose.Contact && trigger is "Cast" or "PowerUp") Play(Gesture.Invoke, Motif.Fan.Tint());
	}

	// Snap a late swing to contact once for the whole group.
	internal void ContactOnImpact(Gesture expected)
	{
		if (!_showing || _move != expected || _charge > 0 ||
			_elapsed is < SpearPose.WindUp or >= SpearPose.Contact) return;
		_elapsed = SpearPose.Contact;
		_pose = Sample(_elapsed);
		Apply(_pose);
		QueueRedraw();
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
			if (_stage == null) CreateStage(texture);
			Modulate = _original;
			_showing = Visible = true;
		}
		_time += (float)delta;
		if (_charge > 0)
		{
			_chargeTime += (float)delta;
			var crouch = SpearPose.Charge with { Spear = 1.12f + Mathf.Sin(_time * 7) * .03f };
			_pose = SpearPose.Mix(_start, crouch, Mathf.SmoothStep(0, .32f, _chargeTime));
			float remaining = _chargeTime - _charge - (_releaseOnAttack ? .5f : 0);
			if (remaining < 0)
			{
				Apply(_pose);
				QueueRedraw();
				return;
			}
			// Keep the card's selected finisher through the charge.
			Play(_move, _light);
			delta = remaining;
		}
		bool moving = _elapsed < SpearPose.Duration;
		float speed = StagePlayback.Speed;
		float step = (float)delta * speed;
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
		// Projectiles keep their flight time in fast mode. Accelerate the
		// salute, then keep pointing through the impact and short follow-ups.
		_elapsed += _move == Gesture.Volley ? step / speed : step;
		// Death effects and reactions can outlast the normal damage wait.
		// Hook.AfterAttack releases the pose even when the last target dies early.
		if (_flurry != null && !_beat.Final)
			_elapsed = Mathf.Min(_elapsed, SpearPose.FlurryReady);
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
		Apply(_pose);
		if (moving) QueueRedraw();
	}

	private SpearPose Sample(float time) =>
		SpearPose.Sample(_move, time, _start, SpearPose.Idle(_time), _advance, _beat);

	private void Apply(SpearPose p)
	{
		Position = p.Travel - new Vector2(512, 512);
		_shadow.Position = new(493 + (p.Step + p.RearStep) * .5f, 963 - p.Travel.Y);
		_shadow.Scale = new(1.1f + (p.Step + p.RearStep) * .0016f, .2f);
		_shadow.Modulate = new(Colors.White, Mathf.Clamp(1 + p.Travel.Y * .003f, .35f, 1));
		var body = new SoldierPose(p);
		_stage!.Update(body, p, _time);
		_castingHand = SoldierStage.Project(body.RightHand);
		bool rightFoot = _move == Gesture.Thrust || _move == Gesture.DashFlurry && _beat.Final;
		_foot = SoldierStage.Project((rightFoot ? body.RightAnkle : body.LeftAnkle) - Vector3.Up * 39);
		_face = SoldierStage.Project(body.Head + body.Skull * new Vector3(0, -85, 141));
		_neck = HaloCollar(body);
		_knees = SoldierStage.Project((body.Knee(true) + body.Knee(false)) * .5f);
		_frontLight.Visible = StagePlayback.Effects && _elapsed < SpearPose.Duration &&
			(p.Palm > 0 || _move is Gesture.Slam or Gesture.Sweep or Gesture.Volley or Gesture.Brace or Gesture.Recoil or Gesture.Flourish);
		if (_frontLight.Visible) _frontLight.QueueRedraw();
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
		if (_move == Gesture.DashFlurry)
		{
			DrawFlurry();
			return;
		}
		if (_move == Gesture.DiagonalCut)
		{
			DrawFootfall();
			DrawDiagonalCut();
			return;
		}
		if (_move is Gesture.Thrust or Gesture.Dash or Gesture.Slam && _elapsed is > .17f and < .35f)
			DrawFootfall();
		if (_move == Gesture.Volley)
		{
			DrawOrder();
			return;
		}
		if (_elapsed is < .022f or >= .32f || _move is Gesture.Recoil or Gesture.Flourish) return;
		float alpha = Mathf.Sin((_elapsed - .022f) * Mathf.Pi / .298f);
		if (_move == Gesture.Slam)
			alpha *= .24f + .76f * Mathf.SmoothStep(SpearPose.WindUp, .157f, _elapsed);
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
		if (_move is Gesture.Thrust or Gesture.Slam or Gesture.Dash or Gesture.RisingCut)
		{
			// Draw behind the weapon. Sample the same curved tip path as the blade.
			Vector2 prev = tip;
			// At a reversal both sides meet at a point, avoiding a square cap on the arc.
			Vector2 edge = Vector2.Zero;
			Vector2 direction = Vector2.Zero;
			for (int i = 1; i <= 24; i++)
			{
				float sampleTime = Mathf.Max(0, _elapsed - i * .004f);
				if (sampleTime < SpearPose.WindUp && (_move is Gesture.Thrust or Gesture.RisingCut ||
					_move == Gesture.Slam && _elapsed >= SpearPose.WindUp)) break;
				var p = Sample(sampleTime);
				var body = new SoldierPose(p);
				Vector2 blade = SoldierStage.Project(body.Shaft(SpearPose.Blade));
				Vector2 point = blade + p.Travel - _pose.Travel;
				float fade = (1 - i / 25f) * Mathf.SmoothStep(0, .055f, sampleTime);
				if (_move == Gesture.Slam && _elapsed >= SpearPose.WindUp)
					fade *= Mathf.SmoothStep(SpearPose.WindUp, SpearPose.WindUp + .028f, sampleTime);
				Vector2 segment = point - prev;
				if (segment.LengthSquared() < .01f) continue;
				if (segment.Dot(direction) < 0) edge = Vector2.Zero;
				direction = segment;
				float speed = Mathf.SmoothStep(0, 12, segment.Length());
				Vector2 next = (blade - SoldierStage.Project(body.Grip)).Normalized() * (90 * fade * speed);
				_ink.Ribbon(prev, point, edge, next, new(_light, alpha * .75f * fade));
				_ink.Ribbon(prev, point, edge * .13f, next * .13f, new(Colors.FloralWhite, alpha * fade));
				prev = point;
				edge = next;
			}
		}
		_ink.Spark(tip, 87 * alpha, new(_light, alpha), _elapsed * 4);
		_ink.Spark(tip, 55 * alpha, new(Colors.White, alpha), _elapsed * 4 + .8f);
	}

	private void DrawJabEcho(SpearPose jab, float opacity)
	{
		if (opacity <= 0) return;
		var offset = jab.Travel - _pose.Travel;
		var body = new SoldierPose(jab);
		var tip = SoldierStage.Project(body.Shaft(SpearPose.Blade)) + offset;
		var grip = SoldierStage.Project(body.Grip) + offset;
		_stage!.DrawSpearEcho(this, body, offset, new(_light.Lerp(Colors.White, .45f), opacity));
		_ink.Taper(grip, tip, 13, new(_light, opacity * .6f), .71f);
		_ink.Taper(grip.Lerp(tip, .62f), tip, 29, new(_light, opacity * .5f), .38f);
	}

	private void DrawFlurry()
	{
		if (_elapsed >= SpearPose.Duration) return;
		if (_beat.First || _elapsed > SpearPose.Follow) DrawWake();
		if (_beat.Final) DrawFootfall();
		float age = _elapsed - SpearPose.Contact;
		// Preserve the contact silhouette across the damage wait and the next
		// wind-up. Cross-fade only once the next point has reached its target.
		if (_lastJab is { } previous && age < .09f)
			DrawJabEcho(previous, .55f * (1 - Mathf.SmoothStep(0, .09f, age)));
		if (!_beat.Final && age > 0)
			DrawJabEcho(Sample(SpearPose.Contact), .55f * Mathf.SmoothStep(.012f, .06f, age)
				* (1 - Mathf.SmoothStep(SpearPose.FlurryReady, .54f, _elapsed)));
		float strength = Mathf.SmoothStep(_beat.First ? -.066f : -.11f, 0, age)
			* (1 - Mathf.SmoothStep(0, _beat.Final ? .15f : .115f, age));
		if (strength <= 0) return;

		// Fan the echoes slightly above and below the actual path so they
		// stay visible even when the thrust is nearly horizontal.
		var point = _pose.Tip;
		var axis = (point - _pose.Shaft(340)).Normalized();
		for (int i = 3; i >= 1; i--)
		{
			var echo = Sample(_elapsed - .021f * i);
			var offset = echo.Travel - _pose.Travel;
			var trail = echo.Tip + offset;
			float fade = strength * (4 - i) * .21f * Mathf.SmoothStep(0, 85, trail.DistanceTo(point));
			var tip = trail + axis.Orthogonal() * ((i + _beat.Index) % 2 == 0 ? 26 + 6 * i : -26 - 6 * i);
			var stem = echo.Shaft(-95) + offset;
			_ink.Taper(stem, tip, 11, new(_light, fade));
			_ink.Taper(stem.Lerp(tip, .73f), tip, 27, new(_light, fade), .38f);
			_ink.Taper(stem.Lerp(tip, .68f), tip, 5, new(Colors.FloralWhite, fade));
		}
		float force = _beat.Final ? 1.7f : 1;
		var end = point + axis * (108 * strength * force);
		_ink.Taper(point - axis * 540, end, 25 * force, new(_light, strength * .82f), .74f);
		_ink.Taper(point - axis * 345, end, 7 * force, new(Colors.White, strength), .71f);
		_ink.Spark(point, 72 * force * strength, new(Colors.FloralWhite, strength), axis.Angle() + .38f);
		if (!_beat.Final || age <= 0) return;
		float wave = Mathf.Sqrt(age / .15f);
		_ink.Arc(point + axis * (95 * wave), 48 + 137 * wave, axis.Angle() - .94f, 1.88f,
			20 * strength, new(_light, strength));
	}

	private void DrawDiagonalCut()
	{
		// Follow the projected tip. A normal to the path stays well defined
		// even when the spear is foreshortened down to a few pixels.
		const float start = SpearPose.CutPlant + .013f, lifetime = .089f;
		float end = Mathf.Min(_elapsed, SpearPose.Follow);
		float begin = Mathf.Max(start, _elapsed - lifetime);
		if (begin >= end) return;
		float fade = 1 - Mathf.SmoothStep(SpearPose.Follow - .03f, SpearPose.Follow + .055f, _elapsed);
		if (fade <= 0) return;

		Vector2 Point(float time)
		{
			var p = Sample(time);
			return p.Tip + p.Travel - _pose.Travel;
		}

		float power = fade * Mathf.SmoothStep(0, .035f, end - begin);
		const int steps = 30;
		var a = Point(begin);
		var b = Point(Mathf.Lerp(begin, end, 1f / steps));
		Vector2 previous = a;
		Vector2 edge = Vector2.Zero;
		for (int i = 1; i <= steps; i++)
		{
			float u = i / (float)steps;
			var next = i == steps ? b : Point(Mathf.Lerp(begin, end, (i + 1f) / steps));
			var normal = (next - previous).Normalized().Orthogonal();
			float strength = Mathf.Sin(Mathf.Pi * u) * power;
			var width = normal * (79 * strength);
			_ink.Ribbon(a, b, edge, width, new(_light, .6f * strength));
			_ink.Ribbon(a, b, edge * .15f, width * .15f, new(Colors.FloralWhite, .98f * strength));
			_ink.Ribbon(a - edge * .57f, b - width * .57f, edge * .045f, width * .045f, new(_light, .82f * strength));
			previous = a;
			a = b;
			b = next;
			edge = width;
		}
		float glint = Mathf.SmoothStep(start, SpearPose.Contact, end) * (1 - Mathf.SmoothStep(SpearPose.Contact, .22f, _elapsed));
		if (glint > 0) _ink.Spark(a, 68 * glint, new(Colors.FloralWhite, glint), .25f);
	}

	private void DrawOrder()
	{
		if (_elapsed is < .048f or >= .36f) return;
		// Flash along the pointing line after the arm has extended.
		float lift = _start.CanRepeatOrder ? 0 : 1 - Mathf.SmoothStep(0, .037f, Mathf.Abs(_elapsed - SpearPose.Salute));
		float send = Mathf.SmoothStep(SpearPose.Contact, .25f, _elapsed);
		float age = Mathf.Clamp((_elapsed - .25f) / .11f, 0, 1);
		float flash = send * (1 - age) * (1 - age);
		Vector2 tip = _pose.Tip;
		Vector2 dir = (tip - _pose.Shaft(350)).Normalized();
		Vector2 point = tip + dir * (390 * age);
		_ink.Taper(tip - dir * 165, point, 16 * flash, new(_light, flash));
		_ink.Taper(tip - dir * 66, point, 5 * flash, new(Colors.White, flash));
		_ink.Spark(tip, 54 * lift + 104 * flash, new(_light, lift + flash), dir.Angle());
		_ink.Spark(tip, 34 * lift + 62 * flash, new(Colors.White, lift + flash), dir.Angle() + .67f);
	}

	private void DrawParry()
	{
		float age = (_elapsed - SpearPose.WindUp) / (SpearPose.Follow - SpearPose.WindUp);
		bool recoil = _move == Gesture.Recoil;
		float flash = recoil ? 1 - age : Mathf.Sin(age * Mathf.Pi);
		var body = new SoldierPose(_pose);
		Vector2 a = SoldierStage.Project(body.RightHand), b = SoldierStage.Project(body.LeftHand);
		Vector2 catchPoint = a.Lerp(b, .58f);
		_frontInk.Taper(a, b, 24 * flash, new(_light, .79f * flash), .58f);
		_frontInk.Spark(catchPoint, (recoil ? 116 : 62) * flash, new(Colors.White, flash), (b - a).Angle());
		if (recoil)
		{
			for (int i = 0; i < 6; i++)
			{
				Vector2 ray = Vector2.FromAngle(-1.25f + i * .43f);
				Vector2 point = catchPoint + ray * (Mathf.Sqrt(age) * (155 + i % 3 * 58));
				_frontInk.Taper(point - ray * 66 * flash, point, 8 * flash, new(_light, flash));
			}
		}
	}

	private void DrawStamp()
	{
		float age = (_elapsed - SpearPose.Contact) / .235f;
		if (age < 0 || age >= 1) return;
		var impact = Sample(SpearPose.Contact);
		var foot = impact.Shaft(SpearPose.Butt) + impact.Travel - _pose.Travel;
		float fade = 1 - age;
		float radius = 16 + 195 * Mathf.Sqrt(age);
		_frontLight.DrawSetTransform(foot, 0, new(1, .16f));
		_frontInk.Arc(Vector2.Zero, radius, 0, Mathf.Tau, 21 * fade, new(_light, .8f * fade));
		_frontInk.Arc(Vector2.Zero, radius * .83f, 0, Mathf.Tau, 9 * fade, new(Colors.FloralWhite, .9f * fade));
		_frontLight.DrawSetTransform(Vector2.Zero);
		_frontInk.Spark(foot, 57 * fade * fade, new(Colors.FloralWhite, fade * fade), 0);
		for (int i = 0; i < 6; i++)
		{
			var dir = new Vector2(i % 2 == 0 ? 1 : -1, -.1f - i * .09f);
			var mote = foot + dir * (radius * (.82f - .07f * i)) + Vector2.Down * (age * age * 53);
			_frontInk.Taper(mote - dir * 28 * fade, mote, 7 * fade, new(_light, fade));
		}
	}

	private void DrawForeground()
	{
		if (!StagePlayback.Effects) return;
		if (_move == Gesture.Flourish) DrawStamp();
		if (_move is Gesture.Brace or Gesture.Recoil && _elapsed >= SpearPose.WindUp && _elapsed < SpearPose.Follow)
			DrawParry();
		if (_pose.Palm > .55f)
		{
			float strength = Mathf.SmoothStep(.55f, 1, _pose.Palm);
			Vector2 center = _castingHand + new Vector2(79 + 33 * strength, -16);
			_frontInk.Spark(center, 106 * strength, new(_light, strength), _time * 3);
			_frontInk.Spark(center, 48 * strength, new(Colors.White, strength), -_time * 3);
			for (int i = 0; i < 3; i++)
				_frontInk.Arc(center, 68 * strength, _time * 6 + i * 2.094f, 1.71f, 7, new(_light, strength));
			if (_move == Gesture.Invoke && _elapsed >= SpearPose.Contact)
			{
				// A short pressure wave leaves the heel of the hand on contact.
				float wave = Mathf.Clamp((_elapsed - SpearPose.Contact) / .15f, 0, 1);
				float pulse = Mathf.Sin(Mathf.Pi * wave);
				Vector2 origin = center + Vector2.Right * (193 * wave);
				_frontInk.Arc(origin, 61 + 98 * wave, -.93f, 1.86f, 16 * pulse, new(_light, .72f * pulse));
				_frontInk.Arc(origin, 59 + 98 * wave, -.65f, 1.3f, 5 * pulse, new(Colors.White, pulse));
				_frontInk.Taper(center, origin + Vector2.Right * 112, 14 * pulse, new(_light, pulse));
			}
		}
		const float begin = SpearPose.WindUp, trail = .112f, fadeOut = .09f;
		if (_move == Gesture.Sweep && _elapsed >= begin && _elapsed < SpearPose.Follow + fadeOut)
		{
			// A ribbon swept out by a radial interval of the blade in the XZ plane.
			float end = Mathf.Min(_elapsed, SpearPose.Follow);
			float start = Mathf.Max(begin, _elapsed - trail);
			var prior = Sample(start);
			var lastBody = new SoldierPose(prior);
			for (int i = 1; i <= 32; i++)
			{
				float t = i / 32f;
				var next = Sample(Mathf.Lerp(start, end, t));
				float fade = t * (1 - Mathf.SmoothStep(SpearPose.Follow, SpearPose.Follow + fadeOut, _elapsed));
				var body = new SoldierPose(next);
				Vector2 a = SoldierStage.Project(lastBody.Shaft(SpearPose.Blade)) + prior.Travel - _pose.Travel;
				Vector2 b = SoldierStage.Project(body.Shaft(SpearPose.Blade)) + next.Travel - _pose.Travel;
				Vector2 edgeA = (SoldierStage.Project(lastBody.Shaft(SpearPose.Blade)) - SoldierStage.Project(lastBody.Shaft(455))) * t;
				Vector2 edgeB = (SoldierStage.Project(body.Shaft(SpearPose.Blade)) - SoldierStage.Project(body.Shaft(455))) * t;
				lastBody = body;
				_frontInk.Ribbon(a, b, edgeA, edgeB, new(_light, .55f * fade));
				_frontInk.Ribbon(a, b, edgeA * .13f, edgeB * .13f, new(Colors.White, fade));
				_frontInk.Stroke(a - edgeA * .67f, b - edgeB * .67f, 3, 3, new(_light, fade));
				prior = next;
			}
		}
		if (_move != Gesture.Slam || _elapsed < SpearPose.Contact) return;
		float age = (_elapsed - SpearPose.Contact) / .27f;
		if (age >= 1) return;
		// Freeze the strike in world space while the fighter stands back up.
		var land = Sample(SpearPose.Contact);
		var strike = new SoldierPose(land);
		var offset = land.Travel - _pose.Travel;
		Vector2 Floor(float s) => SoldierStage.Project(strike.Shaft(s) with { Y = 0 }) + offset;
		Vector2 butt = Floor(-300), blade = Floor(SpearPose.Blade);
		Vector2 contact = Floor(306);
		float spread = Mathf.Sqrt(age);
		float flash = 1 - Mathf.SmoothStep(0, .46f, age);
		_frontInk.Taper(butt, blade, 27 * flash, new(_light, flash * .85f), .65f);
		_frontInk.Taper(butt, blade, 7 * flash, new(Colors.White, flash), .65f);
		_frontLight.DrawSetTransform(contact, 0, new(1, .13f));
		_frontInk.Arc(Vector2.Zero, 224 + 400 * spread, 0, Mathf.Tau, 34, new(_light, 1 - age));
		_frontLight.DrawSetTransform(Vector2.Zero);
		for (int i = 0; i < 15; i++)
		{
			float along = i / 14f;
			Vector2 dir = Vector2.FromAngle(-2.84f + 2.56f * along);
			Vector2 point = butt.Lerp(blade, along) + dir * ((108 + i * 73 % 205) * spread)
				+ Vector2.Down * (age * age * 119);
			_frontInk.Taper(point - dir * 68 * (1 - age), point, 10 * (1 - age), new(_light, 1 - age));
		}
		_frontInk.Spark(Floor(426), 171 * (1 - age), new(Colors.White, 1 - age), 0);
	}

	private void DrawFootfall()
	{
		float landing = _move switch
		{
			Gesture.DiagonalCut => SpearPose.CutPlant,
			Gesture.Thrust => .176f,
			_ => SpearPose.Contact
		};
		float age = (_elapsed - landing) / .15f;
		if (age <= 0 || age >= 1) return;
		float radius = Mathf.Sqrt(age);
		for (int i = 0; i < 8; i++)
		{
			float side = i % 2 == 0 ? 1 : -1;
			var travel = new Vector2(side * (67 + (i * 37) % 91), -9 - (i * 53) % 46);
			var grit = _foot + travel * radius + Vector2.Down * (age * age * 38);
			_ink.Taper(grit - travel * (.41f * (1 - age)), grit, (10 - i) * (1 - age), new(_light, .58f * (1 - age)));
		}
	}

	private void DrawWake()
	{
		if (Figure is not { } figure) return;
		for (int i = 3; i > 0; i--)
		{
			float t = _elapsed - i * .026f;
			if (t < 0) continue;
			var echo = Sample(t);
			var offset = echo.Travel - _pose.Travel;
			float strength = Mathf.Min(1, offset.Length() / 132) * (4 - i) * .155f;
			if (strength < .035f) continue;
			var size = figure.Texture.GetSize() * figure.Scale;
			DrawTextureRect(figure.Texture, new Rect2(figure.Position + offset - size * .5f, size), false, new(_light, strength));
		}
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
		_flurry = null;
		_charge = _chainAt = 0;
		_thunderHit = 0;
		_elapsed = SpearPose.Duration;
		if (GodotObject.IsInstanceValid(_sprite)) _sprite.SelfModulate = _original;
	}
}
