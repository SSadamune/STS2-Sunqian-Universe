#nullable enable
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Squ.Powers;

[RegisterPower]
public sealed class MentalPollutionPower : CompanionSkillPower
{
    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://images/powers/LifeContractPower.png",
        BigIconPath: "res://images/powers/LifeContractPowerBig.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [..base.AdditionalHoverTips, HoverTipFactory.FromPower<StrengthPower>(), HoverTipFactory.FromPower<BurningPower>()];

    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource) =>
        dealer == Owner && result.TotalDamage > 0
            ? Weaken(context, result.Receiver, cardSource) : Task.CompletedTask;

    public override Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource) =>
        applier == Owner && power is BurningPower && amount > 0
            ? Weaken(context, power.Owner, cardSource) : Task.CompletedTask;

    internal async Task Weaken(PlayerChoiceContext context, Creature target, CardModel? cardSource)
    {
        if (!IsActive || !Owner.IsAlive || !target.IsAlive || target.Side == Owner.Side) return;
        Flash();
        await PowerCmd.Apply<MentalPollutionStrengthDownPower>(context, target, 1, Owner, cardSource);
    }

    // Preserve player-based Burning modifiers while recording which companion applied it.
    internal static async Task ApplyBurning(PlayerChoiceContext context, Creature companion,
        Creature target, decimal amount, CardModel? cardSource)
    {
        int before = target.GetPowerAmount<BurningPower>();
        await PowerCmd.Apply<BurningPower>(context, target, amount, companion.PetOwner!.Creature, cardSource);
        if (target.GetPowerAmount<BurningPower>() > before && companion.GetPower<MentalPollutionPower>() is { } skill)
            await skill.Weaken(context, target, cardSource);
    }
}
