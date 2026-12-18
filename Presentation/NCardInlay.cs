#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using Squ.Cards;

namespace Squ.Presentation;

/// <summary>One retained drawing per pooled card. The art, rarity ribbon, text and input stay vanilla.</summary>
internal partial class NCardInlay : Node2D
{
	private const string LayerName = "SquInlay";
	private const string Group = "SquCardInlays";
	private static readonly Color Bronze = new("d5ac73");
	private bool _border, _highlighted;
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
		_highlighted = false;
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
		bool border = model is not ScriptRecordCardTemplate && model.Rarity != CardRarity.Ancient;
		layer.Show();
		if (layer._foil == null && StagePlayback.Effects)
		{
			layer._foil = new NCardFoil { ShowBehindParent = true };
			layer.AddChild(layer._foil);
		}
		if (card.DisplayingPile != PileType.Hand) layer._highlighted = false;
		layer._foil?.Bind(model, card.DisplayingPile, CardMotif.For(model), active, layer.Light());
		if (border == layer._border) return;
		layer._border = border;
		layer.QueueRedraw();
	}

	private HandLight Light()
	{
		if (_owner.DisplayingPile != PileType.Hand || _owner.Model == null) return default;
		var color = _owner.CardHighlight.Modulate;
		return HandLight.Read(_owner.Model, _highlighted,
			color.IsEqualApprox(NCardHighlight.gold), color.IsEqualApprox(NCardHighlight.red));
	}

	internal void UpdateLight() => _foil?.SetLight(Light());

	internal static void Highlight(NCardHighlight highlight, bool shown)
	{
		// AnimHide tweens a shader uniform over half a second. Capture the
		// destination now instead of trying to infer it from a mid-fade frame.
		for (Node? node = highlight.GetParent(); node != null; node = node.GetParent())
		{
			if (node is not NCard card) continue;
			if (card.DisplayingPile == PileType.Hand && Find(card) is { Visible: true } inlay)
				inlay._highlighted = shown;
			break;
		}
	}

	public override void _Draw()
	{
		if (!_border) return;
		// Only ornament the bevel. State changes are confined to the portrait.
		Vector2[] edge = [new(139, -128), new(139, 155), new(133, 161), new(133, 186),
			new(125, 194), new(0, 194)];
		Vector2[] corner = [new(139, 165), new(139, 191), new(130, 200), new(96, 200),
			new(96, 190), new(115, 190), new(115, 194)];
		for (int side = -1; side <= 1; side += 2)
		{
			DrawSetTransform(Vector2.Zero, 0, new(side, 1));
			DrawPolyline(edge, new(Bronze, .58f), 1.5f, true);
			DrawPolyline(corner, new(Bronze, .9f), 1.7f, true);
			DrawLine(new(81, 199), new(36, 199), new(Bronze, .55f), 1.3f, true);
		}
		DrawSetTransform(Vector2.Zero);
	}
}

[HarmonyPatch(typeof(NCardHighlight), nameof(NCardHighlight.AnimShow))]
internal static class HandShowPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCardHighlight __instance) => NCardInlay.Highlight(__instance, true);
}

[HarmonyPatch(typeof(NCardHighlight), nameof(NCardHighlight.AnimHide))]
internal static class HandHidePatch
{
	[HarmonyPostfix]
	private static void Postfix(NCardHighlight __instance) => NCardInlay.Highlight(__instance, false);
}

[HarmonyPatch(typeof(NHandCardHolder), nameof(NHandCardHolder.UpdateCard))]
internal static class CardLightPatch
{
	[HarmonyPostfix]
	private static void Postfix(NHandCardHolder __instance)
	{
		if (__instance.CardNode is { } card && CardMotif.Owns(card.Model))
			NCardInlay.Find(card)?.UpdateLight();
	}
}

// UpdatePortrait runs both in Reload and when the card's preview changes. A null
// model (including the pool reset) can't draw or reveal an earlier card's decoration.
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
