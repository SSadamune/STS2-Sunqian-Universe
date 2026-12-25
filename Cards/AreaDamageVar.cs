#nullable enable
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Squ.Cards;

// 0.111 forwards the hovered enemy into DamageVar even for area attacks.
// Check the live target type because Two Word Poet changes it on upgrade.
internal class AreaDamageVar(decimal amount, ValueProp props) : DamageVar(amount, props)
{
	public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode,
		Creature? target, bool runGlobalHooks) =>
		base.UpdateCardPreview(card, previewMode,
			card.TargetType == TargetType.AllEnemies ? null : target, runGlobalHooks);
}
