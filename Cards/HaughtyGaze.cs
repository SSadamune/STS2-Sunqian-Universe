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

[RegisterCard(typeof(LiubeiCardPool), StableEntryStem = "haughty_gaze")]
public sealed class HaughtyGaze : ModCardTemplate
{
    public HaughtyGaze() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new SummonVar(11)];
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://images/cards/PrisonerPlaceholder.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        CompanionSummonKeywords.NamedHoverTip(CompanionSummons.SecondBrotherId, DynamicVars.Summon),
        ..HoverTipFactory.FromPowerWithPowerHoverTips<SwaggeringDisregardPower>(),
    ];
    protected override void AddExtraArgsToDescription(LocString description) =>
        SquKeywords.AddNestedLoc(description, "SummonText",
            CompanionSummonKeywords.NamedCardText(CompanionSummons.SecondBrotherId, DynamicVars.Summon));
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        await CompanionSummons.SummonSpecific(context, Owner, CompanionSummons.SecondBrotherId,
            DynamicVars.Summon.BaseValue, this);
        await CompanionSkills.UnlockForCompanion<SwaggeringDisregardPower>(
            context, Owner, CompanionSummons.SecondBrotherId);
    }
    protected override void OnUpgrade() => DynamicVars.Summon.UpgradeValueBy(5);
}
