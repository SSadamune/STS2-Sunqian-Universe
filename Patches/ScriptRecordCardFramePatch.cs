using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;
using Squ.Presentation;

#nullable enable

namespace Squ.Patches;

/// <summary>All script records share a deckle-edged kraft sheet, including hover previews.</summary>
internal static class ScriptRecordCardFrame
{
    private const string TextureName = "images/ui/script_record_frame.png";
    internal const string TexturePath = "res://" + SquMod.ModId + "/" + TextureName;
    internal const float TitleBandCenterY = -161f;
    internal const float TitleLabelHeight = 40f;
    internal const float ScriptPlaqueScale = 1f;
    internal const float PortraitDividerFraction = 237f / 422f;
    // Keep the upper edge of the original illustration (hats and eyes) in view.
    internal const float PortraitTopY = -140f;
    private sealed class Layout
    {
        public bool Applied;
        public bool HighlightVisible;
        public Color PlaqueColor;
        public Material? TitleInk, CaptionInk, DescriptionInk;
        public Rect2 DescriptionRect;
        public Rect2 TitleRect;
        public Rect2 PortraitRect;
        public Vector2 PlaquePosition;
        public Vector2 PlaqueScale;
        public Vector2 PlaquePivot;
        public Texture2D? ShadowTexture;
    }
    private static readonly ConditionalWeakTable<NCard, Layout> Layouts = new();
    private static Texture2D? _texture;

    internal static void Apply(NCard card)
    {
        // Ordinary cards only need this pass when a pooled node still has paper layout.
        if (card.Model is not ScriptRecordCardTemplate &&
            (!Layouts.TryGetValue(card, out var previous) || !previous.Applied))
            return;

        var frame = card.GetNode<TextureRect>("%Frame");
        var banner = card.GetNode<TextureRect>("%TitleBanner");
        var border = card.GetNode<TextureRect>("%PortraitBorder");
        var description = card.GetNode<Control>("%DescriptionLabel");
        var shadow = card.GetNode<TextureRect>("CardContainer/Shadow");
        var title = card.GetNode<Control>("%TitleLabel");
        var portrait = card.GetNode<Control>("%Portrait");
        var caption = card.GetNode<Control>("%TypeLabel");
        var plaque = card.GetNode<Control>("%TypePlaque");
        var layout = Layouts.GetValue(card, _ => new Layout());
        if (card.Model is not ScriptRecordCardTemplate)
        {
            // NCard nodes can be reused; vanilla restores the texture/material.
            if (layout.Applied)
            {
                ScriptRecordCardHighlight.SetGlow(frame, false);
                banner.Visible = card.Model?.Rarity != CardRarity.Ancient;
                border.Visible = card.Model?.Rarity != CardRarity.Ancient;
                description.Position = layout.DescriptionRect.Position;
                description.Size = layout.DescriptionRect.Size;
                shadow.Texture = layout.ShadowTexture;
                title.Position = layout.TitleRect.Position;
                title.Size = layout.TitleRect.Size;
                portrait.Position = layout.PortraitRect.Position;
                portrait.Size = layout.PortraitRect.Size;
                plaque.Position = new Vector2(plaque.Position.X, layout.PlaquePosition.Y);
                plaque.Scale = layout.PlaqueScale;
                plaque.PivotOffset = layout.PlaquePivot;
                plaque.SelfModulate = layout.PlaqueColor;
                card.CardHighlight.Visible = layout.HighlightVisible;
                title.Material = layout.TitleInk;
                description.Material = layout.DescriptionInk;
                caption.Material = layout.CaptionInk;
                layout.Applied = false;
            }
            return;
        }
        if (!layout.Applied)
        {
            // Restore the portrait's scale and position before saving the paper layout.
            NCardInlay.Find(card)?.Clear();
            layout.DescriptionRect = new Rect2(description.Position, description.Size);
            layout.ShadowTexture = shadow.Texture;
            layout.TitleRect = new Rect2(title.Position, title.Size);
            layout.PortraitRect = new Rect2(portrait.Position, portrait.Size);
            layout.PlaquePosition = plaque.Position;
            layout.PlaqueScale = plaque.Scale;
            layout.PlaquePivot = plaque.PivotOffset;
            layout.HighlightVisible = card.CardHighlight.Visible;
            layout.PlaqueColor = plaque.SelfModulate;
            layout.TitleInk = title.Material;
            layout.DescriptionInk = description.Material;
            layout.CaptionInk = caption.Material;
            layout.Applied = true;
        }
        _texture ??= ModStorage.For(SquMod.ModId).Load<Texture2D>(TextureName);
        frame.Texture = _texture;
        ScriptRecordCardHighlight.Refresh(card);
        card.CardHighlight.Visible = false;
        plaque.SelfModulate = Colors.Transparent;
        title.Material = description.Material = ScriptRecordCardInk.Print;
        caption.Material = ScriptRecordCardInk.Caption;
        shadow.Texture = _texture;
        // Use moderate title padding and give the freed space back to the art.
        title.Position = new Vector2(layout.TitleRect.Position.X, TitleBandCenterY - TitleLabelHeight * 0.5f);
        title.Size = new Vector2(layout.TitleRect.Size.X, TitleLabelHeight);
        float dividerCenterY = frame.Position.Y + frame.Size.Y * PortraitDividerFraction;
        portrait.Position = new Vector2(layout.PortraitRect.Position.X, PortraitTopY);
        plaque.Position = new Vector2(plaque.Position.X, dividerCenterY - plaque.Size.Y * 0.5f);
        plaque.PivotOffset = plaque.Size * 0.5f;
        plaque.Scale = layout.PlaqueScale * ScriptPlaqueScale;
        // Keep long rules inside the narrower bound manuscript panel.
        description.Position = new Vector2(-112, 42);
        description.Size = new Vector2(224, 130);
        banner.Visible = false;
        border.Visible = false;
    }
}

[HarmonyPatch(typeof(NCard), "UpdatePortrait")]
internal static class ScriptRecordCardPortraitFramePatch
{
    [HarmonyPostfix]
    [HarmonyPriority(Priority.First)]
    private static void Postfix(NCard __instance) => ScriptRecordCardFrame.Apply(__instance);
}

// Reload assigns the pool's frame shader after UpdatePortrait; clear it again so
// the paper retains its own color and activation foil.
[HarmonyPatch(typeof(NCard), "Reload")]
internal static class ScriptRecordCardReloadFramePatch
{
    [HarmonyPostfix]
    private static void Postfix(NCard __instance)
    {
        if (__instance.IsNodeReady() && __instance.Model is not null)
            ScriptRecordCardFrame.Apply(__instance);
    }
}


// Vanilla resizes this plaque after its translated label is laid out.
[HarmonyPatch(typeof(NCard), "UpdateTypePlaqueSizeAndPosition")]
internal static class ScriptRecordCardPlaqueLayoutPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCard __instance)
    {
        if (__instance.Model is ScriptRecordCardTemplate)
            ScriptRecordCardFrame.Apply(__instance);
    }
}
