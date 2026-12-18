#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using Squ.Cards;
using Squ.Patches;

namespace Squ.Presentation;

/// <summary>Keep the armour under the text and the foil above it. Neither receives input.</summary>
internal partial class NCardInlay : Node2D
{
	private const string LayerName = "SquInlay";
	private const string Group = "SquCardInlays";
	private bool _highlighted;
	private NArmourFrame? _frame;
	private NCardFoil? _foil;
	private NCard _owner = null!;

	internal static void RefreshFoils(SceneTree tree)
	{
		foreach (var node in tree.GetNodesInGroup(Group))
			if (node is NCardInlay { Visible: true } layer) Refresh(layer._owner);
	}

	internal static NCardFoil? Foil(NCard? card) =>
		card != null && card.Model is not ScriptRecordCardTemplate && CardMotif.Owns(card.Model) && card.Visibility == ModelVisibility.Visible
			? Find(card)?._foil : null;

	internal void Clear()
	{
		_highlighted = false;
		_foil?.Reset();
		_frame?.Clear();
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
		if (model is ScriptRecordCardTemplate)
		{
			layer.Clear();
			layer.Show();
			ScriptRecordCardHighlight.Refresh(card);
			return;
		}
		bool border = model.Rarity != CardRarity.Ancient;
		if (border)
			(layer._frame ??= new NArmourFrame()).Bind(card, model);
		else
			layer._frame?.Clear();
		layer.Show();
		if (layer._foil == null && StagePlayback.Effects)
		{
			layer._foil = new NCardFoil { ShowBehindParent = true };
			layer.AddChild(layer._foil);
		}
		if (card.DisplayingPile != PileType.Hand) layer._highlighted = false;
		layer._foil?.Bind(model, card.DisplayingPile, CardMotif.For(model), layer.Light());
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
			if (card.DisplayingPile == PileType.Hand && CardMotif.Owns(card.Model) && Find(card) is { Visible: true } inlay)
				inlay._highlighted = shown;
			break;
		}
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

[HarmonyPatch(typeof(NCard), "UpdateTitleLabel")]
internal static class ArmourTitlePatch
{
	[HarmonyPostfix]
	private static void Postfix(NCard __instance)
	{
		if (__instance.Visibility != ModelVisibility.Visible ||
			__instance.Model is not { Rarity: not CardRarity.Ancient, CurrentUpgradeLevel: 0 } model ||
			model is ScriptRecordCardTemplate ||
			!CardMotif.Owns(model)) return;
		var title = __instance.GetNode<Control>("%TitleLabel");
		if (model.Rarity == CardRarity.Uncommon)
			title.AddThemeColorOverride("font_color", new Color("e9d6ff"));
		title.AddThemeColorOverride("font_outline_color",
			new Color(model.Rarity == CardRarity.Rare ? "542613" : "241228"));
	}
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
