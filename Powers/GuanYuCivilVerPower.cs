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
public sealed class GuanYuCivilVerPower : GuanYuScriptPower
{
    protected override int Threshold => 8;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/GuanYuCivilVerPower.png",
        BigIconPath: "res://images/powers/GuanYuCivilVerPowerBig.png");

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromPower<StretchPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<VigorPower>(),
    ];

    protected override Task OnScriptApplied(Creature? applier, CardModel? cardSource)
    {
        SquSfx.Play(SquSfx.GuanDiFormCivilSunqianEvent);
        return PowerCmd.Apply<StretchPower>(ActivationChoiceContext, Owner, Amount, Owner, cardSource);
    }

    public override Task AfterBlockGained(
        Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != Owner) return Task.CompletedTask;
        return Accumulate<VigorPower>(new ThrowingPlayerChoiceContext(), (int)amount);
    }
}
