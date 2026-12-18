#nullable enable
using Godot;
using System;
using System.IO;
using static Godot.Mathf;

namespace Squ.Presentation;

/// <summary>Paint the actor into a transparent 2D canvas. Only the joints carry
/// depth. The same projected landmarks drive the painted layers and the VFX.</summary>
internal sealed class SoldierStage
{
	private const float Distance = 2700;
	private static readonly Basis View = new(Vector3.Right, -.105f);
	private static readonly Vector3 Focus = new(300, 460, 0);
	private static readonly Vector2 Centre = new(800, 509);
	private static readonly Vector2 CanvasCentre = new(782, 322);
	private readonly Node2D _canvas;
	private readonly Texture2D _original;
	private SoldierPose _body;
	private SpearPose _pose;
	private float _time, _previousTime;
	private Vector2 _train, _crest;
	private readonly Vector2[] _quad = new Vector2[4], _uv = new Vector2[4];
	private readonly Color[] _white = [Colors.White];
	internal readonly Sprite2D Illustration;

	// The atlases are embedded once, with their alpha intact. Delay decoding
	// until the first living fighter is actually shown.
	private static class Art
	{
		internal static readonly Texture2D Heads = Load("yaw"), Armour = Load("body"),
			Pivot = Load("pivot"),
			Limbs = Load("limb"), Hands = Load("hand"), Grips = Load("grip");

		private static Texture2D Load(string part)
		{
			using var stream = typeof(SoldierStage).Assembly.GetManifestResourceStream($"Longtao.{part}.png")
				?? throw new InvalidDataException(part);
			byte[] bytes = new byte[stream.Length];
			stream.ReadExactly(bytes);
			using var picture = new Image();
			if (picture.LoadPngFromBuffer(bytes) != Error.Ok) throw new InvalidDataException(part);
			picture.FixAlphaEdges();
			picture.GenerateMipmaps();
			return ImageTexture.CreateFromImage(picture);
		}
	}

	internal static Vector2 Project(Vector3 point)
	{
		var v = View.Transposed() * (point - Focus);
		return Centre + new Vector2(v.X, -v.Y) * (Distance / (Distance - v.Z));
	}

	private static float Scale(Vector3 point) => Distance / (Distance - View.Z.Dot(point - Focus));

	internal static Vector3 TowardEye(Vector3 point) => (Focus + View.Z * Distance - point).Normalized();

	internal SoldierStage(Node2D parent, Texture2D original)
	{
		_original = original;
		var viewport = new SubViewport
		{
			Size = new(1152, 874),
			TransparentBg = true,
			Disable3D = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
		};
		parent.AddChild(viewport);
		_canvas = new Node2D
		{
			Scale = Vector2.One * .5f,
			Position = ((Vector2)viewport.Size - CanvasCentre) * .5f,
			TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps
		};
		viewport.AddChild(_canvas);
		_canvas.Draw += Draw;
		Illustration = new Sprite2D { Texture = viewport.GetTexture(), Position = CanvasCentre, Scale = Vector2.One * 2 };
		parent.AddChild(Illustration);
	}

	internal void Update(in SoldierPose body, SpearPose pose, float time)
	{
		_body = body;
		_pose = pose;
		_time = time;
		float dt = time - _previousTime;
		_previousTime = time;
		Vector2 shoulders = Project(body.Neck) + pose.Travel;
		Vector2 crown = Project(body.Head) + pose.Travel;
		if (_train == Vector2.Zero || dt > .15f)
		{
			_train = shoulders;
			_crest = crown;
		}
		_train = _train.Lerp(shoulders, 1 - Exp(-15 * dt));
		_crest = _crest.Lerp(crown, 1 - Exp(-19 * dt));
		_canvas.QueueRedraw();
	}

	// Pivots are specified as fractions of each source rectangle.
	private void Stamp(Texture2D texture, Rect2 region, Vector2 at, Vector2 size, float rotation = 0,
		float x = .5f, float y = .5f, float shade = 1, float opacity = 1)
	{
		_canvas.DrawSetTransform(at, rotation, new(Sign(size.X), 1));
		size.X = Abs(size.X);
		_canvas.DrawTextureRectRegion(texture, new Rect2(-size * new Vector2(x, y), size),
			region, new Color(shade, shade, shade, opacity));
	}

