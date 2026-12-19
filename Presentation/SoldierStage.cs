#nullable enable
using Godot;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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

	// Each worker owns its Image. Only the main thread publishes GPU textures.
	private static class Art
	{
		internal static readonly string[] Names = ["yaw", "body", "pivot", "limb", "grasp"];
		private static readonly Texture2D?[] Textures = new Texture2D?[Names.Length];
		private static readonly Task<Image>?[] Pending = new Task<Image>?[Names.Length];
		internal static Texture2D Heads => Get(0);
		internal static Texture2D Armour => Get(1);
		internal static Texture2D Pivot => Get(2);
		internal static Texture2D Limbs => Get(3);
		internal static Texture2D Grasp => Get(4);

		internal static void Release()
		{
			for (int i = 0; i < Textures.Length; i++)
			{
				Textures[i]?.Dispose();
				Textures[i] = null;
			}
		}

		internal static async Task Prepare(int i, SceneTree tree, CancellationToken token)
		{
			// A previous run can still be finishing a decode when the next one starts.
			while (Pending[i] != null && !token.IsCancellationRequested)
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			if (token.IsCancellationRequested || Textures[i] != null) return;
			var decode = Pending[i] = Task.Run(() => Decode(Names[i]));
			while (!decode.IsCompleted)
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			if (Pending[i] != decode) return; // Already consumed by a foreground draw.
			if (token.IsCancellationRequested)
			{
				Pending[i] = null;
				using var unused = await decode;
				return;
			}
			Get(i);
		}

		private static Texture2D Get(int i)
		{
			if (Textures[i] is { } texture) return texture;
			// Direct combat entry may race warmup. Reuse its decode instead of starting another.
			var pending = Pending[i];
			Pending[i] = null;
			using var picture = pending == null || pending.IsFaulted
				? Decode(Names[i]) : pending.GetAwaiter().GetResult();
			return Textures[i] = ImageTexture.CreateFromImage(picture);
		}

		private static Image Decode(string part)
		{
			using var stream = typeof(SoldierStage).Assembly.GetManifestResourceStream($"Longtao.{part}.png")
				?? throw new InvalidDataException(part);
			byte[] bytes = new byte[stream.Length];
			stream.ReadExactly(bytes);
			var picture = new Image();
			if (picture.LoadPngFromBuffer(bytes) != Error.Ok)
			{
				picture.Dispose();
				throw new InvalidDataException(part);
			}
			picture.FixAlphaEdges();
			picture.GenerateMipmaps();
			return picture;
		}
	}

	internal static void ReleaseArt() => Art.Release();

	internal static async Task PrepareArt(SceneTree tree, CancellationToken token)
	{
		for (int i = 0; i < Art.Names.Length && !token.IsCancellationRequested; i++)
		{
			await Art.Prepare(i, tree, token);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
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
		float back = SmoothStep(1.62f, 2.23f, Yaw(_body.Torso)) * (1 - _pose.FollowThrough);
		bool rightNear = _body.RightShoulder.Z >= _body.LeftShoulder.Z;
		bool overChest = _body.CutOverChest;
		bool farPole = overChest || _body.CutFarArm || _body.Grip.Z < -10 && _pose.Hold < .3f;
		bool behindCape = farPole && !overChest && _pose.Order > 0;
		bool hideButt = _pose.Pass > .54f;
		if (behindCape) Pole();
		if (back < 1) Cape(1 - back * back);
		// The far wrist must pass in front of the trailing plume when
		// both fists clear the helmet.
		if (_pose.Overhead > 0) Head(plumeOnly: true);
		Arm(!rightNear, false);
		if (farPole && !behindCape && !overChest) Pole();
		bool farHand = behindCape ? _body.LeftHand.Z < 0 : farPole || _pose.Pass > .15f && _body.LeftHand.Z < -45;
		if (farHand && !overChest) Hand(false);
		Leg(false);
		Leg(true);
		Coat();
		if (back > 0) Cape(back);
		// After the blade turns back, keep the haft above the breastplate
		// but below the near arm. The gripping fingers follow the haft.
		if (hideButt || overChest) Pole();
		if (overChest) Hand(false);
		Arm(rightNear, false);
		Head();
		Arm(!rightNear, true);
		Arm(rightNear, true);
		if (!farPole && !hideButt) Pole();
		bool leftFirst = _body.LeftHand.Z < _body.RightHand.Z;
		if (!farHand && leftFirst) Hand(false);
		if (!_body.RightElbowInFront) Hand(true);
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
	private static readonly Cel RestingFace = Face(.61f, 916, 181, 896);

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

	// X coordinates relative to each helmet's centre. Register the ear
	// boss and the nose separately as their apparent speeds differ.
	private static readonly Vector2[] FaceGuides =
	[
		new(-110, 6), new(-100, 39), new(-96, 61), new(-92, 70),
		new(-77, 91), new(-54, 105), new(-21, 120), new(-2, 123),
		new(37, 124), new(64, 123), new(94, 120), new(107, 122)
	];

	private void PortraitTurn(Cel cel, Vector2 source, Vector2 target, Vector2 pivot, Vector2 size, float roll, float alpha)
	{
		// Pin the crown to the plume. Interpolate below the brow,
		// with the outside contour fixed on both sides of the helmet.
		var atlas = Art.Heads;
		Vector2 tex = atlas.GetSize();
		_canvas.DrawSetTransform(pivot, roll);
		_white[0] = new(Colors.White, alpha);
		Span<float> from = stackalloc float[] { -144, source.X, source.Y, 144 };
		Span<float> to = stackalloc float[] { -144, target.X, target.Y, 144 };
		for (int x = 0; x < 3; x++)
		for (int row = 0; row < 2; row++)
		{
			for (int k = 0; k < 4; k++)
			{
				int col = x + (k is 1 or 2 ? 1 : 0);
				int line = row + (k < 2 ? 0 : 1);
				float v = line * .5f;
				float u = line == 0 ? from[col] : to[col];
				_quad[k] = new Vector2(u / 288, v - .03f) * size;
				_uv[k] = (cel.Area.Position + new Vector2(144 + from[col], v * 350)) / tex;
			}
			_canvas.DrawPrimitive(_quad, _white, _uv, atlas);
		}
		_white[0] = Colors.White;
		_canvas.DrawSetTransform(Vector2.Zero);
	}

	private void Turn(Cel[] keys, float yaw, Vector2 pivot, Vector2 size, float roll, float y)
	{
		int i = Interval(keys, yaw);
		var a = keys[i];
		var b = keys[i + 1];
		bool head = keys == Faces;
		float phase = Clamp(InverseLerp(a.Angle, b.Angle, yaw), 0, 1);
		Vector2 target = head ? FaceGuides[i].Lerp(FaceGuides[i + 1], phase) : default;
		float margin = head ? .28f : .18f;
		float t = SmoothStep(margin, 1 - margin, phase);
		// Bring in the upper layer before fading the lower silhouette.
		if (t < 1) Paint(a, 1 - SmoothStep(.72f, 1, t));
		if (t > 0) Paint(b, SmoothStep(0, .82f, t));

		void Paint(Cel cel, float alpha)
		{
			int index = cel == a ? i : i + 1;
			if (head && cel == RestingFace)
			{
				// Register the original portrait to the nearest turn drawing.
				// Finish that handoff before blending to the next angle.
				float turn = SmoothStep(.004f, .085f, Abs(yaw - cel.Angle));
				if (turn > 0) PortraitTurn(cel, FaceGuides[index], target, pivot, size, roll, alpha * SmoothStep(0, .8f, turn));
				if (turn >= 1) return;
				alpha *= 1 - SmoothStep(.22f, 1, turn);
				const float scale = .95f;
				Vector2 origin = pivot - new Vector2(485, 78).Rotated(roll) * scale;
				_canvas.DrawSetTransform(origin, roll, Vector2.One * scale);
				_white[0] = new Color(Colors.White, alpha);
				_canvas.DrawPolygon(Portrait, _white, PortraitUv, _original);
				_white[0] = Colors.White;
				_canvas.DrawSetTransform(Vector2.Zero);
				return;
			}
			if (head) PortraitTurn(cel, FaceGuides[index], target, pivot, size, roll, alpha);
			else Stamp(cel.Inbetween ? Art.Pivot : Art.Armour, cel.Area, pivot, size, roll, .5f, y, opacity: alpha);
		}
	}

	private void Coat()
	{
		float yaw = Yaw(_body.Torso);
		var hip = Project(_body.Hip);
		float belt = Yaw(_body.Belt);
		float stride = _pose.Cut * SmoothStep(65, 248, _pose.Step);
		float bend = _pose.Crouch;
		Turn(Skirt, Abs(belt), hip, new(SignNonZero(belt) * (283 - 36 * Sin(Abs(belt)) + 37 * bend),
			180 - 73 * bend - 77 * stride), .09f * _pose.Lean + .13f * bend + .21f * stride, .12f);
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
		float lift = Max(0, _pose.Lean) * 193 + .62f * lag.Length() + 95 * _pose.Pass + 144 * _pose.Crouch
			+ 119 * _pose.Cut * SmoothStep(65, 248, _pose.Step);
		var end = root + new Vector2(-88 - lift + 13 * Sin(_time * 2.6f), 389 - lift * .73f - 113 * _pose.FollowThrough);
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
	private void Limb(Rect2 region, Vector3 a, Vector3 b, float width, float before, float after, float shade,
		float cant = 0, Vector2 wristOffset = default, float opacity = 1)
	{
		var start = Project(a);
		var end = Project(b) + wristOffset;
		var axis = end - start;
		float length = Max(width * .17f, axis.Length());
		float height = length + before + after;
		Stamp(Art.Limbs, region, (start + end) * .5f, new(width, height),
			axis.Angle() - Pi / 2 + cant, .5f, (before + length * .5f) / height, shade, opacity);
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

	// The palm rotates about the actual haft. Its radial direction is
	// determined before projection, including when we see past the fist
	// straight down the forearm. Keep the thumb end fixed through guard.
	internal enum Grasp { Palm, Back, AlongPalm, AlongBack, Knuckles, RearBack, ThumbWeb }

	internal readonly record struct GripView(Vector2 Axis, Vector2 Arm, float Reach, float Facing, bool Right, bool Thrust, bool Rear, Grasp? CutGrip = null)
	{
		internal bool Lengthwise => Thrust || Reach > .77f && Arm.Dot(Axis) > .72f && Abs(Facing) > .22f;
		internal Grasp Cel => CutGrip ?? (Rear ? Grasp.RearBack : Thrust ? Grasp.AlongBack : Lengthwise
			? (Facing >= 0 ? Grasp.AlongPalm : Grasp.AlongBack)
			: Abs(Facing) < .51f || Abs(Arm.Cross(Axis)) < .44f ? Grasp.Knuckles
			: Facing > 0 ? Grasp.Palm : Grasp.Back);
		internal bool Mirror => Cel == Grasp.Palm ? !Right : Right;
		internal Vector2 CuffOffset(float scale)
		{
			if (CutGrip != null)
				return (Axis * -30 + Axis.Orthogonal() * 17).Slide(Arm) * scale;
			if (Reach < .69f) return Vector2.Zero;
			float side = (Right ? -1 : 1) * Clamp(Facing * 2.5f, -1, 1);
			// Only the component across the wrist needs a correction.
			var socket = Axis * -32 + Axis.Orthogonal() * (side * 15);
			return socket.Slide(Arm) * (scale * SmoothStep(.69f, .9f, Reach) * SmoothStep(.62f, .92f, Arm.Dot(Axis)));
		}
	}

	internal static GripView GripAt(in SoldierPose body, bool right)
	{
		var hand = right ? body.RightHand : body.LeftHand;
		var elbow = body.Elbow(right);
		var pos = Project(hand);
		var arm = (pos - Project(elbow)).Normalized();
		var axis = (Project(hand + body.Axis * 10) - pos).Normalized();
		var forearm = (hand - elbow).Normalized();
		float facing = body.GripNormal(right).Dot(TowardEye(hand));
		Grasp? cutGrip = !right && body.CutAcross ? (body.CutThumbFirst ? Grasp.ThumbWeb : Grasp.AlongPalm) : null;
		return new(axis, arm, forearm.Dot(body.Axis), facing, right, right && body.ThrustGrip, !right && body.RearGrip, cutGrip);
	}

	// Mirror *across* the pole. Flipping a world-space axis instead
	// would also reverse the index and pinky as the shaft turns upright.
	internal static Transform2D GraspFrame(Vector2 pos, Vector2 axis, float scale, bool flip) =>
		new(axis * scale, axis.Orthogonal() * (flip ? scale : -scale), pos);

	private bool Holding(bool right, Vector3 hand) =>
		(right ? _pose.RightGrip >= .55f : _pose.Pass <= .15f) &&
		(hand - _body.Grip).Slide(_body.Axis).LengthSquared() <= 32 * 32;

	private void Arm(bool right, bool front)
	{
		var hand = right ? _body.RightHand : _body.LeftHand;
		var shoulder = right ? _body.RightShoulder : _body.LeftShoulder;
		var elbow = _body.Elbow(right);
		float shade = shoulder.Z < 0 ? .86f : 1;
		// The original portrait shows the far pauldron edge-on, tucked
		// behind the chest strap. Keep the joint and spear grip in place.
		float rest = right ? 0 : _pose.Rest * (1 - SmoothStep(0, .4f, Max(_pose.Order, _pose.Plant)));
		var cap = shoulder + new Vector3(-26, -17, 0) * rest;
		void Upper(float opacity = 1) =>
			Limb(new(85, 15, 266, 396), cap, elbow, 142 - 48 * rest, 68 - 32 * rest, 47 - 20 * rest, shade,
				(-.21f - .05f * rest) * (1 - _pose.Overhead), opacity: opacity);
		bool inward = right && _body.RightElbowInFront;
		float overlap = inward ? SmoothStep(60, 120, elbow.Z - hand.Z) : 0;
		bool raised = right && _pose.Overhead > .29f;
		if (front == raised && overlap < 1) Upper();
		bool nearForearm = hand.Z > 0 || elbow.Z > 0 || _pose.Sweep > .5f && hand.Z > -85;
		if (front == (nearForearm && (right || !_body.CutFarArm)))
		{
			Vector2 offset = default;
			if (Holding(right, hand))
			{
				var grip = GripAt(_body, right);
				offset = grip.CuffOffset(Scale(hand));
			}
			Limb(new(519, 12, 210, 403), elbow, hand, 99, 53 - 29 * overlap, -6, Max(shade, .91f), wristOffset: offset);
			if (inward) Hand(true);
			// The same sleeve moves in front of both the bracer and fist
			// as the forearm turns into depth. Only the overlap changes.
			if (overlap > 0) Upper(overlap);
		}
	}

	// The two neutral hands include the original fabric cuff. Coordinates
	// are in Longtao.png, with each hand pivoted at its knuckles.
	private static readonly Vector2[] Loose =
	[
		new(365, 717), new(380, 712), new(398, 710), new(413, 714), new(430, 729),
		new(435, 753), new(427, 762), new(423, 761), new(420, 771), new(412, 776),
		new(400, 774), new(395, 777), new(389, 775), new(378, 773), new(369, 765),
		new(366, 757)
	];
	private static readonly Vector2[] Closed =
	[
		new(641, 641), new(645, 620), new(655, 610), new(664, 608), new(671, 604),
		new(681, 604), new(692, 610), new(702, 609), new(713, 612), new(718, 619),
		new(718, 628), new(716, 631), new(719, 636), new(718, 642), new(714, 648),
		new(713, 656), new(708, 664), new(707, 671), new(699, 676), new(681, 674),
		new(675, 671), new(664, 672), new(649, 666), new(642, 654)
	];
	private static readonly Vector2[] LooseUv = System.Array.ConvertAll(Loose, p => p / 1024);
	private static readonly Vector2[] ClosedUv = System.Array.ConvertAll(Closed, p => p / 1024);

	// Both painted landmarks matter: the knuckles stay at the grasp,
	// and the middle of the cuff must lie on the line back to the elbow.
	internal static Transform2D HandFrame(Vector2 pos, float wrist, float scale, bool reflect,
		Vector2 centre, Vector2 cuff)
	{
		float mirror = reflect ? -1 : 1;
		float angle = wrist - (centre - cuff).Angle() * mirror;
		return new Transform2D(angle, new Vector2(scale, scale * mirror), 0, pos).TranslatedLocal(-centre);
	}

	private void OriginalHand(Vector2 pos, float wrist, float scale, bool right, bool loose, float opacity = 1)
	{
		var frame = loose
			? HandFrame(pos, wrist, scale, !right, new(397, 746), new(391, 714))
			: HandFrame(pos, wrist, scale, right, new(685, 640), new(647, 636));
		_canvas.DrawSetTransformMatrix(frame);
		_white[0] = new(Colors.White, opacity);
		_canvas.DrawPolygon(loose ? Loose : Closed, _white, loose ? LooseUv : ClosedUv, _original);
		_white[0] = Colors.White;
	}

	// Viewed along the thumb web, the index curls behind the shaft and
	// the thumb crosses it. Keep the wrist on the same side as AlongPalm.
	private static readonly Vector2[] WebOutline =
	[
		new(-40, -32), new(-24, -32), new(-16, -37), new(-7, -37),
		new(-2, -35), new(7, -37), new(14, -36), new(19, -32),
		new(25, -32), new(31, -29), new(36, -22), new(36, -15),
		new(32, -11), new(25, -10), new(23, -6), new(25, 1),
		new(30, 10), new(30, 20), new(27, 27), new(20, 30), new(11, 29),
		new(3, 25), new(-12, 21), new(-23, 14), new(-31, 6), new(-40, 3), new(-40, -32)
	];
	private static readonly Vector2[] WebShadow =
	[
		new(-40, -10), new(-26, -5), new(-13, 8), new(6, 14), new(18, 22),
		new(25, 21), new(30, 16), new(27, 27), new(20, 30), new(11, 29),
		new(3, 25), new(-12, 21), new(-23, 14), new(-31, 6), new(-40, 3)
	];
	private static readonly Vector2[] ThumbCrease = [new(24, -5), new(19, -11), new(12, -14), new(5, -14)];

	private void DrawThumbWeb()
	{
		// The curled fingertips just clear the bottom of the pole.
		_canvas.DrawCircle(new(-5, 21), 11, new("241c19"));
		_canvas.DrawCircle(new(-5, 21), 7, new("b47e5b"));
		_canvas.DrawColoredPolygon(WebOutline, new("dfae87"));
		_canvas.DrawColoredPolygon(WebShadow, new("b47e5b"));
		_canvas.DrawLine(new(-4, -34), new(-6, -25), new("885236"), 3, true);
		_canvas.DrawLine(new(18, -31), new(15, -24), new("885236"), 3, true);
		_canvas.DrawPolyline(ThumbCrease, new("885236"), 3, true);
		_canvas.DrawPolyline(WebOutline, new("241c19"), 4, true);
	}

	private void Hand(bool right)
	{
		var hand = right ? _body.RightHand : _body.LeftHand;
		var pos = Project(hand);
		float scale = Scale(hand);
		float wrist = (pos - Project(_body.Elbow(right))).Angle();

		if (right && _pose.Palm > .42f)
		{
			// Plant the wrist against the bracer, then extend the fingers
			// vertically as the palm heel drives along the line of attack.
			float spread = 2 * SmoothStep(.42f, .78f, _pose.Palm);
			float tilt = Lerp(.42f + wrist * .32f, .025f, SmoothStep(.42f, .92f, _pose.Palm));
			_canvas.DrawSetTransformMatrix(new Transform2D(tilt - Pi / 2, Vector2.One * scale * .88f, 0, pos)
				.TranslatedLocal(new Vector2(-48, -26)));
			_canvas.DrawTextureRectRegion(Art.Grasp, new Rect2(0, 0, 160, 96), new Rect2(Round(spread) * 640, 384, 640, 384));
			return;
		}

		if (!Holding(right, hand))
		{
			OriginalHand(pos, wrist, scale, right, loose: true);
			return;
		}

		var eye = TowardEye(hand);
		float depth = _body.Axis.Dot(eye);
		var grip = GripAt(_body, right);
		var axis = grip.Axis;
		float side = Vector2.FromAngle(wrist).Cross(axis);
		// Keep the fingers wrapped around the vertical haft during the stamp.
		float rest = _pose.Rest * (1 - SmoothStep(0, .35f, _pose.Plant));
		float planted = grip.Cel == Grasp.Palm ? SmoothStep(.95f, .998f, -side) * rest : 0;
		if (planted < 1)
		{
			_canvas.DrawSetTransformMatrix(GraspFrame(pos, axis, scale, grip.Mirror));
			if (grip.Cel == Grasp.ThumbWeb) DrawThumbWeb();
			else _canvas.DrawTextureRectRegion(Art.Grasp, new Rect2(-48, -48, 96, 96),
					new Rect2((int)grip.Cel * 384, 0, 384, 384), new Color(Colors.White, 1 - SmoothStep(.54f, 1, planted)));
		}
		if (planted > 0) OriginalHand(pos, wrist, scale, right, loose: false, SmoothStep(0, .8f, planted));

		// The near end passes over the fingers when looking down the shaft.
		float endOn = SmoothStep(.85f, .98f, Abs(depth));
		if (endOn > 0 && (_pose.Sweep > 0 || _pose.Order > 0))
		{
			_canvas.DrawSetTransform(Vector2.Zero);
			float station = (hand - _body.Grip).Dot(_body.Axis);
			// The visible end starts at the near rim of the fist. Keep
			// the centre occluded even when the two hands overlap.
			float rim = Min(69, 25 / Max(.001f, Sqrt(Max(0, 1 - depth * depth))));
			float from = depth > 0 ? station + rim : Max(-254, station - 200);
			float to = depth > 0 ? (right ? station + 202 : 370) : station - rim;
			_white[0] = new(Colors.White, endOn);
			if (to > from) Strip(from, to, 13, 588 - (to + 254) * .486f, 588 - (from + 254) * .486f);
			if (to == 370) Strip(347, SpearPose.Blade, 41, 11, 292);
			if (from == -254) Strip(-343, -246, 25, 878, 981);
			_white[0] = Colors.White;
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
	internal void DrawSpearEcho(CanvasItem canvas, in SoldierPose body, Vector2 offset, Color tint)
	{
		_white[0] = tint;
		Strip(canvas, body, offset, -254, 370, 13, 285, 588);
		Strip(canvas, body, offset, 347, SpearPose.Blade, 41, 11, 292);
		_white[0] = Colors.White;
	}

	private void Strip(float from, float to, float width, float top, float bottom) =>
		Strip(_canvas, _body, Vector2.Zero, from, to, width, top, bottom);

	private void Strip(CanvasItem canvas, in SoldierPose body, Vector2 offset, float from, float to, float width, float top, float bottom)
	{
		Vector3 start = body.Shaft(from), end = body.Shaft(to);
		Vector2 a = Project(start) + offset, b = Project(end) + offset;
		var normal = (b - a).Normalized().Orthogonal() * width;
		_quad[0] = a + normal * Scale(start); _quad[1] = b + normal * Scale(end);
		_quad[2] = b - normal * Scale(end); _quad[3] = a - normal * Scale(start);
		_uv[0] = PoleUv(bottom, -width); _uv[1] = PoleUv(top, -width);
		_uv[2] = PoleUv(top, width); _uv[3] = PoleUv(bottom, width);
		canvas.DrawPrimitive(_quad, _white, _uv, _original);
	}
}
