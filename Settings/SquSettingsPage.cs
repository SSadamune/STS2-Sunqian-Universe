#nullable enable
using System;
using System.Linq;
using Godot;
using Squ.Presentation;
using Squ.RunData;
using STS2RitsuLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuLib.Utils.Persistence;

namespace Squ.Settings;

/// <summary>
/// 注册游戏内「设置 → Mod 设置」中的孙乾宇宙页面。
/// </summary>
public static class SquSettingsPage
{
	private static readonly IModSettingsValueBinding<StageDetail> PresentationBinding =
		new DefaultModSettingsValueBinding<StageDetail>(
			new ModSettingsValueBinding<SquSettings, StageDetail>(
				SquMod.ModId, SquSettings.DataKey, SaveScope.Global,
				static s => s.Presentation,
				static (s, v) =>
				{
					s.Presentation = v;
					StagePlayback.SetDetail(v);
				}),
			static () => StageDetail.Full);

	internal static readonly IModSettingsValueBinding<CardFrameStyle> CardFrameBinding =
		new DefaultModSettingsValueBinding<CardFrameStyle>(
			new ModSettingsValueBinding<SquSettings, CardFrameStyle>(
				SquMod.ModId, SquSettings.DataKey, SaveScope.Global,
				static s => s.SelectedFrame(),
				static (s, v) =>
				{
					s.CardFrame = v;
					s.SimpleCardFrames = v == CardFrameStyle.Default;
					NCardInlay.SetStyle(s.SelectedFrame());
				}),
			static () => SquSettings.DefaultCardFrame);

