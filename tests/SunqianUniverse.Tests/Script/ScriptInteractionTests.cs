using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using Squ.Cards;
using Squ.Patches;
using Squ.Presentation;
using Squ.Powers;
using Squ.Script;
using Squ.Settings;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Script;

public sealed class ScriptInteractionTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("script-interactions");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exclusive_form_replaces_its_partner_before_the_older_regular_script(bool civilFirst)
    {
        var selector = new ScriptedCardSelector().ThenSelectWhere(
            card => civilFirst ? card is GuanYuCivilVer : card is GuanYuMartialVer);
        using (UseCardSelector(selector))
            await Play(await AddToHand<GuanDiForm>());
        AssertAllSelectionsConsumed(selector);

        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards;
        CardModel older = Combat.CreateCard<ServantScriptRecord>(Player);
        CardModel civil = Assert.Single(records.OfType<GuanYuCivilVer>());
        CardModel martial = Assert.Single(records.OfType<GuanYuMartialVer>());
        CardModel first = civilFirst ? civil : martial;
        CardModel second = civilFirst ? martial : civil;
        var selected = new HashSet<CardModel>();
        var order = new ScriptActivationSelectionOrder();
        selected.Add(older); order.RecordResult(selected, older);
        selected.Add(first); order.RecordResult(selected, first);
        Assert.Same(first, order.MakeRoomForScript(selected, second, 2));
        selected.Remove(first); selected.Add(second); order.RecordResult(selected, second);
        Assert.Equal(new[] { older, second }, order.Confirm(selected));
    }

    [Fact]
    public void Confirm_preserves_click_order_after_deselection_reselection_and_hash_slot_reuse()
    {
        CardModel a = ModelDb.Card<ServantScriptRecord>();
        CardModel b = ModelDb.Card<SunqianScriptRecord>();
        CardModel c = ModelDb.Card<HeadsmanScriptRecord>();
        var selected = new HashSet<CardModel>();
        var order = new ScriptActivationSelectionOrder();
        Click(a); Click(b); Click(a); Click(c); Click(a);
        // Deliberately feed an unrelated enumeration order at confirmation.
        Assert.Equal(new[] { b, c, a }, order.Confirm(new[] { a, b, c }));
        void Click(CardModel card)
        {
            if (!selected.Remove(card)) selected.Add(card);
            order.RecordResult(selected, card);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Screen_confirmation_returns_click_order_instead_of_hash_set_order(bool simple)
    {
        MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCardGridSelectionScreen screen = simple
            ? new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NSimpleCardSelectScreen()
            : new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCombatPileCardSelectScreen();
        try
        {
            var prefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                new MegaCrit.Sts2.Core.Localization.LocString(SquCommonL10n.Table, ScriptSystem.SelectionPromptKey), 2);
            CardModel a = ModelDb.Card<ServantScriptRecord>();
            CardModel b = ModelDb.Card<SunqianScriptRecord>();
            var selected = new HashSet<CardModel> { b };
            CardGridSelectionRotation.AfterClick(screen, b, prefs, selected);
            selected.Add(a);
            CardGridSelectionRotation.AfterClick(screen, a, prefs, selected);
            var task = screen.CardsSelected();
            var source = (TaskCompletionSource<IEnumerable<CardModel>>)AccessTools.Field(
                typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCardGridSelectionScreen), "_completionSource").GetValue(screen)!;
            source.SetResult(new[] { a, b });
            Assert.Equal(new[] { b, a }, await task);
        }
        finally { screen.Free(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Activation_effects_mounting_and_bulk_lifts_follow_selection_order(bool reverse)
    {
        await PlayerCmd.SetEnergy(20, Player);
        await ApplyPower<GuanDiFormPower>(Player.Creature, 1);
        var sunqian = await AddToHand<SunqianScript>();
        var headsman = await AddToHand<HeadsmanScript>();
        await ScriptSystem.UnlockOrUpgradeAsync<SunqianScriptRecord>(new BlockingPlayerChoiceContext(), sunqian, 1, activate: false);
        await ScriptSystem.UnlockOrUpgradeAsync<HeadsmanScriptRecord>(new BlockingPlayerChoiceContext(), headsman, 1, activate: false);
        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards;
        var first = records.OfType<SunqianScriptRecord>().Single();
        var second = records.OfType<HeadsmanScriptRecord>().Single();
        CardModel[] selection = reverse ? [second, first] : [first, second];
        Type[] expected = reverse ? [typeof(ScriptHeadsmanPower), typeof(ScriptSunqianPower)]
            : [typeof(ScriptSunqianPower), typeof(ScriptHeadsmanPower)];
        var applied = new List<Type>();
        var removed = new List<Type>();
        void OnApplied(PowerModel power) => applied.Add(power.GetType());
        void OnRemoved(PowerModel power) { if (power is ScriptPowerTemplate) removed.Add(power.GetType()); }
        Player.Creature.PowerApplied += OnApplied;
        Player.Creature.PowerRemoved += OnRemoved;
        try
        {
            var selector = new ScriptedCardSelector().ThenSelect(selection);
            using (UseCardSelector(selector))
                Assert.True(await ScriptSystem.ChooseActiveScriptsAsync(new BlockingPlayerChoiceContext(), Player, false));
            AssertAllSelectionsConsumed(selector);
            Assert.Equal(expected, Player.Creature.Powers.OfType<ScriptPowerTemplate>().Select(power => power.GetType()));
            Assert.Equal(expected, applied.Where(type => typeof(ScriptPowerTemplate).IsAssignableFrom(type)));
            Assert.Equal(reverse, applied.IndexOf(typeof(VigorPower)) < applied.IndexOf(typeof(TempDexPower)));
            await ScriptSystem.InvalidateScriptsAsync(Player.Creature);
            Assert.Equal(expected, removed);
        }
        finally
        {
            Player.Creature.PowerApplied -= OnApplied;
            Player.Creature.PowerRemoved -= OnRemoved;
        }
    }

    [Fact]
    public async Task Record_frame_is_applied_to_previews_and_restored_for_normal_cards()
    {
        var binding = SquSettingsPage.CardFrameBinding;
        var previous = binding.Read();
        var record = Combat.CreateCard<GuanYuMartialVer>(Player);
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            binding.Write(CardFrameStyle.Amethyst);
            var title = node.GetNode<Control>("%TitleLabel");
            var originalTitle = new Rect2(title.Position, title.Size);
            var portrait = node.GetNode<Control>("%Portrait");
            var originalPortrait = new Rect2(portrait.Position, portrait.Size);
            var plaque = node.GetNode<Control>("%TypePlaque");
            var originalPlaqueScale = plaque.Scale;
            var originalPlaqueColor = plaque.SelfModulate;
            var originalHighlight = node.CardHighlight.Visible;
            var originalGlow = node.CardHighlight.SelfModulate;
            var originalMaterial = title.Material;
            node.Model = record;
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            var frame = node.GetNode<TextureRect>("%Frame");
            Assert.Equal(ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
            Assert.Null(frame.Material);
            Assert.Equal(originalPlaqueScale * ScriptRecordCardFrame.ScriptPlaqueScale, plaque.Scale);
            float dividerCenterY = frame.Position.Y + frame.Size.Y * ScriptRecordCardFrame.PortraitDividerFraction;
            Assert.Equal(dividerCenterY, plaque.Position.Y + plaque.Size.Y * 0.5f, 3);
            Assert.Equal(130, node.GetNode<Control>("%DescriptionLabel").Size.Y);
            Assert.Equal(ScriptRecordCardFrame.TitleBandCenterY, title.Position.Y + title.Size.Y * 0.5f);
            Assert.Equal(ScriptRecordCardFrame.PortraitTopY, portrait.Position.Y);
            Assert.Same(ScriptRecordCardInk.Print, title.Material);
            Assert.Equal(0f, plaque.SelfModulate.A);
            Assert.False(node.CardHighlight.Visible);
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            Assert.Equal(dividerCenterY, plaque.Position.Y + plaque.Size.Y * 0.5f, 3);
            Assert.Equal(ScriptRecordCardFrame.TitleBandCenterY, title.Position.Y + title.Size.Y * 0.5f);
            Assert.False(node.GetNode<TextureRect>("%TitleBanner").Visible);
            Assert.False(node.GetNode<TextureRect>("%PortraitBorder").Visible);
            var inlay = Assert.IsType<NCardInlay>(NCardInlay.Find(node));
            inlay.SetScriptFoil(frame, ScriptRecordCardInk.Foil(true));
            var overlay = inlay.GetNode<TextureRect>("ScriptFoil");
            Assert.True(overlay.IsVisibleInTree());
            node.Model = await AddToHand<SunqianScript>();
            Assert.False(overlay.IsVisibleInTree());
            Assert.NotEqual(ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
            Assert.Equal(originalPlaqueScale, plaque.Scale);
            Assert.Equal(0f, plaque.SelfModulate.A);
            Assert.Equal(originalHighlight, node.CardHighlight.Visible);
            Assert.Same(originalMaterial, title.Material);
            Assert.Equal(originalTitle, new Rect2(title.Position, title.Size));
            var sourcePortrait = new Rect2(portrait.Position, portrait.Size);
            Assert.Equal(0f, frame.SelfModulate.A);
            Assert.True(node.GetNode<TextureRect>("%TitleBanner").Visible);
            Assert.True(node.GetNode<TextureRect>("%PortraitBorder").Visible);

            node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            var handGlow = node.CardHighlight.SelfModulate;
            Assert.InRange(handGlow.A, originalGlow.A * .97f, originalGlow.A);
            Assert.InRange(handGlow.G, originalGlow.G * .6f, originalGlow.G * .9f);
            node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            Assert.Equal(handGlow, node.CardHighlight.SelfModulate);
            node.Model = record;
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            Assert.Equal(originalGlow, node.CardHighlight.SelfModulate);
            Assert.Equal(1f, frame.SelfModulate.A);
            Assert.Equal(ScriptRecordCardFrame.PortraitTopY, portrait.Position.Y);
            Assert.Same(ScriptRecordCardInk.Print, title.Material);

            node.Model = Combat.CreateCard<GruntScript>(Player);
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            Assert.Equal(sourcePortrait, new Rect2(portrait.Position, portrait.Size));

            node.Model = Combat.CreateCard<StrikeIronclad>(Player);
            node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            Assert.Equal(originalPortrait, new Rect2(portrait.Position, portrait.Size));
            Assert.Equal(originalPlaqueColor, plaque.SelfModulate);
            Assert.Equal(1f, frame.SelfModulate.A);
            Assert.Equal(1f, node.GetNode<Control>("%TitleBanner").SelfModulate.A);
            Assert.Equal(1f, node.GetNode<Control>("%PortraitBorder").SelfModulate.A);
            Assert.Same(originalMaterial, title.Material);
        }
        finally
        {
            binding.Write(previous);
            node.QueueFree();
        }
        string? previewPath = System.Environment.GetEnvironmentVariable("SUNQIAN_SCRIPT_FRAME_PREVIEW");
        if (!string.IsNullOrEmpty(previewPath) && DisplayServer.GetName() != "headless")
            await CaptureFramePreview(previewPath);
    }

    private async Task CaptureFramePreview(string path)
    {
        var layer = new CanvasLayer { Layer = 100 };
        NGame.Instance!.AddChild(layer);
        try
        {
            var background = new ColorRect { Color = new Color("182329"), Size = new Vector2(1920, 1080), MouseFilter = Control.MouseFilterEnum.Ignore };
            layer.AddChild(background);
            var source = await AddToHand<HeadsmanScript>();
            await Play(source, EnemyAt(0));
            var active = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<HeadsmanScriptRecord>().Single();
            CardModel[] models = [source.CreateScriptRecordPreview(), active, source];
            for (int index = 0; index < models.Length; index++)
            {
                var preview = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
                layer.AddChild(preview);
                preview.Model = models[index];
                preview.Position = new Vector2(350 + index * 600, 530);
                preview.Scale = new Vector2(1.5f, 1.5f);
                preview.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                var inlay = NCardInlay.Find(preview)!;
                // The test runner disables gameplay animation. Sample the moving
                // material and a mid-sweep normal card for the opt-in screenshot.
                if (models[index] == active)
                    inlay.GetNode<TextureRect>("ScriptFoil").Material = ScriptRecordCardInk.Foil(true);
                if (index == 2)
                {
                    var foil = new NCardFoil();
                    inlay.AddChild(foil);
                    foil.Bind(source, PileType.Hand, CardMotif.For(source), new HandLight(HandSignal.Normal, 0));
                    foil.Focus(true);
                    foil.Show();
                    ((ShaderMaterial)foil.Material).SetShaderParameter("sweep", .48f);
                }
            }
            await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            NGame.Instance.GetViewport().GetTexture().GetImage().SavePng(path);
        }
        finally { layer.QueueFree(); }
    }
}
