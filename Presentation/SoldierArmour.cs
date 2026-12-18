#nullable enable
using Godot;
using System;
using static Squ.Presentation.SoldierMesh;
using static Godot.Mathf;

namespace Squ.Presentation;

/// <summary>Volumes face +Z in their local bind pose. X is the soldier's anatomical left.</summary>
internal static class SoldierArmour
{
	static readonly Color Iron = new("464957"), Black = new("181923"), Rim = new("898891"),
		Dark = new("2a2935"), Silk = new("272438"), Brass = new("c39864"), Edge = new("f8db98"),
		Skin = new("d69469"), Flesh = new("e9ac7e"), Hide = new("3a2b29");

	internal static void Head(SoldierMesh m)
	{
		// Sculpt cheeks, chin and nose under the portrait. The paint turns with
		// the helmet and depth testing hides it completely from behind.
		m.Ball(new(0, -28, 0), new(121, 123, 117), Black, 32);
		m.Grid(46, 34, (u, v) =>
		{
			float a = (u - .5f) * 2.44f;
			float y = -158 + v * 237;
			float chin = SmoothStep(0, .26f, v);
			float w = 52 + 64 * chin + 6 * Sin(v * Pi);
			float z = 117 + 21 * chin + 10 * Sin(v * Pi);
			float nose = Exp(-a * a * 75 - Pow((v - .46f) * 10, 2));
			return new(w * Sin(a), y, z * Cos(a) + 20 * nose);
		}, Colors.White, (u, v) =>
		{
			float x = u < .5f ? Lerp(451, 550, u * 2) : Lerp(550, 614, (u - .5f) * 2);
			return new Vector2(x, 458 - 223 * v) / 1024;
		});
		m.Ball(new(0, -136, 63), new(70, 21, 53), Hide);
		m.Ball(new(0, 100, 0), new(163, 86, 167), Iron, 36);
		// Ridged crown and overlapping rows of riveted plates.
		for (int row = 0; row < 3; row++)
		{
			float y = 40 + row * 37;
			float r = 173 - row * 8;
			float top = r - 8 - row * 8;
			m.Band(y, y + 37, new(r, r + 6), new(top, top + 6), row == 0 ? Iron : Dark);
			m.Band(y - 6, y + 1, new(r + 2, r + 8), new(r + 2, r + 8), Black);
			m.Band(y + 1, y + 4, new(r + 2, r + 8), new(r + 1, r + 7), Rim);
			for (int i = 0; i < 16; i++)
			{
				float a = (i + .5f * (row % 2)) * Tau / 16;
				m.Stud(Ring(a, new((r + top) * .5f, (r + top) * .5f + 6), y + 22), 7, row == 0 ? Brass : Rim);
			}
		}
		m.Band(146, 181, new(127, 130), new(29, 29), Iron);
		for (int i = 0; i < 8; i++)
		{
			float a = i * Pi / 4;
			Vector3 p = Ring(a, new(175, 181), 40);
			for (int j = 1; j <= 4; j++)
			{
				float r = j switch { 1 => 166, 2 => 156, 3 => 125, _ => 24 };
				Vector3 q = Ring(a, new(r, r + 5), j == 4 ? 181 : 40 + j * 37);
				m.Tube(p, q, 4, 5, Iron); p = q;
			}
		}
		// Cheek guards wrap around the nape, with a rolled brass edge.
		Vector3 Guard(float u, float v)
		{
			float angle = Lerp(.88f, Tau - .88f, u);
			float y = -121 - 18 * Cos(3 * angle);
			return Ring(angle, new(174 - 10 * v, 162 + 11 * v), Lerp(y, 43, v));
		}
		m.Grid(42, 4, Guard, Iron);
		for (int j = 0; j < 42; j++) m.Tube(Guard(j / 42f, 0), Guard((j + 1) / 42f, 0), 5, 5, Black);
		for (int j = 0; j <= 20; j++) m.Stud(Guard(j / 20f, .12f), 4, Rim);
		foreach (int side in new[] { -1, 1 })
		{
			var x = Vector3.Right * side;
			m.Ball(x * 164 + new Vector3(0, -33, 29), new(20, 48, 52), Black, 18);
			m.Ball(x * 178 + new Vector3(0, -33, 29), new(13, 36, 38), Iron);
			m.Tube(x * 185 + new Vector3(0, -33, 29), x * 214 + new Vector3(0, -33, 29), 17, 3, Brass);
			float u = side > 0 ? 0 : 1;
			m.Tube(Guard(u, 0), Guard(u, 1), 6, 6, Black);
			m.Tube(Guard(u, 0), new(51 * side, -165, 84), 8, 8, Hide);
		}
		m.Tube(new(0, 167, 0), new(0, 218, -22), 39, 21, Black);
		m.Tube(new(0, 194, -12), new(0, 205, -17), 30, 27, Brass);
		m.Tube(new(0, 206, -18), new(0, 223, -23), 25, 25, Dark);
	}

