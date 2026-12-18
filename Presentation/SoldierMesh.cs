#nullable enable
using Godot;
using System;
using System.Collections.Generic;

namespace Squ.Presentation;

/// <summary>Build one indexed surface per articulated part. All lengths use the 1024px art space.</summary>
internal sealed class SoldierMesh
{
	private readonly List<Vector3> _points = new(), _normals = new();
	private readonly List<Color> _colors = new();
	private readonly List<Vector2> _uv = new();
	private readonly List<int> _indices = new();

	internal ArrayMesh Commit()
	{
		var mesh = new ArrayMesh();
		using var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
		arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
		arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	internal void Grid(int cols, int rows, Func<float, float, Vector3> surface, Color color,
		Func<float, float, Vector2>? uv = null, Func<float, float, Color>? shade = null)
	{
		for (int j = 0; j <= rows; j++)
			for (int i = 0; i <= cols; i++)
			{
				float u = i / (float)cols, v = j / (float)rows;
				Vector3 dx = surface(u + .001f, v) - surface(u - .001f, v);
				Vector3 dy = surface(u, v + .001f) - surface(u, v - .001f);
				int k = _points.Count;
				_points.Add(surface(u, v));
				_normals.Add(dx.Cross(dy).Normalized());
				_colors.Add(shade?.Invoke(u, v) ?? color);
				_uv.Add(uv?.Invoke(u, v) ?? Vector2.Zero);
				if (i == 0 || j == 0) continue;
				int a = k - cols - 2;
				_indices.Add(a); _indices.Add(k - 1); _indices.Add(k);
				_indices.Add(k); _indices.Add(a + 1); _indices.Add(a);
			}
	}

	internal void Ball(Vector3 p, Vector3 radius, Color color, int sides = 12)
	{
		Grid(sides, sides / 2, (u, v) =>
		{
			float a = Mathf.Tau * u, b = (v - .5f) * 3.13f;
			return p + radius * new Vector3(Mathf.Cos(b) * Mathf.Sin(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Cos(a));
		}, color);
	}

	internal void Tube(Vector3 a, Vector3 b, float r, float end, Color color, int sides = 10)
	{
		Vector3 axis = (b - a).Normalized();
		Vector3 x = (Mathf.Abs(axis.X) < .85f ? Vector3.Right : Vector3.Back).Cross(axis).Normalized();
		Vector3 z = x.Cross(axis);
		Grid(sides, 1, (u, v) => a.Lerp(b, v) + (x * Mathf.Sin(u * Mathf.Tau) + z * Mathf.Cos(u * Mathf.Tau)) * Mathf.Lerp(r, end, v), color);
	}

	internal void Band(float y0, float y1, Vector2 lo, Vector2 hi, Color color, float start = -Mathf.Pi, float end = Mathf.Pi, int sides = 32)
	{
		Grid(sides, 1, (u, v) => Ring(Mathf.Lerp(start, end, u), lo.Lerp(hi, v), Mathf.Lerp(y0, y1, v)), color);
	}

	internal static Vector3 Ring(float a, Vector2 radius, float y) =>
		new(Mathf.Sin(a) * radius.X, y, Mathf.Cos(a) * radius.Y);

	internal void Stud(Vector3 p, float r, Color color) => Ball(p, Vector3.One * r, color, 8);
}
