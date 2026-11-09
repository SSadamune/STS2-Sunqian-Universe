#nullable enable
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Commands.Builders;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Squ.Powers;

[RegisterPower]
public sealed class SwaggeringDisregardPower : CompanionSkillPower
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/LifeContractPower.png",
        BigIconPath: "res://images/powers/LifeContractPowerBig.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [..base.AdditionalHoverTips, HoverTipFactory.FromPower<StrengthPower>()];

    public override async Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (!Owner.IsAlive || !IsActive || Owner.PetOwner is not { } player
            || !command.Results.SelectMany(hit => hit).Any(result => result.Receiver == player.Creature)) return;
        Flash();
        await PowerCmd.Apply<StrengthPower>(context, Owner, 1, Owner, null);
    }
}
