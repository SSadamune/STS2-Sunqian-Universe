using System;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// 血红色弧线弹道：从施放者飞向单个目标中心，带沿贝塞尔弧线弯曲的程序化彗尾和命中扩散。
/// 纯 Node2D 绘制，不依赖原版弹道资产；弧线偏移由调用方固定传入，不使用战斗 RNG。
/// 弹体使用一张复用的彩色顶点网格做横向材质分层，命中时用定向白热锐芒和碎片化血环收束。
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

	// 网格横向 9 档：外缘透明酒红 → 暗红体 → 亮红高光 → 局部白热芯。
	private const int Stations = 30;
	private const int Lanes = 9;
	private const int VertexCount = Stations * Lanes;
	private const float HeadHalfWidth = 13.5f;
	private const float CollapseSeconds = 0.06f;
	private const float FlashSeconds = 0.12f;
	private const int RingShards = 13;

	private static readonly Color BloodWine = new("3d030d");
	private static readonly Color BloodDark = new("650714");
	private static readonly Color BloodMid = new("a80e22");
	private static readonly Color BloodCore = new("ef2038");
	private static readonly Color BloodBright = new("ff3347");
	private static readonly Color BloodGlow = new("ff5a67");
	private static readonly Color BloodPale = new("ffb4bc");
	private static readonly Color BloodWhite = new("fff4f4");

	private static readonly int[] MeshIndices = BuildMeshIndices();
	private static readonly Vector2[] NoUvs = Array.Empty<Vector2>();
	private static readonly int[] NoBones = Array.Empty<int>();
	private static readonly float[] NoWeights = Array.Empty<float>();
	private static readonly float[] SpikeAngles = { -0.86f, -0.46f, -0.10f, 0.10f, 0.36f, 0.74f, 1.10f };
	private static readonly float[] SpikeLengths = { 10f, 17f, 30f, 34f, 20f, 14f, 9f };
	private static readonly float[] SpikeWidths = { 1.6f, 2.2f, 3.0f, 3.2f, 2.4f, 1.8f, 1.4f };

	private readonly Vector2[] _meshPoints = new Vector2[VertexCount];
	private readonly Color[] _meshColors = new Color[VertexCount];
	private readonly Vector2[] _spikePoints = new Vector2[3];
	private readonly Color[] _spikeColors = new Color[3];
	private readonly Vector2[] _lensPoints = new Vector2[4];
	private readonly Color[] _lensColors = new Color[4];

	private Vector2 _startWorld;
	private Vector2 _targetWorld;
	private Vector2 _targetLocal;
	private Vector2 _controlLocal;
	private Vector2 _impactTangent = Vector2.Right;
	private Creature? _target;
	private float _arcOffset;
	private float _launchDelay;
	private float _flightSeconds;
	private float _elapsed;
	private float _impactStart;
	private bool _arrived;

	private float FlightElapsed => Mathf.Max(0f, _elapsed - _launchDelay);

	private bool TargetStillValid => _target is not { IsAlive: false };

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

			_impactTangent = TangentAt(1f);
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
		DrawComet(progress, flightElapsed, 0f);
		DrawHotTip(progress, flightElapsed);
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

	private void DrawLaunchFlash(float flightElapsed)
	{
		float fade = 1f - Mathf.Clamp(flightElapsed / 0.16f, 0f, 1f);
		if (fade <= 0f)
		{
			return;
		}

		DrawCircle(Vector2.Zero, 12f + 7f * (1f - fade), new Color(BloodWine, 0.22f * fade));
		DrawCircle(Vector2.Zero, 6.5f + 4f * (1f - fade), new Color(BloodCore, 0.50f * fade));
		DrawCircle(Vector2.Zero, 3.2f + 1.2f * (1f - fade), new Color(BloodPale, 0.70f * fade));
	}

	private void DrawComet(float progress, float flightElapsed, float collapse)
	{
		float p = Mathf.Clamp(progress, 0f, 1f);
		float launch = Smooth01(p / 0.20f);
		float bloom = Smooth01((p - 0.05f) / 0.48f);
		float approach = Smooth01((p - 0.60f) / 0.40f);

		// 前段短团蓄势，中段拉长，末段收窄；只是在固定路径上改变体态，不改总时长。
		float headT = PathProgress(p);
		float span = Mathf.Lerp(0.06f, 0.40f, bloom) * Mathf.Lerp(1f, 0.74f, approach);
		if (collapse > 0f)
		{
			span *= 1f - Smooth01(collapse);
		}

		span = Mathf.Min(span, headT);
		float tailT = Mathf.Max(0f, headT - span);
		if (headT - tailT < 0.0025f)
		{
			return;
		}

		float widthScale = Mathf.Lerp(1.18f, 1f, launch) * Mathf.Lerp(1f, 0.80f, approach);
		float alphaScale = 1f;
		if (collapse > 0f)
		{
			widthScale *= Mathf.Lerp(1f, 0.62f, collapse);
			alphaScale = Mathf.Pow(1f - collapse, 1.25f);
		}

		if (alphaScale <= 0.02f)
		{
			return;
		}

		// 最宽处始终在尖鼻稍后；末段前倾通过沿切线的剪切实现，鼻尖仍钉在固定路径上。
		float peak = Mathf.Lerp(0.70f, 0.80f, bloom) - 0.02f * approach;
		float phase = flightElapsed * 5.4f + p * 2.1f;
		float tailLength = PointAt(tailT).DistanceTo(PointAt(headT));
		float leanBase = Mathf.Min(
			(1f + 11f * approach) * (1f + 1.4f * collapse),
			tailLength * 0.38f);

		for (int i = 0; i < Stations; i++)
		{
			float s = i / (float)(Stations - 1);
			float t = Mathf.Lerp(tailT, headT, s);
			Vector2 spine = PointAt(t);
			Vector2 tangent = TangentAt(t);
			Vector2 normal = new(-tangent.Y, tangent.X);

			float body = TeardropProfile(s, peak);
			float halfWidth = Mathf.Max(0.14f, HeadHalfWidth * widthScale * body);

			// 固定正弦相位形成可复现的软碎边和轻微侧摆，不引入随机数。
			float tatter =
				0.62f * Mathf.Sin(s * 43f + phase * 1.4f)
				+ 0.38f * Mathf.Sin(s * 71f - phase * 0.9f + 1.7f);
			float sway = (0.8f + 2.0f * bloom) * Mathf.Sin(Mathf.Pi * s) * Mathf.Sin(s * 4.2f + phase * 1.25f);
			float asym = 0.075f * Smooth01(s / 0.85f) * Mathf.Sin(s * 5.7f - phase * 0.8f + 1.1f);
			float lean = leanBase * (1f - s) * (1f - s);

			for (int lane = 0; lane < Lanes; lane++)
			{
				float u = -1f + 2f * lane / (Lanes - 1);
				float edgeJag = 1f + u * u * tatter * (0.10f + 0.04f * (1f - launch));
				float lateral = sway + u * halfWidth * edgeJag * (1f + u * asym);
				int index = i * Lanes + lane;

				_meshPoints[index] = spine + normal * lateral + tangent * lean;
				Color color = CometColor(s, u, flightElapsed, p, out float alpha);
				_meshColors[index] = new Color(color, alpha * alphaScale);
			}
		}

		// 一次彩色顶点三角形网格提交，避免逐层叠加造成的平涂和接缝。
		RenderingServer.CanvasItemAddTriangleArray(
			GetCanvasItem(),
			MeshIndices,
			_meshPoints,
			_meshColors,
			NoUvs,
			NoBones,
			NoWeights,
			default(Rid),
			-1);
	}

	private static float PathProgress(float progress)
	{
		float p = Mathf.Clamp(progress, 0f, 1f);
		// 轻微缓入只影响观感，终点仍严格到达原贝塞尔路径的 1.0。
		return Mathf.Lerp(p, Smooth01(p), 0.35f);
	}

	/// <summary>尖鼻、最宽处稍后的前部长水滴；尾部按幂次持续收细成深色长须。</summary>
	private static float TeardropProfile(float s, float peak)
	{
		if (s <= 0f || s >= 1f)
		{
			return 0f;
		}

		float body = Mathf.Pow(s / peak, 2.2f);
		if (s <= peak)
		{
			return body;
		}

		float nose = Mathf.Pow(1f - (s - peak) / (1f - peak), 1.15f);
		return body * nose;
	}

	/// <summary>
	/// 横向材质：酒红外缘、暗红体积阴影、流动亮红高光、靠头部收束的白热芯。
	/// 颜色与透明度都写入网格顶点，由三角形插值形成连续但有层次的截面。
	/// </summary>
	private static Color CometColor(float s, float u, float time, float progress, out float alpha)
	{
		float au = Mathf.Abs(u);
		float edge = Smooth01(Mathf.Clamp((1f - au) / 0.24f, 0f, 1f));

		Color color = BloodBright.Lerp(BloodMid, Smooth01(au * 1.45f));
		color = color.Lerp(BloodDark, Smooth01((au - 0.55f) / 0.45f));
		color = color.Lerp(BloodWine, Smooth01((au - 0.84f) / 0.16f));

		// 背光侧的暗槽让横截面有圆柱感。
		float shade = Mathf.Exp(-Mathf.Pow((u + 0.42f) / 0.20f, 2f));
		color = color.Lerp(BloodDark, 0.28f * shade);

		// 亮红高光沿体和随时间横向游走；它是窄带，不是整幅粉色平涂。
		float highlightCenter = 0.30f * Mathf.Sin(s * 5.1f - time * 4.4f + 0.7f) + 0.06f;
		float highlight = Mathf.Exp(-Mathf.Pow((u - highlightCenter) / 0.27f, 2f));
		float highlightPulse = 0.72f + 0.28f * Mathf.Sin(time * 9.3f + s * 7.1f);
		color = color.Lerp(BloodGlow, Mathf.Clamp(highlight * highlightPulse * 0.85f, 0f, 0.85f));
		color = color.Lerp(BloodPale, Mathf.Clamp(highlight * highlightPulse * 0.23f, 0f, 0.23f));

		// 局部热芯只存在于靠前部的中轴附近，越近鼻尖越白，但保留红色外皮。
		float hot = Smooth01((s - 0.52f) / 0.48f) * Mathf.Exp(-Mathf.Pow(u / 0.42f, 2f));
		float hotPulse = 0.70f + 0.30f * Mathf.Sin(time * 14f - s * 8f);
		float hotBlend = Mathf.Clamp(
			hot * hotPulse * (0.45f + 0.40f * Smooth01((progress - 0.10f) / 0.55f)),
			0f,
			0.92f);
		color = color.Lerp(BloodPale, hotBlend);
		color = color.Lerp(BloodWhite, Mathf.Clamp((hotBlend - 0.55f) * 0.90f, 0f, 0.45f));

		// 尾部压暗，保证长须尾比弹头更细更暗。
		float tailDark = Smooth01((0.42f - s) / 0.42f);
		color = color.Lerp(BloodWine, 0.75f * tailDark);

		float pulse = 0.88f + 0.12f * Mathf.Sin(time * 11f + s * 5.3f - u * 1.8f);
		color = new Color(color.R * pulse, color.G * pulse, color.B * pulse, 1f);

		alpha = edge * Mathf.Lerp(0.22f, 1f, Smooth01(s / 0.55f));
		return color;
	}

	private void DrawHotTip(float progress, float flightElapsed)
	{
		float p = Mathf.Clamp(progress, 0f, 1f);
		float headT = PathProgress(p);
		Vector2 head = PointAt(headT);
		Vector2 tangent = TangentAt(headT);
		float pulse = 0.82f + 0.18f * Mathf.Sin(flightElapsed * 31f);
		float strength = Mathf.Lerp(0.45f, 0.95f, Smooth01(p / 0.40f));

		DrawCircle(head - tangent * 0.8f, 5.2f * pulse, new Color(BloodGlow, 0.10f * strength));
		DrawLine(
			head - tangent * 5.2f,
			head + tangent * 1.6f,
			new Color(BloodPale, 0.55f * strength),
			1.25f,
			true);
		DrawCircle(head - tangent * 0.4f, 1.9f * pulse, new Color(BloodWhite, 0.72f * strength));
	}

	private void DrawImpact()
	{
		float t = Mathf.Max(0f, FlightElapsed - _impactStart);
		Vector2 center = _targetLocal;
		Vector2 direction = _impactTangent.LengthSquared() > 0.0001f
			? _impactTangent.Normalized()
			: Vector2.Right;
		Vector2 normal = new(-direction.Y, direction.X);

		// 局部血色雾晕，只包住命中点，不做全屏闪光。
		float haze = 1f - Mathf.Clamp(t / 0.24f, 0f, 1f);
		if (haze > 0f)
		{
			DrawCircle(center, 10f + 18f * (1f - haze), new Color(BloodWine, 0.20f * haze));
			DrawCircle(center, 5f + 10f * (1f - haze), new Color(BloodMid, 0.26f * haze));
		}

		// 原飞行尾迹继续存在约 0.06 秒，并沿路径向命中点塌缩；目标已死亡时立即停止。
		if (t < CollapseSeconds && TargetStillValid)
		{
			DrawComet(1f, FlightElapsed, t / CollapseSeconds);
		}

		DrawBrokenRing(center, t);
		DrawEmbers(center, t);

		// 白热爆芯之下的一层短促红热，先画以免给最后的白芯染色。
		float emberGlow = 1f - Mathf.Clamp((t - 0.04f) / 0.18f, 0f, 1f);
		if (emberGlow > 0f)
		{
			DrawCircle(center, 3.2f + 3.6f * (1f - emberGlow), new Color(BloodCore, 0.18f * emberGlow));
		}

		float flash = 1f - Mathf.Clamp(t / FlashSeconds, 0f, 1f);
		if (flash > 0f)
		{
			DrawHotBurst(center, direction, normal, flash);
		}
	}

	/// <summary>首帧白热爆点：前向拉长的透镜 + 偏向入射方向的非对称锐芒，而不是均匀放射星。</summary>
	private void DrawHotBurst(Vector2 center, Vector2 direction, Vector2 normal, float flash)
	{
		float f = Mathf.Pow(flash, 1.20f);
		float swell = 1f - flash;

		DrawCircle(center, 21f + 5f * swell, new Color(BloodGlow, 0.16f * f));
		DrawCircle(center, 12f + 2f * swell, new Color(BloodCore, 0.34f * f));
		DrawCircle(center, 8f + swell, new Color(BloodPale, 0.62f * f));

		// 沿入射方向的双层透镜：外层血红、内层白热，尖端透明。
		DrawLens(
			center,
			direction,
			normal,
			40f * (0.60f + 0.40f * flash),
			4.6f,
			new Color(BloodCore, 0.55f * f),
			new Color(BloodWine, 0f));
		DrawLens(
			center,
			direction,
			normal,
			28f * (0.60f + 0.40f * flash),
			2.1f,
			new Color(BloodWhite, 0.92f * f),
			new Color(BloodPale, 0f));

		for (int i = 0; i < SpikeAngles.Length; i++)
		{
			float angle = SpikeAngles[i] + 0.06f * Mathf.Sin(i * 2.3f);
			float length = SpikeLengths[i]
				* (0.65f + 0.35f * flash)
				* (0.90f + 0.10f * Mathf.Sin(i * 1.7f));
			Color baseColor = i is 2 or 3
				? BloodWhite
				: (i % 2 == 0 ? BloodPale : BloodCore);
			DrawSpike(
				center,
				Rotate(direction, angle),
				length,
				SpikeWidths[i],
				baseColor,
				BloodWine,
				0.82f * f);
		}

		// 两条更短的反向碎芒破坏对称性，让爆点像撕裂而不是同心圆。
		DrawSpike(center, Rotate(direction, Mathf.Pi - 0.55f), 8f, 1.6f, BloodMid, BloodWine, 0.45f * f);
		DrawSpike(center, Rotate(direction, Mathf.Pi + 0.38f), 6.5f, 1.3f, BloodDark, BloodWine, 0.35f * f);

		// 白芯最后画，尺寸比旧版更大，保证一眼可见。
		DrawCircle(center, 7.2f + 1.4f * flash, new Color(BloodWhite, 0.96f * f));
		DrawCircle(center, 3.4f, new Color(BloodWhite, 0.95f * f));
	}

	private void DrawLens(
		Vector2 center,
		Vector2 direction,
		Vector2 normal,
		float length,
		float halfWidth,
		Color coreColor,
		Color tipColor)
	{
		_lensPoints[0] = center - direction * 3f;
		_lensPoints[1] = center + normal * halfWidth;
		_lensPoints[2] = center + direction * length;
		_lensPoints[3] = center - normal * halfWidth;
		_lensColors[0] = tipColor;
		_lensColors[1] = coreColor;
		_lensColors[2] = tipColor;
		_lensColors[3] = coreColor;
		DrawPolygon(_lensPoints, _lensColors);
	}

	private void DrawSpike(
		Vector2 center,
		Vector2 direction,
		float length,
		float baseWidth,
		Color baseColor,
		Color tipColor,
		float alpha)
	{
		Vector2 side = new(-direction.Y, direction.X);
		Vector2 root = center + direction * 2f;
		_spikePoints[0] = root + side * baseWidth * 0.5f;
		_spikePoints[1] = root - side * baseWidth * 0.5f;
		_spikePoints[2] = root + direction * length;
		_spikeColors[0] = new Color(baseColor, alpha);
		_spikeColors[1] = new Color(baseColor, alpha);
		_spikeColors[2] = new Color(tipColor, 0f);
		DrawPolygon(_spikePoints, _spikeColors);
	}

	/// <summary>红环从命中点迅速扩展，但一开始就是断续窄弧；越往后弧段越短，最终散成余烬。</summary>
	private void DrawBrokenRing(Vector2 center, float t)
	{
		float ringT = Mathf.Clamp((t - 0.025f) / 0.25f, 0f, 1f);
		if (ringT <= 0f || ringT >= 1f)
		{
			return;
		}

		float ease = 1f - Mathf.Pow(1f - ringT, 2.5f);
		float radius = 7f + 47f * ease;
		float baseAlpha = 0.90f * Mathf.Pow(1f - ringT, 1.25f);
		float spread = Smooth01(ringT);

		for (int i = 0; i < RingShards; i++)
		{
			float angle = Mathf.Tau * i / RingShards + 0.21f + ringT * 0.38f;
			float span = Mathf.Tau / RingShards * Mathf.Lerp(0.66f, 0.18f, spread);
			float wobble =
				1f
				+ 0.045f * Mathf.Sin(i * 2.41f + 0.9f)
				+ 0.025f * Mathf.Sin(ringT * 7f + i);
			float width = (3.0f * (1f - ringT) + 0.35f) * (0.72f + 0.28f * Mathf.Sin(i * 1.93f));
			float alpha = baseAlpha * (0.58f + 0.42f * (0.5f + 0.5f * Mathf.Sin(i * 1.17f + 2.1f)));
			Color color = i % 4 == 0
				? BloodGlow
				: (i % 3 == 0 ? BloodCore : BloodMid);

			DrawArc(
				center,
				radius * wobble,
				angle - span * 0.5f,
				angle + span * 0.5f,
				5,
				new Color(color, alpha),
				width,
				true);
		}
	}

	private void DrawEmbers(Vector2 center, float t)
	{
		float emberT = Mathf.Clamp((t - 0.035f) / 0.255f, 0f, 1f);
		if (emberT <= 0f || emberT >= 1f)
		{
			return;
		}

		float ease = 1f - Mathf.Pow(1f - emberT, 2f);
		float fade = Mathf.Pow(1f - emberT, 1.45f);

		for (int i = 0; i < 12; i++)
		{
			float angle = Mathf.Tau * i / 12f + 0.19f + 0.09f * (i % 3);
			Vector2 outward = new(Mathf.Cos(angle), Mathf.Sin(angle));
			float radius = 10f + (17f + 5f * ((i * 5) % 4)) * ease;
			float alpha = fade * (0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(i * 2.1f)));
			float size = 2.4f * (1f - emberT) + 0.35f;
			Color color = i % 4 == 0
				? BloodPale
				: (i % 2 == 0 ? BloodCore : BloodGlow);
			Vector2 position = center + outward * radius;

			DrawLine(
				position - outward * size * 1.8f,
				position + outward * size * 0.6f,
				new Color(color, alpha),
				size,
				true);
		}

		// 较慢的暗酒红余烬，拉出层次而不增加另一圈同心环。
		for (int i = 0; i < 4; i++)
		{
			float angle = Mathf.Tau * (i + 0.45f) / 4f + 0.31f;
			Vector2 outward = new(Mathf.Cos(angle), Mathf.Sin(angle));
			float radius = 9f + (12f + 4f * i) * ease;
			float alpha = fade * 0.45f;
			DrawCircle(center + outward * radius, 1.6f * (1f - emberT) + 0.3f, new Color(BloodWine, alpha));
		}
	}

	private static Vector2 Rotate(Vector2 value, float angle)
	{
		float cos = Mathf.Cos(angle);
		float sin = Mathf.Sin(angle);
		return new Vector2(value.X * cos - value.Y * sin, value.X * sin + value.Y * cos);
	}

	private static float Smooth01(float value)
	{
		float t = Mathf.Clamp(value, 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private static int[] BuildMeshIndices()
	{
		int[] indices = new int[(Stations - 1) * (Lanes - 1) * 6];
		int cursor = 0;
		for (int i = 0; i < Stations - 1; i++)
		{
			for (int lane = 0; lane < Lanes - 1; lane++)
			{
				int a = i * Lanes + lane;
				int b = a + Lanes;
				int c = b + 1;
				int d = a + 1;
				indices[cursor++] = a;
				indices[cursor++] = b;
				indices[cursor++] = d;
				indices[cursor++] = b;
				indices[cursor++] = c;
				indices[cursor++] = d;
			}
		}

		return indices;
	}
}