	internal static void Plume(SoldierMesh m)
	{
		for (int strand = 0; strand < 9; strand++)
		{
			float shift = (strand - 4) * 8;
			Vector3 At(float t) => new(shift * Sin(2 * t), 56 * Sin(t * Pi * 1.6f) - 354 * t * t, -257 * Sin(t * 1.18f) + shift * .5f + 13 * Sin(t * 8 + strand));
			for (int j = 0; j < 16; j++)
			{
				float u = j / 16f, v = (j + 1) / 16f;
				float Radius(float t) => (13 + 21 * Sin(Pi * t)) * SmoothStep(0, .24f, 1 - t);
				m.Tube(At(u), At(v), Radius(u), Radius(v), strand % 3 == 0 ? new("282836") : new("171722"), 8);
			}
		}
	}

	internal static void Chest(SoldierMesh m)
	{
		m.Ball(new(0, 88, 0), new(109, 107, 74), Black, 22);
		m.Ball(new(0, 188, 0), new(80, 68, 69), Dark, 20);
		m.Band(173, 202, new(88, 72), new(80, 69), Black);
		m.Band(4, 132, new(103, 81), new(132, 96), Iron);
		m.Band(132, 191, new(132, 96), new(92, 60), Dark);
		for (int i = 0; i < 3; i++)
		{
			float y = 44 + i * 29, r = 115 + i * 6;
			m.Band(y, y + 5, new(r, r - 25), new(r, r - 25), Black);
			for (int j = -4; j <= 4; j++) m.Stud(Ring(j * .32f, new(r, r - 25), y + 11), 4, Rim);
		}
		for (int side = -1; side <= 1; side += 2)
		{
			Vector3 a = new(86 * side, 182, 40), b = new(49 * side, 137, 91), c = new(0, 112, 100);
			m.Tube(a, b, 15, 17, Black); m.Tube(b, c, 16, 11, Black);
			m.Tube(a, b, 7, 8, Brass); m.Tube(b, c, 7, 4, Brass);
			m.Stud(b, 13, Brass);
		}
		m.Tube(new(0, 37, 91), new(0, 122, 99), 8, 8, Brass);
		m.Band(-8, 31, new(115, 89), new(115, 89), Hide);
		m.Band(28, 33, new(116, 91), new(116, 91), Brass);
		m.Ball(new(0, 11, 93), new(30, 30, 12), Brass);
		m.Ball(new(0, 11, 105), new(19, 19, 5), Iron);
		m.Stud(new(0, 11, 111), 8, Edge);
		for (int i = -2; i <= 2; i++)
		{
			var p = Ring(i * .25f, new(137, 99), 85);
			m.Tube(p + Vector3.Down * 25, p + Vector3.Up * 24, 3, 3, Rim);
			m.Stud(p + Vector3.Up * 16, 5, Brass);
		}
	}

