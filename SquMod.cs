using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using Squ.Audio;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Interop;
using Squ.Powers;
using Squ.Presentation;
using Squ.Relics;
using Squ.RunData;
using Squ.Script;
using Squ.Settings;
using STS2RitsuLib;
using STS2RitsuLib.Content;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Keywords;
using STS2RitsuLib.Models.Capabilities;
using STS2RitsuLib.Utils;
using STS2RitsuLib.Utils.Persistence;

namespace Squ;

[ModInitializer(nameof(ModLoaded))]
public static class SquMod
{
	public const string ModId = "sunqian-universe";

	public const string CommonL10nStem = "COMMON";

	public static Logger Logger { get; private set; } = null!;

	public static void ModLoaded()
	{
		var assembly = Assembly.GetExecutingAssembly();

		Logger = RitsuLibFramework.CreateLogger(ModId);
		RegisterCommonLocalization();
		ScriptSystem.RegisterPile();
		SquTargetTypes.Register();
		CompanionSummons.Initialize();
		SharedLifeSystem.Initialize();
		EnchantedStrikeRewards.Initialize();
		CompanionSkillBook.Register();
		SelfHarmSystem.Initialize();
		RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger);
		ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);
		SquSfx.Register();
		SquSettingsPage.Register();
		OrderedPoisonHealthBarForecastSource.Register();

		RitsuLibFramework.CreateContentPack(ModId)
			.CharacterStarterRelic<SunqianCharacter, BoxLunchRelic>(1)
			.Card<LiubeiCardPool, WatchFireFromShore>(ModelPublicEntryOptions.FromStem("watch_fire_from_shore"))
			.Card<LiubeiCardPool, WorkLifeBalance>(ModelPublicEntryOptions.FromStem("work_life_balance"))
			.Card<LiubeiCardPool, ThunderOnStillLake>(ModelPublicEntryOptions.FromStem("thunder_on_still_lake"))
			.Card<LiubeiCardPool, KeepPlayingKeepDancing>(ModelPublicEntryOptions.FromStem("keep_playing_keep_dancing"))
			.Card<LiubeiCardPool, BlockFirefighting>(ModelPublicEntryOptions.FromStem("block_firefighting"))
			.Card<LiubeiCardPool, RuthlessStrike>(ModelPublicEntryOptions.FromStem("ruthless_strike"))
			.Card<LiubeiCardPool, SelfDecapitationAscension>(ModelPublicEntryOptions.FromStem("self_decapitation_ascension"))
			.Card<LiubeiCardPool, BurningLinkedCampsScript>(ModelPublicEntryOptions.FromStem("burning_linked_camps_script"))
			.Card<SunqianCardPool, MilkDragonEmerges>(ModelPublicEntryOptions.FromStem("milk_dragon_emerges"))
			.CardKeywordOwnedByLocNamespace("script")
			.CardKeywordOwnedByLocNamespace("script_collection")
			.CardKeywordOwnedByLocNamespace(
				"material_reuse", iconPath: null,
				ModKeywordCardDescriptionPlacement.AfterCardDescription,
				includeInCardHoverTip: false)
			.CardKeywordOwnedByLocNamespace("doom_kill_threshold")
			.CardKeywordOwnedByLocNamespace("multi_target")
			.CardKeywordOwnedByLocNamespace("environmental")
			.CardKeywordOwnedByLocNamespace("piercing_damage")
			.CardKeywordOwnedByLocNamespace("scry")
			.CardKeywordOwnedByLocNamespace("counts_as_played")
			.CardKeywordOwnedByLocNamespace("various_strike_cards")
			.CardKeywordOwnedByLocNamespace("various_defend_cards")
			.CardKeywordOwnedByLocNamespace("companion_skill")
			.CardKeywordOwnedByLocNamespace("charge")
			.CardKeywordOwnedByLocNamespace(
				"family",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.BeforeCardDescription,
				includeInCardHoverTip: true)
			.CardKeywordOwnedByLocNamespace("wrap")
			.CardKeywordOwnedByLocNamespace("strong_monster_encounter")
			.CardKeywordOwnedByLocNamespace("slight_revision")
			.CardKeywordOwnedByLocNamespace(
				"supreme_general",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.BeforeCardDescription,
				includeInCardHoverTip: true)
			.CardKeywordOwnedByLocNamespace(
				"enthralled",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.BeforeCardDescription,
				includeInCardHoverTip: true)
			.CardKeywordOwnedByLocNamespace(
				"eunuch_message",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.None,
				includeInCardHoverTip: true)
			.CardKeywordOwnedByLocNamespace(
				"fit",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.AfterCardDescription,
				includeInCardHoverTip: true)
			.CardKeywordOwnedByLocNamespace(
				"war_feeds_war",
				iconPath: null,
				ModKeywordCardDescriptionPlacement.BeforeCardDescription,
				includeInCardHoverTip: false)
			.ArchaicToothTranscendence<SunqianScript, SunqianUniverse>()
			.TouchOfOrobasRefinement<BoxLunchRelic, AbundantBoxLunchRelic>()
			.Apply();

		CardResolutionTracker.Initialize();
		HeadsmanRewardTracker.Initialize();
		AllInResolutionTracker.Initialize();
		RitsuLibFramework.RegisterModelCapability<SlightRevisionCapability>(ModId);
		RitsuLibFramework.RegisterModelCapability<ChickenFootCheeseStrikeCapability>(ModId);
		ContentSettingsRunData.Initialize();
		RunReloadCount.Initialize();
		DailyWageRunData.Initialize();
		RighteousnessRunData.Initialize();
		RevengeStrikeTrackerPower.Initialize();
		SelfDecapitationReviveData.Initialize();
		ScriptSystem.Initialize();
		SlightRevisionSystem.Initialize();
		ChickenFootCheeseStrikeSystem.Initialize();
		RitsuLibFramework.SubscribeLifecycle<CombatEndedEvent>(_ => WarFeedsWarResolutionTracker.ClearCombat());
		RitsuLibFramework.SubscribeLifecycle<RunStartedEvent>(evt => StageWarmup.Request(evt.RunState));
		RitsuLibFramework.SubscribeLifecycle<RunLoadedEvent>(evt => StageWarmup.Request(evt.RunState));
		RitsuLibFramework.SubscribeLifecycle<MainMenuReadyEvent>(_ => StageWarmup.Release());

		var harmony = new Harmony($"{ModId}.patches");
		PatchAllResilient(harmony, assembly);
		SquStrikeRedirectPatches.Initialize(harmony);

		RitsuLibFramework.SubscribeLifecycleOnce<DeferredInitializationCompletedEvent>(_ =>
			NewsanguoInteropDiagnostics.LogSnapshot("DeferredInitializationCompleted"));

		Logger.Info("sunqian-universe (SQU) mod loaded!");
		NewsanguoInteropDiagnostics.LogSnapshot("ModLoaded");
	}

	private static void PatchAllResilient(Harmony harmony, Assembly assembly)
	{
		foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
		{
			if (!HasHarmonyPatchAnnotations(type))
			{
				continue;
			}

			try
			{
				harmony.CreateClassProcessor(type).Patch();
			}
			catch (Exception ex)
			{
				Logger.Error($"Failed to apply Harmony patches on {type.FullName}: {ex}");
			}
		}
	}

	/// <summary>
	/// Harmony 会把名为 Prefix/Postfix 的方法当成补丁入口。
	/// 手动 <c>harmony.Patch</c> 的类型没有 <see cref="HarmonyPatch"/>，必须跳过，否则会报 Undefined target method。
	/// </summary>
	private static bool HasHarmonyPatchAnnotations(Type type)
	{
		if (type.GetCustomAttributes(true).OfType<HarmonyAttribute>().Any())
		{
			return true;
		}

		return AccessTools.GetDeclaredMethods(type)
			.Any(method => method.GetCustomAttributes(true).OfType<HarmonyAttribute>().Any());
	}

	private static void RegisterCommonLocalization()
	{
		string commonLocRoot = $"{ProfileManager.GetAccountBasePath(ModId)}/localization/common";
		I18N commonL10n = RitsuLibFramework.CreateModLocalization(
			ModId,
			$"{ModId}-common",
			fileSystemFolders: [commonLocRoot],
			pckFolders: [$"res://{ModId}/localization/common"]);

		RitsuLibFramework.RegisterI18NLocTableBridge(ModId, commonL10n, CommonL10nStem);
	}
}
