#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace Squ.Patches;

/// <summary>
/// The power fly animation returns its NCard to the pool even while a remote
/// choice is waiting to resume. Let vanilla show its separate intent preview
/// instead of retaining a node that can already represent another card.
/// </summary>
[HarmonyPatch(typeof(NMultiplayerPlayerIntentHandler), "BeforeActionPausedForPlayerChoice")]
internal static class MultiplayerCardChoiceVisualPatch
{
	internal static bool CanBorrowCard(CardModel card) =>
		card.Type != CardType.Power && card.Pile?.Type == PileType.Play;

	private static NCard? FindChoiceCard(CardModel card, PileType? overridePile) =>
		CanBorrowCard(card) ? NCard.FindOnTable(card, overridePile) : null;

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo find = AccessTools.Method(typeof(NCard), nameof(NCard.FindOnTable),
			[typeof(CardModel), typeof(PileType?)]);
		MethodInfo replacement = AccessTools.Method(typeof(MultiplayerCardChoiceVisualPatch), nameof(FindChoiceCard));
		bool replaced = false;
		foreach (var instruction in instructions)
		{
			if (instruction.Calls(find))
			{
				replaced = true;
				yield return new CodeInstruction(OpCodes.Call, replacement)
					.MoveLabelsFrom(instruction)
					.MoveBlocksFrom(instruction);
			}
			else
			{
				yield return instruction;
			}
		}
		if (!replaced)
			throw new InvalidOperationException("Remote choice handler no longer calls NCard.FindOnTable.");
	}
}
