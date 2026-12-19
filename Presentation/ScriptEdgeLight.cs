using Godot;

#nullable enable

namespace Squ.Presentation;

/// <summary>The pile and selected pages share the same light on different paths.</summary>
internal sealed class ScriptEdgeLight(string code)
{
	private Shader? _shader;
	private ShaderMaterial? _still, _moving;

	internal ShaderMaterial Material(bool moving) => moving
		? _moving ??= Make(true)
		: _still ??= Make(false);

	private ShaderMaterial Make(bool moving)
	{
		var material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = code } };
		material.SetShaderParameter("moving", moving);
		return material;
	}

	// angle advances by TAU per lap. gap and delta use the button width as
	// a unit, independent of the length and shape of the path.
	internal const string Functions = """
		uniform bool moving;
		float band(float d, float width) {
			return 1. - smoothstep(0., width, abs(d));
		}
		float light_phase(float t) { return t * 2.35 - .72; }
		float light_pulse(float t) { return .5 + .5 * sin(t * 3.6); }
		vec4 edge_light(float t, float angle, float gap, vec2 delta, float rim, float fill, float sweep) {
			float phase = light_phase(t);
			float trail = fract((phase - angle) / PI);
			float arc = 1. - smoothstep(.02, .79, trail) + smoothstep(.96, 1., trail);
			float trace = band(gap, .022) * arc;
			float echo = band(gap - .054, .011) * band(trail - .28, .20);
			float flare = band(length(delta), .063);
			flare += band(delta.x, .012) * band(delta.y, .142);
			flare += band(delta.y, .012) * band(delta.x, .115);
			vec3 neon = mix(vec3(.62, .21, 1.), vec3(.03, .97, 1.),
				.5 + .5 * cos(angle - phase + .45));
			float aura = band(gap + .046, .195) *
				(.32 + .17 * light_pulse(t) + .28 * pow(.5 + .5 * cos(TAU * (trail - .12)), 2.));
			float core = trace + .76 * echo + .46 * rim + flare;
			float outside = (1. - fill) * (aura + .48 * rim + trace + echo + flare);
			float shine = .56 * sweep * fill;
			vec3 color = mix(neon, vec3(.94, 1., 1.), clamp(.76 * core + .85 * sweep, 0., 1.));
			return vec4(color, clamp(outside + shine, 0., 1.));
		}
		""";
}
