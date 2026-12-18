#nullable enable
using Godot;

namespace Squ.Presentation;

/// <summary>Paint inside the game's frame alpha below the rules, banner, enchantments and cost.</summary>
internal partial class NArmourFrame : Node2D
{
	private const string Lacquer = """
		shader_type canvas_item;
		render_mode unshaded;
		varying vec2 pos;
		varying vec3 tint;

		void vertex() {
			pos = VERTEX;
			tint = COLOR.rgb;
		}

		float line(float d, float w) {
			return 1.0 - smoothstep(max(0.0, w - .65), w + .65, abs(d));
		}
		float inset(vec2 p, vec2 halfsize, float clip) {
			vec2 d = halfsize - abs(p);
			return min(min(d.x,d.y), (d.x + d.y - clip) * .7071);
		}

		void fragment() {
			float x = abs(pos.x);
			float y = pos.y;
			float grain = fract(52.982 * fract(dot(floor(pos), vec2(.06711,.00584)))) - .5;
			float gleam = .5 + .5 * sin(x * .051 + y * .026);
			float band = .5 + .5 * cos(x * .11 - y * .08);
			vec3 shadow = vec3(.041,.044,.078);
			vec3 bronze = mix(vec3(.39,.216,.134),vec3(.94,.739,.407),gleam);
			vec3 gold = mix(bronze,vec3(1.0,.909,.632),.26 + .39 * band);
			vec3 steel = mix(vec3(.055,.099,.175),vec3(.172,.279,.329),gleam);
			float margin = inset(pos,vec2(145.0,206.0),14.0);
			vec3 paint = mix(shadow,steel,smoothstep(.5,5.0,margin));
			// Engraved scales alternate half a tile down the two forged rails.
			float row = floor((y + 211.0) / 16.0);
			vec2 tile = vec2(mod(x + mod(row,2.0)*6.0,12.0)-6.0,mod(y+211.0,16.0)-8.0);
			float scallop = tile.y - 3.5 + abs(tile.x)*.65;
			paint *= .82 + .18 * smoothstep(-7.0,4.0,scallop);
			paint += vec3(.065,.09,.09)*line(scallop,.72);
			paint = mix(paint,shadow,line(margin-4.0,1.5));
			paint = mix(paint,gold,line(margin-1.3,1.15));
			paint = mix(paint,bronze,line(margin-5.4,.55));
			// Recessed ink panel with faint overlapping waves at its foot.
			float panel = inset(pos,vec2(128.0,185.0),10.0);
			float wave = length(vec2(mod(x,42.0)-21.0, y-194.0));
			float rings = line(mod(wave,5.0)-2.5,.54) * smoothstep(136.0,187.0,y);
			vec3 ink = mix(vec3(.116,.125,.158),vec3(.056,.078,.131),smoothstep(45.0,202.0,y));
			ink += vec3(.016,.02,.023) * cos(pos.x*.023);
			ink += vec3(.052,.064,.075)*rings;
			paint = mix(paint,shadow,smoothstep(-5.0,-3.0,panel));
			paint = mix(paint,bronze,line(panel+2.0,1.05));
			paint = mix(paint,ink,smoothstep(.0,3.0,panel));
			// Lamellar corner guards with overlapping gilded bevels and swept points.
			float point = x + .78*y;
			float wing = min(point-259.0,margin-3.0);
			if (wing > -1.0) {
				float cut = x - .48*y;
				vec3 plate = mix(bronze*.56,gold,.29 + .47*band);
				plate *= .65 + .35 * smoothstep(261.0,291.0,point);
				plate = mix(plate,shadow,line(point-267.0,2.2));
				plate = mix(plate,gold,line(point-271.0,.9));
				plate = mix(plate,steel*.52,smoothstep(275.0,277.0,point));
				plate = mix(plate,gold,line(point-278.0,.88));
				plate = mix(plate,bronze,line(cut-42.0,1.0)*smoothstep(279.0,284.0,point));
				paint = mix(paint,plate,smoothstep(-1.0,1.0,wing));
				paint = mix(paint,gold,line(wing,.75));
			}
			float spear = abs(y-195.0) + x*.057;
			paint = mix(paint,bronze,line(spear-6.6,.7));
			paint = mix(paint,gold,line(y-195.0,.75)*(1.0-smoothstep(.0,100.0,x)));
			paint += grain * .025;
			COLOR = vec4(paint * tint, COLOR.a);
		}
		""";

	private static ShaderMaterial? _finish;
	private Texture2D? _cutout;

	public NArmourFrame()
	{
		_finish ??= new ShaderMaterial { Shader = new Shader { Code = Lacquer } };
		Material = _finish;
	}

	internal void SyncTexture()
	{
		var cutout = GetParent<TextureRect>().Texture;
		if (_cutout == cutout) return;
		_cutout = cutout;
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_cutout != null) DrawTextureRect(_cutout, new(-150, -211, 300, 422), false);
	}
}
