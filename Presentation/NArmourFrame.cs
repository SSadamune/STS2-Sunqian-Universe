#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Cards;
using Squ.Character;
using Squ.Combat;
using Squ.Settings;

namespace Squ.Presentation;

/// <summary>Static rarity frames for playable cards, including cards that activate Scripts.</summary>
internal partial class NArmourFrame : Node2D
{
	// Library entries have no live source. Resolve the built-in pairs once, after model registration.
	private static class RevisionDefaults
	{
		internal static readonly Dictionary<ModelId, CardRarity> ByTarget = ModelDb.AllCards
			.Where(card => CardMotif.Owns(card) && card is ISlightRevisionSource)
			.ToDictionary(card => ((ISlightRevisionSource)card).SlightRevisionTarget.Id, card => card.Rarity);
	}

	private sealed record RevisionFrame(CardRarity Rarity);
	private static readonly ConditionalWeakTable<CardModel, RevisionFrame> Revisions = new();

	// A granted revision can point at a different target. Never tag the shared canonical model.
	internal static void InheritRevisionFrame(CardModel source, CardModel result)
	{
		if (result.Rarity == CardRarity.Token && CardMotif.Owns(result))
			Revisions.AddOrUpdate(result, new RevisionFrame(FrameRarity(source) ?? source.Rarity));
	}

	// Only the presentation changes. Generated cards remain Tokens for rewards and gameplay.
	internal static CardRarity? FrameRarity(CardModel model)
	{
		if (model is ScriptRecordCardTemplate || model.Type is CardType.Quest or CardType.Curse or CardType.Status)
			return null;
		var rarity = model.Rarity;
		if (rarity == CardRarity.Ancient) return rarity;
		if (rarity == CardRarity.Token)
		{
			// The hover-only Bowang card can also be rebuilt without its live source.
			var targetId = model is MilkDragonBowangScriptPreview ? ModelDb.Card<BowangParadoxScript>().Id : model.Id;
			rarity = Revisions.TryGetValue(model, out var revision)
				? revision.Rarity
				: RevisionDefaults.ByTarget.GetValueOrDefault(targetId, CardRarity.Basic);
		}
		return rarity is CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
			? rarity : null;
	}

	// The same canonical card can be registered in both pools. Only shared cards
	// and generated choices follow the actor currently holding them.
	private static class ActorCards
	{
		internal static readonly HashSet<ModelId> Prisoner = ModelDb.CardPool<LiubeiCardPool>()
			.AllCards.Select(card => card.Id).ToHashSet();
		internal static readonly HashSet<ModelId> Shared = ModelDb.CardPool<SunqianCardPool>()
			.AllCards.Select(card => card.Id).Where(Prisoner.Contains).ToHashSet();
	}

	internal static bool IsPrisoner(CardModel card)
	{
		if (ActorCards.Shared.Contains(card.Id) || card.Rarity == CardRarity.Token)
		{
			if (card.IsMutable && card.Owner?.Character is { } actor)
			{
				if (actor is LiubeiCharacter) return true;
				if (actor is SunqianCharacter) return false;
			}
			return card is BrotherAttackChoice or CompanionSummonChoice or HardToRestrainOutcome
				|| card.VisualCardPool is LiubeiCardPool;
		}
		return ActorCards.Prisoner.Contains(card.Id);
	}

	private static readonly Dictionary<(CardFrameStyle, CardRarity, bool), Texture2D> Faces = new();
	private static readonly Dictionary<(CardRarity, bool), Texture2D> GlassCups = new();
	private static readonly Dictionary<(CardRarity, bool), Texture2D> InkCups = new();
	private static readonly Dictionary<CardType, Texture2D> Icons = new();
	private static Texture2D? _cup;
	private static Texture2D? _attackSeal, _skillSeal, _powerSeal;
	internal static Texture2D InkCup(CardRarity rarity, bool prisoner = false) =>
		InkCups.TryGetValue((rarity, prisoner), out var cup) ? cup :
			InkCups[(rarity, prisoner)] = LoadTexture($"Ink.{rarity}.Cup", prisoner);
	internal static Texture2D? InkSeal(string caption) => caption switch
	{
		"攻击" or "攻擊" => _attackSeal ??= LoadTexture("Ink.AttackSeal"),
		"技能" => _skillSeal ??= LoadTexture("Ink.SkillSeal"),
		"能力" => _powerSeal ??= LoadTexture("Ink.PowerSeal"),
		_ => null,
	};
	internal Texture2D? TypeIcon { get; private set; }
	internal Color TypeIconColor { get; private set; }

	private static Texture2D? Icon(CardType type)
	{
		if (type is not (CardType.Attack or CardType.Skill or CardType.Power)) return null;
		if (Icons.TryGetValue(type, out var texture)) return texture;
		return Icons[type] = LoadTexture(type.ToString());
	}

	private static Texture2D Face(CardFrameStyle style, CardRarity rarity, bool prisoner)
	{
		if (Faces.TryGetValue((style, rarity, prisoner), out var texture)) return texture;
		string part = style == CardFrameStyle.Amethyst ? rarity.ToString() : $"{style}.{rarity}";
		return Faces[(style, rarity, prisoner)] = LoadTexture(part, prisoner);
	}

