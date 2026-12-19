using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StrikeIronclad = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;
using Squ.Presentation;
using TestTheSpire;
using Xunit;

namespace Squ.Tests;

public sealed class CardFrameTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("card-frames");

    [Fact]
    public async Task Four_rarities_switch_on_the_same_card_and_restore_the_original_layout()
    {
        var scene = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn");
        var node = scene.Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        CardModel[] models = [Combat.CreateCard<StrikeLongtao>(Player), Combat.CreateCard<StarryNightStrike>(Player),
            Combat.CreateCard<Phasing>(Player), Combat.CreateCard<Metamorphosis>(Player)];
        try
        {
            var frame = node.GetNode<TextureRect>("%Frame");
            var plaque = node.GetNode<Control>("%TypePlaque");
            var portrait = node.GetNode<Control>("%Portrait");
            var shadow = node.GetNode<TextureRect>("CardContainer/Shadow");
            var icon = node.GetNode<TextureRect>("%EnergyIcon");
            var scale = portrait.Scale;
            var origin = portrait.Position;
            var original = shadow.Texture;
            var textures = new HashSet<Texture2D>();
            void Display(CardModel model)
            {
                node.Model = model;
                node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            }

            foreach (var model in models)
            {
                Display(model);
                Assert.True(textures.Add(shadow.Texture));
                Assert.Equal(0, frame.SelfModulate.A);
                Assert.Equal(0, plaque.SelfModulate.A);
                Assert.Equal(scale * 1.08f, portrait.Scale);
                Assert.NotSame(model.EnergyIcon, icon.Texture);
            }
            var overlay = Assert.Single(frame.GetChildren().OfType<NArmourFrame>());
            var shield = Assert.IsType<ImageTexture>(overlay.TypeIcon);
            var gold = overlay.TypeIconColor;
            var rareFrame = shadow.Texture;
            Display(Combat.CreateCard<Blitzkrieg>(Player));
            Assert.Same(rareFrame, shadow.Texture);
            Assert.Equal(gold, overlay.TypeIconColor);
            var sword = Assert.IsType<ImageTexture>(overlay.TypeIcon);
            Assert.NotSame(shield, sword);
            Display(models[0]);
            Assert.Same(sword, overlay.TypeIcon);
            var purple = overlay.TypeIconColor;
            Display(models[1]);
            Assert.Same(sword, overlay.TypeIcon);
            var silver = overlay.TypeIconColor;
            Display(models[2]);
            var blue = overlay.TypeIconColor;
            Assert.Equal(4, new HashSet<Color> { purple, silver, blue, gold }.Count);
            var arrow = Assert.IsType<ImageTexture>(overlay.TypeIcon);
            Assert.NotSame(sword, arrow);
            Assert.NotSame(shield, arrow);
            Display(Combat.CreateCard<Stargazing>(Player));
            Assert.Same(shield, overlay.TypeIcon);
            Assert.Equal(blue, overlay.TypeIconColor);
            Display(Combat.CreateCard<GuanYuMartialVer>(Player));
            Assert.Null(overlay.TypeIcon);
            Assert.Equal(scale, portrait.Scale);
            Assert.Equal(Squ.Patches.ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
            Display(models[1]);
            Assert.Equal(origin + new Vector2(0, 13), portrait.Position);
            Display(Combat.CreateCard<GruntScript>(Player));
            Assert.Null(overlay.TypeIcon);
            Assert.Same(node.Model!.EnergyIcon, icon.Texture);
            Assert.Equal(scale, portrait.Scale);
            Assert.Equal(0, frame.SelfModulate.A);
            Assert.Equal(1, plaque.SelfModulate.A);
            Assert.Same(original, shadow.Texture);
            foreach (var model in new CardModel[] { Combat.CreateCard<SalvoStrike>(Player),
                         Combat.CreateCard<NormalThinking>(Player), Combat.CreateCard<StrikeIronclad>(Player),
                         Combat.CreateCard<LinkToHeaven>(Player) })
            {
                Display(models[0]);
                Assert.Contains(shadow.Texture, textures);
                Display(model);
                Assert.Null(overlay.TypeIcon);
                Assert.Equal(1, frame.SelfModulate.A);
                Assert.Equal(1, plaque.SelfModulate.A);
                Assert.Equal(scale, portrait.Scale);
                Assert.Equal(origin, portrait.Position);
                Assert.Same(original, shadow.Texture);
                Assert.Same(model.EnergyIcon, icon.Texture);
            }
        }
        finally { node.QueueFree(); }
        string? path = System.Environment.GetEnvironmentVariable("SUNQIAN_CARD_FRAME_PREVIEW");
        if (string.IsNullOrEmpty(path) || DisplayServer.GetName() == "headless") return;
        var layer = new CanvasLayer { Layer = 100 };
        NGame.Instance.AddChild(layer);
        try
        {
            layer.AddChild(new ColorRect { Color = new Color("1a1927"), Size = new Vector2(1920, 1080) });
            CardModel[] sample = [..models, Combat.CreateCard<WrapUp>(Player), Combat.CreateCard<WorryWithoutWorry>(Player),
                Combat.CreateCard<DigRaid>(Player), Combat.CreateCard<Blitzkrieg>(Player)];
            sample[5].UpgradeInternal();
            for (int i = 0; i < sample.Length; ++i)
            {
                var card = scene.Instantiate<NCard>();
                layer.AddChild(card);
                card.Model = sample[i];
                card.Position = new Vector2(255 + 475 * (i % 4), i < 4 ? 365 : 894);
                card.Scale = Vector2.One * (i < 4 ? 1.43f : .72f);
                card.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            }
            for (int i = 0; i < 4; ++i)
                await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Assert.Equal(Error.Ok, NGame.Instance.GetViewport().GetTexture().GetImage().SavePng(path));
        }
        finally { layer.QueueFree(); }
    }
}