	private static float Yaw(Basis joint) => Atan2(-joint.X.Z, joint.Z.Z);
	private static float Roll(Basis joint) => Atan2(joint.Y.X, joint.Y.Y);

	private void Draw()
	{
		float back = SmoothStep(1.62f, 2.23f, Yaw(_body.Torso));
		bool rightNear = _body.RightShoulder.Z >= _body.LeftShoulder.Z;
		bool farPole = _body.Grip.Z < -10 && _pose.Hold < .3f;
		// The command travels across the chest, then behind the silhouette.
		// The butt clears the cape before the wrist passes the far shoulder.
		bool behindCape = farPole && (_pose.Order > 0 || _pose.Cut > 0);
		bool hideButt = _pose.Pass > .54f;
		if (behindCape) Pole();
		if (back < 1) Cape(1 - back * back);
		// The far wrist must pass in front of the trailing plume when
		// both fists clear the helmet.
		if (_pose.Overhead > 0) Head(plumeOnly: true);
		Arm(!rightNear, false);
		if (farPole && !behindCape) Pole();
		bool farHand = behindCape ? _body.LeftHand.Z < 0 : farPole || _pose.Pass > .15f && _body.LeftHand.Z < -45;
		if (farHand) Hand(false);
		Leg(false);
		Leg(true);
		Coat();
		if (back > 0) Cape(back);
		if (hideButt) Pole();
		Arm(rightNear, false);
		Head();
		Arm(!rightNear, true);
		Arm(rightNear, true);
		if (!farPole && !hideButt) Pole();
		bool leftFirst = _body.LeftHand.Z < _body.RightHand.Z;
		if (!farHand && leftFirst) Hand(false);
		Hand(true);
		if (!farHand && !leftFirst) Hand(false);
		_canvas.DrawSetTransform(Vector2.Zero);
	}

	// Register each plate to its belt line and each face to its visible outline.
	// Only adjacent drawings overlap, over a short interval around the switch.
	private readonly record struct Cel(float Angle, Rect2 Area, bool Inbetween = false, float Crest = 0);
	private static readonly Cel[] Chest =
	[
		new(0, new(65, 10, 307, 366)), new(.34f, new(86, 14, 370, 453), true),
		new(.64f, new(485, 10, 289, 366)), new(1.08f, new(613, 15, 325, 446), true),
		new(1.57f, new(943, 10, 236, 360)), new(2.04f, new(1130, 14, 313, 445), true),
		new(2.55f, new(66, 813, 299, 401))
	];
	private static readonly Cel[] Skirt =
	[
		new(0, new(22, 446, 388, 313)), new(.32f, new(40, 540, 460, 429), true),
		new(.64f, new(461, 445, 371, 315)), new(1.13f, new(580, 540, 413, 425), true),
		new(1.57f, new(912, 445, 284, 313)), new(2.04f, new(1077, 540, 418, 429), true)
	];
	private static readonly Cel RestingFace = new(.61f, default, Crest: -42f / 314);

	// Each portrait spans the same crown-to-chin distance. Register the
	// dome independently of the changing nose, cheek guards and crest.
	private static readonly Cel[] Faces =
	[
		Face(0, 200, 181, 200), Face(.30f, 558, 181, 552), RestingFace,
		Face(.83f, 1273, 181, 1245), Face(1.01f, 195, 541, 168), Face(1.20f, 551, 541, 517),
		Face(1.39f, 904, 541, 868), Face(Pi / 2, 1263, 541, 1221),
		Face(1.79f, 183, 902, 146), Face(1.99f, 546, 902, 510),
		Face(2.19f, 902, 902, 875), Face(2.40f, 1264, 902, 1237)
	];

	private static Cel Face(float angle, int x, int y, int socket) =>
		new(angle, new(x - 144, y - 175, 288, 350), Crest: (socket - x) / 288f);

	private static int Interval(Cel[] keys, float yaw)
	{
		int i = 0;
		while (i < keys.Length - 2 && yaw > keys[i + 1].Angle) i++;
		return i;
	}

