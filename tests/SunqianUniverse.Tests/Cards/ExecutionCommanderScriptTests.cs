using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Audio;
using Squ.Cards;
using Squ.Powers;
using Squ.Tests.Relics;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class ExecutionCommanderScriptTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle)
    {
        battle
            .Player<Ironclad>()
            .AddEnemy<BigDummy>()
            .WithSeed("sunqian-execution-commander-script");
    }

    [Fact]
    public void ExecutionCommanderScript_upgrade_preview_highlights_seventy_five_percent()
    {
        var card = Combat.CreateCard<ExecutionCommanderScript>(Player);
        card.UpgradePreviewType = CardUpgradePreviewType.Deck;
        card.UpgradeInternal();
        var record = Assert.Single(card.HoverTips.OfType<CardHoverTip>()
            .Select(tip => tip.Card).OfType<ExecutionCommanderScriptRecord>());
        Assert.Equal(75, record.StoredAmount);
        Assert.Contains("[green]75[/green]", record.GetDescriptionForUpgradePreview());
    }

    [Fact]
    public async Task ExecutionCommanderScript_generates_two_salvos_and_applies_bonus()
    {
        var card = await AddToHand<ExecutionCommanderScript>();

        await PlayAndActivateScript(card);

        Assert.Equal(
            ExecutionCommanderScript.GeneratedStrikeCount,
            PileType.Hand.GetPile(Player).Cards.OfType<SalvoStrike>().Count());
        CardTestAssertions.AssertPowerAmount<ScriptExecutionCommanderPower>(
            Player.Creature,
            ExecutionCommanderScript.BaseBonusPercent);
        AssertOnlyScript<ScriptExecutionCommanderPower>();
    }

    [Fact]
    public async Task Loose_arrows_plays_once_per_boosted_card_even_with_multiple_hits_and_replays()
    {
        await PlayAndActivateScript(await AddToHand<ExecutionCommanderScript>());
        await ApplyPower<LoudSecretPlotPower>(Player.Creature, 1);
        var attack = Upgrade(await AddToHand<ThunderOnStillLake>());
        await PlayerCmd.GainEnergy(2 * ThunderOnStillLake.UpgradedCost, Player);
        var enemy = EnemyAt(0);

        TestSquSfxPlayPatch.BeginCapture();
        try
        {
            attack.DynamicVars.Damage.UpdateCardPreview(attack, CardPreviewMode.Normal, enemy, true);
            await Play(await AddToHand<StrikeLongtao>(), enemy);
            Assert.DoesNotContain(SquSfx.ExecutionerLooseArrowsEvent, TestSquSfxPlayPatch.Events);

            for (int play = 1; play <= 2; play++)
            {
                if (play == 2) await CardPileCmd.Add(attack, PileType.Hand);
                int hp = enemy.CurrentHp;
                await Play(attack);
                // 两段攻击各受 50% 加成，且大声密谋额外结算一次。
                Assert.Equal(7 * ThunderOnStillLake.CanonicalHits * 2, hp - enemy.CurrentHp);
                Assert.Equal(play, TestSquSfxPlayPatch.Events.Count(path => path == SquSfx.ExecutionerLooseArrowsEvent));
            }
        }
        finally { TestSquSfxPlayPatch.EndCapture(); }
    }

    [Fact]
    public async Task Upgraded_script_adds_seventy_five_percent_to_the_record()
    {
        await PlayAndActivateScript(Upgrade(await AddToHand<ExecutionCommanderScript>()));

        CardTestAssertions.AssertPowerAmount<ScriptExecutionCommanderPower>(
            Player.Creature,
            ExecutionCommanderScript.UpgradedBonusPercent);
        Assert.Equal(75, ExecutionCommanderScript.UpgradedBonusPercent);
    }
}

public sealed class ExecutionCommanderScriptTargetTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().AddEnemy<BigDummy>()
            .WithSeed("execution-commander-targets");

    [Fact]
    public async Task Salvo_keeps_its_own_sound_and_only_calls_loose_arrows_against_a_lone_enemy()
    {
        await PlayAndActivateScript(await AddToHand<ExecutionCommanderScript>());
        var salvos = PileType.Hand.GetPile(Player).Cards.OfType<SalvoStrike>().ToArray();
        TestSquSfxPlayPatch.BeginCapture();
        try
        {
            await Play(salvos[0]);
            Assert.DoesNotContain(SquSfx.ExecutionerLooseArrowsEvent, TestSquSfxPlayPatch.Events);
            await CreatureCmd.Kill(EnemyAt(1), force: true);
            int hp = EnemyAt(0).CurrentHp;
            await Play(salvos[1]);
            Assert.Equal(15, hp - EnemyAt(0).CurrentHp);
            Assert.Equal(2, TestSquSfxPlayPatch.Events.Count(path => path == SquSfx.ArrowCurtainEvent));
            Assert.Equal(1, TestSquSfxPlayPatch.Events.Count(path => path == SquSfx.ExecutionerLooseArrowsEvent));
        }
        finally { TestSquSfxPlayPatch.EndCapture(); }
    }
}
