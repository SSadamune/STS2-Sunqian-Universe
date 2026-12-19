#nullable enable
using System.Collections.Generic;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;

namespace Squ.Presentation;

/// <summary>Static card faces. Script cards keep the original armour and the foil keeps its mask.</summary>
internal partial class NArmourFrame : Node2D
{
	internal static bool IsScript(CardModel model) =>
		model is ScriptCardTemplate or MilkDragonBowangScriptPreview or ChickenFootCheeseScriptStrikePreview;

	internal static bool AppliesTo(CardModel model) => IsScript(model) ||
		model.Rarity is CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare;

	private static readonly Dictionary<CardRarity, Texture2D> Faces = new();
	private static readonly Dictionary<CardType, Texture2D> Icons = new();
	private static Texture2D? _cup;
	internal Texture2D? TypeIcon { get; private set; }
	internal Color TypeIconColor { get; private set; }

	private static Texture2D? Icon(CardType type)
	{
		if (type is not (CardType.Attack or CardType.Skill or CardType.Power)) return null;
		if (Icons.TryGetValue(type, out var texture)) return texture;
		return Icons[type] = LoadTexture(type.ToString());
	}

	private static Texture2D Face(CardRarity rarity)
	{
		if (Faces.TryGetValue(rarity, out var texture)) return texture;
		return Faces[rarity] = LoadTexture(rarity.ToString());
	}

	private static Texture2D LoadTexture(string part)
	{
		string name = $"CardFrames.{part}.png";
		using var stream = typeof(NArmourFrame).Assembly.GetManifestResourceStream(name)
			?? throw new InvalidDataException(name);
		byte[] bytes = new byte[stream.Length];
		stream.ReadExactly(bytes);
		using var image = new Image();
		if (image.LoadPngFromBuffer(bytes) != Error.Ok) throw new InvalidDataException(name);
		image.FixAlphaEdges();
		image.GenerateMipmaps();
		return ImageTexture.CreateFromImage(image);
	}

	private static int Shape(CardModel card) => card switch
	{
		{ Rarity: CardRarity.Ancient } => 0,
		{ Type: CardType.Attack } => 1,
		{ Type: CardType.Power } => 2,
		_ => 0,
	};

	internal const string Stock = """
		float ridge(float d, float width) {
			return 1.0 - smoothstep(0.0, width, abs(d));
		}
		float clipped(vec2 p, vec2 extent, float cut) {
			vec2 q = extent - abs(p);
			return min(min(q.x, q.y), (q.x+q.y-cut)*.7071);
		}
		// Each guard is folded over the outside rail. Positive distances are metal.
		float shoulder(float x, float y) {
			float u = x-104., v = y+198.;
			return min(min(13.+v-.50*(45.-u), (45.-u)-.21*(v+13.)),
				min(u-.34*v, .86*u+30.-v));
		}
		float heel(float x, float y) {
			float s = 148.-x, t = 208.-y;
			return min(min(1.+s-.10*t, 1.+t-.09*s), min(s+t-16., 54.-s-.69*t));
		}
		float stock(vec2 p) {
			float x = abs(p.x), y = p.y;
			float edge = clipped(p,vec2(145.,202.),25.);
			edge = min(edge,142.5-x+1.7*cos(y*.026));
			edge = min(edge,y+203.-4.*ridge(x-79.,33.));
			float fin = min(min(149.-x-.16*(y+141.), x-115.), min(y+153.-.45*(x-120.), -93.-y-.82*(149.-x)));
			float crest = min(106.-x, min(y+210.-.22*x,-183.-y));
			float foot = min(117.-x, min(210.-y-.19*x, y-174.));
			return max(max(max(edge,fin),max(crest,foot)),max(shoulder(x,y),heel(x,y)));
		}
		""";