	private static Texture2D LoadTexture(string part, bool prisoner = false)
	{
		string name = prisoner ? $"CardFrames.Prisoner.{part}.png" : $"CardFrames.{part}.png";
		using var stream = typeof(NArmourFrame).Assembly.GetManifestResourceStream(name)
			?? throw new InvalidDataException(name);
		byte[] bytes = new byte[stream.Length];
		stream.ReadExactly(bytes);
		using var image = new Image();
		if (image.LoadPngFromBuffer(bytes) != Error.Ok) throw new InvalidDataException(name);
		image.FixAlphaEdges();
		image.GenerateMipmaps();
		return ImageTexture.CreateFromImage(image);
	}

	// NCardFoil uses this mask for its moving edge light.
	internal const string Stock = """
		float ridge(float d, float width) {
			return 1.0 - smoothstep(0.0, width, abs(d));
		}
		float clipped(vec2 p, vec2 extent, float cut) {
			vec2 q = extent - abs(p);
			return min(min(q.x, q.y), (q.x+q.y-cut)*.7071);
		}
		// Each guard is folded over the outside rail. Positive distances are metal.
		float shoulder(float x, float y) {
			float u = x-104., v = y+198.;
			return min(min(13.+v-.50*(45.-u), (45.-u)-.21*(v+13.)),
				min(u-.34*v, .86*u+30.-v));
		}
		float heel(float x, float y) {
			float s = 148.-x, t = 208.-y;
			return min(min(1.+s-.10*t, 1.+t-.09*s), min(s+t-16., 54.-s-.69*t));
		}
		float stock(vec2 p) {
			float x = abs(p.x), y = p.y;
			float edge = clipped(p,vec2(145.,202.),25.);
			edge = min(edge,142.5-x+1.7*cos(y*.026));
			edge = min(edge,y+203.-4.*ridge(x-79.,33.));
			float fin = min(min(149.-x-.16*(y+141.), x-115.), min(y+153.-.45*(x-120.), -93.-y-.82*(149.-x)));
			float crest = min(106.-x, min(y+210.-.22*x,-183.-y));
			float foot = min(117.-x, min(210.-y-.19*x, y-174.));
			return max(max(max(edge,fin),max(crest,foot)),max(shoulder(x,y),heel(x,y)));
		}
		""";

	private TextureRect _shadow = null!;
	private TextureRect _frame = null!, _banner = null!, _border = null!, _portrait = null!;
	private Vector2 _portraitOrigin, _portraitScale;
	private Texture2D? _face, _shadowTexture;
	private TextureRect _energy = null!;
	private Texture2D? _energyTexture, _appliedCup;
	private Texture2D? _glassCup;
	internal Texture2D? VisibleGlassCup => _energy.Visible ? _glassCup : null;
	private Color _plaqueColor;
	private NinePatchRect _plaque = null!;
	private Color _frameColor, _bannerColor, _borderColor;
	private (Control Node, Color Tint)[]? _ancientTrim;
	private bool _ancient;
	private Control _description = null!;
	private Rect2 _descriptionBounds;
	private Vector2 _descriptionScale;

	private CardFaceLayout? _layout;
	internal void RefreshCostColor() => _layout?.RefreshCostColor();

