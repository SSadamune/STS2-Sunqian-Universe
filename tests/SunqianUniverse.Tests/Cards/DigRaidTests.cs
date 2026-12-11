using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class DigRaidTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("dig-raid");

    [Fact]
    public async Task Vigorous_enchantment_scales_damage_and_burning_preview_and_is_retained_once()
    {
        await ApplyPower<CrossTheRiverPower>(Player.Creature, 1);
        await ApplyPower<VigorAmplificationPower>(Player.Creature, 1);
        await ApplyPower<ScriptXiliangSavagePower>(Player.Creature, 1);
        var card = await AddToHand<DigRaid>();
        CardCmd.Enchant<Vigorous>(card, 3);
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;
        var burning = card.DynamicVars[nameof(BurningPower)];
        const int bonus = 9;
        burning.UpdateCardPreview(card, CardPreviewMode.Normal, enemy, true);
        card.DynamicVars.Damage.UpdateCardPreview(card, CardPreviewMode.Normal, enemy, true);
        Assert.Equal(DigRaid.CanonicalBurning + bonus, burning.PreviewValue);
        Assert.Equal(DigRaid.CanonicalDamage + bonus, card.DynamicVars.Damage.PreviewValue);

        await Play(card, enemy);

        Assert.Equal(hp - DigRaid.CanonicalDamage - bonus, enemy.CurrentHp);
        CardTestAssertions.AssertPowerAmount<BurningPower>(enemy, DigRaid.CanonicalBurning + bonus);
        Assert.Equal(DigRaid.CanonicalDamage + bonus, card.DynamicVars.Damage.BaseValue);
        Assert.Equal(DigRaid.CanonicalBurning + bonus, burning.BaseValue);
        Assert.Null(Player.Creature.GetPower<VigorAmplificationPower>());
    }

    [Fact]
    public async Task Upgraded_card_routes_tinder_to_damage_and_vigor_to_burning()
    {
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;
        await ApplyPower<VigorPower>(Player.Creature, 4);
        await ApplyPower<TinderPower>(Player.Creature, 3);

        await Play(Upgrade(await AddToHand<DigRaid>()), enemy);

        Assert.Equal(hp - DigRaid.UpgradedDamage - 3 - 4, enemy.CurrentHp);
        CardTestAssertions.AssertPowerAmount<BurningPower>(enemy, DigRaid.UpgradedBurning + 4 + 3);
    }
}
