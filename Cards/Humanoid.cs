using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Squ.Cards;

[RegisterCard(typeof(LiubeiCardPool), StableEntryStem = "humanoid")]
public sealed class Humanoid : SelfHarmCardTemplate
{
    public Humanoid() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("SelfHarm", 4), new SummonVar(8)];
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://images/cards/PrisonerPlaceholder.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        ..SelfHarmSystem.HasSelfHarm(this)
            ? new[] { SquKeywords.CreateSelfHarmHoverTip(SelfHarmSystem.GetAmountVar(this)) }
            : System.Array.Empty<IHoverTip>(),
        CompanionSummonKeywords.NamedHoverTip(CompanionSummons.ThirdBrotherId, DynamicVars.Summon),
        ..HoverTipFactory.FromPowerWithPowerHoverTips<MentalPollutionPower>(),
    ];
    protected override void AddExtraSelfHarmArgs(LocString description) =>
        SquKeywords.AddNestedLoc(description, "SummonText",
            CompanionSummonKeywords.NamedCardText(CompanionSummons.ThirdBrotherId, DynamicVars.Summon));
    protected override async Task PlayAfterSelfHarm(PlayerChoiceContext context, CardPlay play)
    {
        await CompanionSummons.SummonSpecific(context, Owner, CompanionSummons.ThirdBrotherId,
            DynamicVars.Summon.BaseValue, this);
        await CompanionSkills.UnlockForCompanion<MentalPollutionPower>(
            context, Owner, CompanionSummons.ThirdBrotherId);
    }
    protected override void OnUpgrade() => DynamicVars.Summon.UpgradeValueBy(3);
}
