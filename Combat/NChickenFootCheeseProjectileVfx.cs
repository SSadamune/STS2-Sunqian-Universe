using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// 血红色弧线弹道：从施放者飞向单个目标中心，带沿贝塞尔弧线弯曲的程序化彗尾和命中扩散。
/// 纯 Node2D 绘制，不依赖原版弹道资产；弧线偏移由调用方固定传入，不使用战斗 RNG。
/// </summary>
public partial class NChickenFootCheeseProjectileVfx : Node2D
{
	/// <summary>低弧默认飞行时间；已预约的高弧可按第二段伤害时序延长。</summary>
	public const float TravelSeconds = 0.24f;

	/// <summary>第二波高弧相对第一波低弧的固定起飞延迟。</summary>
	public const float FollowUpLaunchDelaySeconds = 0.10f;

	/// <summary>命中后扩散残留的时间（不计入命中等待）。</summary>
	public const float ImpactSeconds = 0.3f;

	/// <summary>负值向下、正值向上（Godot 的 Y 轴向下）。</summary>
	public const float LowArcOffset = -90f;
	public const float HighArcOffset = 180f;

	private const int TrailSegments = 20;
	private const int CapSegments = 7;
	private const int RibbonVertexCount = TrailSegments * 2 + CapSegments + 1;
	private const float TrailSpan = 0.46f;
	private const float MaxCoreHalfWidth = 8.5f;
	private const float MaxOuterHalfWidth = 12f;

	private static readonly Color BloodCore = new("ff3347");
	private static readonly Color BloodMid = new("c8102e");
	private static readonly Color BloodDark = new("5c0714");
	private static readonly Color BloodGlow = new("ff7180");
	private static readonly Color BloodPale = new("ffd7db");
	private static readonly Color BloodWhite = new("fff2f3");

	private readonly Vector2[] _corePoints = new Vector2[RibbonVertexCount];
	private readonly Color[] _coreColors = new Color[RibbonVertexCount];
	private readonly Vector2[] _outerPoints = new Vector2[RibbonVertexCount];
	private readonly Color[] _outerColors = new Color[RibbonVertexCount];

	private Vector2 _startWorld;
	private Vector2 _targetWorld;
	private Vector2 _targetLocal;
	private Vector2 _controlLocal;
	private Creature? _target;
	private float _arcOffset;
	private float _launchDelay;
	private float _flightSeconds;
	private float _elapsed;
	private float _impactStart;
	private bool _arrived;

	private float FlightElapsed => Mathf.Max(0f, _elapsed - _launchDelay);

	public static NChickenFootCheeseProjectileVfx Create(
		Vector2 sourceWorld,
		Vector2 targetWorld,
		float arcOffset,
		float launchDelaySeconds = 0f,
		float flightSeconds = TravelSeconds,
		Creature? target = null)
	{
		return new NChickenFootCheeseProjectileVfx
		{
			_startWorld = sourceWorld,
			_targetWorld = targetWorld,
			_arcOffset = arcOffset,
			_launchDelay = Mathf.Max(0f, launchDelaySeconds),
			_flightSeconds = Mathf.Max(0.01f, flightSeconds),
			_target = target,
			ZIndex = 5,
		};
	}

	public override void _Ready()
	{
		// 先落到战场坐标，再把目标换算到本地，父容器有变换时也不会画偏。
		GlobalPosition = _startWorld;
		_targetLocal = ToLocal(_targetWorld);
		_controlLocal = _targetLocal * 0.5f + Vector2.Up * _arcOffset;
		QueueRedraw();
	}

