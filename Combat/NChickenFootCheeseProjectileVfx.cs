using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;

#nullable enable

namespace Squ.Combat;

/// <summary>
/// 血红色弧线弹道：从施放者飞向单个目标中心，带拖尾、头部辉光和命中扩散。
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

	private const int TrailSegments = 14;
	private const float TrailSpan = 0.45f;

	private static readonly Color BloodCore = new("ff3347");
	private static readonly Color BloodMid = new("c8102e");
	private static readonly Color BloodDark = new("5c0714");
	private static readonly Color BloodGlow = new("ff7180");
	private static readonly Color BloodPale = new("ffd7db");
	private static readonly Color Shadow = new(0f, 0f, 0f, 0.6f);

	private Vector2 _startWorld;
	private Vector2 _targetWorld;
	private Vector2 _targetLocal;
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
		DrawTrail(progress, flightElapsed);
		DrawHead(progress);
	}

	private Vector2 PointAt(float t)
	{
		Vector2 control = _targetLocal * 0.5f + Vector2.Up * _arcOffset;
		float inverse = 1f - t;
		return 2f * inverse * t * control + t * t * _targetLocal;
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

	private void DrawTrail(float progress, float flightElapsed)
	{
		float tailStart = Mathf.Max(0f, progress - TrailSpan);
		Vector2 previous = PointAt(tailStart);
		for (int i = 1; i <= TrailSegments; i++)
		{
			float weight = i / (float)TrailSegments;
			float t = Mathf.Lerp(tailStart, progress, weight);
			Vector2 point = PointAt(t);

			DrawLine(
				previous + new Vector2(2.5f, 3.5f),
				point + new Vector2(2.5f, 3.5f),
				new Color(Shadow, (0.18f + 0.42f * weight) * Shadow.A),
				1.8f + 7.7f * weight,
				true);
			DrawLine(
				previous,
				point,
				new Color(BloodDark, 0.35f + 0.6f * weight),
				1.5f + 6.3f * weight,
				true);
			DrawLine(
				previous,
				point,
				new Color(BloodMid, 0.3f + 0.7f * weight),
				1.0f + 4.6f * weight,
				true);
			DrawLine(
				previous,
				point,
				new Color(BloodCore, 0.2f + 0.8f * weight),
				0.6f + 2.4f * weight,
				true);

			previous = point;
		}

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

	private void DrawHead(float progress)
	{
		Vector2 head = PointAt(progress);
		DrawCircle(head, 15f, new Color(BloodGlow, 0.14f));
		DrawCircle(head, 9.5f, new Color(BloodMid, 0.42f));
		DrawCircle(head, 5.8f, BloodCore);
		DrawCircle(head, 2.6f, BloodPale);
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