	private void Turn(Cel[] keys, float yaw, Vector2 pivot, Vector2 size, float roll, float y)
	{
		int i = Interval(keys, yaw);
		var a = keys[i];
		var b = keys[i + 1];
		// Keep the exposure short across the nose and eyes. Armour can
		// overlap longer as the buckle travels behind the far arm.
		float margin = keys == Faces ? .30f : .18f;
		float t = SmoothStep(margin, 1 - margin, InverseLerp(a.Angle, b.Angle, yaw));
		// Bring in the upper layer before fading the lower silhouette.
		if (t < 1) Paint(a, 1 - SmoothStep(.72f, 1, t));
		if (t > 0) Paint(b, SmoothStep(0, .82f, t));

		void Paint(Cel cel, float alpha)
		{
			bool head = keys == Faces;
			if (head && cel == RestingFace)
			{
				const float scale = .95f;
				Vector2 origin = pivot - new Vector2(485, 78).Rotated(roll) * scale;
				_canvas.DrawSetTransform(origin, roll, Vector2.One * scale);
				_white[0] = new Color(Colors.White, alpha);
				_canvas.DrawPolygon(Portrait, _white, PortraitUv, _original);
				_white[0] = Colors.White;
				_canvas.DrawSetTransform(Vector2.Zero);
				return;
			}
			var atlas = head ? Art.Heads
				: (cel.Inbetween ? Art.Pivot : Art.Armour);
			Stamp(atlas, cel.Area, pivot, size, roll, .5f, y, opacity: alpha);
		}
	}

	private void Coat()
	{
		float yaw = Yaw(_body.Torso);
		var hip = Project(_body.Hip);
		float belt = Yaw(_body.Belt);
		float bend = _pose.Crouch;
		Turn(Skirt, Abs(belt), hip, new(SignNonZero(belt) * (283 - 36 * Sin(Abs(belt)) + 37 * bend),
			180 - 73 * bend), .09f * _pose.Lean + .13f * bend, .12f);
		float width = 248 - 52 * Sin(Abs(yaw));
		Stamp(Art.Limbs, new(900, 29, 282, 366), Project(_body.Neck), new(131, 108), Roll(_body.Torso));
		Turn(Chest, Abs(yaw), hip, new(SignNonZero(yaw) * width, 267), Roll(_body.Torso), .88f);
		var near = yaw < 0 ? _body.LeftShoulder : _body.RightShoulder;
		if (_pose.Overhead > 0)
		{
			var underarm = _body.Hip + _body.Torso * new Vector3(-107, 166, 0);
			Limb(new(900, 29, 282, 366), underarm, near, 137, 56, 51, .94f);
		}
		Stamp(Art.Limbs, new(900, 29, 282, 366), Project(near), new(141, 125), Roll(_body.Torso));
	}

	private static float SignNonZero(float x) => x < 0 ? -1 : 1;

	// Trace the helmet, chin strap and neck as a single cel on Longtao.png.
	// Leave the crest and shoulder plates free to move with their own joints.
	private static readonly Vector2[] Portrait =
	[
		new(414, 93), new(422, 74), new(446, 66), new(458, 71),
		new(465, 85), new(482, 108), new(511, 122), new(538, 132),
		new(564, 149), new(594, 179), new(604, 184), new(613, 222),
		new(625, 246), new(628, 295), new(625, 328), new(629, 417),
		new(622, 428), new(588, 433), new(576, 453), new(563, 462),
		new(535, 465), new(539, 493), new(521, 501), new(473, 470), new(430, 453),
		new(438, 436), new(369, 434), new(340, 428), new(326, 276),
		new(350, 186), new(365, 179), new(393, 148), new(418, 126)
	];
	private static readonly Vector2[] PortraitUv = System.Array.ConvertAll(Portrait, p => p / 1024);

