using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using Squ.Powers;

namespace Squ.Presentation;

internal enum GeneralForm { None, Civil, Martial }

/// <summary>Read the actual active powers, never the collection of unlocked scripts.</summary>
internal struct StageAura
{
	internal int Scripts;
	internal GeneralForm General;
	internal bool Universe, Phasing, Chained, Tinder;
	internal int Burning;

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
					state.Scripts++;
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
}
