using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StrikeIronclad = MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad;
using Vanilla = MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Patches;
using Squ.Powers;
using Squ.Presentation;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class StagePresentationTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<SunqianCharacter>().AddEnemy<BigDummy>().WithSeed("stage-presentation");

    [Fact]
    public async Task Remote_choice_only_borrows_a_card_that_stays_in_play()
    {
        var power = await AddToHand<FarmingGeneral>();
        await CardPileCmd.Add(power, PileType.Play);
        Assert.False(MultiplayerCardChoiceVisualPatch.CanBorrowCard(power));

        var skill = await AddToHand<VoiceChange>();
        Assert.False(MultiplayerCardChoiceVisualPatch.CanBorrowCard(skill));
        await CardPileCmd.Add(skill, PileType.Play);
        Assert.True(MultiplayerCardChoiceVisualPatch.CanBorrowCard(skill));
        await CardPileCmd.Add(skill, PileType.Discard);
        Assert.False(MultiplayerCardChoiceVisualPatch.CanBorrowCard(skill));
    }

    [Fact]
    public async Task Script_halos_follow_active_powers_and_clear_individually()
    {
        var hero = Player.Creature;
        await ApplyPower<ScriptServantPower>(hero, 1);
        await ApplyPower<ScriptGruntPower>(hero, 1);
        var pair = StageAura.Read(hero.Powers).Scripts!;
        Assert.Equal(2, pair.Count);
        Assert.NotEqual(pair[0].Line, pair[1].Line);
        Assert.NotEqual(pair[0].Ink, pair[1].Ink);

        await PowerCmd.Remove(hero.GetPower<ScriptServantPower>()!);
        var remaining = Assert.Single(StageAura.Read(hero.Powers).Scripts!);
        Assert.Equal(StageAura.StyleFor(ModelDb.Power<ScriptGruntPower>()), remaining);
        await PowerCmd.Remove(hero.GetPower<ScriptGruntPower>()!);
        Assert.Null(StageAura.Read(hero.Powers).Scripts);
    }

    [Fact]
    public void Script_halos_share_one_shader_until_returning_to_the_menu()
    {
        static Godot.ShaderMaterial MaterialFor(HaloLine line)
        {
            var parent = new Godot.Node2D();
            try
            {
                _ = new ScriptHalo(parent, new(line, Godot.Colors.Aqua, Godot.Colors.White));
                return (Godot.ShaderMaterial)parent.GetChild<Godot.Node2D>(0).Material;
            }
            finally
            {
                parent.Free();
            }
        }

        try
        {
            using var first = MaterialFor(HaloLine.Orbit);
            using var second = MaterialFor(HaloLine.Seal);
            Assert.NotSame(first, second);
            var shared = first.Shader;
            Assert.True(Godot.GodotObject.IsInstanceValid(shared));
            Assert.Same(shared, second.Shader);

            StageWarmup.Release();
            Assert.False(Godot.GodotObject.IsInstanceValid(shared));
            using var next = MaterialFor(HaloLine.Orbit);
            Assert.True(Godot.GodotObject.IsInstanceValid(next.Shader));
            Assert.NotSame(shared, next.Shader);
        }
        finally
        {
            StageWarmup.Release();
        }
    }

    [Fact]
    public void Script_halos_have_distinct_palettes_and_independent_motion()
    {
        var styles = ModelDb.AllPowers.OfType<ScriptPowerTemplate>().Select(StageAura.StyleFor).ToList();
        Assert.NotEmpty(styles);
        Assert.Equal(styles.Count, styles.Distinct().Count());
        var low = ScriptHalo.Sample(0, 0);
        var high = ScriptHalo.Sample(ScriptHalo.LiftPeriod / 2, 0);
        var nextLow = ScriptHalo.Sample(ScriptHalo.LiftPeriod, 0);
        Assert.Equal(0f, low.Lift, 5);
        Assert.Equal(1f, high.Lift, 5);
        Assert.Equal(low.Lift, nextLow.Lift, 5);
        Assert.NotEqual(low.Scale, nextLow.Scale);
        var rising = ScriptHalo.Sample(ScriptHalo.LiftPeriod / 4, 0);
        var falling = ScriptHalo.Sample(ScriptHalo.LiftPeriod / 4, MathF.PI);
        Assert.Equal(rising.Lift, falling.Lift, 5);
        Assert.True(rising.Tilt * falling.Tilt < 0);
    }

    [Fact]
    public async Task Persistent_effects_follow_each_creature_and_clear_independently()
    {
        var hero = Player.Creature;
        var enemy = EnemyAt(0);
        await ApplyPower<TinderPower>(hero, 3);
        await ApplyPower<BurningPower>(enemy, 5);
        await ApplyPower<IronChainPower>(enemy, 1);
        Assert.True(StageAura.Read(hero.Powers).Tinder);
        Assert.False(StageAura.Read(hero.Powers).Chained);
        Assert.Equal(0, StageAura.Read(hero.Powers).Burning);
        Assert.Equal(5, StageAura.Read(enemy.Powers).Burning);
        Assert.True(StageAura.Read(enemy.Powers).Chained);
        await PowerCmd.Remove(enemy.GetPower<BurningPower>()!);
        Assert.True(StageAura.Read(enemy.Powers).Chained);
        Assert.Equal(0, StageAura.Read(enemy.Powers).Burning);
        await PowerCmd.Remove(enemy.GetPower<IronChainPower>()!);
        Assert.Equal(default(StageAura), StageAura.Read(enemy.Powers));
    }

    [Fact]
    public void Rapid_moves_blend_from_the_interrupted_pose_and_return_to_idle()
    {
        var start = SpearPose.Idle(1);
        var idle = SpearPose.Idle(2);
        foreach (Gesture move in Enum.GetValues<Gesture>())
        {
            Assert.Equal(start, SpearPose.Sample(move, 0, start, idle));
            var hit = SpearPose.Sample(move, SpearPose.Contact, start, idle);
            Assert.NotEqual(start, hit);
            var end = SpearPose.Sample(move, SpearPose.Duration + .1f, start, idle);
            Assert.True(end.Hip.IsEqualApprox(idle.Hip));
            Assert.True(end.Reach.IsEqualApprox(idle.Reach));
            Assert.Equal(idle.Lean, end.Lean, 5);
            Assert.Equal(idle.Spear, end.Spear, 5);
            Assert.Equal(0, end.Step);
            Assert.True(end.Travel.IsZeroApprox());
            Assert.Equal(0, end.Lift);
            start = hit;
        }
        Assert.Equal(Gesture.Brace, SpearPose.For(ModelDb.Card<DefendLongtao>()));
        Assert.Equal(Gesture.Flourish, SpearPose.For(ModelDb.Card<SunqianScript>()));
        var dash = SpearPose.Sample(Gesture.Dash, SpearPose.Contact, default, idle, 1.5f);
        var next = SpearPose.Sample(Gesture.Sweep, SpearPose.WindUp, dash, idle);
        Assert.True(next.Travel.X > dash.Travel.X / 2);
    }

    [Fact]
    public void Attack_openers_match_their_weapon_or_command()
    {
        static void Check(Gesture gesture, params CardModel[] cards)
        {
            foreach (var card in cards)
                Assert.True(SpearPose.For(card) == gesture, $"{card.Id} should use {gesture}");
        }

        Check(Gesture.Thrust, ModelDb.Card<GruntScript>(), ModelDb.Card<KillingIntentPerception>());
        Check(Gesture.DashFlurry, ModelDb.Card<TransparentHole>(), ModelDb.Card<Vanilla.Peck>());
        Check(Gesture.DiagonalCut, ModelDb.Card<StrikeLongtao>(), ModelDb.Card<FlameStrike>(),
            ModelDb.Card<KnowWrongDenyWrong>(), ModelDb.Card<RespectElders>());
        Check(Gesture.Dash, ModelDb.Card<Blitzkrieg>(), ModelDb.Card<LaserSwordAssassination>(),
            ModelDb.Card<StarryNightStrike>(), ModelDb.Card<Circus>(), ModelDb.Card<WhyDoubtWei>());
        Check(Gesture.RisingCut, ModelDb.Card<ThrowHimOut>(), ModelDb.Card<HateTheHeavensStrike>(),
            ModelDb.Card<DigRaid>(), ModelDb.Card<NotAfraidOfAcid>(), ModelDb.Card<ChickenFootCheeseScript>());
        Check(Gesture.Volley, ModelDb.Card<FireNova>(), ModelDb.Card<FireMeteorShower>(),
            ModelDb.Card<SalvoStrike>(), ModelDb.Card<PartTimeGeneralScript>(), ModelDb.Card<TwoWordPoetScript>());
        Check(Gesture.Sweep, ModelDb.Card<ThunderOnStillLake>(), ModelDb.Card<MusouAttack>(),
            ModelDb.Card<LoyaltyOverKin>(), ModelDb.Card<RuthlessStrike>(),
            ModelDb.Card<RelocateCapital>(), ModelDb.Card<SaidNotAfraidOfAcid>());
        Check(Gesture.Invoke, ModelDb.Card<HuaguMianzhang>(), ModelDb.Card<FingerSnapStrike>(),
            ModelDb.Card<WaterFireInvincible>());
        Check(Gesture.Slam, ModelDb.Card<TableFlip>());
    }

    [Fact]
    public void Sweep_combos_diverge_on_hit_three_and_ruthless_repeats_every_three_hits()
    {
        static Gesture[] Combo(CardModel card, int count)
        {
            var moves = new Gesture[count];
            moves[0] = SpearPose.For(card);
            for (int i = 1; i < count; i++)
                moves[i] = SpearPose.NextAttack(moves[i - 1], card);
            return moves;
        }

        Assert.Equal([Gesture.Sweep, Gesture.RisingCut, Gesture.Slam], Combo(ModelDb.Card<LoyaltyOverKin>(), 3));
        Assert.Equal([Gesture.Sweep, Gesture.RisingCut, Gesture.DiagonalCut,
            Gesture.Sweep, Gesture.RisingCut, Gesture.DiagonalCut, Gesture.Sweep],
            Combo(ModelDb.Card<RuthlessStrike>(), 7));
    }

    private static void CheckVanillaAttack(CardModel card, Gesture opener, Gesture? followUp = null)
    {
        for (int roll = 0; roll < 5; roll++)
            Assert.Equal(opener, SpearPose.For(card, roll));
        foreach (Gesture previous in Enum.GetValues<Gesture>())
            Assert.Equal(followUp ?? opener, SpearPose.NextAttack(previous, card));
        Assert.Equal(opener == Gesture.Volley, SpearPose.QuickOrder(card));
    }

    [Fact]
    public async Task Vanilla_signatures_override_random_openers_all_enemy_targeting_and_combo_rotation()
    {
        var blade = await AddToHand<Vanilla.SovereignBlade>();
        var shiv = await AddToHand<Vanilla.Shiv>();
        CheckVanillaAttack(blade, Gesture.Volley);
        CheckVanillaAttack(shiv, Gesture.Invoke);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Exterminate>(), Gesture.Sweep);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Squash>(), Gesture.Slam);

        await ApplyPower<MegaCrit.Sts2.Core.Models.Powers.SeekingEdgePower>(Player.Creature, 1);
        await ApplyPower<MegaCrit.Sts2.Core.Models.Powers.FanOfKnivesPower>(Player.Creature, 1);
        Assert.Equal(MegaCrit.Sts2.Core.Entities.Cards.TargetType.AllEnemies, blade.TargetType);
        Assert.Equal(MegaCrit.Sts2.Core.Entities.Cards.TargetType.AllEnemies, shiv.TargetType);
        CheckVanillaAttack(Upgrade(blade), Gesture.Volley);
        CheckVanillaAttack(Upgrade(shiv), Gesture.Invoke);
    }

    [Fact]
    public void Colorless_attacks_keep_their_signature_on_each_hit()
    {
        CheckVanillaAttack(ModelDb.Card<Vanilla.Salvo>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Volley>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.GangUp>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.TagTeam>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Fisticuffs>(), Gesture.Invoke);
        CheckVanillaAttack(ModelDb.Card<Vanilla.HandOfGreed>(), Gesture.Invoke);
        CheckVanillaAttack(ModelDb.Card<Vanilla.MindBlast>(), Gesture.Invoke);
        CheckVanillaAttack(ModelDb.Card<Vanilla.GoldAxe>(), Gesture.Slam);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Knockdown>(), Gesture.Slam);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Omnislice>(), Gesture.Sweep);
        CheckVanillaAttack(ModelDb.Card<Vanilla.FlashOfSteel>(), Gesture.DiagonalCut);
    }

    [Fact]
    public async Task Event_and_ancient_attacks_use_orders_repeated_thrusts_and_the_two_hit_combo()
    {
        CheckVanillaAttack(ModelDb.Card<Vanilla.ByrdSwoop>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Whistle>(), Gesture.Volley);
        CheckVanillaAttack(ModelDb.Card<Vanilla.Rebound>(), Gesture.RisingCut);
        CheckVanillaAttack(ModelDb.Card<Vanilla.RipAndTear>(), Gesture.DiagonalCut, Gesture.Sweep);
        var peck = await AddToHand<Vanilla.Peck>();
        CheckVanillaAttack(peck, Gesture.DashFlurry);
        CheckVanillaAttack(Upgrade(peck), Gesture.DashFlurry);
    }

    [Fact]
    public void Unmapped_attacks_use_two_thrust_two_cut_one_uppercut_except_for_all_enemies()
    {
        Gesture[] expected = [Gesture.Thrust, Gesture.Thrust, Gesture.DiagonalCut, Gesture.DiagonalCut, Gesture.RisingCut];
        for (int roll = 0; roll < expected.Length; roll++)
        {
            Assert.Equal(expected[roll], SpearPose.For(ModelDb.Card<StrikeIronclad>(), roll));
            Assert.Equal(expected[roll], SpearPose.For(ModelDb.Card<Vanilla.SwordBoomerang>(), roll));
            Assert.Equal(expected[roll], SpearPose.For(ModelDb.Card<Vanilla.Bolas>(), roll));
            Assert.Equal(expected[roll], SpearPose.For(ModelDb.Card<Vanilla.Clash>(), roll));
            Assert.Equal(Gesture.Sweep, SpearPose.For(ModelDb.Card<Vanilla.Whirlwind>(), roll));
            Assert.Equal(Gesture.Sweep, SpearPose.For(ModelDb.Card<Vanilla.DramaticEntrance>(), roll));
            Assert.Equal(Gesture.DiagonalCut, SpearPose.For(ModelDb.Card<KnowWrongDenyWrong>(), roll));
            Assert.Equal(Gesture.Thrust, SpearPose.For(ModelDb.Card<GruntScript>(), roll));
        }
    }

    [Fact]
    public async Task Follow_ups_keep_their_card_specific_motion()
    {
        var hole = await AddToHand<TransparentHole>();
        Assert.Equal(Gesture.DashFlurry, SpearPose.NextAttack(Gesture.DashFlurry, hole));
        Assert.Equal(Gesture.DiagonalCut, SpearPose.NextAttack(Gesture.Thrust, ModelDb.Card<GruntScript>()));
        var poet = Upgrade(await AddToHand<TwoWordPoetScript>());
        Assert.Equal(Gesture.Volley, SpearPose.For(poet));
        Assert.Equal(Gesture.Volley, SpearPose.NextAttack(Gesture.Volley, poet));

        var strike = Upgrade(await AddToHand<StrikeLongtao>());
        var otherStrike = await AddToHand<StrikeIronclad>();
        Assert.Equal(Gesture.DiagonalCut, SpearPose.For(strike));
        await PlayAndActivateScript(await AddToHand<ChickenFootCheeseScript>());
        Assert.Equal(Gesture.RisingCut, SpearPose.For(strike));
        Assert.Equal(Gesture.RisingCut, SpearPose.For(otherStrike));
        Assert.Equal(Gesture.Sweep, SpearPose.For(await AddToHand<RuthlessStrike>()));
        await PowerCmd.Remove(Player.Creature.GetPower<ScriptChickenFootCheesePower>()!);
        Assert.Equal(Gesture.DiagonalCut, SpearPose.For(strike));
    }

    [Fact]
    public async Task Orders_only_apply_to_the_selected_ally_card_during_its_play()
    {
        var selected = await AddToHand<StrikeLongtao>();
        var other = await AddToHand<StrikeLongtao>();
        using (SquRandomEnemyTargeting.RequireTarget(selected, EnemyAt(0), Player.Creature))
        {
            Assert.Same(Player.Creature, SquRandomEnemyTargeting.CommanderFor(selected));
            Assert.Null(SquRandomEnemyTargeting.CommanderFor(other));
            Assert.Equal(Gesture.DiagonalCut, SpearPose.For(selected));
        }
        Assert.Null(SquRandomEnemyTargeting.CommanderFor(selected));
    }

    [Fact]
    public void Sweep_rotates_the_whole_pole_in_the_horizontal_plane()
    {
        float previous = -2;
        for (int i = 0; i <= 48; i++)
        {
            float t = SpearPose.WindUp + (SpearPose.Follow - SpearPose.WindUp) * i / 48;
            var pose = SpearPose.Sample(Gesture.Sweep, t, default, default);
            Assert.Equal(SpearPose.Level, pose.Spear, 5);
            Assert.Equal(1, pose.Hold, 5);
            Assert.True(pose.Yaw > previous);
            var body = new SoldierPose(pose);
            Assert.Equal(0, body.Axis.Y, 5);
            Assert.Equal(351, body.Grip.Y, 3);
            Assert.True(body.LeftHand.IsEqualApprox(body.Grip));
            Assert.True(body.RightHand.IsEqualApprox(body.Shaft(-202)));
            previous = pose.Yaw;
        }
        var far = SpearPose.Sample(Gesture.Sweep, SpearPose.WindUp, default, default);
        var side = SpearPose.Sample(Gesture.Sweep, SpearPose.Contact, default, default);
        var near = SpearPose.Sample(Gesture.Sweep, SpearPose.Follow, default, default);
        Assert.True(new SoldierPose(far).Shaft(SpearPose.Blade).Z < -550);
        Assert.True(new SoldierPose(near).Shaft(SpearPose.Blade).Z > 550);
        Assert.True(side.Tip.X > far.Tip.X + 450 && side.Tip.X > near.Tip.X + 450);
    }

    [Fact]
    public void Joint_lengths_and_foot_sides_are_preserved_through_each_transition()
    {
        foreach (var move in Enum.GetValues<Gesture>())
        for (int i = 0; i <= 126; i++)
        {
            var sample = SpearPose.Sample(move, .005f * i, default, default);
            var body = new SoldierPose(sample);
            Assert.True(body.RightAnkle.Z > body.LeftAnkle.Z);
            foreach (bool right in new[] { false, true })
            {
                var shoulder = right ? body.RightShoulder : body.LeftShoulder;
                var hand = right ? body.RightHand : body.LeftHand;
                var ankle = right ? body.RightAnkle : body.LeftAnkle;
                var upper = shoulder.DistanceTo(body.Elbow(right));
                var lower = hand.DistanceTo(body.Elbow(right));
                if (move == Gesture.Slam && sample.Overhead > 0)
                {
                    Assert.InRange(upper, 132.99f, 205f);
                    Assert.InRange(MathF.Abs(upper - lower), 0, .001f);
                }
                else
                {
                    Assert.Equal(133, upper, 2);
                    Assert.Equal(133, lower, 2);
                }
                Assert.Equal(127, body.Socket(right).DistanceTo(body.Knee(right)), 2);
                Assert.Equal(127, ankle.DistanceTo(body.Knee(right)), 2);
            }
        }
    }

    [Fact]
    public void Interruptions_route_the_staff_around_the_head_and_chest()
    {
        var moves = Enum.GetValues<Gesture>();
        foreach (var from in moves)
        foreach (float time in new[] { SpearPose.Contact, SpearPose.Follow })
        {
            var start = SpearPose.Sample(from, time, default, default);
            foreach (var next in moves)
            for (int i = 0; i < 20; i++)
            {
                var pose = SpearPose.Sample(next, i * .005f, start, default);
                var body = new SoldierPose(pose);
                float Distance(Godot.Vector3 point)
                {
                    float along = (point - body.Grip).Dot(body.Axis);
                    return point.DistanceTo(body.Shaft(Math.Clamp(along, -335, SpearPose.Blade)));
                }
                Assert.True(MathF.Min(Distance(body.LeftHand), Distance(body.RightHand)) < .01f,
                    $"Both hands lost the shaft from {from} to {next} at {i * 5} ms");
                Assert.True(Distance(body.Head) >= 158, $"{from} to {next} at {i * 5} ms");
                Assert.True(Distance(body.Hip + body.Torso.Y * 110) >= 95, $"{from} to {next} at {i * 5} ms");
            }
        }
    }

    [Fact]
    public void Thunder_rewinds_outside_the_chest_before_taking_off()
    {
        var end = SpearPose.Sample(Gesture.Sweep, SpearPose.Follow, default, default);
        var previous = new SoldierPose(end);
        for (int i = 1; i <= 40; i++)
        {
            var jump = SpearPose.Sample(Gesture.Slam, SpearPose.WindUp * i / 40, end, default);
            var body = new SoldierPose(jump);
            var chest = body.Hip + body.Torso.Y * 110;
            var offset = (body.Grip - chest).Slide(body.Axis);
            Assert.True(offset.Length() > 120);
            Assert.True(body.LeftHand.IsEqualApprox(body.Grip));
            Assert.True(body.RightHand.IsEqualApprox(body.Shaft(-202)));
            Assert.True(body.Elbow(true).DistanceTo(previous.Elbow(true)) < 45);
            Assert.True(body.Elbow(false).DistanceTo(previous.Elbow(false)) < 45);
            previous = body;
        }
    }

    [Fact]
    public void Right_hand_takes_the_weapon_and_steps_past_the_planted_left_foot()
    {
        var exchange = SpearPose.Sample(Gesture.Thrust, SpearPose.WindUp, default, default);
        var hit = SpearPose.Sample(Gesture.Thrust, SpearPose.Contact, default, default);
        Assert.Equal(1, exchange.Hold);
        Assert.Equal(0, exchange.Pass);
        Assert.True(exchange.RearLift > 0);
        var lunge = new SoldierPose(hit);
        Assert.True(lunge.Skull.Z.Z < -.45f && lunge.Torso.Z.Z < -.45f);
        Assert.True(lunge.RightAnkle.X > lunge.LeftAnkle.X);
        Assert.True(lunge.LeftHand.X < lunge.Hip.X);
        for (int i = 0; i <= 30; i++)
        {
            var t = SpearPose.WindUp + (SpearPose.Contact - SpearPose.WindUp) * i / 30;
            var body = new SoldierPose(SpearPose.Sample(Gesture.Thrust, t, default, default));
            Assert.True(body.RightHand.IsEqualApprox(body.Shaft(-202)));
            Assert.True(body.LeftAnkle.IsEqualApprox(lunge.LeftAnkle));
        }
        Assert.Equal(1, hit.Pass);
        Assert.Equal(1, hit.Turn);
        Assert.Equal(0, hit.RearLift);
        var plant = SpearPose.Sample(Gesture.Thrust, SpearPose.Contact - .015f, default, default);
        Assert.Equal(0, plant.RearLift);
        Assert.True(hit.Tip.X - plant.Tip.X > 40);
        var cast = SpearPose.Sample(Gesture.Invoke, SpearPose.Contact, default, default);
        Assert.Equal(1, cast.Palm);
        Assert.Equal(0, cast.Hold);
        var spell = new SoldierPose(cast);
        Assert.True(spell.RightHand.X > spell.RightShoulder.X + 210);
        Assert.True(spell.Skull.Z.X > .9f && spell.Torso.Z.X > .9f);
        Assert.True(spell.LeftHand.IsEqualApprox(spell.Grip));
    }

    [Fact]
    public void Resting_soldier_breathes_with_a_loose_arm_and_both_boot_soles_and_spear_planted()
    {
        var first = new SoldierPose(SpearPose.Idle(0));
        for (int i = 1; i <= 60; i++)
        {
            var body = new SoldierPose(SpearPose.Idle(i * .05f));
            Assert.True(body.RightAnkle.IsEqualApprox(first.RightAnkle));
            Assert.True(body.LeftAnkle.IsEqualApprox(first.LeftAnkle));
            Assert.Equal(0, body.Shaft(-343).Y, 3);
            Assert.True(body.Shaft(-343).DistanceTo(first.Shaft(-343)) < .01f);
            Assert.InRange(MathF.Abs(body.RightHand.X - body.RightShoulder.X), 0, 20);
            Assert.True(body.RightHand.Y < body.Hip.Y - 70);
            Assert.InRange(body.Head.X - body.Neck.X, -10, 0);
            Assert.InRange(body.Head.Y - body.Neck.Y, 150, 160);
            Assert.InRange(body.Skull.Y.X, .01f, .05f);
            Assert.InRange(MathF.Abs(body.Knee(true).X - body.RightAnkle.X), 0, 20);
            Assert.InRange(MathF.Abs(body.Knee(false).X - body.LeftAnkle.X), 0, 20);
        }
        Assert.True(new SoldierPose(SpearPose.Idle(.65f)).Neck.Y > first.Neck.Y + 3);
    }

    [Fact]
    public void Guard_catches_on_the_middle_of_the_haft_and_yields_before_the_hips()
    {
        static SoldierPose At(Gesture move, float time) =>
            new(SpearPose.Sample(move, time, SpearPose.Idle(0), SpearPose.Idle(1)));
        foreach (var move in new[] { Gesture.Brace, Gesture.Recoil })
        for (int i = 0; i <= 40; i++)
        {
            var body = At(move, SpearPose.WindUp + (SpearPose.Follow - SpearPose.WindUp) * i / 40);
            Assert.InRange(body.LeftHand.DistanceTo(body.Shaft(-85)), 0, .001f);
            Assert.InRange(body.RightHand.DistanceTo(body.Shaft(221)), 0, .001f);
            Assert.True(body.RightHand.Y > body.LeftHand.Y + 145);
            Assert.True(body.LeftHand.X > body.RightHand.X + 220);
            Assert.True(body.RightHand.Y > body.Hip.Y + 160 && body.LeftHand.Y < body.Hip.Y + 60);
            Assert.True(body.Shaft(-343).Y > 0);
            var tip = SoldierStage.Project(body.Shaft(SpearPose.Blade));
            var tail = SoldierStage.Project(body.Shaft(-343));
            var face = SoldierStage.Project(body.Head);
            Assert.True(tip.X < face.X - 200 && tail.X > face.X + 300);
            Assert.True(tip.Y < tail.Y - 400);
        }
        var ready = At(Gesture.Recoil, SpearPose.WindUp);
        var caught = At(Gesture.Recoil, SpearPose.WindUp + .035f);
        Assert.True(caught.RightHand.X < ready.RightHand.X - 35);
        Assert.True(caught.Hip.X > ready.Hip.X - 10);
        Assert.True(At(Gesture.Brace, SpearPose.Contact).Hip.X > ready.Hip.X + 20);
    }

    [Fact]
    public void Volley_lifts_points_and_holds_without_sliding()
    {
        static SoldierPose At(float t) =>
            new(SpearPose.Sample(Gesture.Volley, t, SpearPose.Idle(0), SpearPose.Idle(1)));
        var salute = At(SpearPose.Salute);
        var finish = At(SpearPose.Follow);
        Assert.True(salute.LeftHand.Y > salute.Neck.Y + 100 && salute.Axis.Y > .99f);
        Assert.True((salute.LeftHand - salute.Elbow(false)).Slide(salute.Axis).Length() > 80);
        Assert.True(finish.LeftHand.X > finish.Hip.X + 295 && finish.LeftHand.Z < -150);
        Assert.InRange(finish.LeftHand.DistanceTo(finish.LeftShoulder), 245, 260);
        Assert.True(finish.Elbow(false).Y < finish.LeftHand.Y - 12);
        // Follow the gaze and both shoulders into the pointing hold.
        var idle = At(0);
        static float Yaw(Godot.Basis part) => MathF.Atan2(-part.X.Z, part.Z.Z);
        Assert.True(Yaw(finish.Torso) > Yaw(idle.Torso) + .36f);
        Assert.True(Yaw(finish.Skull) > Yaw(idle.Skull) + .32f);
        Assert.True(finish.Shaft(SpearPose.Butt).Z < -40 && finish.Shaft(SpearPose.Blade).Z < -200);
        Assert.True(finish.Axis.X > .98f && MathF.Abs(finish.Axis.Y) < .075f);
        for (int i = 0; i <= 630; i++)
        {
            float t = i * .001f;
            var body = At(t);
            Assert.InRange(MathF.Abs(Yaw(body.Skull) - Yaw(body.Torso)), 0, .08f);
            Assert.InRange(MathF.Abs(Yaw(body.Torso) - Yaw(idle.Torso)), 0, .43f);
            Assert.InRange(MathF.Abs(Yaw(body.Belt) - Yaw(idle.Belt)), 0, .13f);
            var socket = body.Torso.Transposed() * (body.LeftShoulder - body.Neck);
            Assert.True(socket.DistanceTo(new Godot.Vector3(107, -55, 0)) < .001f);
            Assert.True(body.RightHand.DistanceTo(idle.RightHand) < 68);
            Assert.True(body.Head.DistanceTo(idle.Head) < 36);
            // Track a material point on the shaft even during entry and release.
            Assert.True(body.LeftHand.DistanceTo(body.Grip) < .001f);
            Assert.True(body.RightHand.X < body.Hip.X);
            Assert.True(body.Shaft(SpearPose.Butt).Y > -.01f);
            Assert.Equal(idle.LeftAnkle, body.LeftAnkle);
            Assert.Equal(idle.RightAnkle, body.RightAnkle);
            if (i is >= 76 and <= 195)
                Assert.True(body.LeftHand.X >= At(t - .001f).LeftHand.X - .01f);
            if (i is >= 195 and <= 410)
                Assert.True(body.Shaft(SpearPose.Blade).DistanceTo(finish.Shaft(SpearPose.Blade)) < .001f);
        }
    }

    [Fact]
    public void Diagonal_cut_turns_head_and_shoulders_right_before_unwinding_left()
    {
        var idle = SpearPose.Idle(0);
        static float Yaw(Godot.Basis part) => MathF.Atan2(-part.X.Z, part.Z.Z);
        var start = new SoldierPose(idle);
        var previous = start;
        for (int i = 1; i <= 630; i++)
        {
            var pose = SpearPose.Sample(Gesture.DiagonalCut, i * .001f, idle, idle);
            var body = new SoldierPose(pose);
            float chest = Yaw(body.Torso);
            float head = Yaw(body.Skull);
            // Increasing yaw is Longtao's left, towards the enemy.
            int direction = i is > 98 and <= 290 ? 1 : -1;
            Assert.InRange(direction * (chest - Yaw(previous.Torso)), -.001f, .04f);
            Assert.InRange(direction * (head - Yaw(previous.Skull)), -.001f, .04f);
            Assert.InRange(MathF.Abs(head - chest), 0, .075f + .44f * pose.FollowThrough);
            if (i == 98)
            {
                Assert.InRange(Yaw(start.Skull) - head, .19f, .32f);
                Assert.InRange(Yaw(start.Torso) - chest, .19f, .32f);
            }
            if (i == 195)
            {
                Assert.True(head > Yaw(start.Skull) + .45f);
                Assert.True(chest > Yaw(start.Torso) + .45f);
            }
            previous = body;
        }
    }

    [Fact]
    public void Diagonal_cut_descends_in_one_arc_through_contact()
    {
        var idle = SpearPose.Idle(0);
        SpearPose At(float time) => SpearPose.Sample(Gesture.DiagonalCut, time, idle, idle);
        var foot = new SoldierPose(At(SpearPose.CutPlant)).LeftAnkle;
        var previous = At(SpearPose.CutPlant).Tip;
        var velocity = Godot.Vector2.Zero;
        for (int i = (int)MathF.Round(SpearPose.CutPlant * 1000) + 1; i <= 290; i++)
        {
            var pose = At(i * .001f);
            var body = new SoldierPose(pose);
            Assert.True(body.LeftAnkle.IsEqualApprox(foot));
            Assert.True(body.Axis.X < .75f, $"Forward point at {i} ms");
            var tip = pose.Tip;
            var delta = tip - previous;
            // Screen Y increases downwards. Check the actual trail, including
            // the foreshortened frames as the blade passes the far hip.
            if (i <= 260)
                Assert.True(delta.Y > 0 && delta.Length() > 6, $"Stalled cut at {i} ms");
            else
                Assert.True(delta.Y < 0, $"Blade failed to level at {i} ms");
            if (i * .001f >= SpearPose.Contact) Assert.True(delta.X < 0);
            if (velocity != Godot.Vector2.Zero)
                Assert.True(MathF.Abs(velocity.AngleTo(delta)) < .12f, $"Broken arc at {i} ms");
            previous = tip;
            velocity = delta;
        }
    }

    [Fact]
    public void Diagonal_cut_rolls_from_palm_to_thumb_without_sliding_or_hiding_the_haft()
    {
        var idle = SpearPose.Idle(0);
        SoldierPose At(int ms) => new(SpearPose.Sample(Gesture.DiagonalCut, ms * .001f, idle, idle));
        var upright = At(159);
        float station = (upright.LeftHand - upright.Grip).Dot(upright.Axis);
        Assert.Equal(SoldierStage.Grasp.Knuckles, SoldierStage.GripAt(upright, false).Cel);
        for (int i = 98; i <= 290; i++)
        {
            var body = At(i);
            Assert.True(body.LeftHand.DistanceTo(body.Shaft(station)) < .001f, $"Grip slipped at {i} ms");
            if (i >= 159) Assert.True(body.CutFarArm);
            if (i < 175 || i > 205) continue;
            var grip = SoldierStage.GripAt(body, false);
            Assert.True(body.CutAcross);
            Assert.False(grip.Mirror);
            if (i <= 190) Assert.Equal(SoldierStage.Grasp.AlongPalm, grip.Cel);
            if (i >= 195) Assert.Equal(SoldierStage.Grasp.ThumbWeb, grip.Cel);
            Assert.True(grip.Arm.Cross(grip.Axis) < -.3f, $"Haft aligned with bracer at {i} ms");
        }
    }

    [Fact]
    public void Diagonal_cut_carries_the_haft_over_the_chest_only_after_the_blade_turns_back()
    {
        var idle = SpearPose.Idle(0);
        bool turned = false;
        for (int i = 0; i < 630; i++)
        {
            var body = new SoldierPose(SpearPose.Sample(Gesture.DiagonalCut, i * .001f, idle, idle));
            if (i >= 195 && body.Axis.X < 0) turned = true;
            Assert.Equal(turned, body.CutOverChest);
            if (i == 215) Assert.False(turned);
            if (i == 220) Assert.True(turned);
        }
        Assert.False(new SoldierPose(idle).CutOverChest);
    }

    [Fact]
    public void Diagonal_cut_swings_the_free_arm_low_and_finishes_with_a_level_backhand_grip()
    {
        var idle = SpearPose.Idle(0);
        for (int i = 98; i <= 320; i++)
        {
            var body = new SoldierPose(SpearPose.Sample(Gesture.DiagonalCut, i * .001f, idle, idle));
            var shoulder = SoldierStage.Project(body.RightShoulder);
            var elbow = SoldierStage.Project(body.Elbow(true));
            var fist = SoldierStage.Project(body.RightHand);
            Assert.True(shoulder.DistanceTo(elbow) > 100);
            if (i <= 230) Assert.True(fist.DistanceTo(elbow) > 105);
            Assert.True(body.Elbow(true).Z > body.RightHand.Z + 25);
            Assert.True(body.RightElbowInFront);
            Assert.InRange(body.Elbow(true).DistanceTo(body.RightHand), 132.99f, 133.01f);
            if (i <= 225) Assert.True(fist.Y > shoulder.Y + 45);
            // The hand trails the step and swings past the elbow below the belt.
            if (i is >= 155 and <= 165)
                Assert.True(fist.X < elbow.X - 25 && elbow.X < shoulder.X - 65);
            if (i is >= 185 and <= 210)
            {
                Assert.True(fist.Y > elbow.Y + 85 && body.RightHand.Y < body.Hip.Y);
                Assert.True(fist.DistanceTo(shoulder) > 225);
            }
            if (i < 285) continue;

            // The upper arm approaches horizontal on screen, while the
            // forearm lies across the torso and recedes from the viewer.
            Assert.True(elbow.X > shoulder.X + 110);
            Assert.InRange(elbow.Y - shoulder.Y, 0f, 35f);
            var across = body.Torso.Transposed() * (body.RightHand - body.Elbow(true));
            Assert.True(across.X > 110 && MathF.Abs(across.Y) < 45);
            Assert.True(body.Elbow(true).Z > body.RightHand.Z + 110);
            Assert.InRange(fist.DistanceTo(elbow), 45f, 85f);
            Assert.True(fist.X < elbow.X && fist.Y < elbow.Y);
            var grip = SoldierStage.GripAt(body, false);
            Assert.Equal(SoldierStage.Grasp.RearBack, grip.Cel);
            Assert.False(grip.Mirror);
            Assert.True(grip.Axis.X < -.99f && MathF.Abs(grip.Axis.Y) < .08f);
            Assert.True(grip.Arm.X < 0 && grip.Arm.Y > .3f);
        }
    }

    [Fact]
    public void Diagonal_cut_recovers_with_the_left_elbow_trailing_and_the_right_wrist_opening()
    {
        var idle = SpearPose.Idle(0);
        SoldierPose At(int ms) => new(SpearPose.Sample(Gesture.DiagonalCut, ms * .001f, idle, idle));
        var previous = At(320);
        for (int i = 321; i <= 630; i++)
        {
            var body = At(i);
            var left = body.Elbow(false);
            var right = body.Elbow(true);
            Assert.True(left.DistanceTo(previous.Elbow(false)) < 6.5f, $"Left elbow jumped at {i} ms");
            Assert.True(right.DistanceTo(previous.Elbow(true)) < 5, $"Right elbow jumped at {i} ms");
            previous = body;
            if (i < 400 || i > 420) continue;

            // Keep the far bracer visible above the grip while the near wrist clears the elbow.
            var sleeve = SoldierStage.Project(left);
            var grip = SoldierStage.Project(body.LeftHand);
            Assert.True(sleeve.X < SoldierStage.Project(body.LeftShoulder).X - 85);
            Assert.True(sleeve.Y < grip.Y - 40 && sleeve.DistanceTo(grip) > 60);
            Assert.True(SoldierStage.Project(body.RightHand).X > SoldierStage.Project(right).X + 90);
        }
    }

    [Fact]
    public void Diagonal_cut_loads_the_rear_leg_and_plants_the_left_boot_before_the_blade_lands()
    {
        Assert.Equal(Gesture.DiagonalCut, SpearPose.NextAttack(Gesture.Thrust));
        Assert.Equal(Gesture.DiagonalCut, SpearPose.NextAttack(Gesture.Dash));
        Assert.Equal(Gesture.Sweep, SpearPose.NextAttack(Gesture.DiagonalCut));
        Assert.Equal(Gesture.RisingCut, SpearPose.NextAttack(Gesture.Sweep));
        Assert.Equal(Gesture.Thrust, SpearPose.NextAttack(Gesture.RisingCut));
        Assert.Equal(Gesture.Volley, SpearPose.NextAttack(Gesture.Volley));

        var idle = SpearPose.Idle(0);
        SoldierPose At(float time) => new(SpearPose.Sample(Gesture.DiagonalCut, time, idle, idle));
        var ready = At(SpearPose.WindUp);
        var plant = At(SpearPose.CutPlant);
        var hit = At(SpearPose.Contact);
        var finish = At(SpearPose.Follow);
        Assert.True(ready.Hip.X < -40 && ready.LeftHand.X < ready.Hip.X + 70);
        Assert.True(ready.LeftHand.Z > 150 && ready.Axis.X < -.55f && ready.Axis.Y > .7f);
        Assert.True(At(.125f).LeftAnkle.Y > 110);
        Assert.True(plant.LeftAnkle.X > 230 && plant.LeftAnkle.Y < 42 && plant.Axis.Y > 0);
        Assert.True(hit.Axis.Y < plant.Axis.Y && hit.Axis.X > .45f && hit.Axis.Z < -.6f && hit.Hip.X > 90);
        Assert.True(MathF.Abs(finish.Axis.Y) < .08f && finish.Hip.Y < hit.Hip.Y);
        Assert.True(At(.22f).Axis.Z < -.97f);
        var blade = finish.Shaft(SpearPose.Blade);
        Assert.True(blade.X < finish.Hip.X - 560 && blade.Z < -120);
        Assert.True(finish.RightHand.X > finish.Hip.X + 100);
        Assert.InRange(finish.RightHand.Y, finish.RightShoulder.Y, finish.Head.Y);
        Assert.True(finish.Socket(true).DistanceTo(finish.RightAnkle) > 240);
        Assert.True(finish.LeftShoulder.X > finish.Elbow(false).X && finish.Elbow(false).X > finish.LeftHand.X);
        Assert.True(finish.LeftAnkle.X > finish.Hip.X + 150 && finish.LeftAnkle.Y == 41);
        for (int i = 0; i <= 630; i++)
        {
            var pose = SpearPose.Sample(Gesture.DiagonalCut, i * .001f, idle, idle);
            var body = new SoldierPose(pose);
            Assert.Equal(0, pose.RightGrip);
            Assert.Equal(ready.RightAnkle, body.RightAnkle);
            Assert.True(body.Shaft(SpearPose.Butt).Y >= -.01f && body.Shaft(SpearPose.Blade).Y > 0);
            float station = (body.LeftHand - body.Grip).Dot(body.Axis);
            Assert.True(body.LeftHand.DistanceTo(body.Shaft(station)) < .001f);
            Assert.InRange(station, SpearPose.Butt + 140, SpearPose.Blade - 480);
        }
    }

    [Fact]
    public void Quick_follow_up_shortens_the_lift_and_keeps_the_same_grip()
    {
        var idle = SpearPose.Idle(0);
        foreach (var t in new[] { SpearPose.Follow, .47f, .515f })
        {
            var prior = SpearPose.Sample(Gesture.Volley, t, idle, idle);
            for (int i = 0; i <= 290; i++)
            {
                var body = new SoldierPose(SpearPose.Sample(Gesture.Volley, i * .001f, prior, idle));
                Assert.True(body.LeftHand.Y < body.Neck.Y + 65);
                var chest = body.Hip + body.Torso.Y * 110;
                var along = Math.Clamp((chest - body.Grip).Dot(body.Axis), -343, SpearPose.Blade);
                Assert.True(chest.DistanceTo(body.Shaft(along)) >= 95);
                Assert.InRange(body.LeftHand.DistanceTo(body.Grip), 0, .001f);
                if (i == 76) Assert.InRange(body.Axis.Y, .75f, .86f);
                if (i == 195) Assert.True(body.LeftHand.X > 310 && body.Axis.X > .98f);
                if (i == 290) Assert.True(body.LeftHand.Z < -160 && body.Axis.Z < -.1f);
            }
        }
    }

    [Fact]
    public void Flourish_braces_the_free_hand_at_the_hip_and_plants_the_butt_vertically()
    {
        var idle = SpearPose.Idle(0);
        SoldierPose At(float time) => new(SpearPose.Sample(Gesture.Flourish, time, idle, idle));
        var lifted = At(SpearPose.WindUp);
        var impact = At(SpearPose.Contact);
        var ground = impact.Shaft(SpearPose.Butt);
        Assert.True(lifted.Shaft(SpearPose.Butt).Y > 200);
        Assert.True(At(.17f).LeftHand.Y - impact.LeftHand.Y > lifted.LeftHand.Y - At(.17f).LeftHand.Y);
        Assert.InRange(MathF.Abs(ground.Y), 0, .001f);
        Assert.True(impact.Hip.Y < lifted.Hip.Y - 20 && impact.Hip.Y < At(.29f).Hip.Y);
        for (int i = 0; i <= 630; i++)
        {
            var body = At(i * .001f);
            Assert.True(body.LeftHand.DistanceTo(body.Grip) < .001f);
            Assert.True(body.Shaft(SpearPose.Butt).Y > -.01f);
            Assert.Equal(lifted.LeftAnkle, body.LeftAnkle);
            Assert.Equal(lifted.RightAnkle, body.RightAnkle);
            Assert.Equal(SoldierStage.Grasp.Palm, SoldierStage.GripAt(body, false).Cel);
            if (i is < 98 or > 390) continue;
            Assert.True(body.Axis.Y > .9999f);
            Assert.InRange(MathF.Abs(body.RightHand.Y - body.Hip.Y), 0, 12);
            Assert.True(body.Elbow(true).X < body.RightHand.X - 85);
            var butt = body.Shaft(SpearPose.Butt);
            Assert.InRange(MathF.Abs(butt.X - ground.X), 0, .001f);
            if (i >= 195) Assert.True(butt.DistanceTo(ground) < .001f);
        }
    }

    [Fact]
    public void Slam_takes_both_hands_over_the_crown_and_the_blade_behind_the_back()
    {
        var sweep = SpearPose.Sample(Gesture.Sweep, SpearPose.Follow, default, default);
        foreach (var start in new[] { SpearPose.Idle(1), SpearPose.Charge, sweep })
        {
            SoldierPose At(float time) => new(SpearPose.Sample(Gesture.Slam, time, start, default));
            var apex = At(SpearPose.WindUp);
            Assert.True(apex.LeftHand.Y > apex.Head.Y + 215);
            Assert.True(apex.RightHand.Y > apex.Head.Y + 215);
            Assert.True(apex.Shaft(SpearPose.Blade).X < apex.Head.X - 500);
            Assert.True(At(SpearPose.WindUp + .02f).Axis.X < 0);
            for (int i = 0; i <= 80; i++)
            {
                var body = At(SpearPose.WindUp + (SpearPose.Contact - SpearPose.WindUp) * i / 80);
                Assert.True(NLongtaoMotion.HaloCollar(body).Y - SoldierStage.Project(body.Head).Y > 150);
                Assert.True(body.LeftHand.IsEqualApprox(body.Grip));
                Assert.True(body.RightHand.IsEqualApprox(body.Shaft(-202)));
                Assert.True((body.Grip - body.Head).Slide(body.Axis).Length() > 175);
            }
        }
    }

    [Fact]
    public void Resting_grip_meets_the_planted_staff_squarely_through_a_breath()
    {
        for (int i = 0; i <= 600; i++)
        {
            var body = new SoldierPose(SpearPose.Idle(i * .005f));
            var forearm = SoldierStage.Project(body.LeftHand) - SoldierStage.Project(body.Elbow(false));
            var pole = SoldierStage.Project(body.Shaft(10)) - SoldierStage.Project(body.Grip);
            Assert.True(forearm.Length() > 85);
            Assert.InRange(MathF.Abs(forearm.Normalized().Dot(pole.Normalized())), 0, .05f);
        }
    }

    [Fact]
    public void Painted_cuffs_point_back_to_the_elbow_when_mirrored()
    {
        var pos = new Godot.Vector2(206, 85);
        foreach (bool mirror in new[] { false, true })
        for (int i = -12; i <= 12; i++)
        {
            float angle = i * MathF.PI / 12;
            void Check(Godot.Vector2 centre, Godot.Vector2 cuff)
            {
                var frame = SoldierStage.HandFrame(pos, angle, .97f, mirror, centre, cuff);
                Assert.InRange(pos.DistanceTo(frame * centre), 0, .001f);
                Assert.True((pos - frame * cuff).Normalized().Dot(Godot.Vector2.FromAngle(angle)) > .9999f);
            }
            Check(new(397, 746), new(391, 714));
            Check(new(685, 640), new(647, 636));
            Check(new(39, 49), new(14, 49));

            var shaft = Godot.Vector2.FromAngle(angle);
            var grip = SoldierStage.GraspFrame(pos, shaft, .97f, mirror);
            Assert.True(grip.X.Normalized().IsEqualApprox(shaft));
            Assert.True(grip.Y.Normalized().IsEqualApprox(shaft.Orthogonal() * (mirror ? 1 : -1)));
        }
    }

    [Fact]
    public void Grip_views_use_the_spatial_forearm_and_keep_the_front_and_rear_hands_distinct()
    {
        var idle = SpearPose.Idle(0);
        SoldierStage.GripView Grip(Gesture move, bool right, float t) =>
            SoldierStage.GripAt(new SoldierPose(SpearPose.Sample(move, t, idle, idle)), right);

        for (int i = 195; i <= 290; i++)
        {
            float t = i * .001f;
            var order = Grip(Gesture.Volley, false, t);
            var strike = Grip(Gesture.Thrust, true, t);
            Assert.True(order.Lengthwise && order.Facing > .35f);
            Assert.True(strike.Lengthwise && strike.Facing < -.7f);
            Assert.True(strike.Axis.X > .9f && strike.Arm.X > .8f);
            Assert.False(Grip(Gesture.Brace, false, t).Lengthwise);
            Assert.False(Grip(Gesture.Recoil, false, t).Lengthwise);
            var front = Grip(Gesture.Dash, false, t);
            var rear = Grip(Gesture.Dash, true, t);
            Assert.False(front.Lengthwise);
            Assert.True(rear.Facing < -.6f);
            Assert.NotEqual(front.Cel, rear.Cel);
        }

        // The thrust drives over the haft. The cut turns the thumb web toward the viewer.
        var right = Grip(Gesture.Thrust, true, SpearPose.Contact);
        var left = Grip(Gesture.DiagonalCut, false, SpearPose.Contact);
        Assert.False(left.Lengthwise);
        Assert.Equal(SoldierStage.Grasp.ThumbWeb, left.Cel);
        Assert.Equal(SoldierStage.Grasp.AlongBack, right.Cel);
        Assert.NotEqual(right.Mirror, left.Mirror);
    }

    [Fact]
    public void Grip_normals_follow_the_elbow_and_stay_perpendicular_to_the_shaft()
    {
        var idle = SpearPose.Idle(0);
        SoldierPose At(Gesture gesture, float time) => new(SpearPose.Sample(gesture, time, idle, idle));
        static float Facing(SoldierPose body, bool right) =>
            body.GripNormal(right).Dot(SoldierStage.TowardEye(right ? body.RightHand : body.LeftHand));

        Assert.True(Facing(new SoldierPose(idle), false) > .5f);
        Assert.True(Facing(At(Gesture.Brace, SpearPose.Contact), true) < -.85f);
        Assert.True(Facing(At(Gesture.Recoil, SpearPose.Follow), true) < -.85f);
        Assert.True(Facing(At(Gesture.Thrust, SpearPose.Follow), true) < -.7f);
        Assert.True(MathF.Abs(Facing(At(Gesture.DiagonalCut, SpearPose.Contact), false)) < .51f);
        Assert.True(Facing(At(Gesture.Invoke, SpearPose.Contact), false) < -.8f);
        var low = At(Gesture.Slam, SpearPose.Follow);
        Assert.True(Facing(low, true) < -.8f && Facing(low, false) > .7f);

        foreach (var gesture in Enum.GetValues<Gesture>())
        {
            var previous = new SoldierPose(idle);
            for (int i = 1; i <= 630; i++)
            {
                var body = At(gesture, i * .001f);
                Check(previous, body, true);
                Check(previous, body, false);
                previous = body;
            }
        }

        static void Check(SoldierPose previous, SoldierPose body, bool right)
        {
            var normal = body.GripNormal(right);
            Assert.True(normal.IsFinite() && MathF.Abs(normal.Dot(body.Axis)) < .001f);
            Assert.True(body.Elbow(right).DistanceTo(previous.Elbow(right)) < 24);
        }
    }

    [Fact]
    public void Thrust_can_release_into_a_cut_without_the_elbow_flipping_during_the_catch()
    {
        var idle = SpearPose.Idle(0);
        foreach (float time in new[] { SpearPose.Contact, SpearPose.Follow, .37f, .46f, .56f })
        {
            var start = SpearPose.Sample(Gesture.Thrust, time, idle, idle);
            var previous = new SoldierPose(start);
            for (int i = 1; i <= 98; i++)
            {
                var body = new SoldierPose(SpearPose.Sample(Gesture.DiagonalCut, i * .001f, start, idle));
                Assert.True(body.Elbow(true).DistanceTo(previous.Elbow(true)) < 26);
                Assert.True(body.Elbow(false).DistanceTo(previous.Elbow(false)) < 26);
                previous = body;
            }
        }
    }

    [Fact]
    public void Thrust_keeps_the_same_grip_and_the_elbow_below_the_projected_arm()
    {
        var idle = SpearPose.Idle(0);
        for (int i = 0; i <= 630; i++)
        {
            var pose = SpearPose.Sample(Gesture.Thrust, i * .001f, idle, idle);
            var body = new SoldierPose(pose);
            if (pose.RightGrip >= .55f)
                Assert.Equal(SoldierStage.Grasp.AlongBack, SoldierStage.GripAt(body, true).Cel);
            if (i is < 195 or > 290) continue;
            var s = SoldierStage.Project(body.RightShoulder);
            var h = SoldierStage.Project(body.RightHand);
            var e = SoldierStage.Project(body.Elbow(true));
            Assert.InRange((h - s).Normalized().Cross(e - s), 6, 40);
            Assert.True(s.X < e.X && e.X < h.X);
        }
    }

    [Fact]
    public void Palm_strike_chambers_before_extending_at_shoulder_height()
    {
        var idle = SpearPose.Idle(0);
        SoldierPose At(float t) => new(SpearPose.Sample(Gesture.Invoke, t, idle, idle));
        var chamber = At(SpearPose.WindUp);
        Assert.InRange(chamber.RightHand.X - chamber.RightShoulder.X, 55, 100);
        Assert.True(chamber.Elbow(true).Y < chamber.RightHand.Y - 35);
        var hit = At(SpearPose.Contact);
        Assert.True(hit.RightHand.X - hit.RightShoulder.X > 240);
        Assert.InRange(MathF.Abs(hit.RightHand.Y - hit.RightShoulder.Y), 0, 9);
        Assert.True(hit.RightHand.Y > hit.Elbow(true).Y);
        // The left hand is seen from the back once the shaft emerges
        // past the far shoulder, including the first half of recovery.
        for (int i = 120; i <= 400; i++)
        {
            var rear = SoldierStage.GripAt(At(i * .001f), false);
            Assert.Equal(SoldierStage.Grasp.RearBack, rear.Cel);
            Assert.False(rear.Mirror);
        }
        for (int i = 1; i <= 630; i++)
        {
            var before = At((i - 1) * .001f);
            var now = At(i * .001f);
            Assert.True(now.Skull.Z.AngleTo(before.Skull.Z) < .012f);
            Assert.True(now.RightHand.DistanceTo(before.RightHand) < 7);
        }
    }

    [Fact]
    public void Passing_step_turns_continuously_through_the_catch()
    {
        static float Yaw(Godot.Basis part) => MathF.Atan2(-part.X.Z, part.Z.Z);
        static SoldierPose At(float time) => new(SpearPose.Sample(Gesture.Thrust, time, default, default));
        var previous = At(0);
        for (int i = 1; i <= 63; i++)
        {
            var next = At(i * .01f);
            float head = Yaw(next.Skull) - Yaw(previous.Skull);
            float body = Yaw(next.Torso) - Yaw(previous.Torso);
            Assert.InRange(MathF.Abs(head), 0, .16f);
            Assert.InRange(MathF.Abs(body), 0, .18f);
            if (i is >= 3 and <= 18)
            {
                Assert.True(head > 0 && body > 0);
            }
            previous = next;
        }
        var catchPose = At(SpearPose.WindUp);
        Assert.InRange(Yaw(catchPose.Skull), 1.2f, 1.55f);
        Assert.InRange(Yaw(catchPose.Torso), 1.2f, 1.55f);
    }

    [Fact]
    public void Slam_plants_both_feet_then_drives_the_whole_staff_down_and_holds_it_there()
    {
        var sweep = SpearPose.Sample(Gesture.Sweep, SpearPose.Follow, default, default);
        foreach (var start in new[] { default(SpearPose), SpearPose.Charge, sweep })
        {
            SoldierPose At(float seconds) => new(SpearPose.Sample(Gesture.Slam, seconds, start, default));
            var planted = At(SpearPose.Contact - .018f);
            var hit = At(SpearPose.Contact);
            Assert.True(planted.RightHand.Y > hit.RightHand.Y + 30);
            Assert.True(planted.LeftHand.Y > hit.LeftHand.Y + 100);
            Assert.True(hit.LeftAnkle.X - hit.RightAnkle.X > 400);
            Assert.True(hit.Knee(false).Y > hit.Hip.Y);
            Assert.True(hit.Socket(true).DistanceTo(hit.RightAnkle) > 235);
            Assert.True(At(SpearPose.Follow).Hip.Y < hit.Hip.Y - 10);
            for (int i = 0; i <= 20; i++)
            {
                var body = At(SpearPose.Contact + i * (SpearPose.Follow - SpearPose.Contact) / 20);
                Assert.True(body.LeftAnkle.IsEqualApprox(planted.LeftAnkle));
                Assert.True(body.RightAnkle.IsEqualApprox(planted.RightAnkle));
                Assert.True(body.LeftHand.IsEqualApprox(hit.Grip));
                Assert.True(body.RightHand.IsEqualApprox(hit.Shaft(-202)));
                Assert.True(body.Elbow(false).Y > body.LeftHand.Y + 60);
                Assert.True(body.Elbow(true).Y > body.RightHand.Y + 60);
                Assert.InRange(body.Shaft(-343).Y, 0, 55);
                Assert.Equal(0, body.Shaft(SpearPose.Blade).Y, 3);
            }
        }
    }

    [Fact]
    public void Uppercut_stays_planted_and_slam_stops_on_the_floor()
    {
        var start = SpearPose.Charge;
        Assert.True(SpearPose.Sample(Gesture.Slam, SpearPose.WindUp, start, default).Travel.Y < -140);
        var below = SpearPose.Sample(Gesture.RisingCut, SpearPose.Contact - .01f, default, default);
        var above = SpearPose.Sample(Gesture.RisingCut, SpearPose.Contact + .01f, default, default);
        Assert.True(below.Tip.Y - above.Tip.Y > 100);
        for (int i = 0; i < 100; i++)
        {
            float t = SpearPose.Duration * i / 100;
            var cut = SpearPose.Sample(Gesture.RisingCut, t, default, default);
            Assert.Equal(0, cut.Travel.Y);
            Assert.Equal(0, cut.Lift);
            Assert.Equal(0, cut.RearLift);
            Assert.Equal(0, cut.Step);
            var slam = SpearPose.Sample(Gesture.Slam, t, start, default);
            var height = new SoldierPose(slam).Shaft(SpearPose.Blade).Y;
            Assert.True(height - slam.Travel.Y >= -.01f);
            if (t >= SpearPose.Contact && t <= SpearPose.Follow)
            {
                Assert.Equal(0, height, 3);
                Assert.Equal(0, slam.Travel.Y);
            }
        }
    }

    [Fact]
    public void Flurry_counts_waves_instead_of_targets_and_respects_the_command_limit()
    {
        Assert.Equal(1, StagePlayback.CascadeBeats(3, 4, 3));
        Assert.Equal(1, StagePlayback.CascadeBeats(3, 3, 3));
        Assert.Equal(2, StagePlayback.CascadeBeats(3, 2, 3));
        Assert.Equal(3, StagePlayback.CascadeBeats(3, 1, 3));
        Assert.Equal(2, StagePlayback.CascadeBeats(4, 1, 2));
    }

    [Fact]
    public void Flurry_jumps_once_varies_two_handed_jabs_and_finishes_with_a_single_hand()
    {
        var idle = SpearPose.Idle(0);
        foreach (int count in new[] { 1, 2, 3, 4, 8 })
        {
            var start = idle;
            float lastHeight = 0;
            for (int i = 0; i < count; i++)
            {
                var beat = new FlurryBeat(i, count);
                SpearPose At(float t) => SpearPose.Sample(Gesture.DashFlurry, t, start, idle, 1.5f, beat);
                Assert.Equal(start, At(0));
                if (i == 0) Assert.True(At(.085f).Travel.Y < -65);
                else Assert.Equal(start.Travel, At(.085f).Travel);
                var hit = At(SpearPose.Contact);
                var body = new SoldierPose(hit);
                Assert.Equal(new Godot.Vector2(816, 0), hit.Travel);
                Assert.True(body.RightHand.IsEqualApprox(body.Shaft(-202)));
                Assert.Equal(idle, At(SpearPose.Duration));
                if (i == count - 1)
                {
                    Assert.Equal(1, hit.Pass);
                    Assert.True(body.LeftHand.DistanceTo(body.Grip) > 200);
                    Assert.True(hit.Tip.X > At(.12f).Tip.X + 300);
                    Assert.Equal(hit, At(SpearPose.Contact + .04f));
                }
                else
                {
                    Assert.True(body.LeftHand.IsEqualApprox(body.Grip));
                    Assert.Equal(0, hit.Pass);
                    if (i > 0)
                    {
                        Assert.InRange(MathF.Abs(hit.Tip.Y - lastHeight), 15, 100);
                        Assert.True(beat.Delay < .1f);
                    }
                    lastHeight = hit.Tip.Y;
                    start = At(SpearPose.Contact + .2f);
                    Assert.Equal(hit.Travel, start.Travel);
                    Assert.True(start.Tip.X < hit.Tip.X - 140);
                }
            }
        }
    }

    [Fact]
    public void Dash_respects_both_the_target_and_the_centre_card()
    {
        float room = SpearPose.DashScale(3000, 1300);
        Assert.InRange(room * 544 + 375, 1299.9f, 1300.1f);
        Assert.True(SpearPose.DashScale(1390, 1300) < room);
        Assert.InRange(SpearPose.DashScale(0, -1), 0, .2f);
        Assert.Equal(2.1f, SpearPose.DashScale(9000, 9000));
    }

    [Fact]
    public void Fully_blocked_attacks_spark_instead_of_showing_a_damaging_hit()
    {
        foreach (var card in ModelDb.AllCards.Where(CardMotif.Owns))
            Assert.Equal(Effect.Clash, StageEffects.Impact(card, blocked: true));
        Assert.Equal(Effect.Lightning, StageEffects.Impact(ModelDb.Card<ThunderOnStillLake>(), false));
        Assert.Equal(Effect.Cinders, StageEffects.Impact(ModelDb.Card<FlameStrike>(), false));
        Assert.Equal(Effect.Constellation, StageEffects.Impact(ModelDb.Card<StarryNightStrike>(), false));
        Assert.Equal(Effect.Crescent, StageEffects.Impact(ModelDb.Card<MusouAttack>(), false));
        Assert.Equal(Effect.Pierce, StageEffects.Impact(ModelDb.Card<StrikeLongtao>(), false));
    }

    [Fact]
    public async Task Charge_follows_spending_and_resets_when_played()
    {
        var horse = await AddToHand<SendHorseWithoutHay>();
        HandLight Current() => HandLight.Read(horse, true, horse.ShouldGlowGold, false);
        Assert.Equal(0, Current().Charge);
        await Play(await AddToHand<DefendLongtao>());
        var partial = Current();
        Assert.Equal(1f / 3, partial.Charge, 4);
        Assert.Equal(HandSignal.Normal, partial.Signal);
        await Play(await AddToHand<DefendLongtao>());
        Assert.True(Current().Intensity(false, false) > partial.Intensity(false, false));
        await Play(await AddToHand<DefendLongtao>());
        Assert.Equal(new HandLight(HandSignal.Ready, 1), Current());
        await Play(horse);
        Assert.Equal(0, Current().Charge);
    }

    [Fact]
    public async Task Unplayable_cards_stay_dark_even_with_focus_or_a_stored_bonus()
    {
        var lake = Upgrade(await AddToHand<ThunderOnStillLake>());
        Assert.Equal(0, HandLight.Read(lake, true, false, false).Charge);
        lake.EnergyCost.AddUntilPlayed(-2);
        Assert.Equal(.5f, HandLight.Read(lake, true, false, false).Charge);
        lake.DynamicVars.Damage.BaseValue += 1;
        var unavailable = HandLight.Read(lake, false, true, false);
        Assert.Equal(0f, unavailable.Intensity(true, true));
        Assert.Equal(0f, unavailable.Intensity(false, false));
        Assert.Equal(HandSignal.Ready, HandLight.Read(lake, true, false, false).Signal);
        Assert.Equal(HandSignal.Warning, HandLight.Read(lake, true, true, true).Signal);
        var snap = await AddToHand<FingerSnapStrike>();
        snap.EnergyCost.SetThisCombat(0);
        Assert.Equal(new HandLight(HandSignal.Ready, 1), HandLight.Read(snap, true, false, false));
    }

    [Fact]
    public void Motifs_work_without_an_owner_and_survive_card_copies()
    {
        Assert.False(CardMotif.Owns(null));
        Assert.False(CardMotif.Owns(ModelDb.Card<StrikeIronclad>()));
        var cards = ModelDb.AllCards.Where(CardMotif.Owns).ToList();
        Assert.Contains(cards, card => card is StrikeLongtao);
        Assert.Contains(cards, card => card is NextOfKin);
        foreach (var card in cards)
        {
            Motif motif = CardMotif.For(card);
            Assert.Equal(motif, CardMotif.For(card.ToMutable()));
            if (card is ScriptCardTemplate or ScriptRecordCardTemplate)
                Assert.Equal(Motif.Scroll, motif);
            if (card is ChargeCardTemplate)
                Assert.Equal(Motif.Bolt, motif);
            if (card is FamilyCardTemplate)
                Assert.Equal(Motif.Knot, motif);
        }
        Assert.Equal(Motif.Brush, CardMotif.For(ModelDb.Card<FireNova>()));
        Assert.Equal(Motif.Brush, CardMotif.For(ModelDb.Card<FireMeteorShower>()));
        Assert.Equal(Motif.Fire, CardMotif.For(ModelDb.Card<FlameStrike>()));
    }
}
