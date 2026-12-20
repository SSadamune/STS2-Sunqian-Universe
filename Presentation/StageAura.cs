#nullable enable
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using Squ.Powers;

namespace Squ.Presentation;

internal enum GeneralForm { None, Civil, Martial }

/// <summary>Read the actual active powers, never the collection of unlocked scripts.</summary>
internal struct StageAura
{
	internal List<HaloStyle>? Scripts;
	internal GeneralForm General;
	internal bool Universe, Phasing, Chained, Tinder;
	internal int Burning;
	internal readonly bool HasBackdrop => General != GeneralForm.None || Universe || Phasing || Chained || Tinder || Burning > 0;

	internal static bool Supports(PowerModel power) =>
		power is ScriptPowerTemplate or SunqianUniversePower or PhasingPower or IronChainPower
			or TinderPower or GoodFirePower or BurningPower;

	internal static StageAura Read(IReadOnlyList<PowerModel> powers)
	{
		StageAura state = default;
		for (int i = 0; i < powers.Count; i++)
		{
			switch (powers[i])
			{
				case ScriptPowerTemplate script:
					(state.Scripts ??= []).Add(StyleFor(script));
					if (script is GuanYuCivilVerPower) state.General = GeneralForm.Civil;
					if (script is GuanYuMartialVerPower) state.General = GeneralForm.Martial;
					break;
				case SunqianUniversePower: state.Universe = true; break;
				case PhasingPower: state.Phasing = true; break;
				case IronChainPower: state.Chained = true; break;
				case TinderPower or GoodFirePower: state.Tinder = true; break;
				case BurningPower burn: state.Burning = burn.Amount; break;
			}
		}
		return state;
	}

	internal static HaloStyle StyleFor(ScriptPowerTemplate script) => script switch
	{
		GuanYuCivilVerPower => new(HaloLine.Silk, new("08eeb9"), new("fff19a")),
		GuanYuMartialVerPower => new(HaloLine.Blade, new("ff1d43"), new("ffb627")),
		ScriptSunqianPower => new(HaloLine.Stars, new("9952ff"), new("58f3ff")),
		ScriptServantPower => new(HaloLine.Orbit, new("37ceb4"), new("e1fff3")),
		ScriptGruntPower => new(HaloLine.Seal, new("398cff"), new("85ffff")),
		ScriptViceGeneralPower => new(HaloLine.Orbit, new("3976ff"), new("ffdf84")),
		ScriptPartTimeGeneralPower => new(HaloLine.Seal, new("ff982c"), new("fff5ae")),
		ScriptTwoWordPoetPower => new(HaloLine.Silk, new("cb69ff"), new("ffb8da")),
		ScriptOneManOneCityPower => new(HaloLine.Circuit, new("128bff"), new("4effef")),
		ScriptNeutralAmbushPower => new(HaloLine.Circuit, new("7648ff"), new("ff81c4")),
		ScriptNightRaidWuchaoPower => new(HaloLine.Stars, new("3950ff"), new("ffa84d")),
		ScriptBombardChibiPower => new(HaloLine.Flame, new("ff2d52"), new("ffad43")),
		ScriptBurningLinkedCampsPower => new(HaloLine.Flame, new("ff4e0b"), new("ffdf33")),
		ScriptBowangParadoxAdvancePower => new(HaloLine.Circuit, new("20da78"), new("cdff73")),
		ScriptBowangParadoxArsonPower => new(HaloLine.Flame, new("ff276b"), new("ffa9db")),
		ScriptEunuchPower => new(HaloLine.Silk, new("e03298"), new("ffc75d")),
		ScriptExecutionCommanderPower => new(HaloLine.Seal, new("cc235e"), new("ff9958")),
		ScriptHeadsmanPower => new(HaloLine.Blade, new("e8175b"), new("ffd1e3")),
		ScriptXiliangSavagePower => new(HaloLine.Blade, new("ff7431"), new("ffea52")),
		ScriptChickenFootCheesePower => new(HaloLine.Stars, new("ffae16"), new("fff3a3")),
		_ => new(HaloLine.Silk, new("71efd5"), new("ffdb82"))
	};
}
