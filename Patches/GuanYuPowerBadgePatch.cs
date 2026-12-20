using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using Squ.Powers;

#nullable enable

namespace Squ.Patches;

[HarmonyPatch(typeof(NPower), "RefreshAmount")]
internal static class GuanYuPowerBadgePatch
{
    internal const string BadgeName = "GuanYuRemaining";

    [HarmonyPostfix]
    private static void Postfix(NPower __instance, PowerModel? ____model)
    {
        var badge = __instance.GetNodeOrNull<Label>(BadgeName);
        if (____model is not GuanYuScriptPower script)
        {
            badge?.Hide();
            return;
        }

        // 原生角标显示每次奖励，左上角另标出距下次触发的差值。
        if (badge == null)
        {
            var amount = __instance.GetNode<Label>("%AmountLabel");
            badge = new Label
            {
                Name = BadgeName,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = new Vector2(2, -5),
                Size = new Vector2(24, 22),
            };
            badge.AddThemeFontOverride("font", amount.GetThemeFont("font"));
            badge.AddThemeFontSizeOverride("font_size", 16);
            badge.AddThemeColorOverride("font_color", new Color("92edff"));
            badge.AddThemeColorOverride("font_outline_color", new Color("142032"));
            badge.AddThemeConstantOverride("outline_size", 5);
            __instance.AddChild(badge);
        }
        badge.Text = script.Remaining.ToString();
        badge.Show();
    }
}
