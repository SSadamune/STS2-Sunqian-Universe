using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.HoverTips;
using Squ.Cards;
using Squ.Character;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class MetamorphosisTests : SunqianCombatTestSuite
{
    private sealed class FixedProvider(IReadOnlyList<MetamorphosisCandidate> choices)
        : IMetamorphosisCandidateProvider
    {
        public IReadOnlyList<MetamorphosisCandidate> BuildChoices(Squ.Cards.Metamorphosis source, int count) =>
            choices.Take(count).ToArray();
    }

    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("metamorphosis");

    [Fact]
    public void Potentially_useful_is_gold_and_has_a_resource_and_combat_hover_tip()
    {
        var card = ModelDb.Card<Squ.Cards.Metamorphosis>();
        AssertTip(card);
        var upgraded = (Squ.Cards.Metamorphosis)card.ToMutable();
        upgraded.UpgradeInternal();
        AssertTip(upgraded);

        static void AssertTip(CardModel card)
        {
            Assert.Contains("[gold]可能有用[/gold]", card.GetDescriptionForPile(PileType.Deck));
            HoverTip tip = Assert.Single(card.HoverTips.OfType<HoverTip>()
                .Where(tip => tip.Title == "可能有用"));
            Assert.Equal("取决于资源和战况，会出现不同的备选牌。", tip.Description);
        }
    }

    [Fact]
    public async Task Upgrade_adds_selected_upgraded_card_and_records_its_character_pool()
    {
        var silentPool = ModelDb.CardPool<SilentCardPool>();
        CardModel selected = Combat.CreateCard<Neutralize>(Player);
        var candidates = new[]
        {
            new MetamorphosisCandidate(selected, silentPool),
            new MetamorphosisCandidate(Combat.CreateCard<Backflip>(Player), silentPool),
            new MetamorphosisCandidate(Combat.CreateCard<Prepared>(Player), silentPool),
        };
        IMetamorphosisCandidateProvider original = Squ.Cards.Metamorphosis.CandidateProvider;
        Squ.Cards.Metamorphosis.CandidateProvider = new FixedProvider(candidates);
        var selector = new ScriptedCardSelector().ThenSelect(selected);

        try
        {
            using (UseCardSelector(selector))
            {
                await Play(Upgrade(await AddToHand<Squ.Cards.Metamorphosis>()));
            }
        }
        finally
        {
            Squ.Cards.Metamorphosis.CandidateProvider = original;
        }

        AssertAllSelectionsConsumed(selector);
        Assert.True(selected.IsUpgraded);
        AssertInPile(selected, PileType.Hand);
        var power = Assert.IsType<MetamorphosisPower>(Player.Creature.GetPower<MetamorphosisPower>());
        Assert.True(power.HasRecorded(silentPool));
        Assert.Equal(1, power.Amount);
    }

    [Fact]
    public async Task No_candidates_finishes_without_selection_or_power()
    {
        IMetamorphosisCandidateProvider original = Squ.Cards.Metamorphosis.CandidateProvider;
        Squ.Cards.Metamorphosis.CandidateProvider = new FixedProvider([]);
        int handCount = PileType.Hand.GetPile(Player).Cards.Count;

        try
        {
            await Play(await AddToHand<Squ.Cards.Metamorphosis>());
        }
        finally
        {
            Squ.Cards.Metamorphosis.CandidateProvider = original;
        }

        Assert.Equal(handCount, PileType.Hand.GetPile(Player).Cards.Count);
        Assert.Null(Player.Creature.GetPower<MetamorphosisPower>());
    }

    [Fact]
    public async Task Selecting_the_same_character_pool_twice_does_not_increase_record_count()
    {
        var silentPool = ModelDb.CardPool<SilentCardPool>();
        IMetamorphosisCandidateProvider original = Squ.Cards.Metamorphosis.CandidateProvider;
        try
        {
            for (int play = 0; play < 2; play++)
            {
                CardModel selected = Combat.CreateCard<Neutralize>(Player);
                Squ.Cards.Metamorphosis.CandidateProvider = new FixedProvider(
                    [new MetamorphosisCandidate(selected, silentPool)]);
                var selector = new ScriptedCardSelector().ThenSelect(selected);
                using (UseCardSelector(selector))
                {
                    await Play(await AddToHand<Squ.Cards.Metamorphosis>());
                }
                AssertAllSelectionsConsumed(selector);
            }
        }
        finally
        {
            Squ.Cards.Metamorphosis.CandidateProvider = original;
        }

        var power = Assert.IsType<MetamorphosisPower>(Player.Creature.GetPower<MetamorphosisPower>());
        Assert.Equal(1, power.Amount);
        Assert.True(power.HasRecorded(silentPool));
    }
}

