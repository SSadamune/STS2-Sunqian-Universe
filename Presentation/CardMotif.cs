#nullable enable
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;
using Squ.Combat;

namespace Squ.Presentation;

internal enum Motif { Spear, Guard, Fan, Star, Fire, Scroll, Bolt, Knot, Brush, Moon }

internal enum HandSignal { Normal, Dormant, Ready, Warning }

/// <summary>The holder supplies the final selection, playability and conditional glow decisions.</summary>
internal readonly record struct HandLight(HandSignal Signal, float Charge)
{
	internal static HandLight Read(CardModel card, bool shown, bool gold, bool red)
	{
		// Only local discounts are read. Asking for resolved costs here would run
		// global hooks a second time on every visual refresh.
		float Discount()
		{
			int printed = card.EnergyCost.GetWithModifiers(CostModifiers.None);
			int local = card.EnergyCost.GetWithModifiers(CostModifiers.Local);
			return printed > 0 ? Mathf.Clamp(1f - (float)local / printed, 0, 1) : 0;
		}
		float fraction = card switch
		{
			SendHorseWithoutHay horse => horse.ChargeFraction,
			FingerSnapStrike => Discount(),
			ThunderOnStillLake lake when lake.DynamicVars.Damage.BaseValue >
				(lake.IsUpgraded ? ThunderOnStillLake.UpgradedDamage : ThunderOnStillLake.CanonicalDamage) => 1,
			ThunderOnStillLake => Discount(),
			ChargeCardTemplate when gold => 1,
			_ => 0,
		};
		HandSignal signal = !shown ? HandSignal.Dormant : red ? HandSignal.Warning :
			gold || fraction >= 1 ? HandSignal.Ready : HandSignal.Normal;
		return new(signal, fraction);
	}

	internal float Intensity(bool focused, bool special) => Signal switch
	{
		HandSignal.Dormant => 0,
		HandSignal.Ready => focused ? 1.07f : .91f,
		HandSignal.Warning => .66f,
		_ => focused ? .79f : Mathf.Max(special ? .46f : .31f, .31f + Charge * .52f)
	};
}

/// <summary>Choose the palette from the printed card. No player, combat or preview state is required.</summary>
internal static class CardMotif
{
	internal static bool Owns(CardModel? card) => card?.GetType().Assembly == typeof(SquMod).Assembly;

	internal static Motif For(CardModel card) => card switch
	{
		ScriptRecordCardTemplate or ScriptCardTemplate or MilkDragonBowangScriptPreview => Motif.Scroll,
		ChargeCardTemplate => Motif.Bolt,
		FamilyCardTemplate => Motif.Knot,
		ISlightRevisionSource or SlightRevisionDerivedCardTemplate => Motif.Brush,
		Phasing or Stargazing or StarryNightStrike or Portal or Metamorphosis => Motif.Moon,
		_ when SquCardTags.IsBurningCard(card) => Motif.Fire,
		{ Type: CardType.Attack } => Motif.Spear,
		{ Type: CardType.Power } => Motif.Star,
		{ GainsBlock: true } => Motif.Guard,
		_ => Motif.Fan,
	};

	internal static Color Tint(this Motif mark) => mark switch
	{
		Motif.Spear => new("ff987c"),
		Motif.Guard => new("86d8ff"),
		Motif.Star => new("ffe292"),
		Motif.Fire => new("ff983c"),
		Motif.Scroll => new("73ebce"),
		Motif.Bolt => new("ffdc52"),
		Motif.Knot => new("ffa6c8"),
		Motif.Brush => new("b7ec92"),
		Motif.Moon => new("a2b5ff"),
		_ => new("d6a8ff"),
	};

	// Battlefield emblems for the unfurling scroll and general banners.
	internal static void DrawGlyph(this CanvasItem node, Motif mark, Color ink)
	{
		void Line(params Vector2[] path) => node.DrawPolyline(path, ink, 2.1f, true);
		void Fill(params Vector2[] points) => node.DrawColoredPolygon(points, ink);
		switch (mark)
		{
			case Motif.Spear:
				Fill(new(-5, 2), new(1, -6), new(9, -9), new(6, -1), new(-2, 5));
				Line(new(-8, 8), new(-3, 3));
				Line(new(-8, 0), new(0, 8));
				break;
			case Motif.Guard:
				Line(new(0, 9), new(-7, 3), new(-8, -5), new(0, -9), new(8, -5), new(7, 3), new(0, 9));
				Fill(new(0, -6), new(5, -3), new(4, 1), new(0, 5));
				break;
			case Motif.Star:
				Fill(new(0, -11), new(3, -3), new(10, 0), new(3, 3), new(0, 11), new(-3, 3), new(-10, 0), new(-3, -3));
				Line(new(-7, -7), new(7, 7));
				Line(new(7, -7), new(-7, 7));
				break;
			case Motif.Fire:
				Fill(new(-7, 5), new(-8, -3), new(-5, 0), new(0, -11), new(4, -2), new(7, -5),
					new(8, 3), new(3, 9), new(4, 4), new(0, -1), new(-3, 6), new(-2, 9));
				break;
			case Motif.Scroll:
				node.DrawLine(new(-9, -8), new(9, -8), ink, 2.1f, true);
				node.DrawLine(new(-9, 8), new(9, 8), ink, 2.1f, true);
				node.DrawLine(new(-6, -8), new(-6, 8), ink, 2.1f, true);
				node.DrawLine(new(6, -8), new(6, 8), ink, 2.1f, true);
				node.DrawLine(new(-3, -3), new(3, -3), ink, 2.1f, true);
				node.DrawLine(new(-3, 1), new(1, 1), ink, 2.1f, true);
				break;
			case Motif.Bolt:
				Fill(new(0, -10), new(7, -10), new(1, -2), new(8, -2), new(-5, 11), new(-1, 2), new(-8, 2));
				break;
			case Motif.Knot:
				Line(new(0, -9), new(9, 0), new(3, 6), new(-3, 0), new(0, -3), new(3, 0),
					new(-3, 6), new(-9, 0), new(0, -9));
				Line(new(-3, 6), new(-3, 10));
				Line(new(3, 6), new(3, 10));
				break;
			case Motif.Brush:
				Fill(new(-1, 3), new(-4, 0), new(6, -10), new(9, -7));
				Fill(new(-5, 2), new(-2, 5), new(-5, 8), new(-10, 9));
				Line(new(0, 8), new(9, 8));
				break;
			case Motif.Moon:
				node.DrawArc(Vector2.Zero, 8, 1.1f, 4.8f, 16, ink, 2.6f, true);
				Line(new(5, -7), new(5, 2));
				Line(new(1, -3), new(9, -3));
				break;
			default:
				node.DrawArc(new(0, 7), 13, -2.45f, -0.69f, 16, ink, 5, true);
				Line(new(-9, -1), new(0, 8), new(9, -1));
				Line(new(0, -6), new(0, 8));
				break;
		}
	}
}
