using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Cards;
using Squ.Patches;
using Squ.Powers;
using Squ.Script;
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
            await ScriptSystem.UnlockOrUpgradeAsync<GuanYuCivilVer>(context, form, GuanDiForm.BaseReward, activate: false);
            await ScriptSystem.UnlockOrUpgradeAsync<GuanYuMartialVer>(context, form, GuanDiForm.BaseReward, activate: false);
            var servant = await AddToHand<ServantScript>();
            await ScriptSystem.UnlockOrUpgradeAsync<ServantScriptRecord>(context, servant, 1, activate: false);
        }
        using (RunManager.Instance.CardSelectorStack.PushSelector(Player, new VakuuCardSelector()))
            await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), form, null).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(Player.Creature.GetPower<GuanYuCivilVerPower>());
        Assert.Null(Player.Creature.GetPower<GuanYuMartialVerPower>());
        Assert.Equal(existingRecords ? 2 : 1, Player.Creature.Powers.OfType<ScriptPowerTemplate>().Count());
        Assert.Equal(existingRecords, Player.Creature.GetPower<ScriptServantPower>() is not null);
        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<ScriptRecordCardTemplate>().ToArray();
        Assert.Equal(existingRecords ? (1, 2) : (1, 1), ScriptSystem.GetSelectionBounds(Player, records));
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
        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards;
        var civil = Assert.Single(records.OfType<GuanYuCivilVer>());
        var martial = Assert.Single(records.OfType<GuanYuMartialVer>());
        Assert.Equal(2, records.Count);
        Assert.True(civil.CountsTowardActivationLimit);
        Assert.True(martial.CountsTowardActivationLimit);
        Assert.False(civil.ShouldShowInCardLibrary);
        Assert.False(martial.ShouldShowInCardLibrary);
        Assert.Equal(upgraded ? 6 : 4, civil.StoredAmount);
        Assert.Equal(upgraded ? 6 : 4, martial.StoredAmount);
        Assert.Equal(2, ScriptSystem.GetActivationLimit(Player));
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
        Assert.Equal(3, ScriptSystem.GetActivationLimit(Player));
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
    [InlineData(false, 4)]
    [InlineData(true, 6)]
    public async Task Civil_grants_stretch_then_counts_all_block_and_carries_the_remainder(bool upgraded, int reward)
    {
        var form = await AddToHand<GuanDiForm>();
        if (upgraded) Upgrade(form);
        await PlayForm(form);
        var power = Player.Creature.GetPower<GuanYuCivilVerPower>()!;
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, reward);
        Assert.Equal(8, power.Remaining);
        await CreatureCmd.GainBlock(Player.Creature, 7, ValueProp.Unpowered, null);
        Assert.Null(Player.Creature.GetPower<VigorPower>());
        Assert.Equal(1, power.Remaining);
        await EndTurn();
        Assert.Equal(1, power.Remaining);

        await CreatureCmd.GainBlock(Player.Creature, 12, ValueProp.Unpowered, null);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 2 * reward);
        Assert.Equal(5, power.Remaining);
        await CreatureCmd.GainBlock(Player.Creature, 5, ValueProp.Unpowered, null);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 3 * reward);
        Assert.Equal(8, power.Remaining);
        await ScriptSystem.InvalidateScriptsAsync(Player.Creature);
        await CreatureCmd.GainBlock(Player.Creature, 8, ValueProp.Unpowered, null);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 3 * reward);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 6)]
    public async Task Martial_grants_vigor_then_counts_attack_damage_including_blocked_hits(bool upgraded, int reward)
    {
        await SetupMartial(upgraded);
        var power = Player.Creature.GetPower<GuanYuMartialVerPower>()!;
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, reward);
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), EnemyAt(0), 10,
            ValueProp.Unpowered, Player.Creature);
        Assert.Equal(12, power.Remaining);

        await CreatureCmd.GainBlock(EnemyAt(0), 20, ValueProp.Unpowered, null);
        await Play(await AddToHand<StrikeIronclad>(), EnemyAt(0));
        Assert.Equal(12 - (6 + reward) % 12, power.Remaining);
        await Play(Upgrade(await AddToHand<ThunderOnStillLake>()));
        int total = 6 + reward + 4 * 5;
        Assert.Equal(12 - total % 12, power.Remaining);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, total / 12 * reward);
    }

    [Fact]
    public async Task Musou_spends_only_the_stretch_it_started_with_and_keeps_new_martial_rewards()
    {
        await SetupMartial();
        await ApplyPower<StretchPower>(Player.Creature, 2);
        var musou = await AddToHand<MusouAttack>();
        await Play(musou);
        Assert.Equal(21, musou.DynamicVars.Damage.IntValue);
        // Two hits of 21 + 4 Vigor leave two damage toward the next trigger.
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, 16);
        Assert.Equal(10, Player.Creature.GetPower<GuanYuMartialVerPower>()!.Remaining);
    }

    [Fact]
    public async Task Active_record_and_both_icon_labels_refresh_and_clear_on_switch()
    {
        await PlayForm(Upgrade(await AddToHand<GuanDiForm>()));
        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards;
        var civil = records.OfType<GuanYuCivilVer>().Single();
        var martial = records.OfType<GuanYuMartialVer>().Single();
        string Body(CardModel record) => record.GetDescriptionForPile(ScriptSystem.ScriptCollectionPile);
        static string Tooltip(NPower node) => node.Model.HoverTips.OfType<HoverTip>().First().Description;
        Assert.DoesNotContain("还差", Body(martial));
        Assert.Contains("\n（还差8点格挡触发）", Body(civil));
        var icon = NPower.Create(Player.Creature.GetPower<GuanYuCivilVerPower>()!);
        var paper = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(icon);
        NGame.Instance.AddChild(paper);
        try
        {
            var reward = icon.GetNode<Label>("%AmountLabel");
            var remaining = icon.GetNode<Label>(GuanYuPowerBadgePatch.BadgeName);
            Assert.Equal("6", reward.Text);
            Assert.Equal("8", remaining.Text);
            Assert.Contains("\n（还差8点格挡触发）", Tooltip(icon));
            Assert.True(remaining.Visible);
            Assert.True(remaining.Position.Y + remaining.Size.Y <= reward.Position.Y);
            await CreatureCmd.GainBlock(Player.Creature, 11, ValueProp.Unpowered, null);
            Assert.Equal("5", remaining.Text);
            Assert.Contains("\n（还差5点格挡触发）", Tooltip(icon));
            Assert.Equal("6", reward.Text);
            paper.Model = civil;
            paper.UpdateVisuals(ScriptSystem.ScriptCollectionPile, CardPreviewMode.Normal);
            Assert.Contains("（还差5点格挡触发）", paper.GetNode<RichTextLabel>("%DescriptionLabel").GetParsedText());

            icon.Model = Player.Creature.GetPower<VigorPower>()!;
            Assert.False(remaining.Visible);
            await Activate<GuanYuMartialVer>();
            icon.Model = Player.Creature.GetPower<GuanYuMartialVerPower>()!;
            Assert.Equal("12", remaining.Text);
            Assert.Contains("\n（还差12点攻击伤害触发）", Tooltip(icon));
            Assert.True(remaining.Visible);
            Assert.True(remaining.Size.X >= remaining.GetMinimumSize().X);
            Assert.DoesNotContain("还差", Body(civil));
            Assert.Contains("\n（还差12点攻击伤害触发）", Body(martial));
            // 6 活力来自文关羽的格挡触发，另 6 点来自武关羽的激活。
            await PlayerCmd.SetEnergy(1, Player);
            await Play(await AddToHand<StrikeIronclad>(), EnemyAt(0));
            Assert.Equal("6", remaining.Text);
            Assert.Contains("\n（还差6点攻击伤害触发）", Tooltip(icon));
            Assert.Contains("\n（还差6点攻击伤害触发）", Body(martial));
            icon.Model = Player.Creature.GetPower<StretchPower>()!;
            await Activate<GuanYuCivilVer>();
            Assert.Contains("\n（还差5点格挡触发）", Body(civil));
            Assert.DoesNotContain("还差", Body(martial));
            await CreatureCmd.GainBlock(Player.Creature, 5, ValueProp.Unpowered, null);
            CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 6);
            Assert.Contains("\n（还差8点格挡触发）", Body(civil));
            await Activate<GuanYuMartialVer>();
            icon.Model = Player.Creature.GetPower<GuanYuMartialVerPower>()!;
            Assert.Equal("6", remaining.Text);
            Assert.Contains("\n（还差6点攻击伤害触发）", Tooltip(icon));
        }
        finally
        {
            icon.Free();
            paper.Free();
        }
    }

    [Fact]
    public async Task Reselecting_an_upgraded_script_preserves_progress_but_uses_the_new_reward()
    {
        await PlayerCmd.SetEnergy(10, Player);
        await PlayForm(await AddToHand<GuanDiForm>());
        await CreatureCmd.GainBlock(Player.Creature, 3, ValueProp.Unpowered, null);
        await Activate<GuanYuMartialVer>();
        await CreatureCmd.GainBlock(Player.Creature, 7, ValueProp.Unpowered, null);
        var civil = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<GuanYuCivilVer>().Single();
        Assert.Equal(3, civil.Accumulated);
        Assert.Equal(3, Assert.IsType<GuanYuCivilVer>(CardModel.FromSerializable(civil.ToSerializable())).Accumulated);

        await PlayForm(await AddToHand<GuanDiForm>());
        var power = Player.Creature.GetPower<GuanYuCivilVerPower>()!;
        Assert.Equal(5, power.Remaining);
        Assert.Equal(6, power.Amount);
        CardTestAssertions.AssertPowerAmount<StretchPower>(Player.Creature, 10);
        await CreatureCmd.GainBlock(Player.Creature, 5, ValueProp.Unpowered, null);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 10);
        Assert.Equal(8, power.Remaining);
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
        var records = ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<ScriptRecordCardTemplate>().ToArray();
        var civil = records.OfType<GuanYuCivilVer>().Single();
        var martial = records.OfType<GuanYuMartialVer>().Single();
        var servant = records.OfType<ServantScriptRecord>().Single();
        Assert.Equal((1, 2), ScriptSystem.GetSelectionBounds(Player, records));
        Assert.True(ScriptSystem.IsValidActiveSelection(Player, [servant, civil]));
        Assert.True(ScriptSystem.IsValidActiveSelection(Player, [servant, martial]));
        Assert.False(ScriptSystem.IsValidActiveSelection(Player, [civil, martial]));
        var anotherRegular = Combat.CreateCard<ExecutionCommanderScriptRecord>(Player);
        Assert.False(ScriptSystem.IsValidActiveSelection(Player, [servant, anotherRegular, civil]));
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
            .Take(ScriptSystem.GetActivationLimit(Player)).ToArray());
        using (UseCardSelector(selector)) await Play(card);
        AssertAllSelectionsConsumed(selector);
    }

    private async Task Activate<TRecord>() where TRecord : ScriptRecordCardTemplate =>
        await ScriptSystem.ActivatePlayedScriptAsync(new BlockingPlayerChoiceContext(), Player,
            ScriptSystem.ScriptCollectionPile.GetPile(Player).Cards.OfType<TRecord>().Single());

    private async Task SetupMartial(bool upgraded = false)
    {
        await PlayerCmd.SetEnergy(10, Player);
        var card = await AddToHand<GuanDiForm>();
        if (upgraded) Upgrade(card);
        var selector = new ScriptedCardSelector().ThenSelectWhere(candidate => candidate is GuanYuMartialVer);
        using (UseCardSelector(selector)) await Play(card);
        AssertAllSelectionsConsumed(selector);
    }
}
