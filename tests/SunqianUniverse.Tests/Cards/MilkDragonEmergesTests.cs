using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using Squ.Script;
using TestTheSpire;
using Xunit;
namespace Squ.Tests.Cards;

public sealed class MilkDragonEmergesTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<SunqianCharacter>()
        .AddEnemy<BigDummy>().WithSeed("milk-dragon-emerges");

    [Theory]
    [InlineData(false, false, 8)]
    [InlineData(false, true, 8)]
    [InlineData(true, false, 11)]
    [InlineData(true, true, 11)]
    public async Task Immediate_options_apply_without_unlocking_or_activating_scripts(bool upgraded, bool arson, int amount)
    {
        foreach (var existing in Player.PlayerCombatState!.Hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        var attack = await AddToHand<StrikeLongtao>();
        var burningAttack = await AddToHand<FlameStrike>();
        var burningSkill = await AddToHand<BlockFirefighting>();
        var retainedAttack = await AddToHand<FingerSnapStrike>();
        var retainedBurningSkill = await AddToHand<BlockFirefighting>();
        CardCmd.ApplyKeyword(retainedBurningSkill, CardKeyword.Retain);
        var ordinary = await AddToHand<DefendLongtao>();
        var card = await AddToHand<MilkDragonEmerges>();
        if (upgraded) Upgrade(card);
        Assert.Equal(1, card.EnergyCost.GetResolved());
        Assert.Contains("牌；或获得", card.GetDescriptionForPile(PileType.Hand));
        Assert.Equal(CardType.Skill, card.Type);
        Assert.Equal(CardRarity.Token, card.Rarity);
        Assert.False(SlightRevisionSystem.TryGetRevision(card, out _, out _));
        Assert.DoesNotContain(SquKeywords.SlightRevision, card.Keywords);
        Assert.DoesNotContain("稍作修改", card.GetDescriptionForPile(PileType.Hand));
        Assert.Empty(card.HoverTips.OfType<CardHoverTip>());
        Assert.Contains(SquCardTags.Dragon, card.Tags);
        var selector = new ScriptedCardSelector().ThenSelect(options =>
        {
            Assert.Equal(2, options.Count);
            Assert.All(options, option => Assert.Equal(amount, option.DynamicVars["Amount"].IntValue));
            return [options.OfType<MilkDragonOption>().Single(option => option.IsArson == arson)];
        });
        using (UseCardSelector(selector)) await Play(card);
        AssertAllSelectionsConsumed(selector);
        Assert.Equal(amount, arson ? Player.Creature.GetPower<TinderPower>()!.Amount : Player.Creature.GetPower<VigorPower>()!.Amount);
        AssertInPile(attack, arson ? PileType.Hand : PileType.Discard);
        AssertInPile(burningAttack, PileType.Discard);
        AssertInPile(burningSkill, arson ? PileType.Discard : PileType.Hand);
        AssertInPile(retainedAttack, PileType.Hand);
        AssertInPile(retainedBurningSkill, PileType.Hand);
        AssertInPile(ordinary, PileType.Hand);
        AssertInPile(card, PileType.Discard);
        Assert.Empty(ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards);
        Assert.Empty(Player.Creature.Powers.OfType<ScriptPowerTemplate>());
    }

    [Fact]
    public void Only_bowang_is_in_the_reward_pool_and_both_cards_use_the_same_art()
    {
        var milk = ModelDb.Card<MilkDragonEmerges>();
        var script = ModelDb.Card<BowangParadoxScript>();
        var pool = ModelDb.CardPool<SunqianCardPool>();
        var rewards = pool.GetUnlockedCards(Player.UnlockState, Player.RunState.CardMultiplayerConstraint)
            .Select(card => card.Id).ToHashSet();

        Assert.Same(ModelDb.CardPool<TokenCardPool>(), milk.Pool);
        Assert.Same(pool, milk.VisualCardPool);
        Assert.DoesNotContain(milk.Id, rewards);
        Assert.Same(pool, script.Pool);
        Assert.Equal(CardRarity.Uncommon, script.Rarity);
        Assert.Contains(script.Id, rewards);
        Assert.NotEqual(milk.Id, script.Id);
        Assert.Equal("res://images/cards/BowangParadoxScript.png", script.AssetProfile.PortraitPath);
        Assert.Equal(script.AssetProfile.PortraitPath, milk.AssetProfile.PortraitPath);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bowang_directly_previews_both_scripts_without_a_revision(bool upgraded)
    {
        var script = await AddToHand<BowangParadoxScript>();
        if (upgraded) Upgrade(script);
        Assert.False(SlightRevisionSystem.TryGetRevision(script, out _, out _));
        Assert.DoesNotContain("奶龙出山", script.GetDescriptionForPile(PileType.Hand));
        var previews = script.HoverTips.OfType<CardHoverTip>().Select(tip => tip.Card).ToArray();
        Assert.Contains(previews, card => card is BowangParadoxAdvanceScriptRecord);
        Assert.Contains(previews, card => card is BowangParadoxArsonScriptRecord);
        Assert.DoesNotContain(previews, card => card is MilkDragonEmerges);
    }
}
