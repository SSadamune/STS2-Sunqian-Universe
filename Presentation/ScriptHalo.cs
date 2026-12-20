#nullable enable
using Godot;
using static Godot.Mathf;

namespace Squ.Presentation;

internal enum HaloLine { Silk, Blade, Seal, Flame, Stars, Orbit, Circuit }

internal readonly record struct HaloStyle(HaloLine Line, Color Ink, Color Light);

/// <summary>Two retained quads share one animated path. The silhouette hides the far arc.</summary>
internal sealed class ScriptHalo
{
	private static readonly Vector2[] Corners = [new(-124, -51), new(124, -51), new(124, 51), new(-124, 51)];
	private static readonly Vector2[] Near = [Vector2.One, Vector2.One, Vector2.One, Vector2.One];
	private static readonly Vector2[] Far = new Vector2[4];
	private static readonly Color[] White = [Colors.White];
	private static readonly StringName Phase = "phase";
	private static Shader? _shader;
	private readonly ShaderMaterial _paint = new() { Shader = _shader ??= new Shader { Code = Code } };
	private readonly Node2D _back, _front;
	private float? _offset;
	internal HaloStyle Style { get; }

	// All styles share this shader for the run. Each active halo owns its own material.
	internal static void ReleaseShader()
	{
		_shader?.Dispose();
		_shader = null;
	}

	internal ScriptHalo(Node2D parent, HaloStyle style)
	{
		Style = style;
		_paint.SetShaderParameter("ink", style.Ink);
		_paint.SetShaderParameter("light_ink", style.Light);
		_paint.SetShaderParameter("line", (int)style.Line);
		_back = Half(parent, false);
		_front = Half(parent, true);
	}

	private Node2D Half(Node2D parent, bool front)
	{
		var layer = new Node2D { Material = _paint, ShowBehindParent = !front, ZIndex = front ? 1 : 0 };
		layer.Draw += () => layer.DrawPrimitive(Corners, White, front ? Near : Far);
		parent.AddChild(layer);
		return layer;
	}

	internal void Remove()
	{
		_back.Hide();
		_front.Hide();
		_back.QueueFree();
		_front.QueueFree();
	}

	internal const float LiftPeriod = 4.8f, RadiusPeriod = 3.6f;
	internal static (float Lift, float Scale, float Tilt) Sample(float time, float offset)
	{
		float breath = Tau * time / LiftPeriod + offset;
		float swell = Tau * time / RadiusPeriod + offset + .65f;
		// Opposing slopes keep crossing orbits legible even when their radii coincide.
		return (.5f - .5f * Cos(breath), 1 + .115f * Sin(swell), .135f * Sin(breath) + .035f * Cos(swell));
	}

	internal void Update(Vector2 knees, Vector2 neck, float radius, float time, int index, int count, float delta)
	{
		float target = Tau * index / count;
		_offset = LerpAngle(_offset ?? target, target, 1 - Exp(-5 * delta));
		var (lift, scale, tilt) = Sample(time, _offset.Value);
		float size = radius * .01f * scale;
		// In a deep crouch the chin drops almost to the knees. Lower the front arc with it.
		float upright = SmoothStep(.38f, .87f, (knees.Y - neck.Y) / radius);
		var center = knees.Lerp(neck, lift) + Vector2.Up * (size * Lerp(-6, 8 - 5 * lift, upright));
		var transform = new Transform2D(tilt, Vector2.One * size, 0, center);
		_back.Transform = _front.Transform = transform;
		// The arcs converge over the grip as the fighter lands.
		float energy = Lerp(.58f, 1, upright) / Sqrt(1 + .45f * (count - 1));
		_paint.SetShaderParameter(Phase, new Vector3(time * Tau / RadiusPeriod + .72f * _offset.Value,
			time * Tau / LiftPeriod + _offset.Value, energy));
	}

