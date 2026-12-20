#nullable enable
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using Squ.Cards;
using Squ.Patches;
using Squ.Settings;
using STS2RitsuLib.Data;

namespace Squ.Presentation;

/// <summary>Keep the armour under the text and the foil above it. Neither receives input.</summary>
internal partial class NCardInlay : Node2D
{
	private const string LayerName = "SquInlay";
	private const string Group = "SquCardInlays";
	private static CardFrameStyle? _style;
	internal static CardFrameStyle Style => _style ??=
		ModDataStore.For(SquMod.ModId).Get<SquSettings>(SquSettings.DataKey).SelectedFrame();

	private bool _highlighted;
	private Color? _originalHighlight;
	private NArmourFrame? _frame;
	private NCardFoil? _foil;
	private TextureRect? _scriptFoil;
	private NCard _owner = null!;

	internal static void SetStyle(CardFrameStyle value)
	{
		if (_style == value) return;
		_style = value;
		if (NGame.Instance?.IsInsideTree() == true)
			RefreshFoils(NGame.Instance.GetTree(), restyle: true);
	}

	internal static void RefreshFoils(SceneTree tree, bool restyle = false)
	{
		foreach (var node in tree.GetNodesInGroup(Group))
		{
			if (node is not NCardInlay { Visible: true } layer) continue;
			Refresh(layer._owner);
			// Layout changes refit the labels automatically. Reapply the native title colors.
			if (restyle && layer._owner.Model is not (null or ScriptRecordCardTemplate))
				layer._owner.Call(NCard.MethodName.UpdateTitleLabel);
		}
	}

	internal static NCardFoil? Foil(NCard? card) =>
		card != null && card.Model is not ScriptRecordCardTemplate && CardMotif.Owns(card.Model) && card.Visibility == ModelVisibility.Visible
			? Find(card)?._foil : null;

	internal void Clear()
	{
		SetHandGlow(false);
		_highlighted = false;
		_foil?.Reset();
		_scriptFoil?.Hide();
		_frame?.Clear();
		Hide();
	}

	// Draw after the complete face, without replacing the portrait's own material.
	internal void SetScriptFoil(TextureRect frame, ShaderMaterial? material)
	{
		if (material == null)
		{
			_scriptFoil?.Hide();
			return;
		}
		if (_scriptFoil == null)
		{
			_scriptFoil = new TextureRect
			{
				Name = "ScriptFoil",
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				MouseFilter = Control.MouseFilterEnum.Ignore,
			};
			AddChild(_scriptFoil);
		}
		_scriptFoil.Texture = frame.Texture;
		_scriptFoil.Position = frame.Position;
		_scriptFoil.Size = frame.Size;
		_scriptFoil.Material = material;
		_scriptFoil.Show();
	}

	private void SetHandGlow(bool inHand)
	{
		// Leave Modulate intact: the holder uses it to signal playable, gold and red.
		if (inHand && _originalHighlight == null)
		{
			Color color = _owner.CardHighlight.SelfModulate;
			_originalHighlight = color;
			// The additive shader uses alpha as distance (normal width .075).
			// Trim a little of that distance and dim the light through RGB.
			_owner.CardHighlight.SelfModulate = color * new Color(.8f, .8f, .8f, .986f);
		}
		else if (!inHand && _originalHighlight is Color original)
		{
			_owner.CardHighlight.SelfModulate = original;
			_originalHighlight = null;
		}
	}

	internal static NCardInlay? Find(NCard card) =>
		card.IsNodeReady() ? card.Body.GetNodeOrNull<NCardInlay>(LayerName) : null;

	internal void RefreshCostColor() => _frame?.RefreshCostColor();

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
		layer._scriptFoil?.Hide();
		if (Style != CardFrameStyle.Default && NArmourFrame.FrameRarity(model) is { } rarity)
			(layer._frame ??= new NArmourFrame()).Bind(card, model.Type, rarity, Style);
		else
			layer._frame?.Clear();
		layer.Show();
		if (layer._foil == null && StagePlayback.Effects)
		{
			layer._foil = new NCardFoil();
			layer.AddChild(layer._foil);
		}
		layer.SetHandGlow(layer._frame?.Visible == true && card.DisplayingPile == PileType.Hand);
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
			// Grid clicks can bypass the small HighlightCard/UnhighlightCard
			// wrappers' patches. The native animation still receives both changes.
			if (card.Model is ScriptRecordCardTemplate)
				ScriptRecordCardHighlight.Refresh(card);
			else if (card.DisplayingPile == PileType.Hand && CardMotif.Owns(card.Model) && Find(card) is { Visible: true } inlay)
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

[HarmonyPatch(typeof(NCard), "UpdateEnergyCostColor")]
internal static class InkCostColorPatch
{
	[HarmonyPostfix]
	private static void Postfix(NCard __instance)
	{
		if (CardMotif.Owns(__instance.Model) && NCardInlay.Style == CardFrameStyle.Ink)
			NCardInlay.Find(__instance)?.RefreshCostColor();
	}
}

[HarmonyPatch(typeof(NCard), "UpdateTitleLabel")]
internal static class ArmourTitlePatch
{
	[HarmonyPostfix]
	private static void Postfix(NCard __instance)
	{
		if (__instance.Visibility != ModelVisibility.Visible ||
			__instance.Model is not { } model ||
			!CardMotif.Owns(model) || NCardInlay.Style == CardFrameStyle.Default ||
			NArmourFrame.FrameRarity(model) == null) return;
		var title = __instance.GetNode<Control>("%TitleLabel");
		bool prisoner = NArmourFrame.IsPrisoner(model);
		if (NCardInlay.Style == CardFrameStyle.Ink)
		{
			bool upgraded = model.CurrentUpgradeLevel > 0;
			var color = model.Rarity == CardRarity.Ancient
				? (upgraded ? "a4ffce" : "ffe1a3")
				: (upgraded ? "176346" : prisoner ? "43101b" : "281934");
			title.AddThemeColorOverride("font_color", new Color(color));
			title.AddThemeColorOverride("font_outline_color", Colors.Transparent);
			return;
		}
		if (model.CurrentUpgradeLevel > 0) return;
		title.AddThemeColorOverride("font_color", new Color(prisoner ? "fff5ed" : "faf6ff"));
		title.AddThemeColorOverride("font_outline_color", new Color(prisoner ? "300811" : "180d2b"));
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
