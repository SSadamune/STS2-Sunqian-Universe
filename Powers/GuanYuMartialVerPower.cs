using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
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
public sealed class GuanYuMartialVerPower : ScriptPowerTemplate
{
    public override string MutuallyExclusiveGroup => GuanYuCivilVer.FormGroup;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/GuanYuMartialVerPower.png",
        BigIconPath: "res://images/powers/GuanYuMartialVerPowerBig.png");

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<StretchPower>(),
    ];

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner || Owner.IsDead || !props.IsPoweredAttack())
        {
            return;
        }

        decimal stretch = decimal.Floor(result.TotalDamage * (decimal)Amount / 100m);
        if (stretch <= 0m) return;

        Flash();
        await PowerCmd.Apply<StretchPower>(choiceContext, Owner, stretch, Owner, null);
    }
}