	internal static void Skirt(SoldierMesh m)
	{
		m.Band(-83, 14, new(148, 130), new(101, 84), Dark);
		for (int j = 0; j < 8; j++)
		{
			float a = j * Pi / 4;
			for (int i = 0; i < 3; i++)
			{
				float y = -108 + i * 34, r = 160 - i * 15;
				m.Band(y, y + 36, new(r, r - 24), new(r - 10, r - 34), Iron, a - .365f, a + .365f, 6);
				m.Band(y, y + 5, new(r, r - 24), new(r, r - 24), Black, a - .37f, a + .37f, 6);
				foreach (float q in new[] { -.28f, .28f })
					m.Stud(Ring(a + q, new(r - 3, r - 27), y + 12), 4, i == 0 ? Brass : Rim);
			}
		}
	}

	internal static void Cape(SoldierMesh m)
	{
		Vector3 Cloth(float u, float v)
		{
			float x = u * 2 - 1, folds = Cos(25 * u + 1.4f * Sin(u * Pi) + v * 1.6f);
			return new(x * (107 + 81 * v), -v * (372 - 50 * x * x + 15 * folds),
				-22 - 67 * (1 - x * x) - v * (94 + 19 * folds) - 36 * Sin(v * Pi));
		}
		m.Grid(42, 13, Cloth, Silk, null, (u, v) => new Color("2d263e").Darkened(.16f + .14f * Cos(u * 21 + v)));
		for (int i = 0; i < 42; i++)
		{
			m.Tube(Cloth(i / 42f, .946f), Cloth((i + 1) / 42f, .946f), 3, 3, Brass, 6);
			m.Tube(Cloth(i / 42f, 1), Cloth((i + 1) / 42f, 1), 5, 5, Black, 6);
		}
	}

	internal static void Arm(SoldierMesh m)
	{
		m.Tube(Vector3.Zero, new(0, 120, 0), 44, 37, Silk, 16);
		m.Ball(Vector3.Zero, new(60, 48, 59), Iron, 20);
		for (int j = 0; j < 3; j++)
		{
			float r = 59 - j * 3;
			m.Band(j * 24, 22 + j * 24, new(r, r), new(r + 1, r + 1), Iron, sides: 16);
			m.Band(20 + j * 24, 24 + j * 24, new(r + 2, r + 2), new(r + 2, r + 2), j == 2 ? Brass : Black, sides: 16);
			for (int i = 0; i < 10; i++) m.Stud(Ring(i * Tau / 10, new(r, r), 12 + j * 24), 4, Rim);
		}
		m.Ball(new(0, 120, 0), new(39, 38, 39), Dark);
	}
	internal static void Cuff(SoldierMesh m)
	{
		m.Tube(Vector3.Zero, new(0, 120, 0), 37, 25, Black, 16);
		m.Band(12, 86, new(42, 42), new(33, 33), Iron, sides: 16);
		for (int j = 0; j <= 3; j++)
		{
			float r = 43 - j * 3;
			m.Band(13 + 23 * j, 18 + 23 * j, new(r, r), new(r, r), j == 3 ? Brass : Dark, sides: 16);
		}
		m.Ball(new(0, 110, 0), new(27, 27, 27), Hide);
	}

	internal static void Leg(SoldierMesh m)
	{
		m.Tube(Vector3.Zero, new(0, 120, 0), 60, 50, Silk, 18);
		m.Ball(new(0, 74, 0), new(61, 76, 60), Dark, 16);
		m.Ball(new(0, 120, 0), new(50, 46, 50), Iron, 16);
	}

