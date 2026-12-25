using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Audio;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Powers;

[RegisterPower]
public sealed class GuanYuMartialVerPower : GuanYuScriptPower
{
    protected override int Threshold => 12;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/GuanYuMartialVerPower.png",
        BigIconPath: "res://images/powers/GuanYuMartialVerPowerBig.png");

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<StretchPower>(),
    ];

    protected override Task OnScriptApplied(Creature? applier, CardModel? cardSource)
    {
        SquSfx.Play(SquSfx.GuanDiFormMartialZhouCangEvent);
        return PowerCmd.Apply<VigorPower>(ActivationChoiceContext, Owner, Amount, Owner, cardSource);
    }

    public override Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner || !props.IsPoweredAttack()) return Task.CompletedTask;
        return Accumulate<StretchPower>(choiceContext, result.TotalDamage);
    }
}
