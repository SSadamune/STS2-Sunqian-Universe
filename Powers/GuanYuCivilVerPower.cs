using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

[RegisterPower]
public sealed class GuanYuCivilVerPower : ScriptPowerTemplate
{
    public override string MutuallyExclusiveGroup => GuanYuCivilVer.FormGroup;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/GuanYuCivilVerPower.png",
        BigIconPath: "res://images/powers/GuanYuCivilVerPowerBig.png");

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<VigorPower>(),
    ];

    public override async Task AfterBlockGained(
        Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != Owner || Owner.IsDead
            || cardSource?.Type != CardType.Skill || cardSource.Owner.Creature != Owner)
        {
            return;
        }

        decimal vigor = decimal.Floor(decimal.Truncate(amount) * Amount / 100m);
        if (vigor <= 0m) return;

        Flash();
        await PowerCmd.Apply<VigorPower>(
            new ThrowingPlayerChoiceContext(), Owner, vigor, Owner, null);
    }
}
