using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class LinkToHeavenTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("link-to-heaven");

    [Theory]
    [InlineData(false, CardType.Attack, 3, 0, 0)]
    [InlineData(true, CardType.Skill, 0, 2, 0)]
    [InlineData(true, CardType.Power, 0, 0, 1)]
    public async Task Scry_exhausts_only_the_selected_card_and_grants_its_reward(
        bool upgraded, CardType type, int vigor, int stretch, int energy)
    {
        var card = await AddToHand<LinkToHeaven>();
        if (upgraded) Upgrade(card);
        Assert.Equal(1, card.EnergyCost.GetResolved());
        Assert.DoesNotContain(CardKeyword.Innate, card.Keywords);
        int scry = upgraded ? 5 : 3;
        var description = card.GetDescriptionForPile(PileType.Hand);
        Assert.Contains($"[gold]预见[/gold]{scry}。", description);
        Assert.Contains("[gold]活力[/gold]", description);
        Assert.Contains("[gold]拉伸[/gold]", description);
        await Play(card);
        var power = Assert.IsType<LinkToHeavenPower>(Player.Creature.GetPower<LinkToHeavenPower>());
        Assert.Equal(scry, power.Amount);

        await CardPileCmd.Add(PileType.Draw.GetPile(Player).Cards.ToArray(), PileType.Discard);
        for (int i = 0; i < 2; i++)
        {
            await AddToDrawPileTop<StrikeIronclad>();
            await AddToDrawPileTop<DefendIronclad>();
            await AddToDrawPileTop<SunqianUniverse>();
        }
        var draw = PileType.Draw.GetPile(Player).Cards.ToArray();
        var selected = draw.Take(scry).Last(c => c.Type == type);
        int before = Player.PlayerCombatState!.Energy;
        var selector = new ScriptedCardSelector().ThenSelect(options =>
        {
            Assert.Equal(draw.Take(scry), options.ToArray());
            return [selected];
        });
        using (UseCardSelector(selector))
            await power.BeforeHandDrawLate(Player, new BlockingPlayerChoiceContext(), Combat);

        AssertAllSelectionsConsumed(selector);
        AssertInPile(selected, PileType.Exhaust);
        Assert.All(draw.Except([selected]), kept => AssertInPile(kept, PileType.Draw));
        Assert.Equal(vigor, Player.Creature.GetPowerAmount<VigorPower>());
        Assert.Equal(stretch, Player.Creature.GetPowerAmount<StretchPower>());
        Assert.Equal(before + energy, Player.PlayerCombatState.Energy);
        Assert.Null(Player.Creature.GetPower<StrengthPower>());
        Assert.Null(Player.Creature.GetPower<DexterityPower>());
    }
}