	public override void _Process(double delta)
	{
		_elapsed += (float)delta;
		float flightElapsed = FlightElapsed;
		if (flightElapsed <= 0f)
		{
			return;
		}

		if (!_arrived && flightElapsed >= _flightSeconds)
		{
			// 第一击已经击杀目标时，提前起飞的高弧自然消散，不再显示第二次命中扩散。
			if (_target is { IsAlive: false })
			{
				SetProcess(false);
				this.QueueFreeSafely();
				return;
			}

			_arrived = true;
			_impactStart = flightElapsed;
		}

		if (_arrived && flightElapsed - _impactStart >= ImpactSeconds)
		{
			SetProcess(false);
			this.QueueFreeSafely();
			return;
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		float flightElapsed = FlightElapsed;
		if (flightElapsed <= 0f)
		{
			return;
		}

		if (_arrived)
		{
			DrawImpact();
			return;
		}

		float progress = Mathf.Clamp(flightElapsed / _flightSeconds, 0f, 1f);
		DrawLaunchFlash(flightElapsed);
		DrawComet(progress, flightElapsed);
		DrawLeadingGlint(progress, flightElapsed);
	}

	private Vector2 PointAt(float t)
	{
		float inverse = 1f - t;
		return 2f * inverse * t * _controlLocal + t * t * _targetLocal;
	}

	private Vector2 TangentAt(float t)
	{
		Vector2 tangent = 2f * ((1f - t) * _controlLocal + t * (_targetLocal - _controlLocal));
		return tangent.LengthSquared() > 0.0001f ? tangent.Normalized() : Vector2.Right;
	}

	private Vector2 NormalAt(float t)
	{
		Vector2 tangent = TangentAt(t);
		return new Vector2(-tangent.Y, tangent.X);
	}

	private void DrawLaunchFlash(float flightElapsed)
	{
		float fade = 1f - Mathf.Clamp(flightElapsed / 0.16f, 0f, 1f);
		if (fade <= 0f)
		{
			return;
		}

		DrawCircle(Vector2.Zero, 10f + 8f * (1f - fade), new Color(BloodGlow, 0.28f * fade));
		DrawCircle(Vector2.Zero, 4.5f, new Color(BloodCore, 0.75f * fade));
	}

	private void DrawComet(float progress, float flightElapsed)
	{
		// 起飞紧凑 → 中段前部隆起、细尾拉长 → 末段弹头收尖、尾端追上。
		float launchStretch = Smooth01(flightElapsed / 0.11f);
		float approach = Smooth01((progress - 0.66f) / 0.34f);
		float midStretch = Smooth01((progress - 0.08f) / 0.38f);
		float tailSpan = Mathf.Lerp(0.09f, TrailSpan, launchStretch) * (1f - 0.42f * approach);
		float tailStart = Mathf.Max(0f, progress - tailSpan);
		float pulse = 1f + 0.05f * Mathf.Sin(flightElapsed * 17f);
		float widthScale = Mathf.Lerp(0.52f, 1f, launchStretch) * (1f - 0.13f * approach) * pulse;
		float headScale = 1f - 0.15f * approach;

		// 体态参数随时间演化：尾身变细、宽度峰值和亮带一起沿彗尾向后迁移。
		CometShape shape = new(
			bodyPower: Mathf.Lerp(Mathf.Lerp(0.60f, 0.94f, midStretch), 0.78f, approach),
			bulge: Mathf.Lerp(0.08f, 0.46f, midStretch) * (1f - 0.62f * approach),
			peakS: Mathf.Lerp(0.86f, 0.58f, Smooth01((progress - 0.18f) / 0.58f)),
			bandS: Mathf.Lerp(0.82f, 0.44f, Smooth01((progress - 0.14f) / 0.62f)),
			bandStrength: Mathf.Lerp(0.25f, 0.85f, launchStretch) * (1f - 0.45f * approach),
			sway: 2.2f * widthScale,
			swayPhase: flightElapsed * 9f + progress * 4.2f);

		float noseCore = Mathf.Lerp(1.04f, 1.46f, approach);
		float noseOuter = Mathf.Lerp(0.96f, 1.26f, approach);

		// 暗红柔边比血红色主体更宽，两层共用同一条贝塞尔路径的法线采样。
		DrawRibbonLayer(tailStart, progress, MaxOuterHalfWidth * widthScale * headScale, noseOuter, 0.74f, core: false, shape);
		DrawRibbonLayer(tailStart, progress, MaxCoreHalfWidth * widthScale * headScale, noseCore, 1f, core: true, shape);
		DrawTrailMotes(progress, flightElapsed);
	}

	private readonly struct CometShape
	{
		public readonly float BodyPower;
		public readonly float Bulge;
		public readonly float PeakS;
		public readonly float BandS;
		public readonly float BandStrength;
		public readonly float Sway;
		public readonly float SwayPhase;

		public CometShape(float bodyPower, float bulge, float peakS, float bandS, float bandStrength, float sway, float swayPhase)
		{
			BodyPower = bodyPower;
			Bulge = bulge;
			PeakS = peakS;
			BandS = bandS;
			BandStrength = bandStrength;
			Sway = sway;
			SwayPhase = swayPhase;
		}
	}

	/// <summary>沿尾长的基础 taper 叠加前部隆起；两端固定收敛，保证首尾轮廓连续。</summary>
	private static float BodyProfile(float s, in CometShape shape)
	{
		s = Mathf.Clamp(s, 0f, 1f);
		float bulk = Mathf.Pow(s, shape.BodyPower);
		float centered = (s - shape.PeakS) / 0.24f;
		float bulge = shape.Bulge * Mathf.Sin(Mathf.Pi * s) * Mathf.Exp(-centered * centered);
		return Mathf.Clamp(bulk + bulge, 0f, 1.18f);
	}

	/// <summary>极小的横向摆动，只在尾身中段生效，不影响弹头和尾尖。</summary>
	private static float SwayAt(float s, in CometShape shape)
	{
		return shape.Sway * Mathf.Sin(Mathf.Pi * s) * Mathf.Sin(s * 3.9f + shape.SwayPhase);
	}

	/// <summary>两侧各自的轻微宽度差，形成平滑不对称，端点仍与弹头帽重合。</summary>
	private static float SideTaper(float s, float side, in CometShape shape)
	{
		return 1f + side * 0.09f * Mathf.Sin(Mathf.Pi * s) * Mathf.Sin(s * 5.3f + shape.SwayPhase);
	}

	private void DrawRibbonLayer(
		float tailT,
		float headT,
		float headHalfWidth,
		float noseScale,
		float alphaScale,
		bool core,
		in CometShape shape)
	{
		Vector2[] points = core ? _corePoints : _outerPoints;
		Color[] colors = core ? _coreColors : _outerColors;
		Vector2 head = PointAt(headT);
		Vector2 headTangent = TangentAt(headT);
		Vector2 headNormal = new(-headTangent.Y, headTangent.X);
		float noseLength = headHalfWidth * noseScale;
		float tipWidth = core ? 0.16f : 0.28f;

		for (int i = 0; i <= TrailSegments; i++)
		{
			float s = i / (float)TrailSegments;
			float t = Mathf.Lerp(tailT, headT, s);
			float body = BodyProfile(s, shape);
			float halfWidth = Mathf.Lerp(tipWidth, headHalfWidth, Mathf.Clamp(body, 0f, 1f));
			if (body > 1f)
			{
				halfWidth += (body - 1f) * headHalfWidth;
			}

			Vector2 normal = NormalAt(t);
			float sway = SwayAt(s, shape);
			points[i] = PointAt(t) + normal * (sway + halfWidth * SideTaper(s, 1f, shape));
			colors[i] = RibbonColor(s, 1f, core, alphaScale, shape);
		}

		int index = TrailSegments + 1;
		for (int i = 1; i <= CapSegments; i++)
		{
			float q = i / (float)CapSegments;
			float theta = Mathf.Pi * 0.5f - Mathf.Pi * q;
			float lateral = Mathf.Sin(theta);
			points[index] =
				head
				+ headTangent * (noseLength * Mathf.Cos(theta))
				+ headNormal * (headHalfWidth * lateral);
			colors[index] = RibbonColor(1f, lateral, core, alphaScale, shape);
			index++;
		}

		for (int i = TrailSegments - 1; i >= 0; i--)
		{
			float s = i / (float)TrailSegments;
			float t = Mathf.Lerp(tailT, headT, s);
			float body = BodyProfile(s, shape);
			float halfWidth = Mathf.Lerp(tipWidth, headHalfWidth, Mathf.Clamp(body, 0f, 1f));
			if (body > 1f)
			{
				halfWidth += (body - 1f) * headHalfWidth;
			}

			Vector2 normal = NormalAt(t);
			float sway = SwayAt(s, shape);
			points[index] = PointAt(t) + normal * (sway - halfWidth * SideTaper(s, -1f, shape));
			colors[index] = RibbonColor(s, -1f, core, alphaScale, shape);
			index++;
		}

		DrawPolygon(points, colors);
	}

	private static float Smooth01(float value)
	{
		float t = Mathf.Clamp(value, 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static Color RibbonColor(float s, float lateral, bool core, float alphaScale, in CometShape shape)
	{
		float along = Mathf.Clamp(s, 0f, 1f);
		float light = 0.5f + 0.5f * lateral;
		float fade = Mathf.Pow(along, core ? 0.58f : 0.68f);
		float bandDistance = (along - shape.BandS) / 0.17f;
		float band = Mathf.Exp(-bandDistance * bandDistance) * shape.BandStrength * Mathf.Sin(Mathf.Pi * along);
		float alpha;
		Color color;
		if (core)
		{
			color = BloodMid.Lerp(BloodCore, Smooth01(along));
			color = color.Lerp(BloodGlow, 0.18f * light * Smooth01((along - 0.55f) / 0.45f));
			color = color.Lerp(BloodPale, 0.42f * band * light);
			alpha = Mathf.Clamp((0.72f + 0.26f * along) * fade * alphaScale + 0.10f * band, 0f, 1f);
		}
		else
		{
			color = BloodDark.Lerp(BloodMid, 0.34f * along);
			color = color.Lerp(BloodDark, 0.20f * (1f - light) * along);
			color = color.Lerp(BloodCore, 0.34f * band * light);
			alpha = Mathf.Clamp((0.30f + 0.38f * along) * fade * alphaScale + 0.06f * band, 0f, 1f);
		}

		return new Color(color, alpha);
	}

	private void DrawTrailMotes(float progress, float flightElapsed)
	{
		// 固定相位的火星，不用随机数，保证两段表现稳定可复现。
		for (int i = 0; i < 4; i++)
		{
			float t = Mathf.Max(0f, progress - (0.055f + 0.018f * i) * (i + 1));
			if (t <= 0f)
			{
				continue;
			}

			Vector2 drift = new(
				Mathf.Sin(flightElapsed * 27f + i * 2.1f) * (2.6f + 0.4f * i),
				Mathf.Cos(flightElapsed * 23f + i * 1.7f) * (2.6f + 0.4f * i));
			DrawCircle(
				PointAt(t) + drift,
				1.8f - 0.26f * i,
				new Color(i == 0 ? BloodPale : BloodGlow, 0.64f - 0.13f * i));
		}
	}

	private void DrawLeadingGlint(float progress, float flightElapsed)
	{
		Vector2 head = PointAt(progress);
		Vector2 tangent = TangentAt(progress);
		float pulse = 1f + 0.12f * Mathf.Sin(flightElapsed * 24f);
		DrawCircle(head + tangent * 2.2f, 7.5f * pulse, new Color(BloodGlow, 0.10f));
		DrawCircle(head + tangent * 2.2f, 2.2f * pulse, new Color(BloodPale, 0.66f));
	}

	private void DrawImpact()
	{
		float progress = Mathf.Clamp((FlightElapsed - _impactStart) / ImpactSeconds, 0f, 1f);
		float fade = 1f - progress;
		float ease = 1f - Mathf.Pow(1f - progress, 3f);
		Vector2 center = _targetLocal;

		// 底层血红辉光：局部扩散并随主环一起变淡，不做全屏闪烁。
		DrawCircle(center, 9f + 24f * ease, new Color(BloodGlow, 0.20f * fade));
		DrawCircle(center, 4f + 13f * ease, new Color(BloodMid, 0.32f * fade));

		// 命中首几帧的白红爆芯：亮白核心 + 血红辉光，短促且集中在目标处。
		float flash = 1f - Mathf.Clamp(progress / 0.24f, 0f, 1f);

		// 滞后暗外环：起步更晚、更暗，在主环外缘继续撑开。
		float late = Mathf.Clamp((progress - 0.10f) / 0.90f, 0f, 1f);
		if (late > 0f)
		{
			float lateFade = 1f - late;
			float lateEase = 1f - Mathf.Pow(1f - late, 2.2f);
			DrawArc(
				center,
				12f + 58f * lateEase,
				0f,
				Mathf.Tau,
				56,
				new Color(BloodMid, 0.46f * lateFade),
				2.2f * lateFade + 0.5f,
				true);
		}

		// 主环：迅速外扩到约 68px，亮边从约 5.6px 起逐步收细渐隐。
		float ringEase = 1f - Mathf.Pow(1f - progress, 2.6f);
		float ringRadius = 5f + 63f * ringEase;
		float ringWidth = 5.2f * Mathf.Pow(fade, 0.85f) + 0.45f;
		float ringAlpha = 0.92f * Mathf.Pow(fade, 0.62f);
		DrawArc(center, ringRadius, 0f, Mathf.Tau, 64, new Color(BloodCore, ringAlpha), ringWidth, true);
		if (progress < 0.30f)
		{
			float hot = 1f - progress / 0.30f;
			DrawArc(
				center,
				ringRadius + 1.2f,
				0f,
				Mathf.Tau,
				64,
				new Color(BloodWhite, 0.55f * hot),
				ringWidth * 0.42f + 0.4f,
				true);
		}

		// 短促放射闪光：固定相位，长度略有不齐。
		float burst = 1f - Mathf.Clamp(progress / 0.30f, 0f, 1f);
		if (burst > 0f)
		{
			for (int i = 0; i < 11; i++)
			{
				float angle = Mathf.Tau * i / 11f + 0.19f;
				float variation = 0.55f + 0.45f * Mathf.Sin(i * 2.399f + 0.8f);
				Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
				float inner = 4f + 5f * (1f - burst);
				float length = (7f + 17f * variation) * burst;
				DrawLine(
					center + direction * inner,
					center + direction * (inner + length),
					i % 2 == 0
						? new Color(BloodWhite, 0.75f * burst)
						: new Color(BloodCore, 0.80f * burst),
					2.3f * burst + 0.5f,
					true);
			}
		}

		// 离散火星：固定角度和速度，向外抛出后缩小淡出。
		float sparkT = Mathf.Clamp((progress - 0.02f) / 0.78f, 0f, 1f);
		if (sparkT < 1f)
		{
			float sparkEase = 1f - (1f - sparkT) * (1f - sparkT);
			for (int i = 0; i < 9; i++)
			{
				float angle = Mathf.Tau * i / 9f + 0.37f + 0.05f * (i % 3);
				float speed = 30f + 9f * ((i * 5) % 4);
				Vector2 position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (8f + speed * sparkEase);
				float alpha = Mathf.Pow(1f - sparkT, 1.3f) * (i % 2 == 0 ? 0.85f : 0.60f);
				DrawCircle(position, 1.9f - 1.1f * sparkT, new Color(BloodCore, alpha));
			}
		}

		// 爆芯最后绘制，确保亮白核心不被主环覆盖；半径仍限制在目标附近。
		if (flash > 0f)
		{
			float bloom = 1f - flash;
			DrawCircle(center, 16f + 10f * bloom, new Color(BloodGlow, 0.32f * flash));
			DrawCircle(center, 8.5f + 6f * bloom, new Color(BloodCore, 0.66f * flash));
			DrawCircle(center, 4.8f + 3f * bloom, new Color(BloodWhite, 0.96f * flash));
		}
	}
}
