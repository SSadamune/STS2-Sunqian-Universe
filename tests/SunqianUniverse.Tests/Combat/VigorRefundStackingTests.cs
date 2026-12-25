using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using Squ.Cards;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Combat;

public sealed class VigorRefundStackingTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().AddEnemy<BigDummy>().WithSeed("vigor-refund-stacking");

    [Theory]
    [InlineData(true, false, false, false, 0, 6)]
    [InlineData(false, true, false, false, 0, 6)]
    [InlineData(false, false, true, false, 0, 0)]
    [InlineData(false, false, true, true, 0, 6)]
    [InlineData(true, true, true, true, 4, 30)]
    public async Task Vigorous_enchantment_is_refunded_as_player_vigor(
        bool dancing, bool grunt, bool headsman, bool kill, int openingVigor, int expected)
    {
        if (headsman) await Play(await AddToHand<HeadsmanScript>(), EnemyAt(1));
        if (dancing) await ApplyPower<KeepVigorPower>(Player.Creature, 1);
        if (Player.Creature.GetPower<VigorPower>() is { } initial) await PowerCmd.Remove(initial);
        if (openingVigor > 0) await ApplyPower<VigorPower>(Player.Creature, openingVigor);
        await PlayerCmd.SetEnergy(10, Player);
        var victim = EnemyAt(0);
        if (kill) await CreatureCmd.SetCurrentHp(victim, 1);
        CardModel attack = grunt
            ? await AddToHand<GruntScript>() : await AddToHand<StrikeIronclad>();
        var enchantment = CardCmd.Enchant<Vigorous>(attack, 6);

        await Play(attack, victim);

        Assert.Equal(expected, Player.Creature.GetPower<VigorPower>()?.Amount ?? 0);
        Assert.NotNull(enchantment);
        Assert.Equal(EnchantmentStatus.Disabled, enchantment.Status);
        if (dancing) Assert.Null(Player.Creature.GetPower<KeepVigorPower>());
    }

    [Theory]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, true, true, true)]
    public async Task Each_effect_independently_refunds_the_spent_vigor_on_a_kill(
        bool dancing, bool grunt, bool headsman, bool headsmanFirst)
    {
        await Prepare(dancing, headsman, headsmanFirst);
        var victim = EnemyAt(0);
        await CreatureCmd.SetCurrentHp(victim, 1);
        if (grunt) await Play(await AddToHand<GruntScript>(), victim);
        else await Play(await AddToHand<StrikeIronclad>(), victim);
        int refunds = (dancing ? 1 : 0) + (grunt ? 1 : 0) + (headsman ? 1 : 0);
        Assert.True(victim.IsDead);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 4 * refunds);
        if (dancing) Assert.Null(Player.Creature.GetPower<KeepVigorPower>());
        Assert.Equal(headsman ? 10 : 10 - (grunt ? 2 : 1), Player.PlayerCombatState!.Energy);
    }

    [Fact]
    public async Task Vigorous_replay_refunds_once_after_the_last_strike()
    {
        await ApplyPower<KeepVigorPower>(Player.Creature, 2);
        await ApplyPower<VigorAmplificationPower>(Player.Creature, 1);
        await ApplyPower<BenevolenceRighteousnessDualSwordsPower>(Player.Creature, 1);
        var strike = await AddToHand<StrikeIronclad>();
        CardCmd.Enchant<Vigorous>(strike, 6);
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;

        await Play(strike, enemy);

        Assert.Equal(hp - 2 * strike.DynamicVars.Damage.IntValue - 12, enemy.CurrentHp);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 6);
        CardTestAssertions.AssertPowerAmount<KeepVigorPower>(Player.Creature, 1);
        Assert.Null(Player.Creature.GetPower<VigorAmplificationPower>());
    }

    [Fact]
    public async Task Headsman_does_not_add_a_refund_without_a_kill()
    {
        await Prepare(dancing: true, headsman: true, headsmanFirst: true);
        await Play(await AddToHand<GruntScript>(), EnemyAt(0));
        Assert.True(EnemyAt(0).IsAlive);
        CardTestAssertions.AssertPowerAmount<VigorPower>(Player.Creature, 8);
        Assert.Equal(8, Player.PlayerCombatState!.Energy);
    }

    private async Task Prepare(bool dancing, bool headsman, bool headsmanFirst)
    {
        await PlayerCmd.SetEnergy(20, Player);
        if (headsman && headsmanFirst) await Play(await AddToHand<HeadsmanScript>(), EnemyAt(1));
        if (dancing) await Play(await AddToHand<KeepPlayingKeepDancing>());
        if (headsman && !headsmanFirst) await Play(await AddToHand<HeadsmanScript>(), EnemyAt(1));
        await PowerCmd.Remove(Player.Creature.GetPower<VigorPower>()!);
        await ApplyPower<VigorPower>(Player.Creature, 4);
        await PlayerCmd.SetEnergy(10, Player);
    }
}