	private void Head(bool plumeOnly = false)
	{
		float yaw = Yaw(_body.Skull);
		Vector2 pos = Project(_body.Head);
		float angle = Roll(_body.Skull);
		float turn = Sin(yaw);
		// Interpolate the attachment separately. A raked crest must never
		// drag the whole face sideways when the helmet turns.
		var size = new Vector2(314, 404);
		var pivot = pos + new Vector2(-5 * _pose.Rest, -205 + 11 * _pose.Rest).Rotated(angle);
		int i = Interval(Faces, yaw);
		var a = Faces[i];
		var b = Faces[i + 1];
		float socket = Lerp(a.Crest, b.Crest, SmoothStep(a.Angle, b.Angle, yaw));
		Vector2 pin = pivot + new Vector2(socket * size.X, 0).Rotated(angle);
		if (plumeOnly || _pose.Overhead == 0) Plume(pin, pos, turn);
		if (!plumeOnly) Turn(Faces, yaw, pivot, size, angle, .03f);
	}

	private void Plume(Vector2 pin, Vector2 pos, float turn)
	{
		Vector2 drift = (_crest - pos - _pose.Travel).LimitLength(134);
		Vector2 trail = new(-118 - 32 * turn + drift.X + 13 * Sin(_time * 3),
			509 - 116 * _pose.Pass - .6f * drift.Length() + drift.Y * .35f);
		Vector2 start = pin - trail * .15f - new Vector2(3, 0);
		Cloth(new(908, 791, 259, 444), start, start + trail, 268, .74f, .32f, -36);
	}

	private void Cape(float opacity)
	{
		var root = Project(_body.Neck);
		var lag = (_train - root - _pose.Travel).LimitLength(168);
		float back = SmoothStep(1.58f, 2.37f, Yaw(_body.Torso));
		float lift = Max(0, _pose.Lean) * 193 + .62f * lag.Length() + 95 * _pose.Pass + 144 * _pose.Crouch;
		var end = root + new Vector2(-88 - lift + 13 * Sin(_time * 2.6f), 389 - lift * .73f);
		end += new Vector2(lag.X * .58f, lag.Y * .37f);
		Cloth(new(425, 812, 416, 421), root, end, 300 + back * 61 - 72 * _pose.Crouch, 1, 0, -12, opacity);
	}

	// Warp the cloth in strips, with the collar fixed and the hem lagging.
	private void Cloth(Rect2 area, Vector2 pin, Vector2 end, float width, float breadth, float offset, float sway, float opacity = 1)
	{
		_canvas.DrawSetTransform(Vector2.Zero);
		_white[0] = new(Colors.White, opacity);
		var axis = end - pin;
		var side = new Vector2(axis.Y, -axis.X).Normalized();
		Vector2 size = Art.Armour.GetSize();
		Vector2 across = side * width;
		Vector2 prev = pin - across * (.5f + offset);
		for (int i = 1; i <= 14; i++)
		{
			float t = i / 14f;
			Vector2 row = pin.Lerp(end, t) + side * (sway * Sin(t * Pi) + 7 * t * Sin(t * 7 + _time * 4));
			Vector2 span = side * width * Lerp(1, breadth, t * t);
			Vector2 left = row - span * (.5f + offset * (1 - t));
			_quad[0] = prev; _quad[1] = prev + across; _quad[2] = left + span; _quad[3] = left;
			var uv = (area.Position + new Vector2(0, area.Size.Y * (t - 1f / 14))) / size;
			_uv[0] = uv; _uv[1] = uv + Vector2.Right * (area.Size.X / size.X);
			_uv[2] = _uv[1] + Vector2.Down * (area.Size.Y / 14 / size.Y); _uv[3] = new(uv.X, _uv[2].Y);
			_canvas.DrawPrimitive(_quad, _white, _uv, Art.Armour);
			prev = left;
			across = span;
		}
		_white[0] = Colors.White;
	}

	// Extend the painted sockets beyond the endpoints. A foreshortened
	// forearm must still cover the full width of the elbow and the cuff.
	private void Limb(Rect2 region, Vector3 a, Vector3 b, float width, float before, float after, float shade, float cant = 0)
	{
		var start = Project(a);
		var end = Project(b);
		var axis = end - start;
		float length = Max(width * .17f, axis.Length());
		Stamp(Art.Limbs, region, (start + end) * .5f, new(width, length + before + after),
			axis.Angle() - Pi / 2 + cant, .5f, (before + length * .5f) / (length + before + after), shade);
	}

