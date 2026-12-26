using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Squ;
using Squ.Audio;
using Squ.Character;
using Squ.Combat;
using Squ.Powers;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

#nullable enable

namespace Squ.Cards;

[RegisterCard(typeof(SunqianCardPool), StableEntryStem = "chicken_foot_cheese_script")]
public sealed class ChickenFootCheeseScript : ScriptCardTemplate<ChickenFootCheeseScriptRecord>, IRandomEnemyTargetCount
{
	public const int BaseDamage = 6;
	public const int BaseFollowUpDamage = ScriptChickenFootCheesePower.BaseFollowUpDamage;
	public const int RandomEnemyTargetCount = ScriptChickenFootCheesePower.RedirectRandomEnemyCount;
	public const string FollowUpDamageVarName = "FollowUpDamage";
	public const string FollowUpCountVarName = "FollowUpCount";

	protected override IEnumerable<DynamicVar> CanonicalVars => CreateAttackVars();

	internal static IEnumerable<DynamicVar> CreateAttackVars() =>
	[
		new DamageVar(BaseDamage, ValueProp.Move),
		new DamageVar(FollowUpDamageVarName, BaseFollowUpDamage, ValueProp.Move),
		new DynamicVar(FollowUpCountVarName, ScriptChickenFootCheesePower.BaseFollowUpCount),
	];

	public override IEnumerable<CardKeyword> CanonicalKeywords =>
	[
		SquKeywords.Script,
		CardKeyword.Exhaust,
	];

	public override CardAssetProfile AssetProfile => new(
		PortraitPath: "res://images/cards/ChickenFootCheeseScript.png");

	public override TargetType TargetType => SquTargetTypes.RandomEnemies;

	public ChickenFootCheeseScript()
		: base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy, true)
	{
	}

	public int GetRandomEnemyTargetCount() => RandomEnemyTargetCount;

	protected override async Task PlayScriptAsync(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		SquSfx.Play(SquSfx.ChickenFootCheeseScriptChenGongEvent);
		await ExecuteAttack(choiceContext, cardPlay);
		await UnlockScriptAsync(choiceContext);
	}

	internal static async Task ExecuteAttack(PlayerChoiceContext choiceContext, CardPlay cardPlay)
	{
		CardModel card = cardPlay.Card;
		var targets = SquRandomEnemyTargeting.SelectRandomEnemies(card, RandomEnemyTargetCount, cardPlay.Target);
		var damageSequence = SquVigorSnapshot.BeginAttackSequence(card.Owner.Creature, card);
		var bloodArcs = SquHitVfx.CreateBloodArcSequence(card.Owner.Creature);
		await SquRandomEnemyTargeting.ExecuteDamageAgainstTargets(
			card,
			choiceContext,
			targets,
			damageSequence.ResolveNextAttackDamage(),
			hitFx: null,
			cardPlay: cardPlay,
			beforeHit: bloodArcs.BeforeFirst);
		await bloodArcs.ExecuteFollowUps(cardPlay, choiceContext, targets,
			damageSequence.ResolveNextAttackDamage(card.DynamicVars[FollowUpDamageVarName].BaseValue),
			card.DynamicVars[FollowUpCountVarName].IntValue);
	}

	protected override void OnUpgrade() =>
		UpgradeFollowUpCount(this);

	internal static void UpgradeFollowUpCount(CardModel card) =>
		card.DynamicVars[FollowUpCountVarName].UpgradeValueBy(
			ScriptChickenFootCheesePower.UpgradedFollowUpCount - ScriptChickenFootCheesePower.BaseFollowUpCount);
}
