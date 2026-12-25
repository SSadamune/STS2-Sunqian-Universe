using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using Squ.Cards;
using Squ.Combat;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class LaserSwordAssassinationTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle)
    {
        battle
            .Player<Ironclad>()
            .AddEnemy<BigDummy>()
            .WithSeed("sunqian-laser-sword-assassination");
    }

    [Fact]
    public async Task LaserSwordAssassination_uses_intent_based_damage_multiplier()
    {
        var enemy = EnemyAt(0);
        int hpBefore = enemy.CurrentHp;
        bool amplified = !SquEnemyIntent.IntendsToAttack(enemy);
        var card = await AddToHand<LaserSwordAssassination>();

        await Play(card, enemy);

        int multiplier = amplified
            ? LaserSwordAssassination.CanonicalDamageMultiplier
            : 1;
        Assert.Equal(
            hpBefore - LaserSwordAssassination.CanonicalDamage * multiplier,
            enemy.CurrentHp);
    }

    [Fact]
    public void Hover_previews_show_only_remaining_levels_and_preserve_their_highlights()
    {
        var card = ModelDb.Card<LaserSwordAssassination>().ToMutable();
        Assert.Empty(Previews(card));

        OutsideCombat(() =>
        {
            string[] highlights = ["三倍", "穿透伤害", "保留"];
            for (int start = 0; start <= 3; start++)
            {
                var previews = Previews(card);
                Assert.Equal(3 - start, previews.Length);
                for (int i = 0; i < previews.Length; i++)
                {
                    var preview = previews[i];
                    int level = start + i + 1;
                    Assert.Equal(level, preview.CurrentUpgradeLevel);
                    Assert.Equal(CardUpgradePreviewType.Deck, preview.UpgradePreviewType);
                    Assert.EndsWith(new string('+', level), preview.Title);
                    Assert.Empty(Previews(preview));
                    string text = preview.GetDescriptionForUpgradePreview();
                    Assert.Contains($"[green]{highlights[level - 1]}[/green]", text);
                    Assert.Contains($"[green]{4 + level}[/green]", text);
                    if (level < 3) Assert.Contains($"可升级{3 - level}次", text);
                    else Assert.DoesNotContain("可升级", text);
                }
                Assert.Equal(start, card.CurrentUpgradeLevel);
                if (start < 3)
                {
                    card.UpgradeInternal();
                    card.FinalizeUpgradeInternal();
                }
            }
            Assert.Contains(CardKeyword.Retain, card.Keywords);
            Assert.Contains("[gold]保留[/gold]", card.GetDescriptionForPile(PileType.Deck));
        });
    }

    [Fact]
    public void Rendering_the_last_preview_never_mutates_retain_or_notifies_keyword_listeners()
    {
        OutsideCombat(() =>
        {
            var preview = Previews(ModelDb.Card<LaserSwordAssassination>().ToMutable()).Last();
            Assert.Contains(CardKeyword.Retain, preview.Keywords);
            int notifications = 0;
            preview.KeywordsChanged += () => notifications++;
            for (int i = 0; i < 3; i++)
            {
                // The hover container draws Normal first, then UpgradePreviewHoverCardPatch redraws it.
                foreach (string text in new[] { preview.GetDescriptionForPile(PileType.Deck),
                             preview.GetDescriptionForUpgradePreview() })
                {
                    Assert.StartsWith("[green]保留[/green]。\n", text);
                    Assert.Equal(1, text.Split("保留").Length - 1);
                }
            }
            Assert.Equal(0, notifications);
            Assert.Contains(CardKeyword.Retain, preview.Keywords);
            Assert.Contains(preview.HoverTips, tip => tip.Id == HoverTipFactory.FromKeyword(CardKeyword.Retain).Id);
        });
    }

    [Fact]
    public void A_blocked_upgrade_stops_at_the_last_valid_preview_without_retrying()
    {
        OutsideCombat(() =>
        {
            var harmony = new Harmony("sunqian-universe.tests.laser-preview");
            var upgrade = AccessTools.Method(typeof(CardModel), nameof(CardModel.UpgradeInternal));
            blockedAttempts = 0;
            harmony.Patch(upgrade, prefix: new HarmonyMethod(typeof(LaserSwordAssassinationTests),
                nameof(BlockSecondUpgrade)));
            try
            {
                var card = ModelDb.Card<LaserSwordAssassination>().ToMutable();
                var first = Assert.Single(Previews(card));
                Assert.Equal(1, first.CurrentUpgradeLevel);
                Assert.Equal(1, blockedAttempts);
                Assert.Equal(0, card.CurrentUpgradeLevel);
            }
            finally
            {
                harmony.Unpatch(upgrade, HarmonyPatchType.Prefix, harmony.Id);
            }
        });
    }

    private static int blockedAttempts;

    private static bool BlockSecondUpgrade(CardModel __instance)
    {
        if (__instance is not LaserSwordAssassination { CurrentUpgradeLevel: 1,
                UpgradePreviewType: CardUpgradePreviewType.Deck }) return true;
        // Let retries through so a regression fails the test instead of hanging the runner.
        return ++blockedAttempts > 1;
    }

    private static CardModel[] Previews(CardModel card) =>
        IHoverTip.RemoveDupes(card.HoverTips).OfType<CardHoverTip>().Select(tip => tip.Card).ToArray();

    private static void OutsideCombat(Action check)
    {
        // TestTheSpire starts every case in combat. Simulate the reward screen synchronously.
        var turn = AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!;
        var inProgress = AccessTools.Property(turn.GetType(), "IsInProgress");
        var previous = inProgress.GetValue(turn);
        try
        {
            inProgress.SetValue(turn, false);
            check();
        }
        finally
        {
            inProgress.SetValue(turn, previous);
        }
    }
}
