#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;

namespace Squ.Presentation;

/// <summary>One retained drawing per pooled card. The art, rarity ribbon, text and input stay vanilla.</summary>
internal partial class NCardInlay : Node2D
{
	private const string LayerName = "SquInlay";
	private const string Group = "SquCardInlays";
	private static readonly Color Bronze = new("d5ac73");
	private static readonly Color Ink = new("21162d");
	private readonly record struct Style(Motif Mark, bool Upgraded, bool Record, bool Active, bool Ancient);
	private Style? _style;
	private NCardFoil? _foil;
	private NCard _owner = null!;

	internal static void RefreshFoils(SceneTree tree)
	{
		foreach (var node in tree.GetNodesInGroup(Group))
			if (node is NCardInlay { Visible: true } layer) Refresh(layer._owner);
	}

	internal static NCardFoil? Foil(NCard? card) =>
		card != null && CardMotif.Owns(card.Model) && card.Visibility == ModelVisibility.Visible
			? Find(card)?._foil : null;

	internal void Clear()
	{
		_foil?.Reset();
		Hide();
	}

	internal static NCardInlay? Find(NCard card) =>
		card.IsNodeReady() ? card.Body.GetNodeOrNull<NCardInlay>(LayerName) : null;

	internal static void Refresh(NCard card)
	{
		if (!card.IsNodeReady()) return;
		var layer = Find(card);
		var model = card.Model;
		if (model == null || !CardMotif.Owns(model) || card.Visibility != ModelVisibility.Visible)
		{
			layer?.Clear();
			return;
		}

		if (layer == null)
		{
			layer = new NCardInlay { Name = LayerName, _owner = card };
			layer.AddToGroup(Group);
			card.Body.AddChild(layer);
		}
		bool active = model is ScriptRecordCardTemplate { IsMutable: true, ShouldGlowGold: true };
		var style = new Style(CardMotif.For(model), model.IsUpgraded, model is ScriptRecordCardTemplate,
			active, model.Rarity == CardRarity.Ancient);
		layer.Show();
		if (layer._foil == null && StagePlayback.Effects)
		{
			layer._foil = new NCardFoil { ShowBehindParent = true };
			layer.AddChild(layer._foil);
		}
		layer._foil?.Bind(model, card.DisplayingPile, style.Mark, active);
		if (style == layer._style) return;
		layer._style = style;
		layer.QueueRedraw();
	}

	public override void _Draw()
	{
		if (_style is not { } style) return;
		// Use arrays here. Direct collection expressions for Godot spans can emit
		// .NET 10 InlineArray types unavailable on the game runtime.
		void Line(Vector2[] points, Color ink, float width, bool smooth) => DrawPolyline(points, ink, width, smooth);
		void Fill(Vector2[] points, Color ink) => DrawColoredPolygon(points, ink);
		var tint = style.Mark.Tint();
		Color metal = style.Upgraded || style.Active ? new("ffe790") : Bronze;

		if (!style.Ancient && !style.Record)
		{
			// Mirror the meander along the narrow bevel, clear of the description panel.
			for (int side = -1; side <= 1; side += 2)
			{
				DrawSetTransform(Vector2.Zero, 0, new(side, 1));
				Line([new(139, -128), new(139, 155), new(133, 161), new(133, 186),
					new(125, 194), new(20, 194)], new(metal, 0.64f), 1.5f, true);
				Line([new(139, 165), new(139, 191), new(130, 200), new(96, 200),
					new(96, 190), new(115, 190), new(115, 194)], metal, 1.7f, true);
				DrawLine(new(81, 199), new(36, 199), new(metal, 0.55f), 1.3f, true);
				Fill([new(11, 195), new(26, 191), new(21, 195), new(26, 199)], metal);
				DrawSetTransform(Vector2.Zero);
			}
			Fill([new(-12, 195), new(0, 187), new(12, 195), new(0, 203)], Ink);
			Line([new(-12, 195), new(0, 187), new(12, 195), new(0, 203), new(-12, 195)], metal, 1.6f, true);
			Fill([new(-6, 195), new(0, 191), new(6, 195), new(0, 199)], tint);
		}

		DrawSetTransform(new(style.Record ? 96 : 101, style.Record ? -119 : -134));
		if (style.Active)
		{
			DrawCircle(Vector2.Zero, 24, new(tint, 0.25f));
			DrawArc(Vector2.Zero, 23, 0, Mathf.Tau, 36, tint, 2f, true);
		}
		Vector2[] pennant = [new(-16, -16), new(16, -16), new(16, 10), new(0, 20), new(-16, 10), new(-16, -16)];
		DrawPolyline(pennant, new(Ink, 0.8f), 5f, true);
		DrawColoredPolygon(pennant[..^1], Ink.Lerp(tint, style.Active ? 0.34f : 0.11f));
		DrawPolyline(pennant, metal, 1.8f, true);
		DrawLine(new(-11, -13), new(11, -13), new(metal, 0.65f), 1f);
		this.DrawGlyph(style.Mark, style.Active ? Colors.White : tint);
		if (style.Upgraded) DrawCircle(new(0, 15), 2f, metal);
	}
}

// UpdatePortrait runs both in Reload and when the card's preview changes. A null
// model (including the pool reset) can't draw or reveal an earlier card's seal.
[HarmonyPatch(typeof(NCard), "UpdatePortrait")]
internal static class CardInlayPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCard __instance) => NCardInlay.Refresh(__instance);
}

[HarmonyPatch]
internal static class CardInlayPoolPatch
{
	[HarmonyTargetMethods]
	private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
	{
		yield return AccessTools.Method(typeof(NCard), nameof(NCard.OnFreedToPool));
		yield return AccessTools.Method(typeof(NCard), nameof(NCard.OnReturnedFromPool));
	}

	[HarmonyPostfix]
	private static void Postfix(NCard __instance) => NCardInlay.Find(__instance)?.Clear();
}
