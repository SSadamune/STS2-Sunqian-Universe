#nullable enable
using Godot;
using System;
using static Godot.Mathf;

namespace Squ.Presentation;

internal sealed class SoldierStage
{
	private const string Paint = """
		shader_type spatial;
		render_mode unshaded, cull_disabled;
		uniform sampler2D portrait : source_color, filter_linear;
		uniform vec3 drift = vec3(0.);
		void vertex() {
			// The vertex weight pins the collar and crest to the armour.
			float w=smoothstep(0.,360.,-VERTEX.y);
			VERTEX+=drift*w*w;
		}
		void fragment() {
			vec3 n=normalize(NORMAL);
			if(dot(n,VIEW)<0.) n=-n;
			vec3 sun=normalize(vec3(-.43,.81,.46));
			float diffuse=max(0.,dot(n,sun));
			float rim=pow(1.-max(dot(n,VIEW),0.),3.);
			float spec=pow(max(dot(n,normalize(sun+VIEW)),0.),26.);
			vec3 base=COLOR.rgb;
			float metal=smoothstep(.11,.35,base.r)*(1.-smoothstep(.18,.4,base.r-base.b));
			vec3 rgb=base*(.64+.72*diffuse)+vec3(.64,.72,.88)*(.39*spec*metal+.24*rim);
			rgb+=vec3(.98,.64,.32)*max(0.,dot(n,vec3(.89,.43,-.1)))*.14;
			// Vertex paint and highlights are authored in sRGB. Forward+
			// expects linear albedo. The portrait sampler converts on its own.
			if(!OUTPUT_IS_SRGB)
				rgb=mix(rgb/12.92,pow((rgb+.055)/1.055,vec3(2.4)),step(vec3(.04045),rgb));
			if(UV.x>.01) rgb=texture(portrait,UV).rgb*(.83+.24*diffuse);
			ALBEDO=rgb;
		}
		""";
	private const string Outline = """
		shader_type canvas_item;
		render_mode unshaded;
		varying vec4 tint;
		void vertex(){tint=COLOR;}
		void fragment(){
			vec2 d=TEXTURE_PIXEL_SIZE*1.12;
			vec4 v=texture(TEXTURE,UV);
			float a=max(max(texture(TEXTURE,UV+vec2(d.x,0)).a,texture(TEXTURE,UV-vec2(d.x,0)).a),
				max(texture(TEXTURE,UV+vec2(0,d.y)).a,texture(TEXTURE,UV-vec2(0,d.y)).a));
			COLOR=vec4(mix(vec3(.095,.077,.11),v.rgb,v.a),max(a,v.a))*tint;
		}
		""";

	private const float Distance = 2700, Tilt = .105f, Width = 2304, Height = 1728;
	private static readonly Basis View = new(Vector3.Right, -Tilt);
	private static readonly Vector3 Focus = new(300, 460, 0);
	private readonly SubViewport _viewport;
	private readonly ShaderMaterial _paint, _cloth, _hair;
	private Vector3 _train, _crest;
	private float _previousTime;
	private readonly MeshInstance3D _helmet, _chest, _skirt, _plume, _cape, _pole, _open;
	private readonly MeshInstance3D[] _upper = new MeshInstance3D[2], _lower = new MeshInstance3D[2],
		_leg = new MeshInstance3D[2], _shin = new MeshInstance3D[2], _boot = new MeshInstance3D[2], _hands = new MeshInstance3D[2];
	internal readonly Sprite2D Illustration;
	internal static Vector2 Project(Vector3 point)
	{
		var v = View.Transposed() * (point - Focus);
		return new Vector2(800, 509) + new Vector2(v.X, -v.Y) * (Distance / (Distance - v.Z));
	}

	internal SoldierStage(Node2D parent, Texture2D portrait)
	{
		_viewport = new SubViewport
		{
			Size = new(960, 720),
			TransparentBg = true,
			OwnWorld3D = true,
			RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
			Msaa3D = Viewport.Msaa.Msaa2X
		};
		parent.AddChild(_viewport);
		var camera = new Camera3D
		{
			Near = .1f,
			Far = 60,
			Fov = RadToDeg(2 * Atan(Height / (2 * Distance))),
			Transform = new(View, (Focus + View.Z * Distance) * .01f)
		};
		_viewport.AddChild(camera);
		_paint = new ShaderMaterial { Shader = new Shader { Code = Paint } };
		_paint.SetShaderParameter("portrait", portrait);
		_helmet = Part(SoldierArmour.Head);
		_plume = Part(SoldierArmour.Plume);
		_hair = (ShaderMaterial)_paint.Duplicate();
		_plume.MaterialOverride = _hair;
		_chest = Part(SoldierArmour.Chest);
		_skirt = Part(SoldierArmour.Skirt);
		_cape = Part(SoldierArmour.Cape);
		_cloth = (ShaderMaterial)_paint.Duplicate();
		_cape.MaterialOverride = _cloth;
		_pole = Part(SoldierArmour.Pole);
		_open = Part(SoldierArmour.OpenHand);
		for (int i = 0; i < 2; i++)
		{
			_upper[i] = i == 0 ? Part(SoldierArmour.Arm) : Part(_upper[0].Mesh);
			_lower[i] = i == 0 ? Part(SoldierArmour.Cuff) : Part(_lower[0].Mesh);
			_leg[i] = i == 0 ? Part(SoldierArmour.Leg) : Part(_leg[0].Mesh);
			_shin[i] = i == 0 ? Part(SoldierArmour.Shin) : Part(_shin[0].Mesh);
			_boot[i] = i == 0 ? Part(SoldierArmour.Boot) : Part(_boot[0].Mesh);
			_hands[i] = Part(m => SoldierArmour.Grip(m, i == 0 ? 1 : -1));
		}
		Illustration = new Sprite2D
		{
			Texture = _viewport.GetTexture(),
			Position = new(800, 509),
			Scale = Vector2.One * (Width / _viewport.Size.X),
			Material = new ShaderMaterial { Shader = new Shader { Code = Outline } }
		};
		parent.AddChild(Illustration);
	}

