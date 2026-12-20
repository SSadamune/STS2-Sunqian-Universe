using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Squ.Cards;

#nullable enable

namespace Squ.Powers;

public abstract class GuanYuScriptPower : ScriptPowerTemplate
{
    private IGuanYuProgress? _record;

    public override PowerStackType StackType => PowerStackType.Counter;
    public override string MutuallyExclusiveGroup => GuanYuCivilVer.FormGroup;
    protected abstract int Threshold { get; }
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar(nameof(Remaining), Threshold)];
    public int Remaining => DynamicVars[nameof(Remaining)].IntValue;

    // 切换剧本会重建能力，未满一次的进度由本场战斗的剧本记录保留。
    internal void AttachRecord(IGuanYuProgress record)
    {
        _record = record;
        DynamicVars[nameof(Remaining)].BaseValue = Threshold - record.Accumulated;
    }

    protected async Task Accumulate<TReward>(PlayerChoiceContext context, int gained)
        where TReward : PowerModel
    {
        if (gained <= 0 || Owner.IsDead) return;

        int total = Threshold - Remaining + gained;
        int remainder = total % Threshold;
        if (_record != null) _record.Accumulated = remainder;
        DynamicVars[nameof(Remaining)].BaseValue = Threshold - remainder;
        InvokeDisplayAmountChanged();

        // 每次越过门槛都单独发放，让其他能力逐次响应。
        for (int count = total / Threshold; count > 0; count--)
        {
            await PowerCmd.Apply<TReward>(context, Owner, Amount, Owner, null);
        }
    }
}
