using Godot;
using static Godot.Mathf;

namespace Squ.Presentation;

/// <summary>Right-handed space. +X is the enemy, +Y up, +Z towards the camera.
/// A front-facing soldier's anatomical right is -X. Limbs never exchange nodes.</summary>
internal readonly struct SoldierPose
{
	internal readonly Vector3 Hip, Neck, Head, LeftAnkle, RightAnkle;
	internal readonly Basis Torso, Skull, Belt;
	internal readonly Vector3 Grip, Axis, LeftHand, RightHand;
	internal readonly Vector3 RightShoulder, LeftShoulder;
	private readonly float _leftLink, _rightLink;
	private readonly float _crouch, _rest, _overhead, _catchTurn, _salute, _guard, _drive, _shaftSupport, _cut, _palm, _through, _plant;

	internal Vector3 Shaft(float along) => Grip + Axis * along;

	// The right hand closes over the haft before the step. Keep its
	// silhouette through the passing elbow and the return to two hands.
	internal bool RearGrip => _palm >= .64f;
	internal bool ThrustGrip => _catchTurn > 0 && _overhead == 0;

	// The thumb runs towards the blade. With the forearm pointing right
	// and the shaft upright, the left palm and the right knuckles face +Z.
	internal Vector3 GripNormal(bool right)
	{
		var forearm = ((right ? RightHand : LeftHand) - Elbow(right)).Normalized();
		var normal = forearm.Cross(Axis);
		normal = (right ? -normal : normal) / Max(.64f, normal.Length());

		// At extension the cross product degenerates. Carry the roll
		// from the shoulder instead of flipping when the elbow crosses
		// the projected pole. The thrust bears down, the cut cradles the haft.
		var lateral = Torso.Y.Cross(Axis);
		var turned = right ? lateral : -lateral;
		return normal.Lerp(turned, SmoothStep(.52f, .82f, forearm.Dot(Axis)) * lateral.Length());
	}

	internal SoldierPose(SpearPose p)
	{
		_crouch = p.Crouch;
		_cut = p.Cut;
		_palm = p.Palm;
		_through = p.FollowThrough;
		_plant = p.Plant;
		_guard = SmoothStep(0, 1, p.Block);
		_drive = p.Pass * SmoothStep(178, 336, p.Wrist.X - 500 - p.Hip.X);
		_shaftSupport = (1 - SmoothStep(0, .32f, p.Turn)) * p.Hold * (1 - p.Sweep) * (1 - p.Block) * (1 - p.Crouch)
			* (1 - p.Overhead) * (1 - p.Pass) * SmoothStep(.6f, 1.28f, p.Spear);
		_rest = p.Rest;
		_salute = SmoothStep(0, .27f, p.Order) * (1 - SmoothStep(.4f, .86f, p.Order))
			* SmoothStep(0, 97, -p.Reach.Y);
		_catchTurn = SmoothStep(0, .27f, Max(p.Pass, p.Turn * (1 - p.Overhead))) * (1 - p.Sweep)
			* SmoothStep(.48f, 1, p.Hold);
		float sweep = p.Sweep;
		float yaw = Lerp(.64f + 1.91f * p.Turn + 1.18f * p.Palm, .30f - .75f * p.Yaw, sweep);
		float open = SmoothStep(.4f, 1, p.Order);
		float drive = p.Cut * SmoothStep(-.80f, 1.31f, p.Spear);
		// Negative yaw draws the left hand across the chest to the
		// soldier's right. Unwind the eyes and shoulders together as
		// the spear passes through upright. The return stops at neutral.
		float cutTurn = p.Cut * (SmoothStep(-.88f, 1.52f, p.Spear) - .305f);
		yaw += .91f * cutTurn + .81f * _through;
		yaw -= .08f * p.Crouch + .285f * p.Block;
		// Turn with the lift and look along the shaft on extension.
		float orderTurn = .13f * _salute + .415f * open;
		yaw += orderTurn;
		// Look into the turn early, then keep the enemy in sight as the
		// shoulders pass through profile. The neck follows the rotating ribs.
		float look = .61f + 1.79f * p.Turn + .96f * p.Palm + .115f * Sin(Tau * p.Turn);
		float headYaw = Lerp(look, 1.21f - .25f * p.Yaw, sweep);
		headYaw += .87f * cutTurn + .92f * orderTurn + .37f * _through;
		// Settle on a clean profile throughout the grounded hold.
		headYaw = Lerp(headYaw, Pi / 2, p.Crouch);
		headYaw = Clamp(headYaw, yaw - 1.24f, yaw + 1.24f);

		Hip = new(p.Hip.X, 278 - p.Hip.Y, 0);
		Torso = new Basis(Vector3.Back, -p.Lean) * new Basis(Vector3.Up, yaw);
		Belt = new Basis(Vector3.Up, Lerp(.63f, yaw - orderTurn - .51f * _through, .71f) + .29f * orderTurn);
		float breath = p.Breath;
		Neck = Hip + Torso * new Vector3(0, 221 + breath, 0);
		float high = _overhead = p.Overhead;
		// Settle the helmet over the collar and keep the chin slightly tucked.
		Head = Neck + new Vector3(79 * p.Lean + 23 * high - 17 * p.Block - 5 * p.Rest,
			159 - 69 * high - 3 * p.Rest, 0);
		Skull = new Basis(Vector3.Back, -.57f * p.Lean - .21f * high - .023f * p.Rest) * new Basis(Vector3.Up, headYaw);
		LeftAnkle = new(54 + p.Step, 41 + p.Lift, -54);
		RightAnkle = new(-74 + p.RearStep, 41 + p.RearLift, 59 + 36 * Sin(Pi * p.RearStep / 406));
		RightShoulder = Hip + Torso * new Vector3(-107, 166 + breath - 5 * p.Rest, 0);
		LeftShoulder = Hip + Torso * new Vector3(107, 166 + breath, 0);

		float pitch = SpearPose.Level - p.Spear;
		pitch += .50f * p.Palm;
		float clear = Sin(Pi * p.Block);
		float yawPole = p.Yaw + high * .66f - .43f * clear;
		// The blade turns away from the camera before the hand passes
		// the far hip. Let the butt clear the ribs before opening the arm.
		float trail = SmoothStep(.32f, 1, _through);
		yawPole -= 3.18f * SmoothStep(.055f, .88f, _through);
		pitch -= .072f * trail;
		Axis = new(Cos(pitch) * Cos(yawPole), Sin(pitch), Cos(pitch) * Sin(yawPole));
		float held = p.RightGrip;
		Vector3 fore = new(p.Wrist.X - 500, SpearPose.Ground - p.Wrist.Y, Lerp(-55, 161, p.Hold) - 68 * p.Block);
		fore.Z -= 108 * open;
		// Leave a bend in the elbow at the bottom of the arc. The butt
		// clears the forearm instead of passing through the bracer.
		fore.Z += 244 * p.Cut - 321 * drive;
		fore += new Vector3(126, 87, 0) * Sin(Pi * p.Cut);
		fore.X -= 503 * trail;
		fore.Z -= 126 * SmoothStep(.05f, .55f, _through);
		fore.Y += 111 * trail - 19 * Sin(Pi * _through);
		// Stay outside the breastplate as the butt passes across the belt.
		fore.X += p.Hold * (1 - p.Pass) * (1 - p.Block) * Max(0, 169 - (fore.X - p.Hip.X)) * .68f;
		fore.X += 92 * Sin(Pi * p.Hold);
		fore.Y += 36 * clear;
		fore.Z += 48 * Sin(Pi * p.Hold) - 74 * p.Crouch;
		fore.Z += 46 * Sin(Pi * p.Pass);
		fore = fore.Lerp(new Vector3(-113, 348, -196), p.Palm);
		fore.Z -= 132 * Sin(Pi * p.Palm);
		// The staff revolves around the body, with the shoulders leading the blade.
		Vector3 radial = new(-Sin(p.Yaw), 0, Cos(p.Yaw));
		Vector3 wheel = Hip + new Vector3(0, 351 - Hip.Y, 0) + radial * 159 + Axis * 105;
		fore = fore.Lerp(wheel, sweep);
		// In reverse guard the left fist stays low at the ferrule end.
		// Let the free hand catch the upper half only after the pole clears.
		// Point from the planted grip, including the lift and recovery.
		// During a cut, feed the blade forward before it rounds the hip
		// so the counterweight stays outside the armour.
		float slide = -85 * p.Block - 168 * drive + 234 * trail;
		Vector3 spacing = Axis * (202 - 508 * SmoothStep(0, .46f, p.Block));
		// During the handoff the reach target drives the rear hand.
		fore += spacing * p.Pass;
		_leftLink = _rightLink = 133;
		if (high > 0)
		{
			// Carry the centre of the grip around the helmet. The tip leads
			// the backswing and trails the shoulders on the way down.
			float raise = SmoothStep(0, .57f, high);
			var centre = Head + new Vector3(220 * Sin(pitch) - 139 * high * high,
				-(249 + 26 * high * high) * Cos(pitch), 200 * (1 - high * high));
			fore = fore.Lerp(centre + spacing * .5f, raise);
			// The oversized helmet is taller than an entire resting arm.
			// Share the extra reach between a bounded shrug and equal stretch
			// of both painted links, retaining a bend in the leading elbow.
			(LeftShoulder, _leftLink) = Raise(LeftShoulder, fore, raise, 0);
			(RightShoulder, _rightLink) = Raise(RightShoulder, fore - spacing, raise, 36 * high * high);
		}
		Vector3 freeRight = RightShoulder + Torso * new Vector3(-19 - 7 * p.Rest, -206 - 39 * p.Rest, 42 - 13 * p.Rest);
		freeRight += new Vector3(-151, 56, -62) * drive;
		freeRight += new Vector3(-20, 4, -10) * open;
		freeRight = freeRight.Lerp(Hip + Torso * new Vector3(-92, 5, 72), _plant);
		freeRight = freeRight.Lerp(Hip + new Vector3(154, 169, 232), _through)
			+ Vector3.Back * (136 * Sin(Pi * _through));
		// Fold the forearm up first. Drive the heel of the palm forward
		// only after the wrist has risen to chest height.
		float push = SmoothStep(.56f, 1, p.Palm);
		Vector3 cast = RightShoulder + new Vector3(90 + 162 * push, -28 + 32 * push, 62 - 32 * push);
		Vector3 freeLeft = LeftShoulder + new Vector3(1, -128, -93);
		for (int i = 0; i < 3; i++)
		{
			Vector3 reach = fore - LeftShoulder;
			fore = fore.Lerp(LeftShoulder + reach.LimitLength(2 * _leftLink - 2), 1 - SmoothStep(0, .26f, p.Pass));
			reach = fore - spacing - RightShoulder;
			fore = fore.Lerp(RightShoulder + reach.LimitLength(2 * _rightLink - 2) + spacing, held);
		}
		fore.Y = Max(fore.Y, -Axis.Y * (SpearPose.Blade - slide) + 40 * _through);
		Grip = fore - Axis * slide;
		float release = p.Pass;
		var guidingArm = LeftShoulder + (fore - LeftShoulder).LimitLength(2 * _leftLink - 2);
		LeftHand = guidingArm.Lerp(freeLeft, release) + new Vector3(33, 52, -88) * Sin(Pi * release);
		RightHand = freeRight.Lerp(cast, SmoothStep(0, .64f, p.Palm)).Lerp(fore - spacing, held);
	}

	private static (Vector3 Shoulder, float Link) Raise(Vector3 joint, Vector3 hand, float amount, float bend)
	{
		Vector3 reach = hand - joint;
		float extra = Max(0, reach.Length() - 256 + bend) * amount;
		float shrug = Min(81, extra * .47f);
		return (joint + reach.Normalized() * shrug, 133 + (extra - shrug) * .5f);
	}

	// Two-link inverse kinematics. The pole vector chooses which side
	// the knee or elbow bends towards, independently of drawing order.
	internal static Vector3 Joint(Vector3 root, Vector3 end, Vector3 pole, float halfSpan)
	{
		var axis = (end - root).Normalized();
		var direction = pole.Slide(axis).Normalized();
		float height = Sqrt(Max(0, halfSpan * halfSpan - root.DistanceSquaredTo(end) * .25f));
		return root.Lerp(end, .5f) + direction * height;
	}
	internal Vector3 Elbow(bool right)
	{
		float side = right ? -1 : 1;
		Vector3 pole = Torso.X * (.83f * side) - Vector3.Up - Torso.Z * .36f;
		if (right)
		{
			pole = pole.Lerp(new Vector3(-.55f, 0, -.83f), _rest);
			pole = pole.Lerp(new Vector3(-1, -.2f, .17f), _plant);
			// Clear the flank on both sides of the handoff. Otherwise the
			// elbow pole can line up with the reach and flip on recovery.
			pole = pole.Lerp(new Vector3(-1, -.6f, 1.35f), _catchTurn);
			// Flare the rear elbow out of the line of the haft. On the pass
			// drive the hand from above the shaft as the back turns to camera.
			pole = pole.Lerp(new Vector3(-.75f, .12f, 1), _shaftSupport);
			pole = pole.Lerp(new Vector3(-.3f, -1.05f, 1), _drive);
			pole = pole.Lerp(new Vector3(-.8f, -.85f, .65f), _palm);
			pole = pole.Lerp(new Vector3(1, -.58f, .46f), _through);
			pole.Z -= .8f * SmoothStep(0, .2f, _through) * (1 - SmoothStep(.36f, .88f, _through));
		}
		pole = pole.Lerp(right ? new Vector3(-1, 0, 1) : new Vector3(1, 0, -1),
			SmoothStep(right ? .54f : .2f, right ? 1 : .69f, _overhead));
		if (!right) pole = pole.Lerp(new Vector3(-1, 0, -1), SmoothStep(.71f, 1, _overhead));
		// Drop the resting elbow until the forearm meets the original
		// grip at a right angle to the planted spear.
		if (!right)
		{
			pole = pole.Lerp(new Vector3(0, -1, -.58f), _rest);
			// Lift from the elbow, leaving room between the bracer and shaft.
			pole = pole.Lerp(new Vector3(-1, -.4f, -.78f), _salute);
			pole = pole.Lerp(new Vector3(-.49f, -.33f, -1), _plant);
			pole = pole.Lerp(new Vector3(-.95f, -1, -.02f), _guard);
			pole = pole.Lerp(new Vector3(.25f, -1, -.65f), _shaftSupport);
			// Open the elbow as the fist comes to the breastplate, then
			// lead it down and away from the descending blade.
			pole = pole.Lerp(Vector3.Right, _cut * SmoothStep(.1f, .68f, -Axis.X));
			pole = pole.Lerp(new Vector3(-.75f, -1, -.83f), _cut * SmoothStep(.21f, .94f, Axis.X));
			pole = pole.Lerp(new Vector3(-.1f, -.55f, 1), SmoothStep(.03f, .33f, _through));
		}
		// Flare the leading elbow out as the shoulder dips below the knee.
		// A relaxed hanging elbow would pass through the floor here.
		if (!right) pole = pole.Lerp(new Vector3(1, .68f, -.38f), SmoothStep(.25f, .94f, _crouch));
		return Joint(right ? RightShoulder : LeftShoulder, right ? RightHand : LeftHand, pole, right ? _rightLink : _leftLink);
	}
	internal Vector3 Socket(bool right) => Hip + Belt.X * (right ? -58 : 58);
	internal Vector3 Knee(bool right) => Joint(Socket(right), right ? RightAnkle : LeftAnkle,
		new Vector3(1 - .94f * _rest, .1f, right ? .64f + .8f * _cut : -.54f), 127);
}
