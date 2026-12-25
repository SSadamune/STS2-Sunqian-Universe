using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Combat;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class MusouAttackTests : SunqianCombatTestSuite
{
    [Theory]
    [InlineData(false, 15)]
    [InlineData(true, 17)]
    public async Task Printed_base_damage_is_fifteen_or_seventeen(bool upgraded, int damage)
    {
        var card = await AddToHand<MusouAttack>();
        if (upgraded) Upgrade(card);
        int hp = EnemyAt(0).CurrentHp;
        await Play(card);
        Assert.Equal(hp - damage, EnemyAt(0).CurrentHp);
    }
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().AddEnemy<BigDummy>()
            .WithSeed("musou-attack");

    [Fact]
    public void Finale_scenes_load_from_the_installed_mod_pack()
    {
        Assert.NotNull(ModSceneCache.Get(SquHitVfx.FinaleAnticipationScenePath));
        Assert.NotNull(ModSceneCache.Get(NPartTimeGeneralFinaleVfx.SceneName));
    }

    [Fact]
    public async Task Hovering_a_vulnerable_enemy_keeps_the_area_damage_preview_target_independent()
    {
        var enemy = EnemyAt(0);
        await ApplyPower<VulnerablePower>(enemy, 1);
        await ApplyPower<DexterityPower>(Player.Creature, 2);
        var musou = await AddToHand<MusouAttack>();
        var thunder = await AddToHand<ThunderOnStillLake>();
        var poet = await AddToHand<TwoWordPoetScript>();
        CardModel[] areaAttacks = [await AddToHand<TableFlip>(), await AddToHand<HateTheHeavensStrike>()];
        foreach (var area in areaAttacks)
        {
            area.DynamicVars.Damage.UpdateCardPreview(area, CardPreviewMode.Normal, enemy, true);
            Assert.Equal(area.DynamicVars.Damage.BaseValue, area.DynamicVars.Damage.PreviewValue);
        }
        var expectedMusou = MusouAttack.CanonicalDamage + 2 * MusouAttack.CanonicalDexterityMultiplier;

        musou.DynamicVars.Damage.UpdateCardPreview(musou, CardPreviewMode.Normal, enemy, true);
        thunder.DynamicVars.Damage.UpdateCardPreview(thunder, CardPreviewMode.Normal, enemy, true);
        poet.DynamicVars.Damage.UpdateCardPreview(poet, CardPreviewMode.Normal, enemy, true);
        Assert.Equal(expectedMusou, musou.DynamicVars.Damage.PreviewValue);
        Assert.Equal(thunder.DynamicVars.Damage.BaseValue, thunder.DynamicVars.Damage.PreviewValue);
        Assert.True(poet.DynamicVars.Damage.PreviewValue > TwoWordPoetScript.CanonicalDamage);
        Upgrade(poet);
        poet.DynamicVars.Damage.UpdateCardPreview(poet, CardPreviewMode.Normal, enemy, true);
        Assert.Equal(TwoWordPoetScript.CanonicalDamage, poet.DynamicVars.Damage.PreviewValue);
    }

    [Theory]
    [InlineData(false, 0, 3, 24, 24)]
    [InlineData(false, 2, 3, 30, 30)]
    [InlineData(true, 2, 3, 37, 37)]
    [InlineData(true, -2, 3, 21, 29)]
    public async Task Stretch_scales_like_dexterity_and_is_spent_after_hitting_all_enemies(
        bool upgraded, int dexterity, int stretch, int damage, int retainedDamage)
    {
        if (dexterity != 0) await ApplyPower<DexterityPower>(Player.Creature, dexterity);
        await ApplyPower<StretchPower>(Player.Creature, stretch);
        var card = await AddToHand<MusouAttack>();
        if (upgraded) Upgrade(card);
        card.DynamicVars.Damage.UpdateCardPreview(card, CardPreviewMode.Normal, null, true);
        Assert.Equal(damage, card.DynamicVars.Damage.PreviewValue);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, stretch);
        int firstHp = EnemyAt(0).CurrentHp;
        int secondHp = EnemyAt(1).CurrentHp;

        await Play(card);

        Assert.Equal(firstHp - damage, EnemyAt(0).CurrentHp);
        Assert.Equal(secondHp - damage, EnemyAt(1).CurrentHp);
        Assert.Equal(retainedDamage, card.DynamicVars.Damage.IntValue);
        Assert.Null(Player.Creature.GetPower<StretchPower>());
        Assert.Equal(dexterity, Player.Creature.GetPowerAmount<DexterityPower>());
    }

    [Fact]
    public async Task Negative_dexterity_reduces_this_attack_but_is_not_permanently_retained()
    {
        await ApplyPower<DexterityPower>(Player.Creature, 1);
        await ApplyPower<DexterityPower>(Player.Creature, -3);
        CardTestAssertions.AssertPowerAmount<DexterityPower>(Player.Creature, -2);
        var card = await AddToHand<MusouAttack>();
        int hp = EnemyAt(0).CurrentHp;

        await Play(card);

        int expectedDamage = MusouAttack.CanonicalDamage
            - 2 * MusouAttack.CanonicalDexterityMultiplier;
        Assert.Equal(hp - expectedDamage, EnemyAt(0).CurrentHp);
        Assert.Equal(MusouAttack.CanonicalDamage, card.DynamicVars.Damage.IntValue);
    }
}
