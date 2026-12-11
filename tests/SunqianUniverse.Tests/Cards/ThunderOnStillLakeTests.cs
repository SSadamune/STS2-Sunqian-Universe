using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Audio;
using Squ.Tests.Relics;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class ThunderOnStillLakeTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("thunder-on-still-lake");

    [Fact]
    public async Task Vigorous_multi_hit_charges_each_waiting_card_once_and_disabled_replay_gives_no_charge()
    {
        var thunder = await AddToHand<ThunderOnStillLake>();
        var balance = await AddToHand<WorkLifeBalance>();
        var attack = await AddToHand<TwoWordPoetScript>();
        CardCmd.Enchant<Vigorous>(attack, 3);
        await ApplyPower<VigorPower>(Player.Creature, 2);

        await Play(attack, EnemyAt(0));
        Assert.Equal(ThunderOnStillLake.CanonicalDamage + 5, thunder.DynamicVars.Damage.IntValue);
        Assert.Equal(WorkLifeBalance.CanonicalBlock + 5, balance.DynamicVars.Block.IntValue);

        await CardPileCmd.Add(attack, PileType.Hand);
        await Play(attack, EnemyAt(0));
        Assert.Equal(ThunderOnStillLake.CanonicalDamage + 5, thunder.DynamicVars.Damage.IntValue);
        Assert.Equal(WorkLifeBalance.CanonicalBlock + 5, balance.DynamicVars.Block.IntValue);
    }

    [Fact]
    public async Task Playing_charged_card_hits_twice_then_resets_damage_and_cost()
    {
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;
        var thunder = Upgrade(await AddToHand<ThunderOnStillLake>());
        await ApplyPower<VigorPower>(Player.Creature, 3);
        await Play(await AddToHand<StrikeLongtao>(), enemy);
        int hpAfterChargingAttack = enemy.CurrentHp;
        int chargedDamage = thunder.DynamicVars.Damage.IntValue;
        await PlayerCmd.GainEnergy(ThunderOnStillLake.UpgradedCost, Player);

        await Play(thunder);

        Assert.True(hpAfterChargingAttack < hp);
        Assert.Equal(
            hpAfterChargingAttack - chargedDamage * ThunderOnStillLake.CanonicalHits,
            enemy.CurrentHp);
        Assert.Equal(ThunderOnStillLake.UpgradedDamage, thunder.DynamicVars.Damage.IntValue);
        Assert.Equal(ThunderOnStillLake.UpgradedCost, thunder.EnergyCost.GetResolved());
    }

    [Fact]
    public async Task Charge_sounds_distinguish_spent_vigor_from_attack_cost_reduction()
    {
        var thunder = await AddToHand<ThunderOnStillLake>();
        TestSquSfxPlayPatch.BeginCapture();
        try
        {
            await ApplyPower<VigorPower>(Player.Creature, 3);
            Assert.DoesNotContain(SquSfx.ThunderOnStillLakeVigorChargeEvent, TestSquSfxPlayPatch.Events);
            await Play(await AddToHand<StrikeLongtao>(), EnemyAt(0));
            Assert.Equal(1, TestSquSfxPlayPatch.Events.Count(path => path == SquSfx.ThunderOnStillLakeVigorChargeEvent));
            Assert.DoesNotContain(SquSfx.ThunderOnStillLakeCostReductionEvent, TestSquSfxPlayPatch.Events);
            await DamageCmd.Attack(1).FromMonster(EnemyAt(0).Monster!).WithNoAttackerAnim().Execute(null);
            Assert.Equal(1, TestSquSfxPlayPatch.Events.Count(path => path == SquSfx.ThunderOnStillLakeCostReductionEvent));
            Assert.Equal(ThunderOnStillLake.CanonicalCost - 1, thunder.EnergyCost.GetResolved());
        }
        finally { TestSquSfxPlayPatch.EndCapture(); }
    }

    [Fact]
    public async Task Spent_vigor_charges_damage_while_the_card_waits_in_hand()
    {
        var thunder = Upgrade(await AddToHand<ThunderOnStillLake>());
        await ApplyPower<VigorPower>(Player.Creature, 3);

        await Play(await AddToHand<StrikeLongtao>(), EnemyAt(0));

        Assert.Equal(ThunderOnStillLake.UpgradedCost, thunder.EnergyCost.GetResolved());
        Assert.Equal(ThunderOnStillLake.UpgradedDamage + 3, thunder.DynamicVars.Damage.IntValue);
    }
}
