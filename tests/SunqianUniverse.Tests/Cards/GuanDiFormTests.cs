using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class GuanDiFormTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().AddEnemy<BigDummy>().WithSeed("guan-di-scripts");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Vakuu_auto_play_selects_legal_scripts_without_waiting_for_manual_selection(bool existingRecords)
    {
        var form = await AddToHand<GuanDiForm>();
        if (existingRecords)
        {
            var context = new BlockingPlayerChoiceContext();
            await Squ.Script.ScriptSystem.UnlockOrUpgradeAsync<GuanYuCivilVer>(context, form, GuanDiForm.BasePercent, activate: false);
            await Squ.Script.ScriptSystem.UnlockOrUpgradeAsync<GuanYuMartialVer>(context, form, GuanDiForm.BasePercent, activate: false);
            var servant = await AddToHand<ServantScript>();
            await Squ.Script.ScriptSystem.UnlockOrUpgradeAsync<ServantScriptRecord>(context, servant, 1, activate: false);
        }
        using (RunManager.Instance.CardSelectorStack.PushSelector(Player, new VakuuCardSelector()))
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), form, null).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(Player.Creature.GetPower<GuanYuCivilVerPower>());
        Assert.Null(Player.Creature.GetPower<GuanYuMartialVerPower>());
        Assert.Equal(existingRecords ? 2 : 1, Player.Creature.Powers.OfType<ScriptPowerTemplate>().Count());
        Assert.Equal(existingRecords, Player.Creature.GetPower<ScriptServantPower>() is not null);
        var records = Squ.Script.ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<ScriptRecordCardTemplate>().ToArray();
        Assert.Equal(existingRecords ? (1, 2) : (1, 1), Squ.Script.ScriptSystem.GetSelectionBounds(Player, records));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Play_adds_both_scripts_and_one_activation_slot(bool upgraded)
    {
        var sunqian = await AddToDrawPileTop<SunqianScript>();
        var card = await AddToHand<GuanDiForm>();
        if (upgraded) Upgrade(card);
        Assert.Equal(3, card.EnergyCost.GetResolved());
        var selector = new ScriptedCardSelector().ThenSelectWhere(candidate => candidate is GuanYuCivilVer);
        using (UseCardSelector(selector)) { await Play(card); }
        AssertAllSelectionsConsumed(selector);
        Assert.Equal(1, selector.SelectionRequestCount);
        Assert.DoesNotContain(SquCardTags.Script, card.Tags);
        Assert.DoesNotContain(SquKeywords.Script, card.Keywords);
        var records = Squ.Script.ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards;
        var civil = Assert.Single(records.OfType<GuanYuCivilVer>());
        var martial = Assert.Single(records.OfType<GuanYuMartialVer>());
        Assert.Equal(2, records.Count);
        Assert.True(civil.CountsTowardActivationLimit);
        Assert.True(martial.CountsTowardActivationLimit);
        Assert.False(civil.ShouldShowInCardLibrary);
        Assert.False(martial.ShouldShowInCardLibrary);
        Assert.Equal(upgraded ? 50 : 35, civil.StoredAmount);
        Assert.Equal(upgraded ? 50 : 35, martial.StoredAmount);
        Assert.Equal(2, Squ.Script.ScriptSystem.GetActivationLimit(Player));
        AssertOnlyScript<GuanYuCivilVerPower>();
        AssertInPile(sunqian, PileType.Draw);
        Assert.Equal(0, Player.Creature.Block);
    }

    [Fact]
    public async Task Form_and_full_regular_slots_coexist_and_switching_forms_only_removes_the_other_form()
    {
        await PlayerCmd.SetEnergy(10, Player);
        await Play(await AddToHand<ServantScript>());
        await PlayForm(await AddToHand<GuanDiForm>());
        await Activate<GuanYuCivilVer>();
        Assert.NotNull(Player.Creature.GetPower<ScriptServantPower>());
        await Play(await AddToHand<SunqianScript>());
        Assert.Equal(3, Squ.Script.ScriptSystem.GetActivationLimit(Player));
        Assert.Equal(3, Player.Creature.Powers.OfType<ScriptPowerTemplate>().Count());
        await Activate<GuanYuMartialVer>();
        Assert.Null(Player.Creature.GetPower<GuanYuCivilVerPower>());
        Assert.NotNull(Player.Creature.GetPower<GuanYuMartialVerPower>());
        Assert.NotNull(Player.Creature.GetPower<ScriptServantPower>());
        Assert.NotNull(Player.Creature.GetPower<ScriptSunqianPower>());
        var selector = new ScriptedCardSelector().ThenSelectWhere(card => card is ServantScriptRecord);
        using (UseCardSelector(selector)) { await Play(await AddToHand<GruntScript>(), EnemyAt(0)); }
        AssertAllSelectionsConsumed(selector);
        Assert.NotNull(Player.Creature.GetPower<GuanYuMartialVerPower>());
        Assert.Null(Player.Creature.GetPower<ScriptServantPower>());
        Assert.Equal(3, Player.Creature.Powers.OfType<ScriptPowerTemplate>().Count());
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 4)]
    public async Task Civil_converts_each_skill_block_gain_to_vigor(bool upgraded, int expectedVigor)
    {
        await PlayerCmd.SetEnergy(10, Player);
        var form = await AddToHand<GuanDiForm>();
        if (upgraded) Upgrade(form);
        await PlayForm(form);
        Assert.Null(Player.Creature.GetPower<DexterityPower>());
        await CreatureCmd.GainBlock(Player.Creature, 7, ValueProp.Unpowered, null);
        await Play(await AddToHand<ThrowHimOut>(), EnemyAt(0));
        Assert.Null(Player.Creature.GetPower<VigorPower>());

        int blockBefore = Player.Creature.Block;
        await Play(Upgrade(await AddToHand<WorkLifeBalance>()));
        Assert.Equal(blockBefore + 10, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, expectedVigor);

        await Squ.Script.ScriptSystem.InvalidateScriptsAsync(Player.Creature);
        await Play(await AddToHand<DefendIronclad>());
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, expectedVigor);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public async Task Martial_counts_each_hit_on_each_enemy_including_fully_blocked_damage(
        bool upgraded, int expectedStretch)
    {
        await PlayerCmd.SetEnergy(10, Player);
        var form = await AddToHand<GuanDiForm>();
        if (upgraded) Upgrade(form);
        await PlayForm(form);
        await Activate<GuanYuMartialVer>();
        Assert.Null(Player.Creature.GetPower<StrengthPower>());
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), EnemyAt(0), 10,
            ValueProp.Unpowered, Player.Creature);
        Assert.Null(Player.Creature.GetPower<StretchPower>());

        await CreatureCmd.GainBlock(EnemyAt(0), 10, ValueProp.Unpowered, null);
        int hp = EnemyAt(0).CurrentHp;
        await Play(Upgrade(await AddToHand<ThunderOnStillLake>()));
        Assert.Equal(hp, EnemyAt(0).CurrentHp);
        Assert.Equal(0, EnemyAt(0).Block);
        Assert.Equal(0, Player.Creature.Block);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, expectedStretch);

        await Squ.Script.ScriptSystem.InvalidateScriptsAsync(Player.Creature);
        await Play(await AddToHand<StrikeIronclad>(), EnemyAt(0));
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, expectedStretch);
    }

    [Fact]
    public async Task Musou_spends_only_the_stretch_it_started_with_and_keeps_new_martial_rewards()
    {
        await SetupMartial();
        await ApplyPower<StretchPower>(Player.Creature, 2);
        var musou = await AddToHand<MusouAttack>();
        await Play(musou);
        Assert.Equal(21, musou.DynamicVars.Damage.IntValue);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, 14);
    }

    [Fact]
    public async Task Next_turn_keeps_the_script_without_a_form_choice_or_automatic_martial_bonus()
    {
        await SetupMartial();
        var selector = new ScriptedCardSelector();
        using (UseCardSelector(selector)) { await EndTurn(); }
        Assert.Equal(0, selector.SelectionRequestCount);
        Assert.NotNull(Player.Creature.GetPower<GuanYuMartialVerPower>());
        Assert.Null(Player.Creature.GetPower<VigorAmplificationPower>());
    }

    [Fact]
    public async Task Selection_allows_regular_scripts_plus_one_form_and_replaces_conflicting_form_on_click()
    {
        var relic = (Squ.Relics.BoxLunchRelic)ModelDb.Relic<Squ.Relics.BoxLunchRelic>().ToMutable();
        Player.AddRelicInternal(relic, silent: true);
        await PlayerCmd.SetEnergy(10, Player);
        await Play(await AddToHand<ServantScript>());
        await PlayForm(await AddToHand<GuanDiForm>());
        var records = Squ.Script.ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<ScriptRecordCardTemplate>().ToArray();
        var civil = records.OfType<GuanYuCivilVer>().Single();
        var martial = records.OfType<GuanYuMartialVer>().Single();
        var servant = records.OfType<ServantScriptRecord>().Single();
        Assert.Equal((1, 2), Squ.Script.ScriptSystem.GetSelectionBounds(Player, records));
        Assert.True(Squ.Script.ScriptSystem.IsValidActiveSelection(Player, [servant, civil]));
        Assert.True(Squ.Script.ScriptSystem.IsValidActiveSelection(Player, [servant, martial]));
        Assert.False(Squ.Script.ScriptSystem.IsValidActiveSelection(Player, [civil, martial]));
        var anotherRegular = Combat.CreateCard<ExecutionCommanderScriptRecord>(Player);
        Assert.False(Squ.Script.ScriptSystem.IsValidActiveSelection(Player, [servant, anotherRegular, civil]));
        Assert.Same(servant, Squ.Patches.CardGridSelectionRotation.FindScriptConstraintRemoval(
            new CardModel[] { servant, civil }, anotherRegular, new CardModel[] { servant, civil }));
        Assert.Same(civil, Squ.Patches.CardGridSelectionRotation.FindScriptConstraintRemoval(
            new CardModel[] { servant, civil }, martial, new CardModel[] { servant, civil }));
        var selector = new ScriptedCardSelector().ThenSelect(servant, civil);
        using (UseCardSelector(selector))
        {
            Assert.True(await relic.ReselectFromScriptCollectionAsync());
        }
        AssertAllSelectionsConsumed(selector);
        Assert.Equal(0, relic.RemainingSwitchesThisTurn);
        Assert.NotNull(Player.Creature.GetPower<GuanYuCivilVerPower>());
        Assert.NotNull(Player.Creature.GetPower<ScriptServantPower>());
        Assert.Null(Player.Creature.GetPower<GuanYuMartialVerPower>());
    }

    private async Task PlayForm(GuanDiForm card)
    {
        var selector = new ScriptedCardSelector().ThenSelect(options => options
            .Where(record => record is not GuanYuMartialVer)
            .Take(Squ.Script.ScriptSystem.GetActivationLimit(Player)).ToArray());
        using (UseCardSelector(selector)) await Play(card);
        AssertAllSelectionsConsumed(selector);
    }

    private async Task Activate<TRecord>() where TRecord : ScriptRecordCardTemplate =>
        await Squ.Script.ScriptSystem.ActivatePlayedScriptAsync(new BlockingPlayerChoiceContext(), Player,
            Squ.Script.ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<TRecord>().Single());

    private async Task SetupMartial()
    {
        await PlayerCmd.SetEnergy(10, Player);
        await PlayForm(await AddToHand<GuanDiForm>());
        await Activate<GuanYuMartialVer>();
    }
}
