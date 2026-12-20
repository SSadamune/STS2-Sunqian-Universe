#nullable enable
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2RitsuLib.Data.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Visuals;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace Squ.Character;

[RegisterCharacter]
public sealed class LiubeiCharacter : ModCharacterTemplate<
	LiubeiCardPool,
	LiubeiRelicPool,
	LiubeiPotionPool>
{
	public override Color NameColor => LiubeiCardPool.ThemeColor;
	public override Color EnergyLabelOutlineColor => LiubeiCardPool.ThemeOutlineColor;
	public override Color MapDrawingColor => LiubeiCardPool.ThemeOutlineColor;

	public override CharacterGender Gender => CharacterGender.Masculine;

	public override int StartingHp => 75;
	public override int StartingGold => 99;

	public override CharacterAssetProfile AssetProfile => CharacterAssetProfiles.Merge(
		CharacterAssetProfiles.Ironclad(),
		new(
			Scenes: new(
				VisualsPath: "res://scenes/liubei_character.tscn",
				EnergyCounterPath: "res://scenes/liubei_energy_counter.tscn",
				MerchantAnimPath: "res://scenes/liubei_character_merchant.tscn",
				RestSiteAnimPath: "res://scenes/liubei_character_rest_site.tscn"
			),
			Ui: new(
				IconTexturePath: "res://images/character/Liubei_S.png",
				IconPath: "res://scenes/liubei_icon.tscn",
				CharacterSelectBgPath: "res://scenes/liubei_bg.tscn",
				CharacterSelectIconPath: "res://images/scenes/LiubeiCharacterSelectIcon.png",
				CharacterSelectLockedIconPath: "res://images/scenes/LiubeiCharacterSelectLockedIcon.png",
				MapMarkerPath: "res://images/character/Liubei_S.png"
			),
			Audio: new(
				CharacterTransitionSfx: "event:/sfx/ui/wipe_ironclad"
			),
			Multiplayer: new(
				ArmPointingTexturePath: "res://images/character/SunqianArmPointing.png",
				ArmRockTexturePath: "res://images/character/SunqianArmRock.png",
				ArmPaperTexturePath: "res://images/character/SunqianArmPaper.png",
				ArmScissorsTexturePath: "res://images/character/SunqianArmScissors.png"
			),
			VisualCues: ModVisualCues.CueSet()
				.Single("idle", "res://images/character/Liubei.png")
				.Single("hit", "res://images/character/Liubei.png", 0.5f)
				.Single("attack", "res://images/character/Liubei.png", 0.5f)
				.Single("cast", "res://images/character/Liubei.png", 0.5f)
				.Single("dead", "res://images/character/Liubei-dead.png")
				.Single("relaxed", "res://images/character/Liubei.png")
				.Build()
		));

	public override float AttackAnimDelay => 0f;
	public override float CastAnimDelay => 0f;

	public override bool RequiresEpochAndTimeline => false;

	// 刘备是“龙套演员”选角标签下的另一个版本，不单独占据原版选角栏。
	public override bool HideFromVanillaCharacterSelect => true;
	public override bool AllowInVanillaRandomCharacterSelect => false;

	protected override NCreatureVisuals? TryCreateCreatureVisuals() =>
		RitsuGodotNodeFactories.CreateFromScenePath<NCreatureVisuals>(AssetProfile.Scenes!.VisualsPath!);

	protected override ModAnimStateMachine? SetupCustomCombatAnimationStateMachine(
		Node visualsRoot,
		CharacterModel character) =>
		ModAnimStateMachines.StandardCue(
			visualsRoot,
			character,
			idleName: "idle",
			deadName: "dead",
			hitName: "hit",
			attackName: "attack",
			castName: "cast",
			relaxedName: "relaxed");

	public override List<string> GetArchitectAttackVfx() =>
	[
		"vfx/vfx_attack_slash",
		"vfx/vfx_heavy_blunt",
		"vfx/vfx_bloody_impact",
	];
}