	private void Leg(bool right)
	{
		var knee = _body.Knee(right);
		var foot = right ? _body.RightAnkle : _body.LeftAnkle;
		float rest = _pose.Rest;
		float shade = right ? 1 : .83f + .1f * rest;
		Limb(new(899, 13, 284, 401), _body.Socket(right), knee, 130 + 13 * rest, 49, 51, shade);
		float lift = right ? _pose.RearLift : _pose.Lift;
		// In the relaxed stance the trouser folds hang over the greaves
		// and the far boot stands flat just behind the near sole.
		var boot = Project(foot) + Vector2.Down * (right ? 0 : 13 * rest);
		Limb(new(112, 432, 215, 386), knee, foot, 103, 43, 27, shade);
		Stamp(Art.Limbs, new(461, 486, 335, 288), boot, new(136 - 17 * rest, 87 + 12 * rest),
			lift * .003f, .31f, .49f, shade);
	}

	private void Arm(bool right, bool front)
	{
		var hand = right ? _body.RightHand : _body.LeftHand;
		var shoulder = right ? _body.RightShoulder : _body.LeftShoulder;
		var elbow = _body.Elbow(right);
		float shade = shoulder.Z < 0 ? .86f : 1;
		bool raised = right && _pose.Overhead > .29f;
		if (front == raised)
		{
			Limb(new(85, 15, 266, 396), shoulder, elbow, 142, 68, 47, shade, -.21f * (1 - _pose.Overhead));
		}
		if (front == (hand.Z > 0 || elbow.Z > 0 || _pose.Sweep > .5f && hand.Z > -85))
			Limb(new(519, 12, 210, 403), elbow, hand, 99, 53, 23, Max(shade, .91f));
	}

	private void Hand(bool right)
	{
		var hand = right ? _body.RightHand : _body.LeftHand;
		var pos = Project(hand);
		float scale = Scale(hand);
		float wrist = (pos - Project(_body.Elbow(right))).Angle();
		if (right && _pose.Palm > .42f)
		{
			bool open = _pose.Palm > .86f;
			Stamp(Art.Hands, open ? new(638, 87, 603, 482) : new(12, 149, 590, 410),
				pos, new Vector2(128, open ? 96 : 86) * scale, Clamp(wrist, -.48f, .32f), .19f, .64f, .94f);
			return;
		}
		float side = right ? 1 : -1;
		bool released = right ? _pose.RightGrip < .55f : _pose.Pass > .15f;
		if (released || (hand - _body.Grip).Slide(_body.Axis).LengthSquared() > 32 * 32)
		{
			// Hanging fists have the thumb on opposite sides of the cuff.
			Stamp(Art.Grips, new(1064, 514, 410, 456), pos, new Vector2(73 * side, 83) * scale,
				wrist - Pi / 2, .5f, .59f, .92f);
			return;
		}

		// All grip drawings are for the anatomical right hand, thumb up.
		// Mirror in shaft space before rotating. Never fold the projected
		// angle modulo PI: this would exchange thumb and little finger.
		var eye = TowardEye(hand);
		float depth = _body.Axis.Dot(eye);
		float endOn = SmoothStep(.85f, .98f, Abs(depth));
		float facing = _body.GripNormal(right).Dot(eye);
		float roll = (Project(hand + _body.Axis * 10) - pos).Angle() + Pi / 2;
		float broadside = SmoothStep(.18f, .59f, Abs(facing)) * SmoothStep(.06f, .59f, Abs(Cos(wrist - roll)));
		// The cuff belongs to the forearm, independent of wrist rotation.
		Stamp(Art.Limbs, new(524, 14, 201, 138), pos - Vector2.FromAngle(wrist) * (29 * scale),
			new Vector2(73, 54) * scale, wrist - Pi / 2);

		if (endOn < 1)
		{
			float alpha = 1 - SmoothStep(.68f, 1, endOn);
			if (broadside < 1)
				Stamp(Art.Grips, new(605, 34, 315, 428), pos, new Vector2(70 * side, 82) * scale,
					roll, shade: .92f, opacity: alpha * (1 - SmoothStep(.56f, 1, broadside)));
			if (broadside > 0)
				Grip(pos, roll, wrist, side, scale, facing > 0, alpha * SmoothStep(0, .83f, broadside));
		}
		if (endOn > 0)
		{
			// Looking along the staff, the near end determines which edge
			// of the fingers is visible. The projected shaft can vanish here.
			bool thumb = depth > 0;
			Stamp(Art.Grips, thumb ? new(75, 529, 375, 437) : new(578, 525, 365, 438), pos,
				new Vector2(73 * side, 82) * scale, wrist - Pi / 2, .48f, .47f, .92f,
				opacity: SmoothStep(0, .76f, endOn));

			// At the ends of the sweep the part of the shaft coming towards
			// the eye occludes the inside of the fist, then the farther hand.
			if (_pose.Sweep > 0 || _pose.Order > 0)
			{
				_canvas.DrawSetTransform(Vector2.Zero);
				float station = (hand - _body.Grip).Dot(_body.Axis);
				float from = thumb ? station : Max(-254, station - 200);
				float to = thumb ? (right ? station + 202 : 370) : station;
				_white[0] = new(Colors.White, endOn);
				Strip(from, to, 13, 588 - (to + 254) * .486f, 588 - (from + 254) * .486f);
				if (thumb && to == 370) Strip(347, SpearPose.Blade, 41, 11, 292);
				if (!thumb && from == -254) Strip(-343, -246, 25, 878, 981);
				_white[0] = Colors.White;
			}
		}
	}