	private const string Relief = Stock + """
		float sill(float x, float form) {
			if (form==1.) return 15. - .332*x;
			return 10. - max(0.,x-106.);
		}

		// Height, chamfer, lip and signed portrait distance. The deep channels
		// are cut into the plate before either light pass is evaluated.
		vec4 relief(vec2 p, float form) {
			float x = abs(p.x), y = p.y;
			float edge = stock(p);
			float top = -152. + .00042*x*x;
			float window = min(119.5-x, min(sill(x,form)-y, y-top));
			if (form==2.) {
				vec2 arc = max(vec2(x-61.5, y+48.), vec2(0.));
				window = min(y-top, 58.-length(arc));
			}
			float rim = -window;
			float panel = clipped(p,vec2(126.,182.),12.);
			float rail = 1.-smoothstep(0.,5.,panel);
			float head = 1.-smoothstep(top,top+1.,y);
			float h = .11 + .28*rail + .26*head;
			float chamfer = .0, lip = .0;
			// A stepped outside lip and mortised guard.
			h += .64*ridge(edge-3.5,3.5) - .34*ridge(edge-7.,1.8);
			chamfer += ridge(edge-3.,2.8);
			lip += ridge(edge-2.,1.12);
			float rib = x-134.;
			float chevron = mod(y+.91*abs(rib)+220.,34.)-17.;
			float scale = ridge(rib,6.7)*smoothstep(-158.,-139.,y);
			h += scale*(.24+.24*chevron/17.-.49*ridge(chevron+14.,2.));
			chamfer += scale*ridge(chevron+11.5,2.6);
			h += .28*ridge(panel+1.8,2.2) - .18*ridge(panel-1.,1.7);
			lip += .76*ridge(panel+1.8,1.3);

			// Double chamfer following the illustration (point, arch or flat).
			if (rim < 14.) {
				h = .21 + .74*ridge(rim-4.5,5.) + .26*ridge(rim-9.,1.7);
				chamfer = ridge(rim-4.,5.)+.84*ridge(rim-9.,1.75);
				lip = ridge(rim-2.,1.85);
			}
			float arch = abs(y+176.+.00039*x*x);
			float tab = arch + max(0.,x-107.)*.72;
			float seam = 20. - tab;
			if (head>.5 && seam>-3.) {
				h = .44 + .19*ridge(tab-15.,6.) - .23*ridge(seam+1.,2.);
				chamfer = .92*ridge(seam-1.,2.7);
				lip = .92*ridge(seam-2.,1.12);
				float inlay = x+1.28*arch+7.;
				float barb = ridge(inlay-125.,3.)+ridge(inlay-117.,1.8);
				h += .47*barb - .34*ridge(inlay-121.,2.5);
				chamfer += barb;
				lip += ridge(inlay-126.,1.6);
			}
			// Two swept, folded blades cover the ends of the name plate.
			float wing = shoulder(x,y);
			float run = x-.48*(y+174.);
			if (wing>-1.) {
				float flute = run - 132.;
				float blade = abs(flute)+.36*(y+181.);
				float vein = ridge(blade-13.,2.);
				float spine = ridge(flute,14.);
				h = .15 + .76*spine + .43*ridge(wing-3.,3.) - .22*ridge(wing-7.,2.) + .32*vein;
				chamfer = .73*ridge(wing-5.,4.) + .95*ridge(flute-4.,5.);
				lip = ridge(wing-2.,1.45)+ridge(flute,1.85)+.72*vein;
			}
			float shoulderLine = x-.28*(y+159.)-122.;
			if (x>119. && y< -80. && y> -161. && shoulderLine>0. && wing<0.) {
				float side = min(edge, shoulderLine);
				h = .37+.5*ridge(side-6.,5.) - .26*ridge(side-10.,1.6);
				chamfer = ridge(side-3.7,3.9);
				lip = ridge(side-1.9,1.3);
			}
			// Interlocked tail pieces finish in a floating double bevel.
			float tail = heel(x,y);
			if (tail> -1.) {
				float rake = x+.69*y-237.;
				float slot = ridge(rake-17.,3.);
				h = .29 + .58*ridge(tail-6.,6.) + .41*ridge(rake-12.,4.) - .22*slot;
				chamfer = .9*ridge(tail-5.,4.5)+ridge(rake-13.,3.);
				lip = ridge(tail-2.,1.6)+ridge(rake-10.,1.4)+.61*ridge(rake-21.,1.3);
			}
			if (x<108. && y>=182.) {
				float flute = abs(y-195.)+.119*x;
				float bevel = ridge(flute-10.,3.);
				h += .44*bevel + .18*ridge(y-195.,4.) - .32*ridge(flute-6.,2.);
				chamfer += bevel;
				lip += ridge(flute-11.,1.2);
				float cut = abs(y-195.)+.29*x;
				h += .45*ridge(cut-9.,4.) - .23*ridge(cut-14.,2.);
				lip += ridge(cut-8.,1.5);
				chamfer += ridge(cut-6.,4.);
			}
			return vec4(max(0.,h),min(chamfer,1.),min(lip,1.),window);
		}

		// Only the innermost lip of the portrait receives warm metal.
		float portraitThread(vec4 reliefMap) {
			return reliefMap.z * ridge(reliefMap.w+2.,2.);
		}

		// Screen-space slope tracks the card when the hand fans or zooms.
		vec3 facet(float height) {
			vec2 slope = vec2(dFdx(height),dFdy(height));
			return normalize(vec3(-slope*3.6,1.));
		}
		""";

