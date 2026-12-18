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
	private readonly float _crouch;

	internal Vector3 Shaft(float along) => Grip + Axis * along;

	internal SoldierPose(SpearPose p)
	{
		_crouch = p.Crouch;
		float sweep = p.Sweep;
		float yaw = Lerp(.64f + 1.91f * p.Turn + 1.18f * p.Palm, .30f - .75f * p.Yaw, sweep);
		yaw -= .08f * p.Crouch;
		// Look into the turn early, then keep the enemy in sight as the
		// shoulders pass through profile. The neck follows the rotating ribs.
		float look = .61f + 1.79f * p.Turn + .96f * p.Palm + .115f * Sin(Tau * p.Turn);
		float headYaw = Lerp(look, 1.21f - .25f * p.Yaw, sweep);
		// Settle on a clean profile throughout the grounded hold.
		headYaw = Lerp(headYaw, Pi / 2, p.Crouch);
		headYaw = Clamp(headYaw, yaw - 1.24f, yaw + 1.24f);

		Hip = new(p.Hip.X, 278 - p.Hip.Y, 0);
		Torso = new Basis(Vector3.Back, -p.Lean) * new Basis(Vector3.Up, yaw);
		Belt = new Basis(Vector3.Up, Lerp(.63f, yaw, .71f));
		Neck = Hip + Torso * new Vector3(0, 221, 0);
		Head = Neck + new Vector3(79 * p.Lean, 159, 0);
		Skull = new Basis(Vector3.Back, -.57f * p.Lean) * new Basis(Vector3.Up, headYaw);
		LeftAnkle = new(54 + p.Step, 41 + p.Lift, -54);
		RightAnkle = new(-74 + p.RearStep, 41 + p.RearLift, 59 + 36 * Sin(Pi * p.RearStep / 406));
		RightShoulder = Hip + Torso * new Vector3(-107, 166, 0);
		LeftShoulder = Hip + Torso * new Vector3(107, 166, 0);

		float pitch = SpearPose.Level - p.Spear;
		pitch += .50f * p.Palm;
		Axis = new(Cos(pitch) * Cos(p.Yaw), Sin(pitch), Cos(pitch) * Sin(p.Yaw));
		Vector3 fore = new(p.Wrist.X - 500, SpearPose.Ground - p.Wrist.Y, Lerp(-55, 161, p.Hold));
		// Stay outside the breastplate as the butt passes across the belt.
		fore.X += p.Hold * (1 - p.Pass) * Max(0, 169 - (fore.X - p.Hip.X)) * .68f;
		fore.X += 92 * Sin(Pi * p.Hold);
		fore.Z += p.Pass * 30 + 48 * Sin(Pi * p.Hold) - 74 * p.Crouch;
		fore.Z += 46 * Sin(Pi * p.Pass);
		fore = fore.Lerp(new Vector3(-113, 348, -196), p.Palm);
		fore.Z -= 132 * Sin(Pi * p.Palm);
		// The staff revolves around the body, with the shoulders leading the blade.
		Vector3 radial = new(-Sin(p.Yaw), 0, Cos(p.Yaw));
		Vector3 wheel = Hip + new Vector3(0, 351 - Hip.Y, 0) + radial * 159 + Axis * 105;
		fore = fore.Lerp(wheel, sweep);
		// The handoff always keeps the right hand on the same spot on
		// the shaft. After the catch the reach target drives the rear hand.
		Vector3 spacing = Axis * 202;
		fore += spacing * p.Pass;
		Vector3 freeRight = RightShoulder + Torso * new Vector3(-19, -206, 42);
		Vector3 cast = RightShoulder + new Vector3(247, 31, 28);
		Vector3 freeLeft = LeftShoulder + new Vector3(1, -128, -93);
		for (int i = 0; i < 3; i++)
		{
			Vector3 reach = fore - LeftShoulder;
			fore = fore.Lerp(LeftShoulder + reach.LimitLength(264), 1 - SmoothStep(0, .26f, p.Pass));
			reach = fore - spacing - RightShoulder;
			fore = fore.Lerp(RightShoulder + reach.LimitLength(264) + spacing, p.Hold);
		}
		fore.Y = Max(fore.Y, -Axis.Y * SpearPose.Blade);
		Grip = fore;
		float release = p.Pass;
		var guidingArm = LeftShoulder + (fore - LeftShoulder).LimitLength(264);
		LeftHand = guidingArm.Lerp(freeLeft, release) + new Vector3(108, 0, -91) * Sin(Pi * release);
		RightHand = freeRight.Lerp(cast, p.Palm).Lerp(fore - spacing, p.Hold);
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
		// Flare the leading elbow out as the shoulder dips below the knee.
		// A relaxed hanging elbow would pass through the floor here.
		if (!right) pole = pole.Lerp(new Vector3(1, .68f, -.38f), SmoothStep(.25f, .94f, _crouch));
		return Joint(right ? RightShoulder : LeftShoulder, right ? RightHand : LeftHand, pole, 133);
	}
	internal Vector3 Socket(bool right) => Hip + Belt.X * (right ? -58 : 58);
	internal Vector3 Knee(bool right) => Joint(Socket(right), right ? RightAnkle : LeftAnkle,
		new Vector3(1, .1f, right ? .64f : -.54f), 127);
}
