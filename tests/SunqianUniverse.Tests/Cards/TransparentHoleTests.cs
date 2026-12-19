using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Cards;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class TransparentHoleTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) => battle.Player<Ironclad>().AddEnemy<BigDummy>().WithSeed("transparent-hole");

    [Fact]
    public async Task Energy_X_cascades_against_a_lone_enemy_with_twenty_five_percent_growth()
    {
        var enemy = EnemyAt(0);
        int hp = enemy.CurrentHp;
        int x = Player.PlayerCombatState!.Energy;
        Assert.Equal(3, x);

        await Play(await AddToHand<TransparentHole>());

        Assert.Equal(hp - 7 - 8 - 10, enemy.CurrentHp);
    }
}

public sealed class TransparentHoleVolleyTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<Ironclad>().AddEnemy<BigDummy>().AddEnemy<BigDummy>().WithSeed("hole-volleys");

    [Fact]
    public async Task Three_energy_hits_both_enemies_in_two_waves()
    {
        int first = EnemyAt(0).CurrentHp, second = EnemyAt(1).CurrentHp;
        await Play(await AddToHand<TransparentHole>());
        Assert.Equal(first - 7 - 8, EnemyAt(0).CurrentHp);
        Assert.Equal(second - 7 - 8, EnemyAt(1).CurrentHp);
    }

    [Fact]
    public async Task Losing_a_target_extends_the_cascade_for_the_survivor()
    {
        var survivor = EnemyAt(1);
        int hp = survivor.CurrentHp;
        await CreatureCmd.SetCurrentHp(EnemyAt(0), 1);
        await Play(await AddToHand<TransparentHole>());
        Assert.Equal(hp - 7 - 8 - 10, survivor.CurrentHp);
    }
}
