using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Character;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class CardRunAssetTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<SunqianCharacter>().AddEnemy<BigDummy>().WithSeed("card-run-assets");

    [Fact]
    public void Water_fire_invincible_preloads_the_molten_fist_hit_scene()
    {
        var card = ModelDb.Card<WaterFireInvincible>();
        var path = SceneHelper.GetScenePath("vfx/vfx_molten_fist");

        Assert.Contains(path, card.RunAssetPaths);
        Assert.NotNull(ResourceLoader.Load<PackedScene>(path));
    }

    [Fact]
    public void Monster_hunting_method_preloads_both_target_effect_icons()
    {
        AssertPreloadsIcons(ModelDb.Card<MonsterHuntingMethod>(),
            ModelDb.Power<RegenPower>(), ModelDb.Power<VigorPower>());
    }

    [Fact]
    public void Juggle_multiple_shoots_preloads_cross_character_power_icons()
    {
        AssertPreloadsIcons(ModelDb.Card<JuggleMultipleShoots>(),
            ModelDb.Power<UnmovablePower>(), ModelDb.Power<TankPower>(), ModelDb.Power<GuardedPower>());
    }

    private static void AssertPreloadsIcons(CardModel card, params PowerModel[] powers)
    {
        var paths = card.RunAssetPaths.ToHashSet();
        foreach (var power in powers)
        {
            var path = power.ResolvedBigIconPath;
            Assert.Contains(path, paths);
            Assert.NotNull(ResourceLoader.Load<Texture2D>(path));
        }
    }
}
