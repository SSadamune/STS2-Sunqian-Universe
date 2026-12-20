using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StrikeIronclad = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Presentation;
using Squ.Settings;
using STS2RitsuLib.Settings;
using TestTheSpire;
using Xunit;

namespace Squ.Tests;

public sealed class CardFrameTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("card-frames");

    [Fact]
    public void Frame_dropdown_only_offers_three_styles_and_remembers_new_choices()
    {
        var options = SquSettingsPage.CardFrameOptions().Select(option => option.Value).ToArray();
        Assert.Equal(new[] { CardFrameStyle.Default, CardFrameStyle.Refraction, CardFrameStyle.Ink }, options);
        foreach (var style in options)
        {
            var saved = JsonSerializer.Serialize(new SquSettings { CardTemplate = style });
            Assert.Equal(style, JsonSerializer.Deserialize<SquSettings>(saved)!.SelectedFrame());
        }
        foreach (var hidden in new[] { CardFrameStyle.Amethyst, CardFrameStyle.Astrolabe, (CardFrameStyle)999 })
            Assert.Equal(CardFrameStyle.Refraction, new SquSettings { CardTemplate = hidden }.SelectedFrame());
        Assert.Equal(CardFrameStyle.Refraction, new SquSettings().SelectedFrame());
    }

    [Fact]
    public void Upgrade_resets_only_the_old_frame_choice()
    {
        foreach (var old in new[] { "null", "0", "1", "2", "3", "4" })
        {
            var saved = $$"""{"CardFrame":{{old}},"SimpleCardFrames":true,"SfxVolumePercent":27,"Presentation":2}""";
            var settings = JsonSerializer.Deserialize<SquSettings>(saved)!;
            Assert.Equal(CardFrameStyle.Refraction, settings.SelectedFrame());
            Assert.Equal(27, settings.SfxVolumePercent);
            Assert.Equal(StageDetail.Static, settings.Presentation);
        }
    }

    [Fact]
    public void Frame_dropdown_restores_native_visuals_on_new_and_displayed_cards()
    {
        var binding = SquSettingsPage.CardFrameBinding;
        var defaults = Assert.IsAssignableFrom<IDefaultModSettingsValueBinding<CardFrameStyle>>(binding);
        var previous = binding.Read();
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            var frame = node.GetNode<TextureRect>("%Frame");
            var title = node.GetNode<Control>("%TitleLabel");
            var portrait = node.GetNode<Control>("%Portrait");
            var icon = node.GetNode<TextureRect>("%EnergyIcon");
            var plaque = node.GetNode<Control>("%TypePlaque");
            var shadow = node.GetNode<TextureRect>("CardContainer/Shadow");
            var originalShadow = shadow.Texture;
            var originalGlow = node.CardHighlight.SelfModulate;
            var origin = portrait.Position;
            var scale = portrait.Scale;
            var strike = Combat.CreateCard<StrikeLongtao>(Player);
            void Display(CardModel model)
            {
                node.Model = model;
                node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            }
            void CheckNativeStrike()
            {
                Assert.Same(strike.Frame, frame.Texture);
                Assert.Same(strike.FrameMaterial, frame.Material);
                Assert.Equal(1, frame.SelfModulate.A);
                Assert.Equal(1, plaque.SelfModulate.A);
                Assert.Equal(origin, portrait.Position);
                Assert.Equal(scale, portrait.Scale);
                Assert.Same(originalShadow, shadow.Texture);
                Assert.Same(strike.EnergyIcon, icon.Texture);
                Assert.Equal(originalGlow, node.CardHighlight.SelfModulate);
                Assert.Equal(StsColors.cream, title.GetThemeColor("font_color"));
            }

            binding.Write(CardFrameStyle.Default);
            Assert.Equal(CardFrameStyle.Default, binding.Read());
            Display(strike);
            CheckNativeStrike();
            Assert.Empty(frame.GetParent().GetChildren().OfType<NArmourFrame>());
            binding.Write(CardFrameStyle.Refraction);
            Assert.Equal(CardFrameStyle.Refraction, binding.Read());
            var overlay = Assert.Single(frame.GetParent().GetChildren().OfType<NArmourFrame>());
            Assert.True(overlay.Visible);
            Assert.Equal(new Color("faf6ff"), title.GetThemeColor("font_color"));
            binding.Write(CardFrameStyle.Default);
            Assert.False(overlay.Visible);
            CheckNativeStrike();

            Display(Combat.CreateCard<FireMeteorShower>(Player));
            Assert.False(overlay.Visible);
            Display(Combat.CreateCard<SunqianUniverse>(Player));
            var banner = node.GetNode<Control>("%AncientBanner");
            var fullArt = node.GetNode<TextureRect>("%AncientPortrait");
            var art = (fullArt.Texture, fullArt.GetRect(), fullArt.Material);
            var rules = node.GetNode<Control>("%DescriptionLabel");
            var native = (title.GetRect(), title.Rotation, icon.Position, rules.GetRect(), rules.Scale);
            Assert.Equal(1, banner.SelfModulate.A);
            binding.Write(CardFrameStyle.Refraction);
            Assert.Equal(0, banner.SelfModulate.A);
            Assert.Null(overlay.TypeIcon);
            Assert.True(icon.Position.X < 0 && icon.Position.Y < 0);
            Assert.Equal(0f, icon.SelfModulate.A);
            binding.Write(CardFrameStyle.Ink);
            Assert.True(icon.Position.X < 0 && icon.Position.Y < 0);
            Assert.Same(NArmourFrame.InkCup(CardRarity.Ancient), icon.Texture);
            Assert.Equal(1f, icon.SelfModulate.A);
            Assert.Equal(-3.3f, title.RotationDegrees, 3);
            Assert.Equal(art, (fullArt.Texture, fullArt.GetRect(), fullArt.Material));
            Assert.True(node.GetNode<AnimatedSprite2D>("%AncientBanner/Fire").IsVisibleInTree());
            binding.Write(CardFrameStyle.Default);
            Assert.Equal(1, banner.SelfModulate.A);
            Assert.Same(node.Model!.EnergyIcon, icon.Texture);
            Assert.Equal(native, (title.GetRect(), title.Rotation, icon.Position, rules.GetRect(), rules.Scale));
            Display(Combat.CreateCard<SunqianScriptRecord>(Player));
            Assert.Equal(Squ.Patches.ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
            Display(Combat.CreateCard<StrikeIronclad>(Player));
            binding.Write(CardFrameStyle.Ink);
            Assert.False(overlay.Visible);
            Display(strike);
            binding.Write(defaults.CreateDefaultValue());
            Assert.Equal(CardFrameStyle.Refraction, binding.Read());
            Assert.NotSame(originalShadow, shadow.Texture);
            Assert.Equal(0f, icon.SelfModulate.A);
        }
        finally
        {
            binding.Write(previous);
            node.QueueFree();
        }
    }

    [Fact]
    public async Task Rarity_frames_switch_on_the_same_card_and_restore_the_original_layout()
    {
        var previous = NCardInlay.Style;
        try
        {
            NCardInlay.SetStyle(CardFrameStyle.Amethyst);
            await CheckRarityFrames();
        }
        finally { NCardInlay.SetStyle(previous); }
    }

    private async Task CheckRarityFrames()
    {
        var scene = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn");
        var node = scene.Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        CardModel[] models = [Combat.CreateCard<StrikeLongtao>(Player), Combat.CreateCard<StarryNightStrike>(Player),
            Combat.CreateCard<Phasing>(Player), Combat.CreateCard<Metamorphosis>(Player)];
        CardModel[] sources = [Combat.CreateCard<SunqianScript>(Player), Combat.CreateCard<ChickenFootCheeseScript>(Player),
            Combat.CreateCard<OneManOneCity>(Player), Combat.CreateCard<BombardChibiScript>(Player)];
        CardModel[] tokens = [Combat.CreateCard<SalvoStrike>(Player), Combat.CreateCard<ThrowHimOut>(Player),
            Combat.CreateCard<ExactlyWhatToEat>(Player), Combat.CreateCard<ShangfangguSigh>(Player),
            Combat.CreateCard<MilkDragonAdvance>(Player), Combat.CreateCard<MilkDragonArson>(Player)];
        CardModel[] revisions = [Combat.CreateCard<FireMeteorShower>(Player), Combat.CreateCard<BowangParadoxScript>(Player),
            Combat.CreateCard<FarmingGeneral>(Player), Combat.CreateCard<BurnCity>(Player),
            Combat.CreateCard<LensPreShoot>(Player), Combat.CreateCard<SaidNotAfraidOfAcid>(Player)];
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
            var textures = new Dictionary<CardRarity, Texture2D>();
            void Display(CardModel model)
            {
                node.Model = model;
                node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            }

            foreach (var model in models)
            {
                Display(model);
                textures.Add(model.Rarity, shadow.Texture);
                Assert.Equal(0, frame.SelfModulate.A);
                Assert.Equal(0, plaque.SelfModulate.A);
                Assert.Equal(scale * 1.08f, portrait.Scale);
                Assert.NotSame(model.EnergyIcon, icon.Texture);
            }
            Assert.Equal(4, textures.Values.Distinct().Count());
            var overlay = Assert.Single(frame.GetParent().GetChildren().OfType<NArmourFrame>());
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
            var cup = icon.Texture;
            foreach (var source in sources.Append(Combat.CreateCard<ExecutionCommanderScript>(Player))
                         .Append(Combat.CreateCard<GruntScript>(Player)))
            {
                Display(source);
                Assert.Same(textures[source.Rarity], shadow.Texture);
                Assert.Same(source.Type switch { CardType.Attack => sword, CardType.Power => arrow, _ => shield },
                    overlay.TypeIcon);
                Assert.Same(cup, icon.Texture);
                Assert.Equal(scale * 1.08f, portrait.Scale);
                Assert.Equal(0, frame.SelfModulate.A);
                Assert.Equal(0, plaque.SelfModulate.A);
            }
            void CheckToken(CardModel token, CardRarity expected, Color color)
            {
                Display(token);
                Assert.Equal(CardRarity.Token, token.Rarity);
                Assert.Same(textures[expected], shadow.Texture);
                Assert.Equal(color, overlay.TypeIconColor);
                Assert.Same(token.Type switch { CardType.Attack => sword, CardType.Power => arrow, _ => shield },
                    overlay.TypeIcon);
                Assert.Same(cup, icon.Texture);
            }
            foreach (var token in tokens) CheckToken(token, CardRarity.Basic, purple);
            CheckToken(revisions[0], CardRarity.Common, silver);
            CheckToken(revisions[2], CardRarity.Rare, gold);
            foreach (var index in new[] { 1, 3, 4, 5 }) CheckToken(revisions[index], CardRarity.Uncommon, blue);
            var milk = Combat.CreateCard<MilkDragonEmerges>(Player);
            CheckToken(Assert.Single(milk.HoverTips.OfType<CardHoverTip>()).Card, CardRarity.Uncommon, blue);
            var trim = new[] { "%AncientBorder", "%AncientBanner", "%AncientBorderGlassOverlay", "%AncientTextBg" }
                .Select(name => node.GetNodeOrNull<Control>(name)).OfType<Control>()
                .ToDictionary(part => part, part => part.SelfModulate);
            Assert.Contains(node.GetNode<Control>("%AncientBanner"), trim.Keys);
            var description = node.GetNode<Control>("%DescriptionLabel");
            var rulesBounds = description.GetRect();
            var rulesScale = description.Scale;
            var plaqueY = plaque.Position.Y;
            var caption = node.GetNode<Control>("%TypeLabel");
            var originalCaption = caption.SelfModulate;
            var fullArt = node.GetNode<TextureRect>("%AncientPortrait");
            var artBounds = fullArt.GetRect();
            foreach (var ancient in new CardModel[] { Combat.CreateCard<LinkToHeaven>(Player),
                         Combat.CreateCard<SunqianUniverse>(Player) })
            {
                Display(ancient);
                Display(ancient);
                Assert.True(overlay.IsVisibleInTree());
                Assert.True(fullArt.IsVisibleInTree());
                Assert.Equal(0, plaque.SelfModulate.A);
                Assert.Equal(0, caption.SelfModulate.A);
                Assert.Equal(artBounds, fullArt.GetRect());
                Assert.NotNull(fullArt.Texture);
                Assert.Same(cup, icon.Texture);
                Assert.Same(arrow, overlay.TypeIcon);
                Assert.DoesNotContain(overlay.TypeIconColor, new[] { purple, silver, blue, gold });
                Assert.All(trim.Keys, part => Assert.Equal(0, part.SelfModulate.A));
                Assert.True(node.GetNode<AnimatedSprite2D>("%AncientBanner/Fire").IsVisibleInTree());
                Display(models[0]);
                Assert.All(trim, entry => Assert.Equal(entry.Value, entry.Key.SelfModulate));
                Assert.Equal(rulesBounds, description.GetRect());
                Assert.Equal(rulesScale, description.Scale);
                Assert.Equal(plaqueY, plaque.Position.Y);
                Assert.Equal(originalCaption, caption.SelfModulate);
                Assert.Same(textures[CardRarity.Basic], shadow.Texture);
                Assert.Same(sword, overlay.TypeIcon);
            }
            Display(Combat.CreateCard<SunqianUniverse>(Player));
            Display(Combat.CreateCard<SunqianScriptRecord>(Player));
            Assert.False(overlay.Visible);
            Assert.Equal(originalCaption, caption.SelfModulate);
            Assert.Equal(Squ.Patches.ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
            Display(Combat.CreateCard<LinkToHeaven>(Player));
            Assert.True(overlay.IsVisibleInTree());
            Assert.Equal(0, caption.SelfModulate.A);
            Display(Combat.CreateCard<StrikeIronclad>(Player));
            Assert.Equal(originalCaption, caption.SelfModulate);
            Assert.All(trim, entry => Assert.Equal(entry.Value, entry.Key.SelfModulate));
            Assert.Equal(rulesBounds, description.GetRect());
            Assert.Equal(rulesScale, description.Scale);
            Assert.Equal(plaqueY, plaque.Position.Y);
            foreach (var model in new CardModel[] { Combat.CreateCard<CutePet>(Player),
                         Combat.CreateCard<NormalThinking>(Player), Combat.CreateCard<StrikeIronclad>(Player),
                         Combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Wound>(Player),
                         Combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Shiv>(Player) })
            {
                Display(sources[0]);
                Assert.Same(textures[CardRarity.Basic], shadow.Texture);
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
        CardModel[] sample = [..models, Combat.CreateCard<WrapUp>(Player), Combat.CreateCard<WorryWithoutWorry>(Player),
            Combat.CreateCard<DigRaid>(Player), Combat.CreateCard<Blitzkrieg>(Player)];
        sample[5].UpgradeInternal();
        await Capture(sample, path);
        await Capture([..sources, Combat.CreateCard<ExecutionCommanderScript>(Player),
            Combat.CreateCard<SunqianScriptRecord>(Player), Combat.CreateCard<SunqianUniverse>(Player),
            Combat.CreateCard<LinkToHeaven>(Player)], System.IO.Path.ChangeExtension(path, "scripts.png"));
        await Capture([tokens[0], revisions[0], revisions[1], revisions[2], tokens[3], ..revisions.Skip(3)],
            System.IO.Path.ChangeExtension(path, "tokens.png"));
        CardModel[] ancients = [Combat.CreateCard<SunqianUniverse>(Player), Combat.CreateCard<LinkToHeaven>(Player),
            Upgrade(Combat.CreateCard<SunqianUniverse>(Player)), Upgrade(Combat.CreateCard<LinkToHeaven>(Player))];
        await Capture([..ancients, ..ancients], System.IO.Path.ChangeExtension(path, "ancient.png"));
    }

    [Fact]
    public async Task New_layouts_cover_five_rarities_and_restore_live_controls()
    {
        var binding = SquSettingsPage.CardFrameBinding;
        var previous = binding.Read();
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            CardModel[] sample = [Combat.CreateCard<SunqianScript>(Player), Combat.CreateCard<StarryNightStrike>(Player),
                Combat.CreateCard<OneManOneCity>(Player), Combat.CreateCard<BombardChibiScript>(Player),
                Combat.CreateCard<StrikeLongtao>(Player), Upgrade(Combat.CreateCard<WorryWithoutWorry>(Player)),
                Combat.CreateCard<Phasing>(Player), Combat.CreateCard<Metamorphosis>(Player)];
            void Display(CardModel model)
            {
                node.Model = model;
                node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            }
            binding.Write(CardFrameStyle.Default);
            Display(sample[1]);
            var controls = new[] { "%TitleLabel", "%DescriptionLabel", "%EnergyIcon", "%TypeLabel", "%Portrait" }
                .Select(path => node.GetNode<Control>(path))
                .ToDictionary(part => part, part => (part.Position, part.Size, part.Scale, part.SelfModulate, part.Material));
            var shadow = node.GetNode<TextureRect>("CardContainer/Shadow");
            var original = shadow.Texture;
            var energy = node.GetNode<TextureRect>("%EnergyIcon");
            var title = node.GetNode<Label>("%TitleLabel");
            var originalFont = title.GetThemeFont("font");
            var originalRotation = title.Rotation;
            var originalPivot = title.PivotOffset;
            var rules = node.GetNode<RichTextLabel>("%DescriptionLabel");
            var originalText = rules.Text;
            var faces = new HashSet<Texture2D>();
            var positions = new HashSet<Vector2>();
            Assert.Equal(3, new[] { "攻击", "技能", "能力" }.Select(NArmourFrame.InkSeal).OfType<Texture2D>().Distinct().Count());
            Assert.Same(NArmourFrame.InkSeal("攻击"), NArmourFrame.InkSeal("攻擊"));
            Assert.Null(NArmourFrame.InkSeal("Power"));
            var foil = new NCardFoil();
            node.AddChild(foil);
            var material = (ShaderMaterial)foil.Material;
            foreach (var style in new[] { CardFrameStyle.Refraction, CardFrameStyle.Ink, CardFrameStyle.Astrolabe })
            {
                // Exercise the hidden layout without exposing it in settings.
                if (style == CardFrameStyle.Astrolabe) NCardInlay.SetStyle(style);
                else binding.Write(style);
                Assert.Equal(style, NCardInlay.Style);
                Assert.Equal(originalText, rules.Text);
                Assert.True(positions.Add(energy.Position));
                Assert.Equal(style == CardFrameStyle.Ink ? controls[energy].SelfModulate.A : 0f, energy.SelfModulate.A);
                Assert.True(node.GetNode<Control>("%EnergyLabel").IsVisibleInTree());
                for (int i = 0; i < 4; ++i)
                {
                    var item = sample[i];
                    Display(item);
                    if (style is CardFrameStyle.Refraction or CardFrameStyle.Ink)
                    {
                        var center = energy.Position + energy.Size * .5f;
                        var cupY = style == CardFrameStyle.Ink ? 38 : 36;
                        Assert.True(center.IsEqualApprox(new Vector2(-139 * (300f / 360), (cupY - 256) * (422f / 512))));
                    }
                    foil.Bind(item, PileType.Hand, CardMotif.For(item), default);
                    Assert.Equal(style == CardFrameStyle.Ink ? i + 1f : 0f, material.GetShaderParameter("ink_rank").AsSingle());
                    if (style == CardFrameStyle.Ink)
                    {
                        Assert.Same(NArmourFrame.InkCup(item.Rarity), energy.Texture);
                        Assert.NotSame(item.EnergyIcon, energy.Texture);
                        Assert.Equal(-3.3f, title.RotationDegrees, 3);
                        Assert.Equal(title.Size * .5f, title.PivotOffset);
                    }
                    else Assert.Equal(originalRotation, title.Rotation);
                    Assert.True(faces.Add(shadow.Texture));
                    Assert.NotNull(node.GetNode<Control>("%Portrait").Material);
                    if (style != CardFrameStyle.Astrolabe)
                        Assert.True(rules.Size.Y * rules.Scale.Y >= 140);
                }
                var path = System.Environment.GetEnvironmentVariable("SUNQIAN_CARD_FRAME_PREVIEW");
                if (!string.IsNullOrEmpty(path) && DisplayServer.GetName() != "headless")
                    await Capture(sample, System.IO.Path.ChangeExtension(path, style + ".png"));
                var link = Combat.CreateCard<LinkToHeaven>(Player);
                Display(link);
                Assert.True(node.GetNode<Control>("%AncientPortrait").IsVisibleInTree());
                if (style == CardFrameStyle.Astrolabe)
                {
                    Assert.Same(originalFont, title.GetThemeFont("font"));
                    Assert.Equal(originalRotation, title.Rotation);
                    Assert.Equal(originalPivot, title.PivotOffset);
                }
                else
                {
                    Assert.True(title.Position.Y < -140);
                    Assert.True(rules.Size.Y * rules.Scale.Y >= 135);
                    Assert.Equal(style == CardFrameStyle.Ink ? -3.3f : 0f, title.RotationDegrees, 3);
                    Assert.Same(style == CardFrameStyle.Ink ? NArmourFrame.InkCup(CardRarity.Ancient) : link.EnergyIcon, energy.Texture);
                    Assert.Equal(style == CardFrameStyle.Ink ? 1f : 0f, energy.SelfModulate.A);
                    if (!string.IsNullOrEmpty(path) && DisplayServer.GetName() != "headless")
                    {
                        CardModel[] fullArt = [Combat.CreateCard<SunqianUniverse>(Player), link,
                            Upgrade(Combat.CreateCard<SunqianUniverse>(Player)), Upgrade(Combat.CreateCard<LinkToHeaven>(Player))];
                        await Capture([..fullArt, ..fullArt], System.IO.Path.ChangeExtension(path, style + ".Ancient.png"));
                        CardModel[] longText = [Combat.CreateCard<Blitzkrieg>(Player), Combat.CreateCard<GoldenUprising>(Player),
                            Combat.CreateCard<WhyDoubtWei>(Player), Upgrade(Combat.CreateCard<LinkToHeaven>(Player))];
                        await Capture([..longText, ..longText], System.IO.Path.ChangeExtension(path, style + ".Rules.png"));
                    }
                }
                Display(sample[1]);
                Display(Combat.CreateCard<SunqianScriptRecord>(Player));
                Assert.Equal(Squ.Patches.ScriptRecordCardFrame.TexturePath, shadow.Texture.ResourcePath);
                Display(sample[1]);
                Display(Combat.CreateCard<StrikeIronclad>(Player));
                Assert.Same(original, shadow.Texture);
                Display(sample[1]);
            }
            binding.Write(CardFrameStyle.Default);
            Assert.Same(original, shadow.Texture);
            Assert.Same(originalFont, title.GetThemeFont("font"));
            foreach (var (part, expected) in controls)
                Assert.Equal(expected, (part.Position, part.Size, part.Scale, part.SelfModulate, part.Material));
        }
        finally
        {
            binding.Write(previous);
            node.QueueFree();
        }
    }

    [Fact]
    public async Task Cups_follow_native_cost_visibility_when_reusing_a_card()
    {
        var previous = NCardInlay.Style;
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            var energy = node.GetNode<TextureRect>("%EnergyIcon");
            var stargazing = Combat.CreateCard<Stargazing>(Player);
            var upgraded = Upgrade(Combat.CreateCard<Stargazing>(Player));
            var x = Combat.CreateCard<TransparentHole>(Player);
            var zero = Combat.CreateCard<GoldenUprising>(Player);
            var paid = Combat.CreateCard<Phasing>(Player);
            foreach (var style in new[] { CardFrameStyle.Refraction, CardFrameStyle.Ink })
            {
                NCardInlay.SetStyle(style);
                // The first four share the same rarity, so changing frames cannot mask a stale cup.
                foreach (var card in new CardModel[] { paid, stargazing, x, upgraded, zero, stargazing, paid })
                {
                    node.Model = card;
                    node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    bool show = card is not Stargazing;
                    Assert.Equal(show, energy.IsVisibleInTree());
                    var frame = Assert.Single(node.GetNode<Control>("%Frame").GetParent().GetChildren().OfType<NArmourFrame>());
                    Assert.Equal(show && style == CardFrameStyle.Refraction, frame.VisibleGlassCup != null);
                    if (style == CardFrameStyle.Ink && show) Assert.Same(NArmourFrame.InkCup(card.Rarity), energy.Texture);
                }
                var path = System.Environment.GetEnvironmentVariable("SUNQIAN_CARD_FRAME_PREVIEW");
                if (!string.IsNullOrEmpty(path) && DisplayServer.GetName() != "headless")
                    await Capture([stargazing, zero, x, paid, upgraded, zero, x, paid],
                        System.IO.Path.ChangeExtension(path, style + ".Costs.png"));
            }
        }
        finally
        {
            NCardInlay.SetStyle(previous);
            node.QueueFree();
        }
    }

    [Fact]
    public async Task Ink_costs_keep_native_states_readable_on_all_five_cups()
    {
        var previous = NCardInlay.Style;
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            var label = node.GetNode<Label>("%EnergyLabel");
            var icon = node.GetNode<TextureRect>("%EnergyIcon");
            var cards = new CardModel[] { await AddToHand<StrikeLongtao>(), await AddToHand<StarryNightStrike>(),
                await AddToHand<Phasing>(), await AddToHand<Blitzkrieg>(), await AddToHand<LinkToHeaven>() };
            var cups = new HashSet<Texture2D>();
            NCardInlay.SetStyle(CardFrameStyle.Ink);
            void Check(string hex)
            {
                node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                var color = label.GetThemeColor("font_color");
                Assert.Equal(new Color(hex), color);
                Assert.Equal(color, label.GetThemeColor("font_outline_color"));
                Assert.True(label.GetThemeConstant("outline_size") > 0);
                using var image = icon.Texture.GetImage();
                var fill = image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
                float contrast = (fill.SrgbToLinear().Luminance + .05f) / (color.SrgbToLinear().Luminance + .05f);
                Assert.True(contrast >= 4.5f, $"{node.Model!.Id}: {hex} on {fill.ToHtml()} = {contrast:F2}");
            }
            foreach (var card in cards)
            {
                await PlayerCmd.SetEnergy(10, Player);
                node.Model = card;
                Check("251b32");
                Assert.True(cups.Add(icon.Texture));
                card.EnergyCost.SetThisCombat(0);
                Check("005937");
                card.EnergyCost.SetThisCombat(card.EnergyCost.Canonical + 1);
                Check("1545a0");
                await PlayerCmd.SetEnergy(0, Player);
                Check("a30921");
                node.SetPretendCardCanBePlayed(true);
                Assert.Equal(new Color("251b32"), label.GetThemeColor("font_color"));
                node.SetPretendCardCanBePlayed(false);
                Assert.Equal(new Color("a30921"), label.GetThemeColor("font_color"));
                NCardInlay.SetStyle(CardFrameStyle.Default);
                Assert.Equal(StsColors.red, label.GetThemeColor("font_color"));
                Assert.NotEqual(new Color("a30921"), label.GetThemeColor("font_outline_color"));
                NCardInlay.SetStyle(CardFrameStyle.Ink);
                Assert.Equal(new Color("a30921"), label.GetThemeColor("font_color"));
            }
        }
        finally
        {
            NCardInlay.SetStyle(previous);
            node.QueueFree();
        }
    }

    private static CardRarity? ExpectedFrame(CardModel card) => card switch
    {
        ScriptRecordCardTemplate => null,
        { Type: CardType.Quest or CardType.Status or CardType.Curse } => null,
        ChickenFootCheeseScriptStrikePreview => ModelDb.Card<StrikeLongtao>().Rarity,
        NightRaidWuchaoScriptStarryNightStrikePreview => ModelDb.Card<StarryNightStrike>().Rarity,
        FireMeteorShower => ModelDb.Card<FireNova>().Rarity,
        BowangParadoxScript or MilkDragonBowangScriptPreview => ModelDb.Card<MilkDragonEmerges>().Rarity,
        FarmingGeneral => ModelDb.Card<IronChainBoats>().Rarity,
        BurnCity => ModelDb.Card<RelocateCapital>().Rarity,
        LensPreShoot => ModelDb.Card<LensReshoot>().Rarity,
        SaidNotAfraidOfAcid => ModelDb.Card<NotAfraidOfAcid>().Rarity,
        SalvoStrike or ThrowHimOut or ExactlyWhatToEat or ShangfangguSigh or MilkDragonOption => CardRarity.Basic,
        BrotherAttackChoice or CompanionSummonChoice or CompanionSkillRecord or SoulContractRecord
            or HardToRestrainOutcome or EmperorsMarch => CardRarity.Basic,
        { Rarity: CardRarity.Token } => throw new InvalidOperationException($"Check new token {card.Id}"),
        _ => card.Rarity,
    };

    [Fact]
    public void All_registered_cards_use_the_expected_frame_in_every_selectable_style()
    {
        var registered = ModelDb.AllCards.Where(CardMotif.Owns).OrderBy(card => card.Id.Entry).ToArray();
        var types = typeof(StrikeLongtao).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(STS2RitsuLib.Interop.AutoRegistration.RegisterCardAttribute), false));
        Assert.Equal(types.OrderBy(type => type.FullName), registered.Select(card => card.GetType()).OrderBy(type => type.FullName));
        var cards = registered.Select(card => Combat.CreateCard(card, Player)).ToList();
        // Also exercise native status cards when the character has none of its own.
        cards.AddRange(ModelDb.AllCards.Where(c => !CardMotif.Owns(c) && c.Type == CardType.Status)
            .Select(card => Combat.CreateCard(card, Player)));
        var previous = NCardInlay.Style;
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            var frame = node.GetNode<TextureRect>("%Frame");
            var plaque = node.GetNode<Control>("%TypePlaque");
            var shadow = node.GetNode<TextureRect>("CardContainer/Shadow");
            var energy = node.GetNode<TextureRect>("%EnergyIcon");
            var rules = node.GetNode<Control>("%DescriptionLabel");
            var native = (shadow.Texture, frame.SelfModulate, plaque.SelfModulate, energy.Position, rules.Scale);
            void Display(CardModel model)
            {
                node.Model = model;
                node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
            }

            var faces = new HashSet<Texture2D>();
            var nativeFrames = new Dictionary<ModelId, Texture2D>();
            CardModel[] anchors = [Combat.CreateCard<StrikeLongtao>(Player), Combat.CreateCard<StarryNightStrike>(Player),
                Combat.CreateCard<Phasing>(Player), Combat.CreateCard<Metamorphosis>(Player),
                Combat.CreateCard<StrikeLiubei>(Player), Combat.CreateCard<LureAndRelease>(Player),
                Combat.CreateCard<RevengeStrike>(Player), Combat.CreateCard<DragonEmperorMarch>(Player)];
            foreach (var style in new[] { CardFrameStyle.Default, CardFrameStyle.Refraction, CardFrameStyle.Ink })
            {
                NCardInlay.SetStyle(style);
                var reference = new Dictionary<(CardRarity, bool), Texture2D>();
                foreach (var anchor in anchors)
                {
                    Display(anchor);
                    if (style == CardFrameStyle.Default) continue;
                    Assert.True(faces.Add(shadow.Texture), $"Duplicate reference frame for {style} {anchor.Id}");
                    bool prisoner = anchor is StrikeLiubei or LureAndRelease or RevengeStrike or DragonEmperorMarch;
                    reference.Add((anchor.Rarity, prisoner), shadow.Texture);
                    using var image = shadow.Texture.GetImage();
                    var panel = image.GetPixel(image.GetWidth() / 2, image.GetHeight() * 2 / 3);
                    Assert.True(prisoner ? panel.R > panel.B : panel.B > panel.R, $"{style} {anchor.Id} {panel}");
                }
                foreach (var card in cards)
                {
                    var rarity = ExpectedFrame(card);
                    Assert.True(rarity == NArmourFrame.FrameRarity(card), $"{card.Id} expected {rarity}");
                    // Force a transition from a custom frame before checking each native exception.
                    if (rarity == null) Display(anchors[0]);
                    Display(card);
                    var overlay = frame.GetParent().GetChildren().OfType<NArmourFrame>().SingleOrDefault();
                    var custom = style != CardFrameStyle.Default && rarity.HasValue;
                    Assert.True(custom == (overlay?.IsVisibleInTree() == true), $"{style} {card.Id}");
                    if (card is ScriptRecordCardTemplate)
                        Assert.Equal(Squ.Patches.ScriptRecordCardFrame.TexturePath, frame.Texture.ResourcePath);
                    else if (!custom)
                    {
                        Assert.Equal(native, (shadow.Texture, frame.SelfModulate, plaque.SelfModulate, energy.Position, rules.Scale));
                        Assert.Same(card.EnergyIcon, energy.Texture);
                        if (style == CardFrameStyle.Default) nativeFrames.Add(card.Id, frame.Texture);
                        else Assert.Same(nativeFrames[card.Id], frame.Texture);
                    }
                    else
                    {
                        bool prisoner = NArmourFrame.IsPrisoner(card);
                        if (style == CardFrameStyle.Ink) Assert.Same(NArmourFrame.InkCup(rarity!.Value, prisoner), energy.Texture);
                        if (rarity == CardRarity.Ancient)
                            Assert.True(node.GetNode<Control>("%AncientPortrait").IsVisibleInTree(), $"{style} {card.Id} full art");
                        else Assert.Same(reference[(rarity!.Value, prisoner)], shadow.Texture);
                    }
                }
            }
            if (System.Environment.GetEnvironmentVariable("SUNQIAN_CARD_FRAME_PREVIEW") != null)
                foreach (var card in cards)
                    GD.Print($"FrameAudit {card.GetType().Name} {card.Type} {card.Rarity} " +
                        $"{ExpectedFrame(card)?.ToString() ?? (card is ScriptRecordCardTemplate ? "Record" : "Native")} {card.Id.Entry}");
        }
        finally
        {
            NCardInlay.SetStyle(previous);
            node.QueueFree();
        }
    }

    [Fact]
    public async Task Granted_revision_uses_the_actual_source_only_for_its_preview_and_result()
    {
        var source = await AddToHand<Blitzkrieg>();
        var target = ModelDb.Card<FireMeteorShower>();
        SlightRevisionSystem.Set(source, target, targetUpgraded: true);
        var preview = source.HoverTips.OfType<CardHoverTip>().Single(tip => tip.Card is FireMeteorShower).Card;
        Assert.Equal(CardRarity.Rare, NArmourFrame.FrameRarity(preview));
        await SlightRevisionSystem.TransformAsync(source, target, targetUpgraded: true);
        var result = Assert.Single(Player.PlayerCombatState!.Hand.Cards.OfType<FireMeteorShower>());
        Assert.Equal(CardRarity.Token, result.Rarity);
        Assert.Equal(CardRarity.Rare, NArmourFrame.FrameRarity(result));
        Assert.Equal(CardRarity.Common, NArmourFrame.FrameRarity(target));
    }

    private static async Task Capture(CardModel[] sample, string path)
    {
        var scene = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn");
        var layer = new CanvasLayer { Layer = 100 };
        NGame.Instance!.AddChild(layer);
        try
        {
            layer.AddChild(new ColorRect { Color = new Color("1a1927"), Size = new Vector2(1920, 1080) });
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
            if (path.EndsWith(".Rules.png"))
                foreach (var card in layer.GetChildren().OfType<NCard>().Take(4))
                {
                    var text = card.GetNode<RichTextLabel>("%DescriptionLabel");
                    GD.Print($"Rules {NCardInlay.Style} {card.Model!.Id} font={text.GetThemeFontSize("normal_font_size") * text.Scale.Y:F2} height={text.GetContentHeight()}/{text.Size.Y:F1}");
                    Assert.True(text.GetContentHeight() <= text.Size.Y);
                }
            if (NCardInlay.Style == CardFrameStyle.Ink && path.EndsWith(".Ink.png") &&
                System.Environment.GetEnvironmentVariable("SUNQIAN_INK_CLIP") == "1")
            {
                // The runner normally suppresses animations. Use the same material as the game.
                foreach (var card in layer.GetChildren().OfType<NCard>().Take(4))
                {
                    var foil = new NCardFoil();
                    NCardInlay.Find(card)!.AddChild(foil);
                    foil.Bind(card.Model!, PileType.None, CardMotif.For(card.Model!), default);
                    foil.Show();
                }
                for (int i = 0; i < 144; i++)
                {
                    await NGame.Instance.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var frame = NGame.Instance.GetViewport().GetTexture().GetImage();
                    using var strip = frame.GetRegion(new Rect2I(0, 26, 1920, 680));
                    Assert.Equal(Error.Ok, strip.SaveJpg(System.IO.Path.ChangeExtension(path, $"{i:D4}.jpg"), .97f));
                }
            }
        }
        finally { layer.QueueFree(); }
    }
}

