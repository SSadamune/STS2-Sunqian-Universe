using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;

namespace Squ.Presentation;

internal enum Gesture { Thrust, Sweep, Volley, Brace, Invoke, Flourish, Recoil, Rise, Dash, RisingCut }

/// <summary>Keyframes in the original 1024px art space. Positive angles turn the spear clockwise.</summary>
internal readonly record struct SpearPose(Vector2 Hip, float Lean, Vector2 Reach, float Spear, float Step,
	Vector2 Travel = default, float Lift = 0)
{
	internal static Gesture For(CardModel card) => card switch
	{
		Blitzkrieg or LaserSwordAssassination or StarryNightStrike or RuthlessStrike => Gesture.Dash,
		HateTheHeavensStrike or ThrowHimOut or TableFlip => Gesture.RisingCut,
		SalvoStrike or FireNova or FireMeteorShower or ChickenFootCheeseScript => Gesture.Volley,
		{ Type: CardType.Attack, TargetType: TargetType.AllEnemies } or MusouAttack or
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
			a.Travel.Lerp(b.Travel, t), Mathf.Lerp(a.Lift, b.Lift, t));

	internal static SpearPose Sample(Gesture move, float seconds, SpearPose start, SpearPose idle, float advance = 1)
	{
		// Anticipation, contact, follow-through. Start each interrupted move from the actual current pose.
		(SpearPose wind, SpearPose hit, SpearPose follow) = move switch
		{
			Gesture.Thrust => (LowGuard,
				new SpearPose(new(78, 31), .214f, new(97, -80), 1.335f, 138, new(75, 0)),
				new SpearPose(new(64, 26), .18f, new(55, -62), 1.4f, 135, new(81, 0))),
			Gesture.Sweep => (new SpearPose(new(-29, 34), -.095f, new(76, -94), .31f, 47, default, 34),
				new SpearPose(new(55, 12), .164f, new(94, -102), 1.17f, 114, new(96, -39), 12),
				new SpearPose(new(75, 44), .247f, new(80, -73), 1.75f, 144, new(143, 0))),
			Gesture.Dash => (LowGuard,
				new SpearPose(new(86, 38), .284f, new(96, -101), 1.31f, 154, new(497, -29), 23),
				new SpearPose(new(71, 40), .223f, new(71, -84), 1.47f, 146, new(544, 0))),
			Gesture.RisingCut => (new SpearPose(new(-34, 42), .14f, new(30, -38), 1.69f, 57),
				new SpearPose(new(48, 11), .085f, new(71, -83), 1.1f, 106, new(181, -76), 39),
				new SpearPose(new(24, 12), -.074f, new(63, -118), .52f, 102, new(229, -110), 18)),
			Gesture.Volley => (DrawBack, new SpearPose(new(21, 7), .074f, new(70, -74), .78f, 34),
				new SpearPose(new(9, 5), .03f, new(48, -53), .55f, 30)),
			Gesture.Brace => (DrawBack, new SpearPose(new(-13, 31), -.05f, new(59, -20), .38f, 43),
				new SpearPose(new(-18, 28), -.062f, new(52, -25), .31f, 41)),
			Gesture.Flourish => (DrawBack, new SpearPose(new(5, -10), -.03f, new(36, -103), .21f, 16),
				new SpearPose(new(8, 23), .018f, new(23, 4), -.07f, 22)),
			Gesture.Recoil => (new SpearPose(new(-23, 11), -.1f, new(12, -25), .25f, 3),
				new SpearPose(new(-25, 18), -.115f, new(8, -19), .31f, 2), DrawBack),
			Gesture.Rise => (new SpearPose(new(-10, 48), .11f, new(4, -10), .38f, 6),
				new SpearPose(new(0, 10), .01f, new(17, -10), .15f, 10),
				new SpearPose(new(0, -9), -.024f, new(20, -68), -.01f, 8)),
			_ => (DrawBack, new SpearPose(new(12, 3), .045f, new(52, -45), .36f, 20),
				new SpearPose(new(10, -3), .027f, new(40, -64), .2f, 16)),
		};
		// In a combo, pivot on the planted foot instead of resetting to home between hits.
		float carry = start.Travel.X * .76f;
		wind = wind with { Travel = new(carry, start.Travel.Y * .3f) };
		hit = hit with { Travel = new(Mathf.Max(carry, hit.Travel.X * advance), hit.Travel.Y) };
		follow = follow with { Travel = new(Mathf.Max(carry, follow.Travel.X * advance), follow.Travel.Y) };
		if (seconds < WindUp) return Mix(start, wind, Ease(seconds / WindUp));
		if (seconds < Contact) return Mix(wind, hit, Ease((seconds - WindUp) / (Contact - WindUp)));
		if (seconds < Follow) return Mix(hit, follow, Ease((seconds - Contact) / (Follow - Contact)));
		float recover = Ease((seconds - Follow) / (Duration - Follow));
		var pose = Mix(follow, idle, recover);
		// Push off the front foot on withdrawal, then settle. Both feet end exactly at rest.
		float spring = recover * (1 - recover) * 4;
		return pose with { Travel = pose.Travel + Vector2.Up * (Mathf.Min(88, follow.Travel.X * .13f) * spring),
			Lift = pose.Lift + follow.Step * .23f * spring };
	}

	internal const float WindUp = .098f;
	internal const float Contact = .195f;
	private const float Follow = .29f;
	internal const float Duration = .63f;
	private static readonly SpearPose LowGuard = new(new(-28, 39), .035f, new(-25, -17), .96f, 32, default, 42);
	private static readonly SpearPose DrawBack = new(new(-12, 10), -.029f, new(6, -19), .09f, 6);
	private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
}