	private const string Finish = """
		shader_type canvas_item;
		render_mode unshaded;
		varying vec2 pos;
		uniform float shape;
		uniform float rank;
		void vertex() { pos = VERTEX; }
		""" + Relief + """
		void fragment() {
			vec4 map = relief(pos, shape);
			vec3 n = facet(map.x);
			float x=abs(pos.x), y=pos.y;
			float edge = stock(pos);
			float grain = fract(52.982 * fract(dot(floor(pos*vec2(.38,1.4)),vec2(.06711,.00584))))-.5;
			float sheen = .5+.5*cos(pos.x*.051+y*.023+n.x*2.8);
			float flash = pow(.5+.5*cos(x*.064-y*.021+n.y*3.7),5.);
			float light = max(0.,dot(n,vec3(-.47,.68,.55)));
			float depth = smoothstep(.08,.64,map.x);
			// Smoky violet in the body, neutral reflections on the polished edges.
			vec3 violet = mix(vec3(.039,.027,.057),vec3(.166,.123,.223),depth);
			violet += vec3(.096,.078,.126)*sheen + vec3(.149,.142,.182)*flash;
			vec3 silver = mix(vec3(.14,.125,.19),vec3(.57,.556,.667),sheen);
			vec3 edgeLight = mix(vec3(.48,.45,.54),vec3(.968,.942,.959),.28+.72*sheen);
			vec3 champagne = mix(vec3(.71,.52,.29),vec3(1.,.92,.70),.38+.62*sheen);
			vec3 trim = mix(silver,edgeLight,map.z);
			trim = mix(trim,champagne,portraitThread(map));
			vec3 paint = mix(violet,trim,max(map.y,map.z));
			paint *= .31+.5*depth+.3*light;
			paint += (.044+.19*flash+.082*sheen)*light*depth;
			paint += grain*.026;
			// A charcoal rules field, with a subtle hammered arc at the foot.
			float panel = clipped(pos,vec2(126.,182.),12.);
			float arc = length(vec2(mod(x,36.)-18.,y-194.));
			float rings = ridge(mod(arc,5.)-2.5,.93)*smoothstep(135.,193.,y);
			vec3 ink = mix(vec3(.129,.107,.165),vec3(.055,.043,.078),smoothstep(24.,190.,y));
			ink += .011*grain + vec3(.04,.032,.051)*rings;
			paint = mix(paint,ink,smoothstep(0.,4.,panel)*smoothstep(10.,19.,-map.w)*smoothstep(-148.,-140.,y));
			// Rarity is still visible on the arch and portrait trim.
			float ribbon = 1.-smoothstep(-161.,-151.,y);
			vec3 accent = rank>1.5 ? champagne : vec3(.68,.56,.87);
			float wire = max(ridge(map.w+3.,2.7),ridge(y+198.+.00043*x*x,1.9)*ribbon);
			paint = mix(paint,accent,step(.5,rank)*wire*.92);
			paint *= .46+.54*smoothstep(0.,2.,edge);
			float opacity = smoothstep(-.5,.5,edge)*(1.-smoothstep(-.5,.5,map.w));
			COLOR = vec4(paint*COLOR.rgb, opacity*COLOR.a);
		}
		""";

	private const string Shadow = """
		shader_type canvas_item;
		render_mode unshaded;
		varying vec2 pos;
		varying vec4 shade;
		void vertex() {
			pos = VERTEX-vec2(150.,211.);
			shade = COLOR;
		}
		""" + Stock + """
		void fragment() {
			COLOR = vec4(shade.rgb, shade.a*smoothstep(-2.,2.,stock(pos)));
		}
		""";

	private const string Plate = """
		shader_type canvas_item;
		render_mode unshaded;
		varying float row;
		void vertex() { row = VERTEX.y; }
		void fragment() {
			float light = .5+.5*cos(.14*row-.8);
			vec3 face = mix(vec3(.42,.408,.473), vec3(.915,.898,.94),.4+.6*light);
			COLOR.rgb = face * (.37 + .73 * COLOR.g) + .12 * (1.-smoothstep(0.,2.,abs(row-6.)));
		}
		""";

	private static readonly ShaderMaterial?[,] Finishes = new ShaderMaterial[3,3];
	private static Shader? _steel;
	private static ShaderMaterial? _plate, _shade;
	private TextureRect _shadow = null!;
	private Material? _originalShadow;
	private TextureRect _frame = null!, _banner = null!, _border = null!, _portrait = null!;
	private Vector2 _portraitOrigin, _portraitScale;
	private Texture2D? _face, _shadowTexture;
	private TextureRect _energy = null!;
	private Texture2D? _energyTexture;
	private Color _plaqueColor;
	private NinePatchRect _plaque = null!;
	private Material? _originalPlate;
	private Color _frameColor, _bannerColor, _borderColor;

