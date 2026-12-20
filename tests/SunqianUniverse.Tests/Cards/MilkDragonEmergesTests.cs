using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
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
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<LiubeiCharacter>()
        .AddEnemy<BigDummy>().WithSeed("milk-dragon-emerges");

    [Theory]
    [InlineData("zhs", "并丢弃所有非[gold]保留[/gold]的[gold]攻击[/gold]牌；或者获得")]
    [InlineData("eng", "and discard all [gold]Attacks[/gold] without [gold]Retain[/gold]; or gain")]
    public void Milk_dragon_description_uses_the_discard_and_alternative_wording(string language, string expected)
    {
        using JsonDocument table = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(
            $"res://sunqian-universe/localization/{language}/cards.json"));
        string text = table.RootElement
            .GetProperty("SUNQIAN_UNIVERSE_CARD_MILK_DRAGON_EMERGES.description")
            .GetString()!;
        Assert.Contains(expected, text);
        Assert.DoesNotContain("{SlightRevisionText}", text);
        Assert.DoesNotContain(language == "zhs" ? "选择一项：" : "Choose one:", text);
    }

    [Theory]
    [InlineData(false, false, 8)]
    [InlineData(false, true, 8)]
    [InlineData(true, false, 11)]
    [InlineData(true, true, 11)]
    public async Task Immediate_options_apply_without_unlocking_or_activating_scripts(bool upgraded, bool arson, int amount)
    {
        foreach (var existing in Player.PlayerCombatState!.Hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        var attack = await AddToHand<StrikeLiubei>();
        var burningAttack = await AddToHand<FlameStrike>();
        var burningSkill = await AddToHand<BlockFirefighting>();
        var retainedAttack = await AddToHand<FingerSnapStrike>();
        var retainedBurningSkill = await AddToHand<BlockFirefighting>();
        CardCmd.ApplyKeyword(retainedBurningSkill, CardKeyword.Retain);
        var ordinary = await AddToHand<DefendLiubei>();
        var card = await AddToHand<MilkDragonEmerges>();
        if (upgraded) Upgrade(card);
        Assert.Equal(1, card.EnergyCost.GetResolved());
        Assert.Contains("牌；或者获得", card.GetDescriptionForPile(PileType.Hand));
        Assert.Equal(CardType.Skill, card.Type);
        Assert.Equal(CardRarity.Uncommon, card.Rarity);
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
    public async Task Dragon_tag_triggers_after_the_option_has_finished_discarding_attacks()
    {
        await CompanionSummons.SummonSpecific(new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext(),
            Player, CompanionSummons.SecondBrotherId, 10, null);
        await Play(await AddToHand<DragonEmperorMarch>());
        var earlier = Assert.Single(Player.PlayerCombatState!.Hand.Cards.OfType<EmperorsMarch>());
        var selector = new ScriptedCardSelector().ThenSelectWhere(option => option is MilkDragonAdvance);
        using (UseCardSelector(selector)) await Play(await AddToHand<MilkDragonEmerges>());
        AssertInPile(earlier, PileType.Discard);
        Assert.Single(Player.PlayerCombatState.Hand.Cards.OfType<EmperorsMarch>());
    }

    [Fact]
    public void Both_cards_are_exclusive_to_their_own_pool_and_share_the_same_art()
    {
        var milk = ModelDb.Card<MilkDragonEmerges>();
        var script = ModelDb.Card<BowangParadoxScript>();
        var actor = ModelDb.CardPool<SunqianCardPool>();
        var prisoner = ModelDb.CardPool<LiubeiCardPool>();
        Assert.Same(prisoner, milk.Pool);
        Assert.Same(actor, script.Pool);
        Assert.Contains(milk, prisoner.AllCards);
        Assert.DoesNotContain(milk, actor.AllCards);
        Assert.Contains(script, actor.AllCards);
        Assert.DoesNotContain(script, prisoner.AllCards);
        Assert.Equal(CardRarity.Uncommon, script.Rarity);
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
