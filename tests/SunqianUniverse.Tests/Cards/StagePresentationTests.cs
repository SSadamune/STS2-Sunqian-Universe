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
    public void Rapid_moves_blend_from_the_interrupted_pose_and_return_to_idle()
    {
        var start = SpearPose.Idle(1);
        var idle = SpearPose.Idle(2);
        foreach (Gesture move in Enum.GetValues<Gesture>())
        {
            Assert.Equal(start, SpearPose.Sample(move, 0, start, idle));
            var hit = SpearPose.Sample(move, SpearPose.Contact, start, idle);
            Assert.NotEqual(start, hit);
            var end = SpearPose.Sample(move, SpearPose.Duration + .1f, start, idle);
            Assert.True(end.Hip.IsEqualApprox(idle.Hip));
            Assert.True(end.Reach.IsEqualApprox(idle.Reach));
            Assert.Equal(idle.Lean, end.Lean, 5);
            Assert.Equal(idle.Spear, end.Spear, 5);
            Assert.Equal(0, end.Step);
            start = hit;
        }
        Assert.Equal(Gesture.Thrust, SpearPose.For(ModelDb.Card<StrikeLongtao>()));
        Assert.Equal(Gesture.Brace, SpearPose.For(ModelDb.Card<DefendLongtao>()));
        Assert.Equal(Gesture.Sweep, SpearPose.For(ModelDb.Card<ThunderOnStillLake>()));
        Assert.Equal(Gesture.Volley, SpearPose.For(ModelDb.Card<FireNova>()));
        Assert.Equal(Gesture.Flourish, SpearPose.For(ModelDb.Card<SunqianScript>()));
    }

    [Fact]
    public void Fully_blocked_attacks_spark_instead_of_showing_a_damaging_hit()
    {
        foreach (var card in ModelDb.AllCards.Where(CardMotif.Owns))
            Assert.Equal(Effect.Clash, StageEffects.Impact(card, blocked: true));
        Assert.Equal(Effect.Lightning, StageEffects.Impact(ModelDb.Card<ThunderOnStillLake>(), false));
        Assert.Equal(Effect.Cinders, StageEffects.Impact(ModelDb.Card<FlameStrike>(), false));
        Assert.Equal(Effect.Constellation, StageEffects.Impact(ModelDb.Card<StarryNightStrike>(), false));
        Assert.Equal(Effect.Crescent, StageEffects.Impact(ModelDb.Card<MusouAttack>(), false));
        Assert.Equal(Effect.Pierce, StageEffects.Impact(ModelDb.Card<StrikeLongtao>(), false));
    }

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