	private static readonly IModSettingsValueBinding<int> SfxVolumePercentBinding =
		new DefaultModSettingsValueBinding<int>(
			new ModSettingsValueBinding<SquSettings, int>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => Math.Clamp(s.SfxVolumePercent, SquSettings.MinSfxVolumePercent, SquSettings.MaxSfxVolumePercent),
				static (s, v) =>
				{
					s.SfxVolumePercent = Math.Clamp(
						v,
						SquSettings.MinSfxVolumePercent,
						SquSettings.MaxSfxVolumePercent);
					SquSfxPreview.PlaySelected();
				}),
			static () => SquSettings.DefaultSfxVolumePercent);

	private static readonly IModSettingsValueBinding<string> PreviewSfxBinding =
		new DefaultModSettingsValueBinding<string>(
			new ModSettingsValueBinding<SquSettings, string>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => SquSfxPreview.NormalizeId(s.PreviewSfxId),
				static (s, v) =>
				{
					s.PreviewSfxId = SquSfxPreview.NormalizeId(v);
					SquSfxPreview.PlaySelected();
				}),
			static () => SquSfxPreview.DefaultId);

	private static readonly IModSettingsValueBinding<NeutralContentPermissionMode> NeutralPotionModificationBinding =
		new DefaultModSettingsValueBinding<NeutralContentPermissionMode>(
			new ModSettingsValueBinding<SquSettings, NeutralContentPermissionMode>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => ContentSettingsRunData.DisplayedPotionMode(s),
				static (s, v) => ContentSettingsRunData.TryWriteLocalPotionMode(s, v)),
			static () => SquSettings.DefaultNeutralPotionModificationMode);

	private static readonly IModSettingsValueBinding<NeutralContentPermissionMode> NeutralCardRegistrationBinding =
		new DefaultModSettingsValueBinding<NeutralContentPermissionMode>(
			new ModSettingsValueBinding<SquSettings, NeutralContentPermissionMode>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => ContentSettingsRunData.DisplayedCardMode(s),
				static (s, v) => ContentSettingsRunData.TryWriteLocalCardMode(s, v)),
			static () => SquSettings.DefaultNeutralCardRegistrationMode);

	private static readonly IModSettingsValueBinding<NeutralContentPermissionMode> NeutralRelicRegistrationBinding =
		new DefaultModSettingsValueBinding<NeutralContentPermissionMode>(
			new ModSettingsValueBinding<SquSettings, NeutralContentPermissionMode>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => ContentSettingsRunData.DisplayedRelicMode(s),
				static (s, v) => ContentSettingsRunData.TryWriteLocalRelicMode(s, v)),
			static () => SquSettings.DefaultNeutralRelicRegistrationMode);

	private static readonly IModSettingsValueBinding<NeutralContentPermissionMode> EventRegistrationBinding =
		new DefaultModSettingsValueBinding<NeutralContentPermissionMode>(
			new ModSettingsValueBinding<SquSettings, NeutralContentPermissionMode>(
				SquMod.ModId,
				SquSettings.DataKey,
				SaveScope.Global,
				static s => ContentSettingsRunData.DisplayedEventMode(s),
				static (s, v) => ContentSettingsRunData.TryWriteLocalEventMode(s, v)),
			static () => SquSettings.DefaultEventRegistrationMode);

	public static void Register()
	{
		ModDataStore.For(SquMod.ModId).Register<SquSettings>(
			key: SquSettings.DataKey,
			fileName: SquSettings.FileName,
			scope: SaveScope.Global,
			defaultFactory: () => new SquSettings(),
			autoCreateIfMissing: true);

		RitsuLibFramework.RegisterModSettings(SquMod.ModId, page =>
		{
			page.WithModDisplayName(Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.modDisplayName", "孙乾宇宙"))
				.WithTitle(Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.pageTitle", "模组设置"))
				.WithDescription(Loc(
					"SUNQIAN_UNIVERSE_COMMON.SETTINGS.pageDescription",
					"调整孙乾宇宙的音效、动态演出和游戏内容覆写。"))
				.WithVisibleOnHostSurfaces(
					ModSettingsHostSurface.MainMenu
					| ModSettingsHostSurface.RunPause
					| ModSettingsHostSurface.CombatPause)
				.AddSection("sfx", section =>
				{
					section.WithTitle(Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.sectionSfxTitle", "音效音量"))
						.AddIntSlider(
							id: "sfx_volume_percent",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.sfxVolumeLabel", "模组音效音量"),
							binding: SfxVolumePercentBinding,
							minValue: SquSettings.MinSfxVolumePercent,
							maxValue: SquSettings.MaxSfxVolumePercent,
							step: 5,
							valueFormatter: static v => $"{v}%")
						.AddCustom(
							"sfx_preview_clip",
							Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfxLabel", "试听音效"),
							CreatePreviewSfxRow);
				})
				.AddSection("presentation", section =>
				{
					section.WithTitle(Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.sectionPresentationTitle", "画面"))
						.AddChoice(
							id: "stage_detail",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.stageDetailLabel", "动态演出"),
							binding: PresentationBinding,
							options:
							[
								new(StageDetail.Full, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.stageDetail.full", "完整")),
								new(StageDetail.MotionOnly, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.stageDetail.motion", "仅角色动作")),
								new(StageDetail.Static, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.stageDetail.static", "静态")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.stageDetailDescription",
								"完整演出包含卡面流光、角色动作和战斗光效。"),
							presentation: ModSettingsChoicePresentation.Dropdown)
						.AddChoice(
							id: "card_frame",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrameLabel", "卡面模板"),
							binding: CardFrameBinding,
							options:
							[
								new(CardFrameStyle.Default, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrame.default", "原版")),
								new(CardFrameStyle.Amethyst, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrame.amethyst", "紫水晶")),
								new(CardFrameStyle.Refraction, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrame.refraction", "折光")),
								new(CardFrameStyle.Ink, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrame.ink", "新三国国道")),
								new(CardFrameStyle.Astrolabe, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrame.astrolabe", "月相天仪")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.cardFrameDescription", "选择孙乾卡牌的外观。剧本记录保留纸页样式。"),
							presentation: ModSettingsChoicePresentation.Dropdown);
				})
				.AddSection("gameplay", section =>
				{
					section.WithTitle(Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.sectionGameplayTitle", "游戏内容"))
						.WithEnabledWhen(static () => !ContentSettingsRunData.IsReadOnly)
						.AddChoice(
							id: "neutral_potion_modification",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModificationLabel", "允许修改中立药水"),
							binding: NeutralPotionModificationBinding,
							options:
							[
								new(NeutralContentPermissionMode.Allow, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.allow", "允许")),
								new(NeutralContentPermissionMode.WhenModCharacterPresent, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.whenModCharacterPresent", "有本模组角色时允许")),
								new(NeutralContentPermissionMode.Deny, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.deny", "不允许")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModificationDescription", "控制本模组是否覆写中立药水的效果。"),
							presentation: ModSettingsChoicePresentation.Dropdown)
						.AddChoice(
							id: "neutral_card_registration",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralCardRegistrationLabel", "允许添加中立卡牌"),
							binding: NeutralCardRegistrationBinding,
							options:
							[
								new(NeutralContentPermissionMode.Allow, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.allow", "允许")),
								new(NeutralContentPermissionMode.WhenModCharacterPresent, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.whenModCharacterPresent", "有本模组角色时允许")),
								new(NeutralContentPermissionMode.Deny, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.deny", "不允许")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralCardRegistrationDescription", "是否允许本模组向中立牌池添加卡牌（例如「哀兵必胜」）。"),
							presentation: ModSettingsChoicePresentation.Dropdown)
						.AddChoice(
							id: "neutral_relic_registration",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralRelicRegistrationLabel", "允许添加中立遗物"),
							binding: NeutralRelicRegistrationBinding,
							options:
							[
								new(NeutralContentPermissionMode.Allow, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.allow", "允许")),
								new(NeutralContentPermissionMode.WhenModCharacterPresent, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.whenModCharacterPresent", "有本模组角色时允许")),
								new(NeutralContentPermissionMode.Deny, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.deny", "不允许")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralRelicRegistrationDescription", "是否允许本模组添加中立遗物（例如「七星宝刀」）。"),
							presentation: ModSettingsChoicePresentation.Dropdown)
						.AddChoice(
							id: "event_registration",
							label: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.eventRegistrationLabel", "允许添加事件"),
							binding: EventRegistrationBinding,
							options:
							[
								new(NeutralContentPermissionMode.Allow, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.allow", "允许")),
								new(NeutralContentPermissionMode.WhenModCharacterPresent, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.whenModCharacterPresent", "有本模组角色时允许")),
								new(NeutralContentPermissionMode.Deny, Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.neutralPotionModification.deny", "不允许")),
							],
							description: Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.eventRegistrationDescription", "是否允许本模组向事件池添加事件（例如「原生家庭」和「不速之客」）。"),
							presentation: ModSettingsChoicePresentation.Dropdown);
				});
		});
	}

	private static Control CreatePreviewSfxRow(IModSettingsUiActionHost host)
	{
		HBoxContainer row = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 10);

		var title = ModSettingsUiFactory.CreateHeaderLabel(
			Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfxLabel", "试听音效").Resolve(),
			RitsuShellTheme.Current.Metric.FontSize.SettingLineTitle,
			HorizontalAlignment.Left,
			null,
			RitsuShellTheme.Current.Text.RichTitle);
		title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		title.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

		ModSettingsTextButton play = new(
			Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.play", "播放").Resolve(),
			ModSettingsButtonTone.Accent,
			SquSfxPreview.PlaySelected);
		play.CustomMinimumSize = new Vector2(96f, RitsuShellTheme.Current.Metric.Entry.ValueMinHeight);

		ModSettingsDropdownChoiceControl<string> dropdown = new(
			PreviewOptions().Select(o => (o.Value, o.Label.Resolve())).ToArray(),
			PreviewSfxBinding.Read(),
			value =>
			{
				PreviewSfxBinding.Write(value);
				host.MarkDirty(PreviewSfxBinding);
			});

		row.AddChild(title);
		row.AddChild(play);
		row.AddChild(dropdown);
		return row;
	}

	private static ModSettingsChoiceOption<string>[] PreviewOptions() =>
	[
		new("eat", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.eat", "是啊吃什么")),
		new("yiling", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.yiling", "夷陵好火")),
		new("xiliang", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.xiliang", "西凉野人")),
		new("cybertron", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.cybertron", "赛博坦之力")),
		new("voice", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.voice", "变声期")),
		new("meteor", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.meteor", "飞火流星")),
		new("hole", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.hole", "透明窟窿")),
		new("poet", Loc("SUNQIAN_UNIVERSE_COMMON.SETTINGS.previewSfx.poet", "二言诗人剧本")),
	];

	private static ModSettingsText Loc(string key, string fallback) =>
		ModSettingsText.LocString(SquCommonL10n.Table, key, fallback);
}
