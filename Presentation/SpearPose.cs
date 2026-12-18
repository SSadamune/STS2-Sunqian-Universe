using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;

namespace Squ.Presentation;

internal enum Gesture { Thrust, Sweep, Volley, Brace, Invoke, Flourish, Recoil, Rise, Dash, RisingCut, Slam }

/// <summary>Keyframes in the original 1024px art space. Positive angles turn the spear clockwise.</summary>
internal readonly record struct SpearPose(Vector2 Hip, float Lean, Vector2 Reach, float Spear, float Step,
	Vector2 Travel = default, float Lift = 0, float Hold = 0, float Yaw = 0,
	float Turn = 0, float Pass = 0, float RearStep = 0, float RearLift = 0, float Palm = 0)
{
	internal static Gesture For(CardModel card) => card switch
	{
		Blitzkrieg or LaserSwordAssassination or StarryNightStrike or RuthlessStrike => Gesture.Dash,
		TableFlip or MusouAttack => Gesture.Slam,
		HateTheHeavensStrike or ThrowHimOut => Gesture.RisingCut,
		SalvoStrike or FireNova or FireMeteorShower or ChickenFootCheeseScript => Gesture.Volley,
		{ Type: CardType.Attack, TargetType: TargetType.AllEnemies } or
			ArmInjuryWindmill or BenevolenceRighteousnessDualSwords => Gesture.Sweep,
		{ Type: CardType.Attack } => Gesture.Thrust,
		{ GainsBlock: true } => Gesture.Brace,
		ScriptCardTemplate or { Type: CardType.Power } => Gesture.Flourish,
		_ => Gesture.Invoke,
	};

	internal static SpearPose Idle(float time)
	{
		float breath = Mathf.Sin(time * 2.4f);
		return new(new(0, 4 * breath), 0.004f * breath, new(0, 3 * breath),
			0.012f * Mathf.Sin(time * 2.4f - 0.65f), 0);
	}

	internal static float DashScale(float targetX, float cardEdgeX) =>
		Mathf.Clamp(Mathf.Min(targetX - 1020, cardEdgeX - 375) / 544, .18f, 2.1f);

	internal static SpearPose Mix(SpearPose a, SpearPose b, float t) =>
		new(a.Hip.Lerp(b.Hip, t), Mathf.Lerp(a.Lean, b.Lean, t), a.Reach.Lerp(b.Reach, t),
			Mathf.Lerp(a.Spear, b.Spear, t), Mathf.Lerp(a.Step, b.Step, t),
			a.Travel.Lerp(b.Travel, t), Mathf.Lerp(a.Lift, b.Lift, t),
			Mathf.Lerp(a.Hold, b.Hold, t), Mathf.Lerp(a.Yaw, b.Yaw, t),
			Mathf.Lerp(a.Turn, b.Turn, t), Mathf.Lerp(a.Pass, b.Pass, t),
			Mathf.Lerp(a.RearStep, b.RearStep, t), Mathf.Lerp(a.RearLift, b.RearLift, t),
			Mathf.Lerp(a.Palm, b.Palm, t));

	internal const float Level = 1.446f;
	internal const float Blade = 627;
	internal const float Ground = 969;
	internal Vector2 Wrist => new Vector2(684, 638) + Reach;
	internal float Depth(float s) => s * Mathf.Cos(Spear - Level) * Mathf.Sin(Yaw);
	internal float Perspective(float s) => 1 / (1 - Depth(s) / 1580);

	// Rotate the entire rigid pole about the vertical axis before projecting.
	// Positive Z is towards the lens, the camera is slightly above chest height.
	internal Vector2 Shaft(float s)
	{
		float elevation = Spear - Level;
		float z = Depth(s);
		return Wrist + new Vector2(s * Mathf.Cos(elevation) * Mathf.Cos(Yaw),
			s * Mathf.Sin(elevation) + z * .115f) * Perspective(s);
	}

	internal Vector2 Tip => Shaft(Blade);
	internal Vector2 RearGrip => Shaft(-206 * (1 - Pass));
	internal static readonly SpearPose Charge = new(new(-32, 40), .067f, new(-62, 32), 1.12f, 65, Hold: 1);
	private static readonly SpearPose Land = new(new(71, 58), .21f, new(73, 24),
		Level + Mathf.Asin((Ground - 662) / Blade), 156, Hold: 1);

	internal static SpearPose Sample(Gesture move, float seconds, SpearPose start, SpearPose idle, float advance = 1)
	{
		if (seconds <= 0) return start;
		if (seconds >= Duration) return idle;
		(SpearPose wind, SpearPose hit, SpearPose follow) = move switch
		{
			// The right hand takes the load while both hands still share the shaft.
			Gesture.Thrust => (new SpearPose(new(-26, 36), -.044f, new(-57, 2), 1.27f, 0,
					Hold: 1, Turn: .19f, RearStep: 76, RearLift: 72),
				new SpearPose(new(105, 29), .22f, new(262, -66), 1.422f, 0, Hold: 1,
					Turn: 1, Pass: 1, RearStep: 353),
				new SpearPose(new(94, 34), .186f, new(222, -60), 1.447f, 0, Hold: 1,
					Turn: .94f, Pass: 1, RearStep: 353)),
			// The attacking arc is entirely horizontal in world space.
			Gesture.Sweep => (new SpearPose(new(-21, 23), -.055f, new(-104, -30), Level, 52,
					Hold: 1, Yaw: -1.40f, Turn: .73f),
				new SpearPose(new(38, 19), .11f, new(41, -24), Level, 89, Hold: 1, Turn: .24f),
				new SpearPose(new(50, 28), .085f, new(-159, -21), Level, 89, Hold: 1, Yaw: 1.875f)),
			Gesture.Dash => (LowGuard,
				new SpearPose(new(86, 38), .284f, new(225, -91), 1.31f, 154, new(497, -29), 23, 1),
				new SpearPose(new(71, 40), .223f, new(165, -44), 1.47f, 146, new(544, 0), Hold: 1)),
			Gesture.RisingCut => (new SpearPose(new(-23, 51), .15f, new(-7, 87), 1.8f, 0, Hold: 1),
				new SpearPose(new(24, 16), .06f, new(60, -12), 1.23f, 0, Hold: 1),
				new SpearPose(new(16, -12), -.114f, new(-7, -135), .49f, 0, Hold: 1)),
			Gesture.Slam => (new SpearPose(new(8, -9), -.16f, new(-52, -180), .36f, 82, new(0, -182), 59, 1,
					Turn: .25f, RearLift: 23),
				Land, Land with { Hip = new(58, 46), Lean = .176f }),
			Gesture.Volley => (DrawBack, new SpearPose(new(21, 7), .074f, new(92, -67), .78f, 34, Hold: .9f),
				new SpearPose(new(9, 5), .03f, new(61, -51), .55f, 30, Hold: .7f)),
			Gesture.Brace => (Guard, Guard with { Hip = new(-16, 32), Reach = new(-49, -113), Step = 49 },
				Guard with { Hip = new(-21, 28), Reach = new(-54, -105), Step = 49 }),
			Gesture.Recoil => (Guard, Guard with { Hip = new(-31, 25), Lean = -.176f, Reach = new(-122, -97) },
				Guard with { Hip = new(-37, 32), Lean = -.131f, Reach = new(-101, -85) }),
			Gesture.Flourish => (DrawBack, new SpearPose(new(5, -10), -.03f, new(36, -103), .21f, 16),
				new SpearPose(new(8, 23), .018f, new(23, 4), -.07f, 22)),
			Gesture.Rise => (new SpearPose(new(-10, 48), .11f, new(4, -10), .38f, 6),
				new SpearPose(new(0, 10), .01f, new(17, -10), .15f, 10),
				new SpearPose(new(0, -9), -.024f, new(20, -68), -.01f, 8)),
			_ => (DrawBack with { Palm = .39f }, new SpearPose(new(3, 4), -.04f, new(2, 1), .02f, 0, Palm: 1),
				new SpearPose(new(5, -3), -.035f, new(0, -3), .014f, 0, Palm: .96f)),
		};
		float carry = start.Travel.X * .76f;
		wind = wind with { Travel = wind.Travel + new Vector2(carry, start.Travel.Y * .3f) };
		hit = hit with { Travel = new(Mathf.Max(carry, hit.Travel.X * advance), hit.Travel.Y) };
		follow = follow with { Travel = new(Mathf.Max(carry, follow.Travel.X * advance), follow.Travel.Y) };
		if (seconds < WindUp)
		{
			float t = seconds / WindUp;
			var anticipation = Mix(start, wind, Ease(t));
			if (move == Gesture.Slam)
			{
				// Complete the preceding sweep before the legs extend.
				var push = Charge with { Travel = new(carry, 0), Yaw = start.Yaw };
				return t < .28f ? Mix(start, push, Ease(t / .28f)) : Mix(push, wind, 1 - Mathf.Pow((1 - t) / .72f, 2));
			}
			if (move == Gesture.Sweep)
				return anticipation with { Yaw = Mathf.Lerp(start.Yaw, wind.Yaw, Ease(t * 1.66f)) };
			return anticipation;
		}
		if (seconds < Contact)
		{
			float t = (seconds - WindUp) / (Contact - WindUp);
			if (move == Gesture.Slam) return Mix(wind, hit, t * t);
			if (move == Gesture.Thrust)
			{
				var lunge = Mix(wind, hit, Ease(t));
				return lunge with { Pass = Ease(t * 1.62f), RearStep = Mathf.Lerp(wind.RearStep, hit.RearStep, Ease(t * 1.15f)) };
			}
			if (move == Gesture.Sweep)
				return Mix(wind, hit, t * t * (1.68f - .68f * t));
			if (move == Gesture.RisingCut)
				return Mix(wind, hit, t * t * (1.6f - .6f * t));
			return Mix(wind, hit, Ease(t));
		}
		if (seconds < Follow)
		{
			float t = (seconds - Contact) / (Follow - Contact);
			// Keep angular velocity through impact. Only the end of the arc brakes.
			float progress = move switch
			{
				Gesture.Sweep => t * (.96f + t * (1.08f - 1.04f * t)),
				Gesture.RisingCut => t * (1.06f + t * (.88f - .94f * t)),
				_ => Ease(t)
			};
			return Mix(hit, follow, progress);
		}
		float recover = Ease((seconds - Follow) / (Duration - Follow));
		if (move == Gesture.Thrust)
		{
			var back = Mix(follow, wind, Ease(recover / .65f));
			return recover < .65f ? back with { RearLift = wind.RearLift * Mathf.Sin(recover * (.5f * Mathf.Pi / .65f)) }
				: Mix(wind, idle, Ease((recover - .65f) / .35f));
		}
		var pose = Mix(follow, idle, recover);
		if (move == Gesture.Sweep)
		{
			// Pull the butt back under the elbow before raising the point. Lifting
			// too early would align the pole with the camera's optical axis.
			pose = pose with
			{
				Yaw = Mathf.Lerp(follow.Yaw, idle.Yaw, Ease(recover * 1.64f)),
				Spear = Mathf.Lerp(follow.Spear, idle.Spear, Ease((recover - .28f) / .72f)),
				Hold = 1 - Ease((recover - .46f) / .54f)
			};
		}
		float spring = recover * (1 - recover) * 4;
		return pose with
		{
			Travel = pose.Travel + Vector2.Up * (Mathf.Min(88, follow.Travel.X * .13f) * spring),
			Lift = pose.Lift + follow.Step * .23f * spring
		};
	}

	internal const float WindUp = .098f;
	internal const float Contact = .195f;
	internal const float HeavyContact = .36f;
	internal const float Follow = .29f;
	internal const float Duration = .63f;
	private static readonly SpearPose Guard = new(new(-9, 21), -.04f, new(-39, -100), .69f, 26, Hold: 1);
	private static readonly SpearPose LowGuard = new(new(-28, 39), .035f, new(-25, -17), .96f, 32, default, 42, 1);
	private static readonly SpearPose DrawBack = new(new(-12, 10), -.029f, new(6, -19), .09f, 6);
	private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
}
