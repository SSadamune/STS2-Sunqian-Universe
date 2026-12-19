#nullable enable
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;
using Squ.Powers;
using Vanilla = MegaCrit.Sts2.Core.Models.Cards;

namespace Squ.Presentation;

internal enum Gesture { Thrust, Sweep, Volley, Brace, Invoke, Flourish, Recoil, Rise, Dash, RisingCut, Slam, DiagonalCut, DashFlurry }

// Each beat starts only when the attack command has a live target. A default
// beat is the single-hit version used when sampling a gesture in isolation.
internal readonly record struct FlurryBeat(int Index, int Count)
{
	internal bool First => Index == 0;
	internal bool Final => Index + 1 >= Count;
	internal float Delay => First ? (Final ? SpearPose.HeavyContact : .25f) : (Final ? .185f : .075f);
}

/// <summary>Keyframes in the original 1024px art space. Positive angles turn the spear clockwise.</summary>
internal readonly record struct SpearPose(Vector2 Hip, float Lean, Vector2 Reach, float Spear, float Step,
	Vector2 Travel = default, float Lift = 0, float Hold = 0, float Yaw = 0,
	float Turn = 0, float Pass = 0, float RearStep = 0, float RearLift = 0, float Palm = 0, float Sweep = 0,
	float Crouch = 0, float Rest = 0, float Breath = 0, float Overhead = 0, float Block = 0, float Order = 0,
	float Cut = 0, float FollowThrough = 0, float Plant = 0)
{
	// Only roll for an unmapped attack. Keep cosmetic choices off the run's RNG streams.
	private static readonly System.Random OpenerRng = new();

	// These overrides take priority even when a power changes targeting to AllEnemies.
	internal static Gesture? VanillaAttack(CardModel? card, bool followUp = false) => card switch
	{
		Vanilla.SovereignBlade or Vanilla.Salvo or Vanilla.Volley or Vanilla.GangUp or
			Vanilla.TagTeam or Vanilla.ByrdSwoop or Vanilla.Whistle => Gesture.Volley,
		Vanilla.Shiv or Vanilla.Fisticuffs or Vanilla.HandOfGreed or Vanilla.MindBlast => Gesture.Invoke,
		Vanilla.Exterminate or Vanilla.Omnislice => Gesture.Sweep,
		Vanilla.Squash or Vanilla.GoldAxe or Vanilla.Knockdown => Gesture.Slam,
		Vanilla.FlashOfSteel => Gesture.DiagonalCut,
		Vanilla.Peck => Gesture.DashFlurry,
		Vanilla.Rebound => Gesture.RisingCut,
		Vanilla.RipAndTear => followUp ? Gesture.Sweep : Gesture.DiagonalCut,
		_ => null
	};

	internal static bool QuickOrder(CardModel? card) => card is TwoWordPoetScript || VanillaAttack(card) == Gesture.Volley;

	internal static Gesture For(CardModel card, int? openerRoll = null) => VanillaAttack(card) ?? card switch
	{
		_ when UsesBloodArcs(card) => Gesture.RisingCut,
		TransparentHole => Gesture.DashFlurry,
		Blitzkrieg or LaserSwordAssassination or StarryNightStrike or Circus or WhyDoubtWei => Gesture.Dash,
		TableFlip => Gesture.Slam,
		HateTheHeavensStrike or ThrowHimOut or DigRaid or NotAfraidOfAcid => Gesture.RisingCut,
		StrikeLongtao or KnowWrongDenyWrong or FlameStrike or RespectElders => Gesture.DiagonalCut,
		SalvoStrike or FireNova or FireMeteorShower or PartTimeGeneralScript or TwoWordPoetScript => Gesture.Volley,
		HuaguMianzhang or FingerSnapStrike or WaterFireInvincible => Gesture.Invoke,
		RelocateCapital or SaidNotAfraidOfAcid or LoyaltyOverKin or RuthlessStrike => Gesture.Sweep,
		{ Type: CardType.Attack, TargetType: TargetType.AllEnemies } or
			ArmInjuryWindmill or BenevolenceRighteousnessDualSwords => Gesture.Sweep,
		GruntScript or KillingIntentPerception => Gesture.Thrust,
		{ Type: CardType.Attack } => (openerRoll ?? OpenerRng.Next(5)) switch
		{
			0 or 1 => Gesture.Thrust,
			2 or 3 => Gesture.DiagonalCut,
			_ => Gesture.RisingCut
		},
		{ GainsBlock: true } => Gesture.Brace,
		ScriptCardTemplate or { Type: CardType.Power } => Gesture.Flourish,
		_ => Gesture.Invoke,
	};

	internal static bool UsesBloodArcs(CardModel card) =>
		card is ChickenFootCheeseScript or ChickenFootCheeseScriptStrikePreview ||
		card.Rarity == CardRarity.Basic && ScriptChickenFootCheesePower.ShouldRedirectBasicStrike(card);

	internal static Gesture NextAttack(Gesture current, CardModel? source = null) => VanillaAttack(source, followUp: true) ?? current switch
	{
		_ when source is TransparentHole => Gesture.DashFlurry,
		_ when source is TwoWordPoetScript => Gesture.Volley,
		Gesture.RisingCut when source is LoyaltyOverKin => Gesture.Slam,
		Gesture.RisingCut when source is RuthlessStrike => Gesture.DiagonalCut,
		Gesture.Thrust or Gesture.Dash => Gesture.DiagonalCut,
		Gesture.DiagonalCut => Gesture.Sweep,
		Gesture.Sweep => Gesture.RisingCut,
		Gesture.Volley => Gesture.Volley,
		_ => Gesture.Thrust
	};

	internal static SpearPose Idle(float time)
	{
		float breath = Mathf.Sin(time * 2.4f);
		// Let the fingers ride the planted spear. Breathe from the chest
		// without pumping the knees or lifting the ferrule off the ground.
		float sway = Mathf.Sin(time * 2.4f - .65f);
		float angle = .009f * sway;
		var grip = Vector2.FromAngle(angle - Level) * -Butt;
		return new(new(-5 + 2 * sway, -12), .012f + .006f * breath,
			new Vector2(146, Ground) + grip - new Vector2(184, 638), angle, 0, Rest: 1, Breath: 4 * breath);
	}

	internal static float DashScale(float targetX, float cardEdgeX) =>
		Mathf.Clamp(Mathf.Min(targetX - 1020, cardEdgeX - 375) / 544, .18f, 2.1f);

	internal static SpearPose Mix(SpearPose a, SpearPose b, float t)
	{
		// An interruption near the end of a sweep must bring the shaft
		// around the body before either hand releases it.
		if (a.Sweep > 0 && Mathf.Abs(a.Yaw) > .2f && b.Sweep == 0)
		{
			var front = a with { Yaw = 0 };
			return t < .42f ? Blend(a, front, Ease(t / .42f)) : Mix(front, b, (t - .42f) / .58f);
		}
		// A right-handed thrust cannot release into a left-handed move
		// until the returning left hand has closed around the shaft.
		if (a.Pass > 0 && (b.Hold == 0 || b.Block > 0))
		{
			const float handoff = .53f;
			var caught = Transfer with { Travel = a.Travel.Lerp(b.Travel, handoff) };
			if (t < handoff)
			{
				float remaining = 1 - t / handoff;
				return Blend(a, caught, 1 - remaining * remaining);
			}
			float exit = (t - handoff) / (1 - handoff);
			// Reverse guard also moves the right hand to the other end.
			return b.Block > 0 ? Mix(caught, b, exit) : Blend(caught, b, exit);
		}
		// Return to a single upright grip between opposite sides of the
		// body or when the right hand must change ends of the haft.
		if (a.Cut > 0 && (b.Cut == 0 || b.Spear < 0 && a.Spear > 0) || b.Cut > 0 && (a.Hold > 0 || a.Palm > 0) ||
			a.Order > 0 && b.Order == 0 || a.Palm > 0 && b.Hold > 0 || (b.Palm > 0 || b.Order > 0) && a.Hold > 0 ||
			(a.Block > 0) != (b.Block > 0) && a.Hold > 0 && b.Hold > 0)
		{
			var ready = Blend(a, b, .5f) with
			{
				Reach = new(24 + 145 * a.Crouch + 32 * a.Cut, -25), Hold = 0, Palm = 0, Turn = 0, Pass = 0,
				Yaw = 0, Sweep = 0, Spear = .16f, Block = 0, Order = 0, Cut = 0, FollowThrough = 0, Plant = 0
			};
			if (a.FollowThrough > 0)
				return t < .64f ? Blend(a, ready, t / .64f) : Blend(ready, b, (t - .64f) / .36f);
			return t < .5f ? Blend(a, ready, Ease(2 * t)) : Blend(ready, b, Ease(2 * t - 1));
		}
		return Blend(a, b, t);
	}

	private static SpearPose Blend(SpearPose a, SpearPose b, float t) =>
		new(a.Hip.Lerp(b.Hip, t), Mathf.Lerp(a.Lean, b.Lean, t), a.Reach.Lerp(b.Reach, t),
			Mathf.Lerp(a.Spear, b.Spear, t), Mathf.Lerp(a.Step, b.Step, t),
			a.Travel.Lerp(b.Travel, t), Mathf.Lerp(a.Lift, b.Lift, t),
			Mathf.Lerp(a.Hold, b.Hold, t), Mathf.Lerp(a.Yaw, b.Yaw, t),
			Mathf.Lerp(a.Turn, b.Turn, t), Mathf.Lerp(a.Pass, b.Pass, t),
			Mathf.Lerp(a.RearStep, b.RearStep, t), Mathf.Lerp(a.RearLift, b.RearLift, t),
			Mathf.Lerp(a.Palm, b.Palm, t), Mathf.Lerp(a.Sweep, b.Sweep, t),
			Mathf.Lerp(a.Crouch, b.Crouch, t), Mathf.Lerp(a.Rest, b.Rest, t),
			Mathf.Lerp(a.Breath, b.Breath, t), Mathf.Lerp(a.Overhead, b.Overhead, t),
			Mathf.Lerp(a.Block, b.Block, t), Mathf.Lerp(a.Order, b.Order, t), Mathf.Lerp(a.Cut, b.Cut, t),
			Mathf.Lerp(a.FollowThrough, b.FollowThrough, t), Mathf.Lerp(a.Plant, b.Plant, t));

	internal const float Level = 1.446f;
	internal const float Blade = 627;
	internal const float Butt = -343;
	internal const float Ground = 969;
	private const float Upright = Level - Mathf.Pi / 2;
	private const float PlantedY = Ground - 638 + Butt;
	internal float RightGrip => Block > 0 ? Mathf.SmoothStep(.38f, .92f, Block) : Hold;
	internal bool CanRepeatOrder => Order >= .4f;
	internal Vector2 Wrist => new Vector2(684, 638) + Reach;
	internal Vector2 Shaft(float s) => SoldierStage.Project(new SoldierPose(this).Shaft(s));
	internal Vector2 Tip => Shaft(Blade);
	internal static readonly SpearPose Charge = new(new(-32, 40), .067f, new(-62, 32), 1.12f, 65, Hold: 1);
	// Leave room for the knuckles under the haft while the blade meets the floor.
	private const float KnuckleHeight = 34;
	private static readonly SpearPose Land = new(new(113, 143), 1.114f, new(218, Ground - 638 - KnuckleHeight),
		Level + Mathf.Asin(KnuckleHeight / Blade), 216, Hold: 1, RearStep: -87, Crouch: 1);

	internal const float CutPlant = .149f;

	private static SpearPose Diagonal(float seconds, SpearPose start, SpearPose idle)
	{
		float carry = start.Travel.X * .76f;
		var wind = new SpearPose(new(-53, 30), -.085f, new(-180, -106), -.88f, 0,
			new(carry, start.Travel.Y * .3f), Yaw: -.41f, Cut: 1);
		if (seconds < WindUp)
		{
			// Draw the passing foot back under the hips after a right-hand thrust.
			float t = seconds / WindUp;
			var back = Mix(start, wind, Ease(t));
			return back with { RearLift = back.RearLift + 73 * start.Pass * Mathf.Sin(t * Mathf.Pi) };
		}

		var finish = new SpearPose(new(141, 91), .305f, new(264, 144), Level + .43f, 250,
			new(Mathf.Max(0, carry), 0), Yaw: -3.18f, Cut: 1, FollowThrough: 1);
		if (seconds < Follow)
		{
			// Contact is an event inside one continuous stroke. The lead foot
			// plants as the hand crests. The hips keep sinking after the step,
			// while the blade turns into depth and clears the far hip.
			float t = (seconds - WindUp) / (Follow - WindUp);
			float step = Ease((seconds - WindUp) / (CutPlant - WindUp));
			float lift = Mathf.Sin(Mathf.Pi * Mathf.Min(1, t / .62f));
			float edge = .62f * Ease(t / .6f) + .38f * Ease((t - .15f) / .85f);
			float turn = Ease((t - .36f) / .64f);
			var cut = Blend(wind, finish, Ease(t / .41f));
			return cut with
			{
				Hip = new(cut.Hip.X, Mathf.Lerp(wind.Hip.Y, finish.Hip.Y, Ease(t / .56f))),
				Step = finish.Step * step, Lift = 82 * Mathf.Sin(Mathf.Pi * step),
				Reach = new(Mathf.Lerp(wind.Reach.X, finish.Reach.X, Ease(t / .47f)),
					Mathf.Lerp(wind.Reach.Y, finish.Reach.Y, Ease(t)) - 106 * lift * lift
						+ 55 * Mathf.Sin(Mathf.Pi * turn)),
				Spear = Mathf.Lerp(wind.Spear, finish.Spear, edge),
				Yaw = Mathf.Lerp(wind.Yaw, finish.Yaw, .04f * Ease(t / .48f) + .96f * turn),
				FollowThrough = turn
			};
		}
		float u = (seconds - Follow) / (Duration - Follow);
		float rise = Ease((u - .09f) / .91f);
		float foot = Ease((u - .17f) / .83f);
		var rest = Blend(finish, idle, rise);
		return rest with
		{
			Step = finish.Step * (1 - foot), Lift = 52 * Mathf.Sin(Mathf.Pi * foot),
			// Guide the grip round the belt before lifting it to the guard.
			Reach = rest.Reach + new Vector2(-70, -8) * Mathf.Sin(Mathf.Pi * rise)
		};
	}

	private static SpearPose DashFlurry(float seconds, SpearPose start, SpearPose idle, float advance, FlurryBeat beat)
	{
		// Land once, then keep the feet planted while the shoulders pump the shaft.
		float plant = beat.Final ? .102f : .124f;
		var travel = new Vector2(544 * advance, 0);
		var ready = new SpearPose(new(2, 50), .026f, new(-49, 5), Level - .07f, 94, travel, Hold: 1);
		if (beat.First && seconds < plant)
		{
			const float spring = .047f;
			var coil = LowGuard with { Travel = start.Travel * .8f };
			if (seconds < spring) return Mix(start, coil, Ease(seconds / spring));
			float jump = (seconds - spring) / (plant - spring);
			float arc = 4 * jump * (1 - jump);
			var air = Blend(coil, ready, Ease(jump));
			return air with { Travel = air.Travel + Vector2.Up * (85 * arc), Lift = air.Lift + 43 * arc };
		}

		float begin = beat.First ? plant : 0;
		float t = (seconds - begin) / (Contact - begin);
		var from = beat.First ? ready : start;
		if (beat.Final)
		{
			// Gather over the back leg, pass the grip and drive through the
			// planted right foot. Hold the full reach briefly before recoiling.
			const float gather = .40f;
			if (t < gather)
				return Blend(from, Transfer with { RearLift = 81, Step = ready.Step, Travel = travel }, Ease(t / gather));
			float time = seconds < Contact ? Mathf.Lerp(WindUp, Contact, (t - gather) / (1 - gather))
				: Contact + Mathf.Max(0, seconds - Contact - .045f) * (Duration - Contact) / (Duration - Contact - .045f);
			var thrust = Sample(Gesture.Thrust, time, default, idle);
			float back = Ease((time - Follow) / (Duration - Follow));
			return thrust with
			{
				Travel = travel * (1 - back) + Vector2.Up * (280 * back * (1 - back)),
				Step = ready.Step * (1 - back), Lift = 155 * back * (1 - back)
			};
		}

		float offset = (beat.Index % 5) switch { 0 => -.046f, 1 => .048f, 2 => -.013f, 3 => .068f, _ => .008f };
		var jab = ready with { Hip = new(85, 40), Lean = .27f, Reach = new(220, -18 + 180 * offset), Spear = Level - .052f + offset };
		if (seconds < Contact)
			return Blend(from, jab, t * t * (1.8f - .8f * t));
		// Draw back during the engine's damage reaction. If the target dies
		// and no further beat arrives, recover without another attack.
		if (seconds < FlurryReady) return Blend(jab, ready, Ease((seconds - Contact - .022f) / .15f));
		float retreat = Ease((seconds - FlurryReady) / (Duration - FlurryReady));
		return Blend(ready, idle, retreat) with { Lift = 160 * retreat * (1 - retreat) };
	}

	internal static SpearPose Sample(Gesture move, float seconds, SpearPose start, SpearPose idle, float advance = 1,
		FlurryBeat beat = default)
	{
		if (seconds <= 0) return start;
		if (seconds >= Duration) return idle;
		if (move == Gesture.DiagonalCut) return Diagonal(seconds, start, idle);
		if (move == Gesture.DashFlurry) return DashFlurry(seconds, start, idle, advance, beat);
		(SpearPose wind, SpearPose hit, SpearPose follow) = move switch
		{
			// The right hand takes the load while both hands still share the shaft.
			Gesture.Thrust => (Transfer with { RearLift = 81 },
				new SpearPose(new(157, 57), .334f, new(365, -39), 1.422f, 0, Hold: 1,
					Turn: 1, Pass: 1, RearStep: 406),
				new SpearPose(new(148, 61), .282f, new(326, -27), 1.447f, 0, Hold: 1,
					Turn: .985f, Pass: 1, RearStep: 406)),
			// The attacking arc is entirely horizontal in world space.
			Gesture.Sweep => (new SpearPose(new(-24, 39), -.076f, new(-104, -30), Level, 89,
					Hold: 1, Yaw: -1.40f, Turn: .34f, Sweep: 1),
				new SpearPose(new(43, 23), .136f, new(41, -24), Level, 89, Hold: 1, Turn: .24f, Sweep: 1),
				new SpearPose(new(58, 35), .095f, new(-159, -21), Level, 89, Hold: 1, Yaw: 1.789f, Sweep: 1)),
			Gesture.Dash => (LowGuard,
				new SpearPose(new(86, 38), .284f, new(225, -24), 1.31f, 154, new(497, -29), 23, 1),
				new SpearPose(new(71, 40), .223f, new(165, 4), 1.47f, 146, new(544, 0), Hold: 1)),
			Gesture.RisingCut => (new SpearPose(new(-23, 51), .15f, new(-7, 87), 1.8f, 0, Hold: 1),
				new SpearPose(new(24, 16), .06f, new(60, -12), 1.23f, 0, Hold: 1),
				new SpearPose(new(16, -12), -.172f, new(-20, -181), .31f, 0, Hold: 1)),
			Gesture.Slam => (new SpearPose(new(8, -9), -.445f, new(-52, -180), Level - 2.89f, 103, new(0, -211), 112, 1,
					Turn: .54f, RearLift: 34, Overhead: 1),
				Land, Land with { Hip = new(121, 158), Lean = 1.15f }),
			Gesture.Volley => (new SpearPose(new(-10, -13), -.009f, new(36, -297), -.11f, 0, Order: .4f, Rest: 1),
				new SpearPose(new(15, -7), .055f, new(137, -82), Level - .057f, 0, Yaw: -.12f, Order: 1, Rest: 1),
				new SpearPose(new(15, -7), .055f, new(137, -82), Level - .057f, 0, Yaw: -.12f, Order: 1, Rest: 1)),
			Gesture.Brace => (Guard, Guard with { Hip = new(14, 52), Lean = .084f, Reach = new(119, 62), Spear = -1.09f },
				Guard with { Hip = new(5, 55), Lean = .056f, Reach = new(103, 71), Spear = -1.11f }),
			Gesture.Recoil => (Guard, Guard with { Hip = new(-53, 51), Lean = -.32f, Reach = new(-5, 92), Spear = -1.17f },
				Guard with { Hip = new(-42, 63), Lean = -.135f, Reach = new(25, 85), Spear = -1.14f }),
			// The hand stops one butt-length above ground. The knees absorb
			// the impact while the planted ferrule stays put.
			Gesture.Flourish => (new SpearPose(new(-8, -12), -.02f, new(90, PlantedY - 225), Upright, 0, Rest: 1, Plant: 1),
				new SpearPose(new(3, 14), .044f, new(90, PlantedY), Upright, 0, Rest: 1, Plant: 1),
				new SpearPose(new(2, 2), .021f, new(90, PlantedY), Upright, 0, Rest: 1, Plant: 1)),
			Gesture.Rise => (new SpearPose(new(-10, 48), .11f, new(4, -10), .38f, 6),
				new SpearPose(new(0, 10), .01f, new(17, -10), .15f, 10),
				new SpearPose(new(0, -9), -.024f, new(20, -68), -.01f, 8)),
			_ => (DrawBack with { Palm = .5f }, new SpearPose(new(26, 21), .125f, new(2, 1), .02f, 0, Palm: 1),
				new SpearPose(new(23, 15), .081f, new(0, -3), .014f, 0, Palm: .96f)),
		};
		float carry = start.Travel.X * .76f;
		wind = wind with { Travel = wind.Travel + new Vector2(carry, start.Travel.Y * .3f) };
		hit = hit with { Travel = new(Mathf.Max(carry, hit.Travel.X * advance), hit.Travel.Y) };
		follow = follow with { Travel = new(Mathf.Max(carry, follow.Travel.X * advance), follow.Travel.Y) };
		if (move == Gesture.Volley && seconds < Contact)
		{
			// One lift, then lead with the wrist and point. A second
			// order can start with a shorter lift from the current pose.
			bool repeat = start.CanRepeatOrder;
			if (repeat)
				wind = wind with { Reach = new(75, -200), Spear = .51f };
			if (seconds < Salute) return Mix(start, wind, Ease(seconds / Salute));
			float send = (seconds - Salute) / (Contact - Salute);
			var point = Blend(wind, hit, Ease(send));
			return point with { Reach = point.Reach + Vector2.Right * (41 * Mathf.Sin(Mathf.Pi * send) * (1 - send)) };
		}
		if (seconds < WindUp)
		{
			float t = seconds / WindUp;
			var anticipation = Mix(start, wind, Ease(t));
			// Start the pivot on the passing step. Both parts share the same
			// angular velocity at the catch instead of stopping at the key.
			if (move == Gesture.Thrust)
				return anticipation with { Turn = Mathf.Lerp(start.Turn, wind.Turn, t * t) };
			if (move == Gesture.Invoke && start.Hold == 0)
				return anticipation with { Palm = Mathf.Lerp(start.Palm, hit.Palm, Ease(t * .5f)) };
			if (move is Gesture.Sweep or Gesture.Brace or Gesture.Recoil)
				anticipation = anticipation with { Lift = anticipation.Lift + wind.Step * .42f * Mathf.Sin(t * Mathf.Pi) };
			if (move == Gesture.Slam)
			{
				// Rewind around the outside of the ribs before tipping the pole
				// up. Interpolating the two grips directly cuts through the chest.
				var push = Charge with { Travel = new(carry, 0) };
				if (start.Sweep > 0)
				{
					float lift = DrawBackArc((t - .17f) / .83f);
					var gather = Blend(start, push, Ease(t / .6f));
					var jump = Blend(gather, wind, 1 - Mathf.Pow(Mathf.Clamp((1 - t) / .66f, 0, 1), 2));
					return jump with
					{
						Yaw = start.Yaw * (1 - Ease(t / .64f)),
						Sweep = start.Sweep * (1 - Ease((t - .3f) / .4f)),
						Spear = Mathf.Lerp(start.Spear, wind.Spear, lift),
						Overhead = lift
					};
				}
				if (t < .24f) return Mix(start, push, Ease(t / .24f));
				float draw = DrawBackArc((t - .24f) / .76f);
				var takeoff = Blend(push, wind, 1 - Mathf.Pow((1 - t) / .76f, 2));
				return takeoff with { Turn = wind.Turn * draw, Spear = Mathf.Lerp(push.Spear, wind.Spear, draw), Overhead = draw };
			}
			if (move == Gesture.Sweep && start.Order == 0 && start.Block == 0 && start.Cut == 0)
				return anticipation with { Yaw = Mathf.Lerp(start.Yaw, wind.Yaw, Ease(t * 1.66f)) };
			return anticipation;
		}
		if (seconds < Contact)
		{
			float t = (seconds - WindUp) / (Contact - WindUp);
			if (move == Gesture.Flourish)
			{
				float fall = Mathf.Max(0, (t - .22f) / .78f);
				return Blend(wind, hit, fall * fall);
			}
			if (move == Gesture.Slam)
			{
				// Open the stance in the air. The feet catch the fall before
				// the waist folds and the hands drive the last part of the cut.
				float feet = Ease(t / .79f);
				float fall = Mathf.Min(1, t * t / (.79f * .79f));
				var cut = Blend(wind, hit, t * t);
				float swing = t * t * (1.8f - .8f * t);
				return cut with
				{
					Travel = wind.Travel.Lerp(hit.Travel, fall),
					Step = Mathf.Lerp(wind.Step, hit.Step, feet),
					RearStep = hit.RearStep * feet,
					Lift = wind.Lift * (1 - feet), RearLift = wind.RearLift * (1 - feet),
					Hip = wind.Hip.Lerp(hit.Hip, t * t * (1.7f - .7f * t)),
					Overhead = 1 - swing,
					Spear = Mathf.Lerp(wind.Spear, hit.Spear, swing)
				};
			}
			if (move == Gesture.Invoke)
				return Blend(wind, hit, Ease(t)) with { Palm = Ease(.5f + .5f * t) };
			if (move == Gesture.Recoil)
			{
				// Catch the blow on the shaft. The elbows yield before the
				// shoulders and the hips stop the backward travel last.
				var rock = Blend(wind, hit, Ease(t));
				return rock with
				{
					Reach = wind.Reach.Lerp(hit.Reach, Ease(t * 1.65f)),
					Hip = wind.Hip.Lerp(hit.Hip, Ease((t - .18f) / .82f))
				};
			}
			if (move == Gesture.Thrust)
			{
				// Plant before the arm locks. Lead with the hips and send the
				// weapon last, so the tip is still moving just before contact.
				var lunge = Mix(wind, hit, Ease(t));
				float plant = Ease(t * 1.23f);
				return lunge with
				{
					Turn = Mathf.Lerp(wind.Turn, hit.Turn, t * (1.27f + t * (.46f - .73f * t))),
					Pass = Ease(t * 1.19f),
					Hip = wind.Hip.Lerp(hit.Hip, Ease(t * 1.13f)),
					RearStep = Mathf.Lerp(wind.RearStep, hit.RearStep, plant),
					RearLift = wind.RearLift * (1 - plant),
					Reach = wind.Reach.Lerp(hit.Reach, t * t * (1.7f - .7f * t))
				};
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
				Gesture.Volley => t * (2 - t),
				Gesture.Slam => 1 - (1 - t) * (1 - t) * (1 - t),
				Gesture.Sweep => t * (.96f + t * (1.08f - 1.04f * t)),
				Gesture.RisingCut => t * (1.06f + t * (.88f - .94f * t)),
				_ => Ease(t)
			};
			return Mix(hit, follow, progress);
		}
		float u = (seconds - Follow) / (Duration - Follow);
		float recover = Ease(u);
		if (move == Gesture.Flourish)
		{
			float release = Ease((u - .30f) / .70f);
			var rest = Blend(follow, idle, release);
			return rest with { Reach = rest.Reach + Vector2.Up * (14 * Mathf.Sin(Mathf.Pi * release)) };
		}
		if (move == Gesture.Volley)
		{
			float settle = Ease((u - .36f) / .64f);
			var rest = Blend(follow, idle, settle);
			return rest with { Reach = rest.Reach + new Vector2(64, -70) * Mathf.Sin(settle * Mathf.Pi) };
		}
		if (move == Gesture.Slam)
		{
			// Recover the shaft with both hands before releasing the butt.
			float rise = Ease((u - .12f) / .88f);
			float gather = Ease((u - .27f) / .73f);
			var up = Blend(follow, idle, rise);
			return up with
			{
				Step = follow.Step * (1 - gather), RearStep = follow.RearStep * (1 - rise),
				Lift = 46 * Mathf.Sin(Mathf.Pi * gather),
				RearLift = 24 * Mathf.Sin(Mathf.Pi * rise),
				Hold = 1 - Ease((u - .57f) / .43f),
				Spear = Mathf.Lerp(follow.Spear, idle.Spear, Ease((u - .26f) / .74f))
			};
		}
		if (move == Gesture.Thrust)
		{
			var back = u < .59f ? Mix(follow, wind, Ease(u / .59f)) with
				{ RearLift = wind.RearLift * Mathf.Sin(u * (.5f * Mathf.Pi / .59f)) }
				: Mix(wind, idle, Ease((u - .59f) / .41f));
			return back with { Turn = Mathf.Lerp(follow.Turn, idle.Turn, recover) };
		}
		var pose = Mix(follow, idle, recover);
		if (move == Gesture.Sweep)
		{
			// Tuck the point upwards on the way back to distinguish the
			// recovery from a second attacking arc.
			pose = pose with
			{
				Yaw = Mathf.Lerp(follow.Yaw, idle.Yaw, Ease(u / .68f)),
				Sweep = 1 - Ease((u - .30f) / .44f),
				Spear = Mathf.Lerp(follow.Spear, idle.Spear, Ease((u - .09f) / .91f)),
				Hold = 1 - Ease((u - .55f) / .45f)
			};
		}
		float spring = recover * (1 - recover) * 4;
		return pose with
		{
			Travel = pose.Travel + Vector2.Up * (Mathf.Min(88, follow.Travel.X * .13f) * spring),
			Lift = pose.Lift + follow.Step * .23f * spring
		};
	}

	private static readonly SpearPose Transfer = new(new(-26, 36), -.044f, new(-58, 2), 1.27f, 0,
		Hold: 1, Turn: .39f, RearStep: 94);
	internal const float WindUp = .098f;
	internal const float Salute = .076f;
	internal const float Contact = .195f;
	internal const float HeavyContact = .36f;
	internal const float Follow = .29f;
	internal const float FlurryReady = .44f;
	internal const float Duration = .63f;
	private static readonly SpearPose Guard = new(new(-17, 46), .052f, new(72, 65), -1.11f, 91,
		Hold: 1, Yaw: -.27f, Block: 1);
	private static readonly SpearPose LowGuard = new(new(-28, 39), .035f, new(-25, -17), .96f, 32, default, 42, 1);
	private static readonly SpearPose DrawBack = new(new(-12, 10), -.029f, new(6, -19), .09f, 6);
	// A broad, constant-speed middle keeps the hands from snapping past
	// the helmet in a single frame. Brake to zero at the crest.
	private static float DrawBackArc(float t)
	{
		const float ramp = .155f;
		t = Mathf.Clamp(t, 0, 1);
		if (t < ramp) return t * t / (2 * ramp * (1 - ramp));
		if (t > 1 - ramp) return 1 - (1 - t) * (1 - t) / (2 * ramp * (1 - ramp));
		return (t - ramp * .5f) / (1 - ramp);
	}

	private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
}