	private MeshInstance3D Part(Action<SoldierMesh> create)
	{
		var draft = new SoldierMesh();
		create(draft);
		return Part(draft.Commit());
	}

	private MeshInstance3D Part(Mesh mesh)
	{
		var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = _paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		_viewport.AddChild(part);
		return part;
	}

	static void Set(MeshInstance3D part, Vector3 pivot, Basis basis) =>
		part.Transform = new(basis.Scaled(Vector3.One * .01f), pivot * .01f);

	static void Bone(MeshInstance3D part, Vector3 from, Vector3 to)
	{
		var axis = to - from;
		var rotation = new Basis(new Quaternion(Vector3.Up, axis.Normalized()));
		Set(part, from, new Basis(rotation.X, axis / 120, rotation.Z));
	}

	internal void Update(in SoldierPose body, SpearPose p, float time)
	{
		Set(_helmet, body.Head, body.Skull);
		float dt = time - _previousTime;
		_previousTime = time;
		var travel = new Vector3(p.Travel.X, -p.Travel.Y, 0);
		var wave = .06f * Sin(time * 3) + p.Lean * .74f;
		// Lag the free ends in world space. Keep the trailing cloth behind
		// the back even when an attack is interrupted by a new card.
		var tail = body.Neck + travel - body.Torso.Z * 310;
		var crest = body.Head + travel - body.Skull.Z * 260;
		if (_train == Vector3.Zero || dt > .15f)
		{
			_train = tail;
			_crest = crest;
		}
		_train = _train.Lerp(tail, 1 - Exp(-16 * dt));
		_crest = _crest.Lerp(crest, 1 - Exp(-22 * dt));
		var wind = body.Torso.Transposed() * (_train - tail).LimitLength(186);
		var flick = body.Skull.Transposed() * (_crest - crest).LimitLength(139);
		_cloth.SetShaderParameter("drift", new Vector3(wind.X, .34f * wind.Length() + Max(wind.Y, 0) * .24f, -.44f * wind.Length()));
		_hair.SetShaderParameter("drift", new Vector3(flick.X, .4f * flick.Length() + flick.Y * .27f, Min(flick.Z, 0)));
		Set(_plume, body.Head + body.Skull * new Vector3(0, 219, -23), body.Skull * new Basis(Vector3.Right, .19f + wave));
		Set(_chest, body.Hip, body.Torso);
		Set(_skirt, body.Hip, body.Belt);
		Set(_cape, body.Neck - Vector3.Up * 42, body.Torso * new Basis(Vector3.Right, .1f + wave + p.Pass * .21f));
		Basis pole = new(new Quaternion(Vector3.Up, body.Axis));
		Set(_pole, body.Grip, pole);
		_open.Visible = p.Palm > .41f;
		Set(_open, body.RightHand, new Basis(Vector3.Back, .23f) * new Basis(Vector3.Right, .46f));
		for (int i = 0; i < 2; i++)
		{
			bool right = i == 0;
			var ankle = right ? body.RightAnkle : body.LeftAnkle;
			var knee = body.Knee(right);
			Bone(_leg[i], body.Socket(right), knee);
			Bone(_shin[i], knee, ankle);
			Set(_boot[i], ankle, new Basis(Vector3.Back, -.004f * (right ? p.RearLift : p.Lift)) * new Basis(Vector3.Up, right ? 1.16f + .38f * p.Turn : 1.52f));
			var elbow = body.Elbow(right);
			var hand = right ? body.RightHand : body.LeftHand;
			Bone(_upper[i], right ? body.RightShoulder : body.LeftShoulder, elbow);
			Bone(_lower[i], elbow, hand);
			_hands[i].Visible = !right || !_open.Visible;
			float curl = right ? p.Hold : 1 - SmoothStep(.04f, .66f, p.Pass);
			var relaxed = new Basis(Vector3.Back, -1.04f);
			var grasp = pole * new Basis(Vector3.Up, right ? -.62f * p.Hold : .29f * p.Hold);
			Set(_hands[i], hand, relaxed.Slerp(grasp, curl));
		}
	}
}
