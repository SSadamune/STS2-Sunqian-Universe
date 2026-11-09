using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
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

public sealed class HaughtyGazeTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<LiubeiCharacter>().AddRemotePlayer<LiubeiCharacter>()
            .AddEnemy<BigDummy>().WithSeed("haughty-gaze");
    private static BlockingPlayerChoiceContext Choice() => new();
    private Creature Second => CompanionSummons.GetCompanion(Player, CompanionSummons.SecondBrotherId)!;
    private Task Hurt(Creature creature, int amount) => CreatureCmd.Damage(Choice(), creature, amount,
        ValueProp.Unblockable | ValueProp.Unpowered, null, null);
    private Task Summon(int amount) => CompanionSummons.SummonSpecific(
        Choice(), Player, CompanionSummons.SecondBrotherId, amount, null);

    private Task AttackPlayer(int amount, int hits = 1) => DamageCmd.Attack(amount)
        .FromMonster(EnemyAt(0).Monster!).WithNoAttackerAnim().WithHitCount(hits).Execute(Choice());

    [Theory]
    [InlineData(false, 11)]
    [InlineData(true, 16)]
    public async Task Card_has_requested_stats_summons_second_brother_and_records_the_skill(bool upgraded, int amount)
    {
        var card = await AddToHand<HaughtyGaze>();
        if (upgraded) Upgrade(card);
        Assert.Equal(CardType.Skill, card.Type);
        Assert.Equal(CardRarity.Uncommon, card.Rarity);
        Assert.Equal(2, card.EnergyCost.GetResolved());
        Assert.Contains(ModelDb.CardPool<LiubeiCardPool>().AllCards, entry => entry.Id == card.Id);
        Assert.Equal(amount, card.DynamicVars.Summon.IntValue);
        Assert.Contains($"{amount}", card.GetDescriptionForPile(PileType.Hand));
        Assert.Contains("[gold]二弟[/gold]解锁[gold]逼王无视[/gold]。", card.GetDescriptionForPile(PileType.Hand));
        Assert.Contains(card.HoverTips.OfType<HoverTip>(), tip => tip.Title == "逼王无视");
        await Play(card);
        Assert.Equal(amount, Second.CurrentHp);
        Assert.Equal(amount, Second.MaxHp);
        Assert.True(Second.GetPower<SwaggeringDisregardPower>()!.IsActive);
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
        var record = Assert.Single(CompanionSkillBook.Pile.GetPile(Player).Cards.OfType<CompanionSkillRecord>());
        Assert.Equal("SwaggeringDisregard", record.Skill);
        Assert.Equal(CompanionSummons.SecondBrotherId, record.CompanionId);
        Assert.Contains("逼王无视", record.Title);
        Assert.Contains("[gold]力量[/gold]+1", record.GetDescriptionForPile(CompanionSkillBook.Pile));
    }

    [Fact]
    public async Task Each_attack_against_player_grants_strength_only_to_second_brother()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await AttackPlayer(1);
        await AttackPlayer(3);
        Assert.Equal(2, Second.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
        int enemyHp = EnemyAt(0).CurrentHp;
        await Play(await AddToHand<NominalBrothers>(), EnemyAt(0));
        Assert.Equal(enemyHp - 15, EnemyAt(0).CurrentHp);
    }

    [Fact]
    public async Task Direct_damage_to_companions_and_other_creatures_does_not_trigger_the_skill()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await Hurt(Second, 2);
        await Hurt(Second, 0);
        await Hurt(EnemyAt(0), 3);
        var other = (await CompanionSummons.SummonSpecific(Choice(), Players[1],
            CompanionSummons.SecondBrotherId, 11, null)).Creature!;
        await Hurt(other, 1);
        Assert.Equal(0, Second.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, other.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Damage_redirected_from_the_player_triggers_the_second_brothers_skill()
    {
        await Play(await AddToHand<HaughtyGaze>());
        int hp = Player.Creature.CurrentHp;
        await AttackPlayer(2);
        Assert.Equal(hp, Player.Creature.CurrentHp);
        Assert.Equal(9, Second.CurrentHp);
        Assert.Equal(1, Second.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Repeated_card_plays_add_hp_but_do_not_duplicate_the_skill_or_its_gains()
    {
        await PlayerCmd.SetEnergy(4, Player);
        await Play(await AddToHand<HaughtyGaze>());
        await Play(await AddToHand<HaughtyGaze>());
        Assert.Equal(22, Second.MaxHp);
        Assert.Single(Second.Powers.OfType<SwaggeringDisregardPower>());
        Assert.Single(CompanionSkillBook.Pile.GetPile(Player).Cards.OfType<CompanionSkillRecord>());
        await AttackPlayer(1);
        Assert.Equal(1, Second.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Death_and_revival_restore_all_strength_even_when_the_skill_is_inactive()
    {
        await CompanionSkills.UnlockForCompanion<SharedLifePower>(Choice(), Player, CompanionSummons.SecondBrotherId);
        await CompanionSkills.UnlockForCompanion<SpareTheYoungAndOldPower>(Choice(), Player, CompanionSummons.SecondBrotherId);
        await Play(await AddToHand<HaughtyGaze>());
        var skill = Second.GetPower<SwaggeringDisregardPower>()!;
        Assert.Equal(20, skill.RequiredMaxHp);
        Assert.False(skill.IsActive);
        await AttackPlayer(1);
        Assert.Equal(0, Second.GetPowerAmount<StrengthPower>());
        await Summon(9);
        Assert.True(skill.IsActive);
        await PowerCmd.Apply<StrengthPower>(Choice(), Second, 4, Player.Creature, null);
        await AttackPlayer(1);
        await AttackPlayer(1);
        Assert.Equal(6, Second.GetPowerAmount<StrengthPower>());
        await Hurt(Second, 100);
        Assert.True(Second.IsDead);
        await Summon(7);
        Assert.Same(skill, Second.GetPower<SwaggeringDisregardPower>());
        Assert.False(skill.IsActive);
        Assert.Equal(6, Second.GetPowerAmount<StrengthPower>());
        await AttackPlayer(1);
        await Summon(13);
        Assert.True(skill.IsActive);
        Assert.Equal(6, Second.GetPowerAmount<StrengthPower>());
        await Summon(1);
        Assert.Equal(6, Second.GetPowerAmount<StrengthPower>());
        await AttackPlayer(1);
        Assert.Equal(7, Second.GetPowerAmount<StrengthPower>());
        await CreatureCmd.Kill(Second, force: true);
        await Summon(20);
        Assert.Equal(7, Second.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
    }

    [Theory]
    [InlineData(CompanionSummons.SecondBrotherId, 4, 5)]
    [InlineData(CompanionSummons.ThirdBrotherId, 4, 5)]
    [InlineData(CompanionSummons.OstyId, 4, 5)]
    [InlineData(CompanionSummons.SecondBrotherId, -2, 5)]
    [InlineData(CompanionSummons.SecondBrotherId, 4, 0)]
    [InlineData(CompanionSummons.SecondBrotherId, 0, 0)]
    public async Task Summons_restore_only_positive_death_stats_once_and_replace_them_on_each_death(
        string id, int strength, int vigor)
    {
        var pet = (await CompanionSummons.SummonSpecific(Choice(), Player, id, 12, null)).Creature!;
        await PowerCmd.Apply<StrengthPower>(Choice(), pet, strength, Player.Creature, null);
        await PowerCmd.Apply<VigorPower>(Choice(), pet, vigor, Player.Creature, null);
        await CreatureCmd.Kill(pet, force: true);
        await CompanionSummons.SummonSpecific(Choice(), Player, id, 8, null);
        int retainedStrength = Math.Max(0, strength);
        Assert.Equal(retainedStrength, pet.GetPowerAmount<StrengthPower>());
        Assert.Equal(vigor, pet.GetPowerAmount<VigorPower>());
        await CompanionSummons.SummonSpecific(Choice(), Player, id, 2, null);
        Assert.Equal(retainedStrength, pet.GetPowerAmount<StrengthPower>());
        Assert.Equal(vigor, pet.GetPowerAmount<VigorPower>());
        // Spend all retained stats before dying again: old snapshots must not return.
        if (retainedStrength > 0) await PowerCmd.Apply<StrengthPower>(Choice(), pet, -retainedStrength, pet, null);
        if (vigor > 0) await PowerCmd.Remove(pet.GetPower<VigorPower>()!);
        await CreatureCmd.Kill(pet, force: true);
        await CompanionSummons.SummonSpecific(Choice(), Player, id, 8, null);
        Assert.Equal(0, pet.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, pet.GetPowerAmount<VigorPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<StrengthPower>());
        Assert.Equal(0, Player.Creature.GetPowerAmount<VigorPower>());
    }

    [Fact]
    public async Task Fully_blocked_attack_grants_strength_once_after_all_hits()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await CreatureCmd.GainBlock(Player.Creature, 20, ValueProp.Move, null);
        int hp = Second.CurrentHp;
        await AttackPlayer(2, 3);
        Assert.Equal(hp, Second.CurrentHp);
        Assert.Equal(1, Second.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Attack_grants_strength_when_die_for_you_is_disabled()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await PowerCmd.Apply<ActuallyNotClosePower>(Choice(), Second, 1, Player.Creature, null);
        int hp = Player.Creature.CurrentHp;
        await AttackPlayer(2);
        Assert.Equal(hp - 2, Player.Creature.CurrentHp);
        Assert.Equal(11, Second.CurrentHp);
        Assert.Equal(1, Second.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Attack_killing_second_brother_does_not_grant_strength()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await AttackPlayer(11);
        Assert.True(Second.IsDead);
        await Summon(8);
        Assert.Equal(0, Second.GetPowerAmount<StrengthPower>());
    }

    [Fact]
    public async Task Non_attack_hp_loss_to_player_does_not_grant_strength()
    {
        await Play(await AddToHand<HaughtyGaze>());
        await Hurt(Player.Creature, 1);
        Assert.Equal(0, Second.GetPowerAmount<StrengthPower>());
    }
}