	private const string Code = """
		shader_type canvas_item;
		render_mode unshaded, blend_premul_alpha;
		// HaloLine
		const int SILK = 0;
		const int BLADE = 1;
		const int SEAL = 2;
		const int FLAME = 3;
		const int STARS = 4;
		const int ORBIT = 5;
		const int CIRCUIT = 6;
		uniform vec4 ink : source_color;
		uniform vec4 light_ink : source_color;
		uniform int line;
		uniform vec3 phase;
		varying vec2 pos;
		varying float front;

		void vertex() {
			pos = VERTEX;
			front = UV.x;
		}

		float band(float d, float r) {
			return 1.0 - smoothstep(0.0, r, abs(d));
		}

		float glint(vec2 q, float size) {
			q = abs(q) / size;
			float star = band(q.x, 1.25) * band(q.y, 13.0) + band(q.y, 1.0) * band(q.x, 8.5);
			return star + band(length(q), 3.2) + .32 * band(length(q), 10.0);
		}

		// A counter-rotating inner track, short ticks and three scanning sectors.
		vec3 circuit(float edge, float projection, float a, float theta, float t) {
			float sector = fract(3.0 * theta / TAU);
			float sweep = 1.0 - smoothstep(.08, .85, sector);
			float gate = smoothstep(.03, .047, sector) * (1.0 - smoothstep(.88, .90, sector));
			float rail = band(edge / projection, 1.75) * (.18 + .82 * gate);
			float scan = band((edge - 2.0) / projection, 3.0) * gate * sweep;
			float inner = a + t;
			float trace = band((edge + 21.0) / projection, 1.3) * smoothstep(.28, .35, abs(sin(inner * 4.0)));
			float ticks = band(edge + 10.0, 7.0) * band(sin(theta * 20.0), .56);
			float blocks = band(edge - 12.0, 5.0) * (1.0 - smoothstep(.6, .73, abs(sin(inner * 6.0))));
			return vec3(rail + .6 * trace, scan, ticks * (.35 + .65 * sweep) + blocks * .66);
		}

		void fragment() {
			float spin = phase.x;
			float t = phase.y;
			vec2 p = pos;
			// Warp both halves together so even the crests join at the silhouette.
			if (line == SILK) p.y -= 4.8 * sin(p.x * .044 - spin * 2.0);
			if (line == SEAL) p.y -= 3.0 * (abs(p.x * .02) - 1.0);
			if (line == FLAME) p.y -= 3.6 * sin(p.x * .093 - spin * 3.0) + 1.6 * sin(p.x * .18 - spin * 4.0);
			vec2 v = p * vec2(1.0, 5.0);
			float a = atan(v.y, v.x + .0001);
			float theta = a - spin;
			float radius = length(v);
			float edge = radius - 96.0;
			float normal = a;
			if (line == SEAL) {
				float facet = mod(theta + PI/8.0, PI/4.0) - PI/8.0;
				edge = radius * cos(facet) - 91.0;
				normal -= facet;
			}
			if (line == STARS) edge -= 5.0 * cos(5.0 * theta);
			// Convert radial distance back to screen units to keep the rim hair-thin.
			float projection = length(vec2(cos(normal), 5.0 * sin(normal)));
			float d = edge / projection;
			float near_arc = smoothstep(-2.0, 2.0, p.y);
			float mask = mix(1.0 - near_arc, near_arc, front);
			float trail = fract(-theta / PI);
			float sweep = (1.0 - smoothstep(.0, .76, trail)) + smoothstep(.95, 1.0, trail);
			float echo = sin(3.0 * theta + t) * 4.5;
			float weight = .33 + .67 * sweep;
			if (line == BLADE) {
				echo = 6.0 * sin(theta * 2.0);
				weight = .18 + .98 * sweep;
			}
			if (line == SEAL) {
				echo = 12.0 / projection;
				weight *= .35 + .65 * smoothstep(.08, .24, abs(sin(theta * 8.0)));
			}
			if (line == FLAME) echo = 3.0 + 3.0 * sin(theta * 7.0 + t);
			if (line == STARS) echo = 5.0 * cos(theta * 5.0);
			float core = band(d, 1.58 + .55 * sweep) * weight;
			float thread = band(d - echo, 1.24) * (.2 + .6 * sweep);
			float mist = .35 * band(d, 5.0) + .16 * band(d, 12.0);
			float beads = band(d + 4.7, 1.45) * band(sin(theta * 13.0), .40) * (1.0 - sweep);
			if (line == ORBIT) {
				core = band(d, 1.75) * (.67 + .48 * sweep);
				thread = 0.0;
				beads = 0.0;
			}
			if (line == CIRCUIT) {
				vec3 tracks = circuit(edge, projection, a, theta, t);
				core = tracks.x;
				thread = tracks.y;
				beads = tracks.z;
			}
			vec3 hue = mix(ink.rgb, light_ink.rgb, .5 + .5 * cos(2.0 * theta + .55));
			vec3 color = ink.rgb * (mist * weight + thread) + hue * (core + beads);
			color += vec3(.39) * core * sweep;

			// A pair of leading stars, with smaller pinpricks drifting off the wake.
			vec2 head = vec2(cos(spin), .2 * sin(spin));
			float lead = line == STARS ? 101.0 : (line == SEAL ? 91.0 : 96.0);
			float tail = line == STARS || line == SEAL ? 91.0 : 96.0;
			float shine = glint(p - head * lead, 1.05 + .21 * sin(3.0*t)) + glint(p + head * tail, .75);
			if (line == STARS) {
				vec2 twin = vec2(cos(spin + 1.26), .2 * sin(spin + 1.26));
				shine += glint(p - twin * 101.0, .6) + glint(p + twin * 91.0, .45);
			}
			if (line == CIRCUIT) shine *= .32;
			color += mix(light_ink.rgb, vec3(1.0), .48) * shine;
			float cell = floor((p.x + 100.0) / 20.0);
			float seed = fract(cell * .618 + front * .38);
			float age = fract(t / TAU * 3.0 + seed * 7.0);
			float x = cell * 20.0 - 90.0 + 6.0 * sin(t * 2.0 + seed * 37.0);
			float y = (front * 2.0 - 1.0) * sqrt(max(0.0, 10000.0 - x*x)) * .2;
			vec2 dust = vec2(x, y + (line == FLAME ? -1.0 : sign(seed - .5)) * (3.0 + age * 15.0));
			float mote = band(length(p - dust), 1.3 + seed * 1.2) * sin(PI * age);
			mote *= smoothstep(2.0, 14.0, abs(dust.y)) * (1.0 - smoothstep(94.0, 108.0, abs(x)));
			if (line == ORBIT || line == CIRCUIT) mote *= .33;
			// Keep a little pigment under the emission on pale backgrounds.
			// Ease the far arc into the silhouette, especially beside a face in profile.
			float rear = mix(.16, .64, smoothstep(32.0, 76.0, abs(p.x)));
			float energy = mix(rear, 1.0, front) * phase.z * COLOR.a;
			float pigment = (.54 * core + .35 * thread + .24 * mist) * mask + .25 * mote;
			COLOR = vec4((color * mask + light_ink.rgb * mote) * COLOR.rgb, pigment) * energy;
		}
		""";
}
