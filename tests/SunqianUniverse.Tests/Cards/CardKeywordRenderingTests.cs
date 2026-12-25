using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using Squ.Character;
using Squ.Presentation;
using TestTheSpire;
using Xunit;

namespace Squ.Tests.Cards;

public sealed class CardKeywordRenderingTests : SunqianCombatTestSuite
{
    protected override void ConfigureBattle(CombatTestBattleBuilder battle) =>
        battle.Player<SunqianCharacter>().AddEnemy<BigDummy>().WithSeed("card-keyword-rendering");

    [Fact]
    public void Reward_cards_and_hover_previews_leave_bound_keywords_unchanged() =>
        OutsideCombat(() => CheckAllCards(PileType.None));

    [Fact]
    public void Hand_cards_and_hover_previews_leave_bound_keywords_unchanged() =>
        CheckAllCards(PileType.Hand);

    private void CheckAllCards(PileType pile)
    {
        var registered = ModelDb.AllCards.Where(CardMotif.Owns).OrderBy(c => c.Id.Entry).ToArray();
        Assert.NotEmpty(registered);
        var node = PreloadManager.Cache.GetScene("res://scenes/cards/card.tscn").Instantiate<NCard>();
        NGame.Instance!.AddChild(node);
        try
        {
            Assert.True(node.IsNodeReady());
            foreach (var canonical in registered)
            {
                // Material Reuse records have no finite upgrade limit.
                int max = canonical.MaxUpgradeLevel == int.MaxValue ? 3 : canonical.MaxUpgradeLevel;
                for (int level = 0; level <= max; level++)
                {
                    CheckVariant(canonical, level, false);
                    if (level > 0) CheckVariant(canonical, level, true);
                }
            }
        }
        finally
        {
            node.QueueFree();
        }

        void CheckVariant(CardModel canonical, int level, bool preview)
        {
            var card = pile == PileType.Hand
                ? Combat.CreateCard(canonical, Player)
                : Player.RunState.CreateCard(canonical, Player);
            for (int i = 1; i <= level; i++)
            {
                if (preview && i == level)
                    card.UpgradePreviewType = pile == PileType.Hand
                        ? CardUpgradePreviewType.Combat : CardUpgradePreviewType.Deck;
                card.UpgradeInternal();
                if (!preview || i < level) card.FinalizeUpgradeInternal();
            }

            string context = $"{card.Id} level={level} preview={card.UpgradePreviewType} pile={pile}";
            AssertStable(card, context, () =>
            {
                node.Model = card;
                node.UpdateVisuals(pile, CardPreviewMode.Normal);
                if (preview) node.UpdateVisuals(pile, CardPreviewMode.Upgrade);
                foreach (var tip in IHoverTip.RemoveDupes(card.HoverTips).OfType<CardHoverTip>())
                    CheckHoverCard(tip, context);
                node.UpdateVisuals(pile, CardPreviewMode.Normal);
                if (pile == PileType.None) node.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                _ = card.HoverTips.ToArray();
            });
        }
    }

    private static void CheckHoverCard(CardHoverTip tip, string context)
    {
        // The factory may add keywords to a fresh clone before the UI binds it.
        var container = new NHoverTipCardContainer();
        NGame.Instance!.AddChild(container);
        try
        {
            AssertStable(tip.Card, $"{context} -> {tip.Card.Id} level={tip.Card.CurrentUpgradeLevel}", () =>
            {
                container.Add(tip);
                var preview = container.GetChild(0).GetNode<NCard>("%Card");
                Assert.True(preview.IsNodeReady());
                Assert.Same(tip.Card, preview.Model);
            });
        }
        finally
        {
            container.Free();
        }
    }

    private static void AssertStable(CardModel card, string context, Action render)
    {
        // Removing an absent keyword still notifies listeners and can trigger another redraw.
        var before = card.Keywords.ToHashSet();
        int notifications = 0;
        void OnChange() => notifications++;
        card.KeywordsChanged += OnChange;
        try
        {
            render();
            Assert.True(notifications == 0 && before.SetEquals(card.Keywords),
                $"{context}: KeywordsChanged={notifications}, before=[{string.Join(", ", before)}], " +
                $"after=[{string.Join(", ", card.Keywords)}]");
        }
        finally
        {
            card.KeywordsChanged -= OnChange;
        }
    }
}