	internal static void Shin(SoldierMesh m)
	{
		m.Tube(Vector3.Zero, new(0, 120, 0), 41, 30, Hide, 16);
		m.Band(10, 94, new(44, 44), new(34, 34), Iron, sides: 14);
		for (int i = 0; i < 4; i++)
		{
			float r = 48 - 4 * i;
			m.Band(10 + i * 26, 19 + i * 26, new(r, r), new(r, r), i == 0 ? Brass : Black, sides: 14);
		}
	}
	internal static void Boot(SoldierMesh m)
	{
		m.Ball(new(0, -10, 24), new(41, 31, 74), Dark, 18);
		m.Ball(new(0, -28, 24), new(44, 13, 77), Black, 18);
		m.Ball(new(0, -10, 67), new(42, 23, 41), Iron, 16);
		m.Band(-8, 18, new(38, 41), new(37, 37), Hide);
		m.Band(11, 17, new(39, 39), new(38, 38), Brass);
	}

	// Palm is behind the knuckles. In a power grip the index and thumb
	// approach the blade end, the little finger closes towards the butt.
	internal static void Grip(SoldierMesh m, int side)
	{
		m.Ball(new(-7, 0, side * 16), new(24, 32, 16), Skin, 18);
		for (int i = 0; i < 4; i++)
		{
			float y = 23 - i * 15;
			Vector3 a = new(10, y, side * 23), b = new(23, y, side * 4), c = new(14, y, -side * 14);
			m.Tube(a, b, 10, 9, Flesh); m.Stud(a, 10, Flesh); m.Stud(b, 9, Skin);
			m.Tube(b, c, 9, 8, Skin); m.Stud(c, 8, Skin);
			m.Tube(c, new(0, y, -side * 17), 8, 7, Skin);
		}
		Vector3 root = new(-17, 12, side * 17), mid = new(-22, 30, -side * 5), tip = new(3, 23, -side * 22);
		m.Stud(root, 15, Skin); m.Tube(root, mid, 15, 12, Skin); m.Stud(mid, 12, Flesh);
		m.Tube(mid, tip, 12, 10, Flesh); m.Stud(tip, 10, Flesh);
	}

	// Right hand, fingers along +X and palm up. Thumb opens on the near (+Z) side.
	internal static void OpenHand(SoldierMesh m)
	{
		m.Ball(new(9, 0, 0), new(36, 17, 33), Skin, 18);
		m.Ball(new(14, 8, 0), new(29, 11, 29), Flesh);
		for (int i = 0; i < 4; i++)
		{
			float z = 21 - 14 * i, length = i switch { 1 => 48, 3 => 32, _ => 43 };
			Vector3 a = new(31, 4, z), b = a + new Vector3(length * .57f, 8, z * .32f), c = b + new Vector3(length * .34f, 15, z * .18f);
			m.Tube(a, b, 9, 7, Flesh); m.Stud(b, 7, Flesh); m.Tube(b, c, 7, 6, Flesh); m.Stud(c, 6, Flesh);
		}
		m.Tube(new(0, 0, 18), new(20, 17, 40), 16, 10, Skin); m.Stud(new(20, 17, 40), 10, Skin);
		m.Tube(new(20, 17, 40), new(42, 23, 44), 10, 9, Flesh); m.Stud(new(42, 23, 44), 9, Flesh);
	}

	internal static void Pole(SoldierMesh m)
	{
		m.Tube(new(0, -335, 0), new(0, 413, 0), 12, 11, Hide, 14);
		foreach (float y in new[] { -333f, 357f })
		{
			m.Tube(new(0, y, 0), new(0, y + 55, 0), 17, 16, Iron, 14);
			for (int i = 0; i < 3; i++) m.Band(y + i * 24, y + i * 24 + 6, new(20, 20), new(20, 20), i == 1 ? Brass : Rim, sides: 14);
		}
		m.Stud(new(0, -333, 0), 15, Iron);
		m.Tube(new(0, 412, 0), new(0, 449, 0), 16, 31, Iron, 6);
		for (int i = 0; i < 6; i++)
		{
			float a = i * Tau / 6;
			m.Grid(1, 1, (u, v) => Ring(a + u * Tau / 6, new(31 * (1 - v), 17 * (1 - v)), 449 + 178 * v),
				i % 2 == 0 ? new("bbcadc") : new("747e8c"));
		}
	}
}
