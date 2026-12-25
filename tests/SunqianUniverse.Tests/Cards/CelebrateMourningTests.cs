using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class CelebrateMourningTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("celebrate-mourning");

    [Fact]
    public async Task Own_exhaust_creates_one_sadness_per_power_stack()
    {
        await Play(await AddToHand<CelebrateMourning>());
        await Play(await AddToHand<CelebrateMourning>());
        CardTestAssertions.AssertPowerAmount<CelebrateMourningPower>(Player.Creature, 2);

        await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), await AddToHand<DefendIronclad>());

        Assert.Equal(
            2,
            PileType.Hand.GetPile(Player).Cards.OfType<Sadness>().Count());
    }

    [Fact]
    public async Task End_of_turn_transforms_sadness_to_joy_and_removes_power()
    {
        await Play(await AddToHand<CelebrateMourning>());
        await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), await AddToHand<DefendIronclad>());
        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Sadness>());

        await EndTurn();

        Assert.Empty(PileType.Hand.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Joy>());
        Assert.Null(Player.Creature.GetPower<CelebrateMourningPower>());
    }

    [Fact]
    public async Task Ethereal_exhaust_at_end_of_turn_is_transformed_after_it_resolves()
    {
        await Play(await AddToHand<CelebrateMourning>());
        await AddToHand<BenevolenceRighteousnessDualSwords>();

        await EndTurn();

        Assert.Empty(PileType.Hand.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Joy>());
        Assert.Null(Player.Creature.GetPower<CelebrateMourningPower>());
    }

    [Fact]
    public async Task Full_hand_sadness_in_discard_is_transformed_at_end_of_turn()
    {
        await Play(await AddToHand<CelebrateMourning>());
        CardModel exhaustSource = await AddCardToPile<DefendIronclad>(PileType.Discard);
        while (PileType.Hand.GetPile(Player).Cards.Count < CardPile.MaxCardsInHand)
        {
            await AddCardToPile<DefendIronclad>(PileType.Hand);
        }

        await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), exhaustSource);

        Assert.Single(PileType.Discard.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Equal(CardPile.MaxCardsInHand, PileType.Hand.GetPile(Player).Cards.Count);

        await EndTurn();

        Assert.Empty(PileType.Discard.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Single(PileType.Discard.GetPile(Player).Cards.OfType<Joy>());
        Assert.Null(Player.Creature.GetPower<CelebrateMourningPower>());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task Joy_grants_energy_draws_one_and_exhausts(bool upgraded, int energy)
    {
        var joy = await AddToHand<Joy>();
        if (upgraded) Upgrade(joy);
        var draw = await AddToDrawPileTop<DefendIronclad>();
        int before = Player.PlayerCombatState!.Energy;
        await Play(joy);
        Assert.Equal(before + energy, Player.PlayerCombatState.Energy);
        AssertInPile(draw, PileType.Hand);
        AssertInPile(joy, PileType.Exhaust);
    }

    [Fact]
    public async Task Upgrade_grants_retain()
    {
        CelebrateMourning upgraded = Upgrade(await AddToHand<CelebrateMourning>());

        Assert.Contains(CardKeyword.Retain, upgraded.Keywords);
    }
}

public sealed class CelebrateMourningMultiplayerTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle
            .AddPlayer<Ironclad>(1)
            .AddPlayer<Silent>(2)
            .LocalNetId(1)
            .AddEnemy<BigDummy>()
            .WithSeed("celebrate-mourning-multiplayer");

    [Fact]
    public async Task Player_power_converts_all_players_sadness_but_ally_exhaust_does_not_trigger()
    {
        Player ally = PlayerWithNetId(2);
        await Play(await AddToHand<CelebrateMourning>(Player));
        await AddToHand<Sadness>(Player);
        await AddToHand<Sadness>(ally);
        var allyDraw = PileType.Draw.GetPile(ally);
        await AddCardToPile<Sadness>(PileType.Draw, owner: ally);
        var between = await AddCardToPile<DefendSilent>(PileType.Draw, owner: ally);
        await AddCardToPile<Sadness>(PileType.Draw, owner: ally);
        int betweenIndex = Array.IndexOf(allyDraw.Cards.ToArray(), between);

        await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), await AddToHand<DefendIronclad>(ally));

        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Single(PileType.Hand.GetPile(ally).Cards.OfType<Sadness>());

        CelebrateMourningPower power = Assert.IsType<CelebrateMourningPower>(
            Player.Creature.GetPower<CelebrateMourningPower>());
        await power.AfterSideTurnEnd(
            new BlockingPlayerChoiceContext(),
            CombatSide.Player,
            [Player.Creature, ally.Creature]);

        Assert.Empty(PileType.Hand.GetPile(Player).Cards.OfType<Sadness>());
        Assert.Empty(PileType.Hand.GetPile(ally).Cards.OfType<Sadness>());
        Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<Joy>());
        Assert.Single(PileType.Hand.GetPile(ally).Cards.OfType<Joy>());
        Assert.IsType<Joy>(allyDraw.Cards[betweenIndex - 1]);
        Assert.Same(between, allyDraw.Cards[betweenIndex]);
        Assert.IsType<Joy>(allyDraw.Cards[betweenIndex + 1]);
        Assert.Null(Player.Creature.GetPower<CelebrateMourningPower>());
    }
}
