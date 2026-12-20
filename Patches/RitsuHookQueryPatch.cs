#nullable enable
using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace Squ.Patches;

/// <summary>
/// In RitsuLib 0.6.23 every query rescans all dynamic assemblies before
/// checking the incomplete-index flag. While it is set the library already
/// falls back to visiting all listeners. Keep that conservative result and
/// periodically let the original retry. Assembly loads still refresh the index.
/// </summary>
[HarmonyPatch]
internal static class RitsuHookQueryPatch
{
	private static readonly Type? Index = AccessTools.TypeByName("STS2RitsuLib.Performance.ModelHookIndex");
	[ThreadStatic] private static long _retryAt;

	private static bool Prepare() =>
		Index?.Assembly.GetName().Version == new Version(0, 6, 23, 0)
		&& AccessTools.DeclaredField(Index, "_hasUninspectedCapabilityAssembly") is { IsStatic: true } field
		&& field.FieldType == typeof(int)
		&& AccessTools.DeclaredMethod(Index, "CanFilterQuery") is { IsStatic: true } method
		&& method.ReturnType == typeof(bool);

	private static MethodBase TargetMethod() => AccessTools.DeclaredMethod(Index, "CanFilterQuery");

	private static bool Prefix(ref int ____hasUninspectedCapabilityAssembly, ref bool __result)
	{
		if (Volatile.Read(ref ____hasUninspectedCapabilityAssembly) == 0)
			return true;

		long now = Environment.TickCount64;
		if (now >= _retryAt)
		{
			_retryAt = now + 1000;
			return true;
		}
		__result = false;
		return false;
	}
}
