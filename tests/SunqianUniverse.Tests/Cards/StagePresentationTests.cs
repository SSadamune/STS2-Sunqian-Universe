using MegaCrit.Sts2.Core.Models;
using StrikeIronclad = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Cards;
using Squ.Character;
using Squ.Presentation;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class StagePresentationTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<SunqianCharacter>().AddEnemy<BigDummy>().WithSeed("stage-presentation");

    [Fact]
    public void Seals_work_without_an_owner_and_survive_card_copies()
    {
        Assert.False(CardMotif.Owns(null));
        Assert.False(CardMotif.Owns(ModelDb.Card<StrikeIronclad>()));
        var cards = ModelDb.AllCards.Where(CardMotif.Owns).ToList();
        Assert.Contains(cards, card => card is StrikeLongtao);
        Assert.Contains(cards, card => card is NextOfKin);
        foreach (var card in cards)
        {
            Motif seal = CardMotif.For(card);
            Assert.Equal(seal, CardMotif.For(card.ToMutable()));
            if (card is ScriptCardTemplate or ScriptRecordCardTemplate)
                Assert.Equal(Motif.Scroll, seal);
            if (card is ChargeCardTemplate)
                Assert.Equal(Motif.Bolt, seal);
            if (card is FamilyCardTemplate)
                Assert.Equal(Motif.Knot, seal);
        }
        Assert.Equal(Motif.Brush, CardMotif.For(ModelDb.Card<FireNova>()));
        Assert.Equal(Motif.Brush, CardMotif.For(ModelDb.Card<FireMeteorShower>()));
        Assert.Equal(Motif.Fire, CardMotif.For(ModelDb.Card<FlameStrike>()));
    }
}
