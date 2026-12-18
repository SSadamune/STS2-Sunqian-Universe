#nullable enable
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using Squ.Presentation;
using STS2RitsuLib.Data.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Characters;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Godot;
using STS2RitsuLib.Scaffolding.Visuals;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace Squ.Character;

[RegisterCharacter]
public sealed class SunqianCharacter : ModCharacterTemplate<SunqianCardPool, SunqianRelicPool, SunqianPotionPool>
{
	public override Color NameColor => new("6B3FA0");
	public override Color EnergyLabelOutlineColor => new("3F2568");
	public override Color MapDrawingColor => new("3F2568");

	public override CharacterGender Gender => CharacterGender.Masculine;

	public override int StartingHp => 75;
	public override int StartingGold => 99;

	public override CharacterAssetProfile AssetProfile => CharacterAssetProfiles.Merge(
		CharacterAssetProfiles.Ironclad(),
		new(
			Scenes: new(
				VisualsPath: "res://scenes/sunqian_character.tscn",
				EnergyCounterPath: "res://scenes/sunqian_energy_counter.tscn",
				MerchantAnimPath: "res://scenes/sunqian_character_merchant.tscn",
				RestSiteAnimPath: "res://scenes/sunqian_character_rest_site.tscn"
			),
			Ui: new(
				IconTexturePath: "res://images/scenes/Sunqian_S.png",
				IconPath: "res://scenes/sunqian_icon.tscn",
				CharacterSelectBgPath: "res://scenes/sunqian_bg.tscn",
				CharacterSelectIconPath: "res://images/scenes/CharacterSelectIcon.png",
				CharacterSelectLockedIconPath: "res://images/scenes/CharacterSelectLockedIcon.png",
				MapMarkerPath: "res://images/scenes/Sunqian_S.png"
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
				.Single("idle", "res://images/character/Longtao.png")
				.Single("hit", "res://images/character/Longtao.png", 0.5f)
				.Single("attack", "res://images/character/Longtao.png", 0.5f)
				.Single("cast", "res://images/character/Longtao.png", 0.5f)
				.Single("dead", "res://images/character/Longtao-dead.png")
				.Single("relaxed", "res://images/character/Longtao.png")
				.Build(),
			VanillaRelicVisualOverrides:
			[
				new(
					"YUMMY_COOKIE",
					new RelicAssetProfile(
						IconPath: "res://images/relics/YummyCookieSunqian.png",
						IconOutlinePath: "res://images/relics/YummyCookieSunqianOutline.png",
						BigIconPath: "res://images/relics/YummyCookieSunqianBig.png"))
			]
		));

	public override float AttackAnimDelay => StagePlayback.Enabled ? SpearPose.Contact : 0f;
	public override float CastAnimDelay => 0f;

	public override bool RequiresEpochAndTimeline => false;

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
		"vfx/vfx_attack_blunt",
		"vfx/vfx_heavy_blunt",
		"vfx/vfx_attack_slash",
		"vfx/vfx_bloody_impact",
		"vfx/vfx_rock_shatter",
	];
}
