using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class ArmInjuryWindmillTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("arm-injury-windmill");

    [Fact]
    public async Task Stretch_adds_block_only_to_the_next_block_card()
    {
        await ApplyPower<StretchPower>(Player.Creature, 4);
        await Play(await AddToHand<StrikeIronclad>(), EnemyAt(0));
        var defend = await AddToHand<DefendIronclad>();
        int block = defend.DynamicVars.Block.IntValue;
        await Play(defend);
        Assert.Equal(block + 4, Player.Creature.Block);
        Assert.Null(Player.Creature.GetPower<StretchPower>());
        await Play(await AddToHand<DefendIronclad>());
        Assert.Equal(2 * block + 4, Player.Creature.Block);
    }

    [Theory]
    [InlineData(false, 2, 3)]
    [InlineData(true, 3, 4)]
    public async Task Draws_cards_and_grants_vigor_stretch_and_a_wound(bool upgraded, int drawCount, int amount)
    {
        var next = await AddToDrawPileTop<StrikeLongtao>();
        var draws = new CardModel[drawCount];
        for (int i = 0; i < drawCount; i++)
            draws[i] = await AddToDrawPileTop<DefendLongtao>();
        var card = await AddToHand<ArmInjuryWindmill>();
        if (upgraded) Upgrade(card);

        await Play(card);

        Assert.All(draws, drawn => AssertInPile(drawn, PileType.Hand));
        AssertInPile(next, PileType.Draw);
        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Wound>());
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, amount);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, amount);
        Assert.Null(Player.Creature.GetPower<DexterityPower>());
        Assert.Null(Player.Creature.GetPower<StrengthPower>());
    }
}