public sealed class SharedCardFrameTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<LiubeiCharacter>()
        .AddRemotePlayer<SunqianCharacter>().AddEnemy<BigDummy>().WithSeed("shared-card-frames");

    [Fact]
    public void Shared_card_switches_palette_with_its_owner_on_the_same_node()
    {
        var previous = NCardInlay.Style;
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            var red = Combat.CreateCard<MilkDragonEmerges>(Player);
            var purple = Combat.CreateCard<MilkDragonEmerges>(Players[1]);
            Assert.Equal(new Color("c3273b"), Player.Character.NameColor);
            Assert.Equal(Player.Character.NameColor, Player.Character.CardPool.DeckEntryCardColor);
            Assert.Equal(new Color("6b3fa0"), Players[1].Character.NameColor);
            Assert.True(NArmourFrame.IsPrisoner(ModelDb.Card<StrikeLiubei>()));
            Assert.False(NArmourFrame.IsPrisoner(ModelDb.Card<StrikeLongtao>()));
            foreach (var style in new[] { CardFrameStyle.Refraction, CardFrameStyle.Ink })
            {
                NCardInlay.SetStyle(style);
                (Texture2D Face, Texture2D Cup, Color Title) Display(CardModel card)
                {
                    node.Model = card;
                    node.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                    var overlay = Assert.Single(node.GetNode<Control>("%Frame").GetParent().GetChildren().OfType<NArmourFrame>());
                    var cup = style == CardFrameStyle.Ink ? node.GetNode<TextureRect>("%EnergyIcon").Texture
                        : Assert.IsAssignableFrom<Texture2D>(overlay.VisibleGlassCup);
                    return (node.GetNode<TextureRect>("CardContainer/Shadow").Texture, cup,
                        node.GetNode<Control>("%TitleLabel").GetThemeColor("font_color"));
                }
                var first = Display(red);
                var second = Display(purple);
                Assert.NotSame(first.Face, second.Face);
                Assert.NotSame(first.Cup, second.Cup);
                Assert.Equal(new Color(style == CardFrameStyle.Ink ? "43101b" : "fff5ed"), first.Title);
                Assert.Equal(new Color(style == CardFrameStyle.Ink ? "281934" : "faf6ff"), second.Title);
                Assert.Equal(first, Display(red));
            }
        }
        finally
        {
            NCardInlay.SetStyle(previous);
            node.QueueFree();
        }
    }
}