	internal void Bind(NCard card, CardModel model)
	{
		if (_frame == null)
		{
			_frame = card.GetNode<TextureRect>("%Frame");
			_banner = card.GetNode<TextureRect>("%TitleBanner");
			_border = card.GetNode<TextureRect>("%PortraitBorder");
			_portrait = card.GetNode<TextureRect>("%Portrait");
			_shadow = card.GetNode<TextureRect>("CardContainer/Shadow");
			_energy = card.GetNode<TextureRect>("%EnergyIcon");
			_plaque = card.GetNode<NinePatchRect>("%TypePlaque");
			Position = -_frame.Position;
			Hide();
			_frame.AddChild(this);
		}
		Texture2D? face = IsScript(model) ? null : Face(model.Rarity);
		if (_face != face)
		{
			Clear();
			_face = face;
			// Tint the shared white glyph with a bright midtone from the frame.
			TypeIconColor = model.Rarity switch
			{
				CardRarity.Basic => new Color("d18aff"),
				CardRarity.Common => new Color("c2d1e5"),
				CardRarity.Uncommon => new Color("57deff"),
				CardRarity.Rare => new Color("ffcb52"),
				_ => Colors.White,
			};
			QueueRedraw();
		}
		var icon = face == null ? null : Icon(model.Type);
		if (TypeIcon != icon)
		{
			TypeIcon = icon;
			QueueRedraw();
		}
		if (!Visible)
		{
			_frameColor = _frame.SelfModulate;
			_bannerColor = _banner.SelfModulate;
			_borderColor = _border.SelfModulate;
			_originalShadow = _shadow.Material;
			_shadowTexture = _shadow.Texture;
			_plaqueColor = _plaque.SelfModulate;
			_portraitOrigin = _portrait.Position;
			_portraitScale = _portrait.Scale;
			_frame.SelfModulate = _banner.SelfModulate = _border.SelfModulate = Colors.Transparent;
			if (face != null)
			{
				// The portrait pivots at its centre. Bleed past the 264-unit aperture.
				_portrait.Scale *= 1.08f;
				_portrait.Position += new Vector2(0, 13);
				_shadow.Texture = face;
				_plaque.SelfModulate = Colors.Transparent;
				Material = null;
				TextureFilter = TextureFilterEnum.LinearWithMipmaps;
			}
			else
			{
				_shadow.Material = _shade ??= new ShaderMaterial { Shader = new Shader { Code = Shadow } };
				_portrait.Position += new Vector2(0, 9);
			}
		}
		Show();
		if (face != null)
		{
			// Reload can supply a fresh icon without changing the frame.
			if (_energy.Texture != _cup || _cup == null)
			{
				_energyTexture = _energy.Texture;
				_energy.Texture = _cup ??= LoadTexture("Cup");
			}
			return;
		}
		if (_plaque.Material != _plate || _plate == null)
		{
			_originalPlate = _plaque.Material;
			_plaque.Material = _plate ??= new ShaderMaterial { Shader = new Shader { Code = Plate } };
		}
		int shape = Shape(model);
		int rank = model.Rarity switch { CardRarity.Rare => 2, CardRarity.Uncommon => 1, _ => 0 };
		if (Finishes[shape,rank] is not { } finish)
		{
			finish = new ShaderMaterial { Shader = _steel ??= new Shader { Code = Finish } };
			finish.SetShaderParameter("shape", shape);
			finish.SetShaderParameter("rank", rank);
			Finishes[shape,rank] = finish;
		}
		Material = finish;
	}

	internal void Clear()
	{
		if (!Visible) return;
		TypeIcon = null;
		_frame.SelfModulate = _frameColor;
		_banner.SelfModulate = _bannerColor;
		_border.SelfModulate = _borderColor;
		_portrait.Position = _portraitOrigin;
		_portrait.Scale = _portraitScale;
		_plaque.SelfModulate = _plaqueColor;
		_shadow.Texture = _shadowTexture;
		if (_cup != null && _energy.Texture == _cup) _energy.Texture = _energyTexture;
		_shadow.Material = _originalShadow;
		if (_plate != null && _plaque.Material == _plate) _plaque.Material = _originalPlate;
		Hide();
	}

	public override void _Draw()
	{
		Rect2 rect = new(-150, -211, 300, 422);
		if (_face == null)
		{
			DrawRect(rect, Colors.White);
			return;
		}
		DrawTextureRect(_face, rect, false);
		// Centre the glyph on the inset at (127, 31) relative to the top edge.
		if (TypeIcon != null) DrawTextureRect(TypeIcon, new Rect2(107, -200, 40, 40), false, TypeIconColor);
	}
}