	// The knuckles follow the pole. Bend only the heel of the hand
	// towards the forearm, so the wrist cannot stick out of a straight jab.
	private void Grip(Vector2 pos, float roll, float wrist, float side, float scale, bool palm, float alpha)
	{
		_canvas.DrawSetTransform(pos, roll, new Vector2(side, 1) * scale);
		var cuff = -Vector2.FromAngle(wrist - roll) * 42;
		float sign = palm ? 1 : -1;
		float x = Clamp(cuff.X * side * sign, 27, 42);
		float y = Clamp(cuff.Y - 14, -22, 16);
		float u = palm ? 1062 : 487;
		_white[0] = new(.92f, .92f, .92f, alpha);
		Panel(-34, 0, 14, 0, u, u + sign * 238);
		Panel(14, 0, x, y, u + sign * 238, u + sign * 424);
		_white[0] = Colors.White;

		void Panel(float start, float dy, float end, float bend, float u0, float u1)
		{
			_quad[0] = new(sign * start, dy - 41);
			_quad[1] = new(sign * end, bend - 41);
			_quad[2] = new(sign * end, bend + 41);
			_quad[3] = new(sign * start, dy + 41);
			var size = Art.Grips.GetSize();
			_uv[0] = new Vector2(u0, 42) / size;
			_uv[1] = new Vector2(u1, 42) / size;
			_uv[2] = new Vector2(u1, 452) / size;
			_uv[3] = new Vector2(u0, 452) / size;
			_canvas.DrawPrimitive(_quad, _white, _uv, Art.Grips);
		}
	}

	private static Vector2 PoleUv(float y, float offset) => new Vector2(684 - (y - 638) * .125f + offset, y) / 1024;
	private void Pole()
	{
		_canvas.DrawSetTransform(Vector2.Zero);
		Strip(-254, 370, 13, 285, 588);
		Strip(-343, -246, 25, 878, 981);
		Strip(347, SpearPose.Blade, 41, 11, 292);
	}
	private void Strip(float from, float to, float width, float top, float bottom)
	{
		Vector3 start = _body.Shaft(from), end = _body.Shaft(to);
		Vector2 a = Project(start), b = Project(end);
		var normal = (b - a).Normalized().Orthogonal() * width;
		_quad[0] = a + normal * Scale(start); _quad[1] = b + normal * Scale(end);
		_quad[2] = b - normal * Scale(end); _quad[3] = a - normal * Scale(start);
		_uv[0] = PoleUv(bottom, -width); _uv[1] = PoleUv(top, -width);
		_uv[2] = PoleUv(top, width); _uv[3] = PoleUv(bottom, width);
		_canvas.DrawPrimitive(_quad, _white, _uv, _original);
	}
}
