using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Squ.Audio;
using Squ.Presentation;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "table_flip")]
public sealed class TableFlip : ModCardTemplate
{
	public const int WeakAmount = 3;
	public const int DamageAmount = 18;
	public const float ChargeSeconds = 2.2f;

	protected override IEnumerable<DynamicVar> CanonicalVars =>
	[
		new PowerVar<WeakPower>(WeakAmount),
		new DamageVar(DamageAmount, ValueProp.Move | ValueProp.IsAoe),
	];

	protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
	[
		HoverTipFactory.FromPower<WeakPower>(),
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/TableFlip.png");

	public TableFlip()
		: base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
	{
	}

	protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		ICombatState? combatState = CombatState;
		ArgumentNullException.ThrowIfNull(combatState, nameof(combatState));

		SquHitVfx.PlayFinaleAnticipation(Owner.Creature, ChargeSeconds, new Color(1f, 0.22f, 0.16f));
		await SquSfx.PlayAndWait(SquSfx.TableFlipReluctantEvent, maxSeconds: 3f);
		SquSfx.Play(SquSfx.TableFlipHumEvent);

		decimal weakAmount = DynamicVars[nameof(WeakPower)].BaseValue;

		await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
			.FromCard(this, cardPlay)
			.WithAttackerAnim("Attack", StagePlayback.Enabled && Owner.Character is Squ.Character.SunqianCharacter
				? SpearPose.HeavyContact : Owner.Character.AttackAnimDelay)
			.TargetingAllOpponents(combatState)
			.WithHitFx("vfx/vfx_heavy_blunt")
			.WithHitVfxSpawnedAtBase()
			.SpawningHitVfxOnEachCreature()
			.Execute(choiceContext);

		foreach (Creature target in combatState.HittableEnemies)
		{
			if (!target.IsAlive)
			{
				continue;
			}

			await PowerCmd.Apply<WeakPower>(
				choiceContext,
				target,
				weakAmount,
				Owner.Creature,
				this);
		}

		await TroubleAgainPower.ApplyTrackingAsync(choiceContext, Owner.Creature, this);
	}

	protected override void OnUpgrade()
	{
		EnergyCost.UpgradeBy(-1);
	}
}
