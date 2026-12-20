using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Saves.Runs;
using Squ.Powers;
using Squ.Script;

namespace Squ.Cards;

internal interface IGuanYuProgress
{
    int Accumulated { get; set; }
}

public abstract class GuanYuScriptRecord<TPower> : MaterialReuseScriptRecordCardTemplate<TPower, GuanDiForm>, IGuanYuProgress
    where TPower : GuanYuScriptPower
{
    [SavedProperty]
    public int Accumulated { get; set; }

    public override bool CanBeGeneratedInCombat => false;
    protected override int InitialAmount => GuanDiForm.BaseReward;
    protected override int AmountPerUpgrade => GuanDiForm.RewardPerUpgrade;
    public override string MutuallyExclusiveGroup => GuanYuCivilVer.FormGroup;

    protected override void ConfigurePower(TPower power, GuanDiForm source, Player player) =>
        power.AttachRecord(this);

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        string progress = string.Empty;
        if (IsMutable && Pile?.Type == ScriptSystem.ScriptCollectionPile
            && Owner.Creature.GetPower<TPower>() is { } active)
        {
            var line = new LocString("cards", Id.Entry + ".progress");
            line.Add("Remaining", active.Remaining);
            progress = "\n" + line.GetFormattedText();
        }
        description.Add("Progress", progress);
    }
}
