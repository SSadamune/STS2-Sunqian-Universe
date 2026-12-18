using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;


namespace Squ.Presentation;

internal enum Gesture { Thrust, Sweep, Volley, Brace, Invoke, Flourish, Recoil, Rise }

/// <summary>Keyframes in the original 1024px art space. Positive angles turn the spear clockwise.</summary>
internal readonly record struct SpearPose(Vector2 Hip, float Lean, Vector2 Reach, float Spear, float Step)
{
	internal static Gesture For(CardModel card) => card switch
	{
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

	internal static SpearPose Mix(SpearPose a, SpearPose b, float t) =>
		new(a.Hip.Lerp(b.Hip, t), Mathf.Lerp(a.Lean, b.Lean, t), a.Reach.Lerp(b.Reach, t),
			Mathf.Lerp(a.Spear, b.Spear, t), Mathf.Lerp(a.Step, b.Step, t));

	internal static SpearPose Sample(Gesture move, float seconds, SpearPose start, SpearPose idle)
	{
		// Anticipation, contact, follow-through. Start each interrupted move from the actual current pose.
		(SpearPose wind, SpearPose hit, SpearPose follow) = move switch
		{
			Gesture.Thrust => (DrawBack, new SpearPose(new(49, 20), .149f, new(97, -45), 1.38f, 81),
				new SpearPose(new(40, 18), .127f, new(75, -36), 1.42f, 70)),
			Gesture.Sweep => (DrawBack, new SpearPose(new(38, 14), .13f, new(79, -65), 1.12f, 65),
				new SpearPose(new(48, 20), .14f, new(82, -15), 1.73f, 76)),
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
		if (seconds < .045f) return Mix(start, wind, Ease(seconds / .045f));
		if (seconds < Contact) return Mix(wind, hit, Ease((seconds - .045f) / (Contact - .045f)));
		if (seconds < .21f) return Mix(hit, follow, Ease((seconds - Contact) / (.21f - Contact)));
		return Mix(follow, idle, Ease((seconds - .21f) / (Duration - .21f)));
	}

	internal const float Contact = .12f;
	internal const float Duration = .46f;
	private static readonly SpearPose DrawBack = new(new(-12, 10), -.029f, new(6, -19), .09f, 6);
	private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
}
