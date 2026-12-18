using Godot;

namespace Squ.Presentation;

/// <summary>Reused vertex buffers for a soft ink wash, a sharp edge and a tapered point.</summary>
internal sealed class StageInk(CanvasItem canvas)
{
	private readonly Vector2[] _quad = new Vector2[4];
	private readonly Color[] _colors = new Color[4];

	internal void Arc(Vector2 center, float radius, float angle, float sweep, float width, Color ink)
	{
		int steps = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(sweep) * 13));
		Vector2 previous = center + Vector2.FromAngle(angle) * radius;
		Vector2 offset = Vector2.Zero;
		for (int i = 1; i <= steps; i++)
		{
			float t = i / (float)steps;
			Vector2 direction = Vector2.FromAngle(angle + sweep * t);
			Vector2 next = center + direction * radius;
			Vector2 nextOffset = direction * (width * Mathf.Sin(t * Mathf.Pi));
			Ribbon(previous, next, offset, nextOffset, ink);
			previous = next;
			offset = nextOffset;
		}
	}

	internal void Stroke(Vector2 a, Vector2 b, float widthA, float widthB, Color ink)
	{
		Vector2 normal = (b - a).Normalized().Orthogonal();
		Ribbon(a, b, normal * widthA, normal * widthB, ink);
	}

	internal void Taper(Vector2 a, Vector2 b, float width, Color ink, float peak = .5f)
	{
		var mid = a.Lerp(b, peak);
		Stroke(a, mid, 0, width, ink);
		Stroke(mid, b, width, 0, ink);
	}

	internal void Ribbon(Vector2 a, Vector2 b, Vector2 offsetA, Vector2 offsetB, Color ink)
	{
		_quad[0] = a;
		_quad[1] = b;
		_colors[0] = _colors[1] = ink;
		_colors[2] = _colors[3] = new(ink, 0);
		_quad[2] = b + offsetB;
		_quad[3] = a + offsetA;
		canvas.DrawPrimitive(_quad, _colors, System.Array.Empty<Vector2>());
		_quad[2] = b - offsetB;
		_quad[3] = a - offsetA;
		canvas.DrawPrimitive(_quad, _colors, System.Array.Empty<Vector2>());
	}

	internal void Spark(Vector2 point, float size, Color ink, float angle = 0)
	{
		Vector2 arm = Vector2.FromAngle(angle) * size;
		for (int i = 0; i < 4; i++)
		{
			Stroke(point, point + arm, size * .24f, .1f, ink);
			arm = arm.Orthogonal() * (i % 2 == 0 ? .68f : 1 / .68f);
		}
		canvas.DrawCircle(point, size * .09f, new(Colors.White, ink.A));
	}
}
