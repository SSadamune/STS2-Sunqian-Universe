using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class HumanoidTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<LiubeiCharacter>().AddRemotePlayer<LiubeiCharacter>().AddEnemy<BigDummy>().AddEnemy<BigDummy>().WithSeed("mental-pollution");
    private static BlockingPlayerChoiceContext Choice() => new();
    private Creature Third => CompanionSummons.GetCompanion(Player, CompanionSummons.ThirdBrotherId)!;
    private Task Hit(Creature dealer, Creature target, int amount) =>
        CreatureCmd.Damage(Choice(), target, amount, ValueProp.Unblockable | ValueProp.Unpowered, dealer);

    [Theory]
    [InlineData(false, 8)]
    [InlineData(true, 11)]
    public async Task Card_pays_self_harm_then_summons_and_unlocks_skill(bool upgraded, int hp)
    {
        var card = await AddToHand<Humanoid>();
        if (upgraded) Upgrade(card);
        Assert.Equal("类人生物" + (upgraded ? "+" : ""), card.Title);
        Assert.Equal(1, card.EnergyCost.Canonical);
        Assert.Equal(0, card.EnergyCost.GetResolved());
        Assert.Equal(CardType.Skill, card.Type);
        Assert.Equal(CardRarity.Common, card.Rarity);
        Assert.Equal(4, card.SelfHarmAmount);
        var lines = card.GetDescriptionForPile(PileType.Hand).Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Contains("自残", lines[0]);
        Assert.Contains("召唤", lines[0]);
        Assert.Contains("三弟", lines[0]);
        Assert.Contains("精神污染", lines[1]);
        int before = Player.Creature.CurrentHp;
        await Play(card);
        var after = card.GetDescriptionForPile(PileType.Discard);
        Assert.DoesNotContain("自残", after);
        Assert.StartsWith("[gold]召唤[/gold]", after);
        Assert.Equal(before - 4, Player.Creature.CurrentHp);
        Assert.Equal(hp, Third.MaxHp);
        Assert.True(Third.GetPower<MentalPollutionPower>()!.IsActive);
        Assert.Contains(CompanionSkillBook.Pile.GetPile(Player).Cards.OfType<CompanionSkillRecord>(),
            entry => entry.Skill == "MentalPollution" && entry.CompanionId == CompanionSummons.ThirdBrotherId);
    }

    [Fact]
    public async Task Damage_and_burning_each_stack_one_strength_loss_and_expire_only_at_enemy_turn_end()
    {
        await Play(await AddToHand<Humanoid>());
        var enemy = EnemyAt(0);
        await PowerCmd.Apply<StrengthPower>(Choice(), enemy, 5, enemy, null);
        await Hit(Third, enemy, 2);
        await PowerCmd.Apply<BurningPower>(Choice(), enemy, 3, Third, null);
        await PowerCmd.Apply<BurningPower>(Choice(), enemy, 2, Third, null);
        Assert.Equal(2, enemy.GetPowerAmount<StrengthPower>());
        Assert.Equal(3, enemy.GetPowerAmount<MentalPollutionStrengthDownPower>());
        var reduction = enemy.GetPower<MentalPollutionStrengthDownPower>()!;
        await reduction.AfterSideTurnEnd(Choice(), CombatSide.Player, [Player.Creature, Third]);
        Assert.Equal(2, enemy.GetPowerAmount<StrengthPower>());
        Assert.Equal(3, enemy.GetPowerAmount<MentalPollutionStrengthDownPower>());
        await reduction.AfterSideTurnEnd(Choice(), CombatSide.Enemy, [EnemyAt(0), EnemyAt(1)]);
        Assert.Equal(5, enemy.GetPowerAmount<StrengthPower>());
        Assert.False(enemy.HasPower<MentalPollutionStrengthDownPower>());
    }

    [Fact]
    public async Task Other_sources_zero_damage_and_allied_targets_do_not_trigger()
    {
        await Play(await AddToHand<Humanoid>());
        var enemy = EnemyAt(0);
        await Hit(Third, enemy, 0);
        await Hit(Player.Creature, enemy, 2);
        await PowerCmd.Apply<BurningPower>(Choice(), enemy, 2, Player.Creature, null);
        await Hit(Third, Player.Creature, 1);
        Assert.Equal(0, enemy.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Existing_companion_burning_keeps_player_modifiers_and_triggers_skill()
    {
        await Play(await AddToHand<Humanoid>());
        await PowerCmd.Apply<GoodFirePower>(Choice(), Player.Creature, 100, Player.Creature, null);
        await CompanionSkills.UnlockForCompanion<HardToRestrainPower>(Choice(), Player, CompanionSummons.ThirdBrotherId);
        await CompanionSummons.SummonSpecific(Choice(), Player, CompanionSummons.ThirdBrotherId, 2, null);
        await PowerCmd.Apply<TinderPower>(Choice(), Player.Creature, 2, Player.Creature, null);
        await Third.GetPower<HardToRestrainPower>()!.ExecuteEffect(Choice(), HardToRestrainPower.Effect.Burn);
        var target = Assert.Single(new[] { EnemyAt(0), EnemyAt(1) }.Where(enemy => enemy.HasPower<BurningPower>()));
        Assert.Equal(8, target.GetPowerAmount<BurningPower>());
        Assert.Equal(-1, target.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Later_skill_waits_for_hp_threshold_and_survives_death_without_duplication()
    {
        await CompanionSkills.UnlockForCompanion<SharedLifePower>(Choice(), Player, CompanionSummons.ThirdBrotherId);
        await Play(await AddToHand<Humanoid>());
        await Hit(Third, EnemyAt(0), 1);
        Assert.Equal(0, EnemyAt(0).GetPowerAmount<StrengthPower>());
        await CompanionSummons.SummonSpecific(Choice(), Player, CompanionSummons.ThirdBrotherId, 2, null);
        await Hit(Third, EnemyAt(0), 1);
        Assert.Equal(-1, EnemyAt(0).GetPowerAmount<StrengthPower>());
        await CreatureCmd.Kill(Third, force: true);
        await CompanionSummons.SummonSpecific(Choice(), Player, CompanionSummons.ThirdBrotherId, 10, null);
        await Hit(Third, EnemyAt(0), 1);
        Assert.Equal(-2, EnemyAt(0).GetPowerAmount<StrengthPower>());
        Assert.Single(Third.Powers.OfType<MentalPollutionPower>());
    }

    [Fact]
    public async Task Insufficient_hp_uses_one_energy_without_self_harm()
    {
        await CreatureCmd.SetCurrentHp(Player.Creature, 4);
        var card = await AddToHand<Humanoid>();
        Assert.Equal(1, card.EnergyCost.GetResolved());
        int energy = Player.PlayerCombatState!.Energy;
        await Play(card);
        Assert.Equal(4, Player.Creature.CurrentHp);
        Assert.Equal(energy - 1, Player.PlayerCombatState.Energy);
        Assert.Equal(8, Third.CurrentHp);
    }

    [Fact]
    public async Task Damage_and_burning_on_players_and_companions_never_weaken_allies()
    {
        await Play(await AddToHand<Humanoid>());
        var second = (await CompanionSummons.SummonSpecific(Choice(), Player,
            CompanionSummons.SecondBrotherId, 12, null)).Creature!;
        foreach (var ally in new[] { Player.Creature, Players[1].Creature, second, Third })
        {
            await Hit(Third, ally, 1);
            await PowerCmd.Apply<BurningPower>(Choice(), ally, 1, Third, null);
            await MentalPollutionPower.ApplyBurning(Choice(), Third, ally, 1, null);
            Assert.Equal(0, ally.GetPowerAmount<StrengthPower>());
            Assert.False(ally.HasPower<MentalPollutionStrengthDownPower>());
        }
    }
}