	internal void Bind(NCard card, CardType type, CardRarity frameRarity, CardFrameStyle style)
	{
		if (_frame == null)
		{
			_frame = card.GetNode<TextureRect>("%Frame");
			_banner = card.GetNode<TextureRect>("%TitleBanner");
			_border = card.GetNode<TextureRect>("%PortraitBorder");
			_portrait = card.GetNode<TextureRect>("%Portrait");
			_shadow = card.GetNode<TextureRect>("CardContainer/Shadow");
			_energy = card.GetNode<TextureRect>("%EnergyIcon");
			_plaque = card.GetNode<NinePatchRect>("%TypePlaque");
			// Native Ancient cards hide %Frame. Both layouts share the layer just beneath the text.
			Hide();
			var container = _frame.GetParent();
			container.AddChild(this);
			container.MoveChild(this, _frame.GetIndex() + 1);
		}
		// Only the retired Astrolabe layout lacks a full-art variant.
		if (frameRarity == CardRarity.Ancient && style == CardFrameStyle.Astrolabe)
			style = CardFrameStyle.Amethyst;
		bool prisoner = style is CardFrameStyle.Refraction or CardFrameStyle.Ink && IsPrisoner(card.Model!);
		var face = Face(style, frameRarity, prisoner);
		if (_face != face)
		{
			Clear();
			_face = face;
			_ancient = frameRarity == CardRarity.Ancient;
			// Tint the shared white glyph with a bright midtone from the frame.
			TypeIconColor = frameRarity switch
			{
				CardRarity.Basic => new Color(prisoner ? "ff9789" : "d18aff"),
				CardRarity.Common => new Color("c2d1e5"),
				CardRarity.Uncommon => new Color("57deff"),
				CardRarity.Rare => new Color("ffcb52"),
				CardRarity.Ancient => new Color("fff2cf"),
				_ => Colors.White,
			};
			QueueRedraw();
		}
		var icon = style == CardFrameStyle.Amethyst ? Icon(type) : null;
		if (TypeIcon != icon)
		{
			TypeIcon = icon;
			QueueRedraw();
		}
		if (!Visible)
		{
			_frameColor = _frame.SelfModulate;
			_bannerColor = _banner.SelfModulate;
			_borderColor = _border.SelfModulate;
			_shadowTexture = _shadow.Texture;
			_plaqueColor = _plaque.SelfModulate;
			_portraitOrigin = _portrait.Position;
			_portraitScale = _portrait.Scale;
			_frame.SelfModulate = _banner.SelfModulate = _border.SelfModulate = Colors.Transparent;
			if (_ancient)
			{
				// Keep the native full-bleed portrait, shadow, and the banner's animated flame.
				_ancientTrim ??= new[] { "%AncientBorderGlassOverlay", "%AncientBorder",
					"%AncientTextBg", "%AncientBanner", "%TypeLabel" }.Select(name => card.GetNodeOrNull<Control>(name))
					.OfType<Control>().Select(node => (node, Colors.White)).ToArray();
				foreach (ref var part in _ancientTrim.AsSpan())
				{
					part.Tint = part.Node.SelfModulate;
					part.Node.SelfModulate = Colors.Transparent;
				}
			}
			if (style != CardFrameStyle.Amethyst)
			{
				_layout = new CardFaceLayout(card, style, _ancient, prisoner);
				if (!_ancient) _shadow.Texture = face;
				if (style == CardFrameStyle.Refraction)
				{
					if (!GlassCups.TryGetValue((frameRarity, prisoner), out _glassCup))
						GlassCups[(frameRarity, prisoner)] = _glassCup = LoadTexture($"Refraction.{frameRarity}.Cup", prisoner);
					// NCard updates the native energy icon after the portrait, including X and zero costs.
					_energy.VisibilityChanged += QueueRedraw;
					QueueRedraw();
				}
			}
			else if (_ancient)
			{
				_description = card.GetNode<Control>("%DescriptionLabel");
				_descriptionBounds = _description.GetRect();
				_descriptionScale = _description.Scale;
				// Fit a complete script-expiry sentence on one line within the 252-unit safe area.
				_description.Size = new Vector2(268, 128);
				_description.Scale = Vector2.One * .94f;
				_description.Position = new Vector2(-126, 49);
			}
			else
			{
				// The portrait pivots at its centre. Bleed past the 264-unit aperture.
				_portrait.Scale *= 1.08f;
				_portrait.Position += new Vector2(0, 13);
				_shadow.Texture = face;
			}
			_plaque.SelfModulate = Colors.Transparent;
			TextureFilter = TextureFilterEnum.LinearWithMipmaps;
			Show();
		}
		if (_layout != null)
		{
			if (_layout.Refresh(_portrait)) QueueRedraw();
			if (style != CardFrameStyle.Ink) return;
		}
		// Reload can supply a fresh icon without changing the frame.
		var cup = style == CardFrameStyle.Ink ? InkCup(frameRarity, prisoner) : (_cup ??= LoadTexture("Cup"));
		if (_energy.Texture != cup)
		{
			_energyTexture = _energy.Texture;
			_energy.Texture = cup;
		}
		_appliedCup = cup;
	}

	internal void Clear()
	{
		if (!Visible) return;
		if (_glassCup != null)
		{
			_energy.VisibilityChanged -= QueueRedraw;
			_glassCup = null;
		}
		_layout?.Restore(_portrait);
		TypeIcon = null;
		if (_ancient && _ancientTrim != null)
		{
			foreach (var part in _ancientTrim) part.Node.SelfModulate = part.Tint;
			if (_layout == null)
			{
				_description.Position = _descriptionBounds.Position;
				_description.Size = _descriptionBounds.Size;
				_description.Scale = _descriptionScale;
			}
		}
		_layout = null;
		_frame.SelfModulate = _frameColor;
		_banner.SelfModulate = _bannerColor;
		_border.SelfModulate = _borderColor;
		_portrait.Position = _portraitOrigin;
		_portrait.Scale = _portraitScale;
		_plaque.SelfModulate = _plaqueColor;
		_shadow.Texture = _shadowTexture;
		if (_appliedCup != null && _energy.Texture == _appliedCup)
			_energy.Texture = _energyTexture;
		_appliedCup = null;
		Hide();
	}

	public override void _Draw()
	{
		Rect2 rect = new(-150, -211, 300, 422);
		if (_face == null) return;
		DrawTextureRect(_face, rect, false);
		if (VisibleGlassCup is { } cup)
			DrawTextureRect(cup, new Rect2(rect.Position, rect.Size * new Vector2(96f / 360, 96f / 512)), false);
		_layout?.DrawType(this, TypeIconColor);
		// Centre the glyph on the inset at (127, 31) relative to the top edge.
		if (TypeIcon != null) DrawTextureRect(TypeIcon, new Rect2(107, -200, 40, 40), false, TypeIconColor);
	}
}
