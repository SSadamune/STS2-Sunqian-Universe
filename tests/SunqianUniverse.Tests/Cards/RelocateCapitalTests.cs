using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class RelocateCapitalTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("relocate-capital");

    [Fact]
    public async Task Active_Vigorous_enchantment_grants_block_and_tinder_once()
    {
        var card = await AddToHand<RelocateCapital>();
        var enchantment = CardCmd.Enchant<Vigorous>(card, 6);
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;

        await Play(card, enemy);

        Assert.Equal(hp - RelocateCapital.DamageAmount - 6, enemy.CurrentHp);
        Assert.Equal(6, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<TinderPower>(Player.Creature, 6);
        Assert.NotNull(enchantment);
        Assert.Equal(EnchantmentStatus.Disabled, enchantment.Status);

        await CardPileCmd.Add(card, PileType.Hand);
        await Play(card, enemy);
        Assert.Equal(hp - 2 * RelocateCapital.DamageAmount - 6, enemy.CurrentHp);
        Assert.Equal(6, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<TinderPower>(Player.Creature, 6);
    }

    [Fact]
    public async Task Vigorous_enchantment_and_player_vigor_both_grant_block_and_tinder()
    {
        var card = await AddToHand<RelocateCapital>();
        CardCmd.Enchant<Vigorous>(card, 6);
        await ApplyPower<VigorPower>(Player.Creature, 4);

        await Play(card, EnemyAt(0));

        Assert.Equal(10, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<TinderPower>(Player.Creature, 10);
        Assert.Null(Player.Creature.GetPower<VigorPower>());
    }

    [Fact]
    public async Task Spent_vigor_becomes_block_and_tinder()
    {
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;
        await ApplyPower<VigorPower>(Player.Creature, 4);

        await Play(await AddToHand<RelocateCapital>(), enemy);

        Assert.Equal(hp - RelocateCapital.DamageAmount - 4, enemy.CurrentHp);
        Assert.Equal(4, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<TinderPower>(Player.Creature, 4);
        Assert.Null(Player.Creature.GetPower<VigorPower>());
    }
}