public sealed class FoolMetamorphosisTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<SunqianCharacter>().AddEnemy<BigDummy>().AddEnemy<BigDummy>().AddEnemy<BigDummy>()
            .WithSeed("metamorphosis-fool");

    private async Task<MetamorphosisPower> RecordAllOtherCharactersExceptFool()
    {
        var power = (MetamorphosisPower)ModelDb.Power<MetamorphosisPower>().ToMutable();
        foreach (var pool in MetamorphosisCharacterCatalog.GetSupportedPools(Player))
        {
            if (pool.Id != Player.Character.CardPool.Id && pool is not FoolCardPool)
                Assert.True(power.Record(pool));
        }
        await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power, Player.Creature,
            1, Player.Creature, null);
        return Assert.IsType<MetamorphosisPower>(Player.Creature.GetPower<MetamorphosisPower>());
    }

    [Fact]
    public async Task Fool_offers_exactly_eleven_cards_and_prioritizes_sweep_and_stretch()
    {
        await RecordAllOtherCharactersExceptFool();
        await AddToHand<DefendLongtao>();
        var source = await AddToHand<Squ.Cards.Metamorphosis>();
        Type[] expected =
        [
            typeof(WahSweep), typeof(WahKi), typeof(WahTouch), typeof(WahCho), typeof(WahChoKi),
            typeof(KiWhip), typeof(KiChant), typeof(ChoBarbs), typeof(DeepStretch),
            typeof(HiddenRoots), typeof(Bounce),
        ];

        var choices = Squ.Cards.Metamorphosis.CandidateProvider.BuildChoices(source, expected.Length + 1);

        Assert.Equal(expected.Length, choices.Count);
        Assert.All(choices, choice => Assert.IsType<FoolCardPool>(choice.CharacterPool));
        Assert.Equal(expected.ToHashSet(), choices.Select(choice => choice.Card.GetType()).ToHashSet());
        Assert.IsType<WahSweep>(choices[0].Card);
        Assert.IsType<KiChant>(choices[1].Card);
        Assert.True(choices[2].Card is DeepStretch or Bounce);
    }

    [Fact]
    public async Task Consecutive_offers_recheck_energy_and_hand_state()
    {
        await RecordAllOtherCharactersExceptFool();
        var source = await AddToHand<Squ.Cards.Metamorphosis>();
        var provider = Squ.Cards.Metamorphosis.CandidateProvider;
        await PlayerCmd.SetEnergy(3, Player);
        Assert.IsType<WahSweep>(Assert.Single(provider.BuildChoices(source, 1)).Card);

        await AddToHand<DefendLongtao>();
        await PlayerCmd.SetEnergy(0, Player);
        Assert.IsType<WahCho>(Assert.Single(provider.BuildChoices(source, 1)).Card);

        await PlayerCmd.SetEnergy(3, Player);
        Assert.IsType<WahSweep>(Assert.Single(provider.BuildChoices(source, 1)).Card);
    }

    [Fact]
    public async Task Choosing_fool_unlocks_colorless_and_refunds_only_the_first_fool_card_each_turn()
    {
        var power = await RecordAllOtherCharactersExceptFool();
        int before = power.Amount;
        var fool = ModelDb.CardPool<FoolCardPool>();
        Assert.False(power.HasRecorded(fool));
        await AddToHand<DefendLongtao>();
        var source = Upgrade(await AddToHand<Squ.Cards.Metamorphosis>());
        await PlayerCmd.SetEnergy(1, Player);
        var selector = new ScriptedCardSelector().ThenSelect(options => [Assert.IsType<WahCho>(options[0])]);
        using (UseCardSelector(selector))
            await Play(source);
        AssertAllSelectionsConsumed(selector);

        Assert.True(power.HasRecorded(fool));
        Assert.Equal(before + 1, power.Amount);
        Assert.Contains(power.HoverTips.OfType<HoverTip>(), tip => tip.Description.Contains("愚者"));
        var next = Squ.Cards.Metamorphosis.CandidateProvider.BuildChoices(source, 3);
        Assert.Equal(3, next.Count);
        Assert.All(next, choice => Assert.Null(choice.CharacterPool));

        var selected = Assert.Single(PileType.Hand.GetPile(Player).Cards.OfType<WahCho>());
        Assert.True(selected.IsUpgraded);
        Assert.Equal(0, Player.PlayerCombatState!.Energy);
        await Play(selected, EnemyAt(0));
        Assert.Equal(1, Player.PlayerCombatState.Energy);
        var bounce = await AddToHand<Bounce>();
        await Play(bounce);
        Assert.Equal(0, Player.PlayerCombatState.Energy);

        await EndTurn();
        AssertInPile(bounce, PileType.Hand);
        int energy = Player.PlayerCombatState.Energy;
        await Play(bounce);
        Assert.Equal(energy, Player.PlayerCombatState.Energy);
    }
}
