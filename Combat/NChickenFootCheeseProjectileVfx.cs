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
		// 起飞时短而细，飞行中舒展，临近命中再略收束，形成有呼吸感的彗尾。
		float launchStretch = Smooth01(flightElapsed / 0.11f);
		float approach = Smooth01((progress - 0.70f) / 0.30f);
		float tailSpan = Mathf.Lerp(0.10f, TrailSpan, launchStretch) * (1f - 0.34f * approach);
		float tailStart = Mathf.Max(0f, progress - tailSpan);
		float pulse = 1f + 0.035f * Mathf.Sin(flightElapsed * 19f);
		float widthScale = Mathf.Lerp(0.58f, 1f, launchStretch) * (1f - 0.16f * approach) * pulse;

		// 暗红柔边比血红色主体更宽，两层共用同一条贝塞尔路径的法线采样。
		DrawRibbonLayer(tailStart, progress, MaxOuterHalfWidth * widthScale, 1.12f, 0.74f, core: false);
		DrawRibbonLayer(tailStart, progress, MaxCoreHalfWidth * widthScale, 1.12f, 1f, core: true);
		DrawTrailMotes(progress, flightElapsed);
	}

	private void DrawRibbonLayer(
		float tailT,
		float headT,
		float headHalfWidth,
		float noseScale,
		float alphaScale,
		bool core)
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
			float halfWidth = Mathf.Lerp(tipWidth, headHalfWidth, TrailBulk(s));
			points[i] = PointAt(t) + NormalAt(t) * halfWidth;
			colors[i] = RibbonColor(s, 1f, core, alphaScale);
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
			colors[index] = RibbonColor(1f, lateral, core, alphaScale);
			index++;
		}

		for (int i = TrailSegments - 1; i >= 0; i--)
		{
			float s = i / (float)TrailSegments;
			float t = Mathf.Lerp(tailT, headT, s);
			float halfWidth = Mathf.Lerp(tipWidth, headHalfWidth, TrailBulk(s));
			points[index] = PointAt(t) - NormalAt(t) * halfWidth;
			colors[index] = RibbonColor(s, -1f, core, alphaScale);
			index++;
		}

		DrawPolygon(points, colors);
	}

	private static float TrailBulk(float s) => Mathf.Pow(Mathf.Clamp(s, 0f, 1f), 0.62f);

	private static float Smooth01(float value)
	{
		float t = Mathf.Clamp(value, 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static Color RibbonColor(float s, float lateral, bool core, float alphaScale)
	{
		float along = Mathf.Clamp(s, 0f, 1f);
		float light = 0.5f + 0.5f * lateral;
		float fade = Mathf.Pow(along, core ? 0.58f : 0.68f);
		float alpha;
		Color color;
		if (core)
		{
			color = BloodMid.Lerp(BloodCore, Smooth01(along));
			color = color.Lerp(BloodGlow, 0.18f * light * Smooth01((along - 0.55f) / 0.45f));
			alpha = (0.72f + 0.26f * along) * fade * alphaScale;
		}
		else
		{
			color = BloodDark.Lerp(BloodMid, 0.34f * along);
			color = color.Lerp(BloodDark, 0.20f * (1f - light) * along);
			alpha = (0.30f + 0.38f * along) * fade * alphaScale;
		}

		return new Color(color, alpha);
	}

	private void DrawTrailMotes(float progress, float flightElapsed)
	{
		// 固定相位的火星，不用随机数，保证两段表现稳定可复现。
		for (int i = 0; i < 3; i++)
		{
			float t = Mathf.Max(0f, progress - 0.07f * (i + 1));
			if (t <= 0f)
			{
				continue;
			}

			Vector2 drift = new(
				Mathf.Sin(flightElapsed * 27f + i * 2.1f) * 3.2f,
				Mathf.Cos(flightElapsed * 23f + i * 1.7f) * 3.2f);
			DrawCircle(
				PointAt(t) + drift,
				1.7f - 0.25f * i,
				new Color(BloodGlow, 0.6f - 0.13f * i));
		}
	}

	private void DrawLeadingGlint(float progress, float flightElapsed)
	{
		Vector2 head = PointAt(progress);
		Vector2 tangent = TangentAt(progress);
		float pulse = 1f + 0.10f * Mathf.Sin(flightElapsed * 24f);
		DrawCircle(head + tangent * 1.5f, 7f * pulse, new Color(BloodGlow, 0.09f));
		DrawCircle(head + tangent * 1.5f, 2.1f * pulse, new Color(BloodPale, 0.62f));
	}

	private void DrawImpact()
	{
		float progress = Mathf.Clamp((FlightElapsed - _impactStart) / ImpactSeconds, 0f, 1f);
		float fade = 1f - progress;
		float ease = 1f - (1f - progress) * (1f - progress) * (1f - progress);
		Vector2 center = _targetLocal;

		DrawCircle(center, 6f + 12f * ease, new Color(BloodGlow, 0.24f * fade));
		DrawCircle(center, 3.2f + 4.5f * ease, new Color(BloodCore, 0.7f * fade));

		float ringRadius = 7f + 30f * ease;
		DrawArc(center, ringRadius, 0f, Mathf.Tau, 40, new Color(BloodCore, 0.9f * fade), 2.6f * fade + 0.8f, true);

		float late = Mathf.Clamp((progress - 0.16f) / 0.84f, 0f, 1f);
		if (late > 0f)
		{
			float lateFade = 1f - late;
			float lateEase = 1f - (1f - late) * (1f - late);
			DrawArc(
				center,
				10f + 44f * lateEase,
				0f,
				Mathf.Tau,
				48,
				new Color(BloodMid, 0.5f * lateFade),
				1.6f * lateFade + 0.6f,
				true);
		}

		for (int i = 0; i < 8; i++)
		{
			float angle = Mathf.Tau * i / 8f + 0.22f;
			Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
			float inner = 5f + 9f * ease;
			float outer = inner + 10f + 20f * ease;
			DrawLine(
				center + direction * inner,
				center + direction * outer,
				new Color(BloodCore, 0.85f * fade),
				2.2f * fade + 0.6f,
				true);
		}

		if (progress < 0.3f)
		{
			float flash = 1f - progress / 0.3f;
			DrawCircle(center, 2.5f + 5f * (1f - flash), new Color(BloodPale, 0.9f * flash));
		}
	}
}
