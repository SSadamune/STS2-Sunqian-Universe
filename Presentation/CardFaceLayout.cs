#nullable enable
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Squ.Settings;

namespace Squ.Presentation;

/// <summary>Positions the game's live labels and portrait inside the free-layout frames.</summary>
internal sealed class CardFaceLayout
{
	// Local portrait coordinates are independent of the atlas and the card holder's zoom.
	private static readonly Shader Clip = new()
	{
		Code = """
			shader_type canvas_item;
			uniform float radius;
			varying vec2 local;
			void vertex() { local = VERTEX * 1.2; }
			void fragment() {
				vec2 q = max(vec2(abs(local.x - 150.) - 150., -local.y) + radius, vec2(0.));
				COLOR.a *= 1. - smoothstep(radius - 1., radius, length(q));
			}
			"""
	};
	internal static float Radius(CardFrameStyle style) => style == CardFrameStyle.Refraction ? 28f : 11f;
	private static ShaderMaterial Mask(float radius)
	{
		var mask = new ShaderMaterial { Shader = Clip };
		mask.SetShaderParameter("radius", radius);
		return mask;
	}
	private static readonly ShaderMaterial GlassMask = Mask(Radius(CardFrameStyle.Refraction));
	private static readonly ShaderMaterial PaperMask = Mask(Radius(CardFrameStyle.Ink));
	private readonly Color _inkNormal;
	private static readonly Color InkDiscount = new("005937");
	private static readonly Color InkInsufficient = new("a30921");
	private static readonly Color InkIncrease = new("1545a0");

	private readonly record struct Placement(Control Node, Vector2 Position, Vector2 Size, Vector2 Scale)
	{
		internal Placement(Control node) : this(node, node.Position, node.Size, node.Scale) { }
		internal void Restore()
		{
			Node.Size = Size;
			Node.Position = Position;
			Node.Scale = Scale;
		}
	}

	// Retain the game's font if no compatible system face is installed.
	private static readonly Font? Brush = Match("STXingkai", "华文行楷", "KaiTi", "楷体");
	private static readonly Font? Song = Match("STZhongsong", "华文中宋", "Songti SC", "SimSun", "宋体");

	private static Font? Match(params string[] names)
	{
		foreach (var name in names)
			if (!string.IsNullOrEmpty(OS.GetSystemFontPath(name))) return new SystemFont { FontNames = [name] };
		return null;
	}

	private readonly CardFrameStyle _style;
	private readonly bool _ancient;
	private readonly Font? _originalFont;
	private readonly Vector2 _titlePivot;
	private readonly float _titleRotation;
	private readonly bool _clipTitle;
	private readonly int _minTitleSize;
	private readonly Color? _titleShadow;
	private readonly Color? _costShadow;
	private Color? _nativeCostColor, _nativeCostOutlineColor;
	private readonly int? _titleOutline, _costOutline;
	private readonly Control _cost;
	private readonly Placement _title, _description, _energy;
	private readonly Label _type;
	private readonly Color _typeColor, _energyColor;
	private readonly ShaderMaterial _mask;
	private string? _caption;

	internal CardFaceLayout(NCard card, CardFrameStyle style, bool ancient, bool prisoner)
	{
		_inkNormal = new Color(prisoner ? "43101b" : "251b32");
		_style = style;
		_ancient = ancient;
		_mask = style == CardFrameStyle.Refraction ? GlassMask : PaperMask;
		var title = card.GetNode<MegaLabel>("%TitleLabel");
		_title = new(title);
		_titlePivot = title.PivotOffset;
		_titleRotation = title.Rotation;
		_description = new(card.GetNode<Control>("%DescriptionLabel"));
		_energy = new(card.GetNode<Control>("%EnergyIcon"));
		_type = card.GetNode<Label>("%TypeLabel");
		_cost = card.GetNode<Control>("%EnergyLabel");
		_typeColor = _type.SelfModulate;
		// Keep long localized names from expanding the label's minimum width
		// before MegaLabel measures the available space.
		_clipTitle = title.ClipText;
		_minTitleSize = title.MinFontSize;
		title.ClipText = true;
		title.MinFontSize = 9;
		_originalFont = title.HasThemeFontOverride("font") ? title.GetThemeFont("font") : null;
		_titleShadow = title.HasThemeColorOverride("font_shadow_color") ? title.GetThemeColor("font_shadow_color") : null;
		_titleOutline = title.HasThemeConstantOverride("outline_size") ? title.GetThemeConstant("outline_size") : null;
		_costOutline = _cost.HasThemeConstantOverride("outline_size") ? _cost.GetThemeConstant("outline_size") : null;
		if ((style == CardFrameStyle.Ink ? Brush : Song) is { } font && IsHanPair(_type.Text))
			title.AddThemeFontOverride("font", font);
		title.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
		title.AddThemeConstantOverride("outline_size", 0);
		_cost.AddThemeConstantOverride("outline_size", style == CardFrameStyle.Ink ? 2 : 1);
		if (style == CardFrameStyle.Ink)
		{
			_costShadow = _cost.HasThemeColorOverride("font_shadow_color") ? _cost.GetThemeColor("font_shadow_color") : null;
			_cost.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
			RefreshCostColor();
		}
		_energyColor = _energy.Node.SelfModulate;
		// Ink supplies its cup on the live energy node. Other layouts draw it on the frame.
		_type.SelfModulate = Colors.Transparent;
		if (style != CardFrameStyle.Ink) _energy.Node.SelfModulate = Colors.Transparent;
		switch (style)
		{
			case CardFrameStyle.Refraction:
				// Both frames share the top-left cup. Full art keeps the type above the illustration.
				if (ancient) Place(34, 174, 327, 491, 266, .94f, 41, 36, .73f);
				else Place(235, 235, 272, 444, 252, .96f, 41, 36, .73f);
				break;
			case CardFrameStyle.Ink:
				// The last lines may extend over the shaded hills.
				if (ancient) Place(34, 173, 327, 491, 266, .94f, 41, 38, .73f);
				else Place(260, 173, 295, 478, 266, .98f, 41, 38, .78f);
				// Match the slant of inkTitle in violet-frames.cjs without skewing glyphs.
				title.PivotOffset = title.Size * .5f;
				title.RotationDegrees = -3.3f;
				break;
			case CardFrameStyle.Astrolabe:
				Place(314, 252, 340, 452, 246, .81f, 180, 235, .69f);
				break;
		}
	}

	private static bool IsHanPair(string text) => text.Length == 2 && text[0] is >= '\u4e00' and <= '\u9fff';

	// Match the 360 × 512 drawing grid in devtools/violet-frames.cjs.
	private static Vector2 Point(float x, float y) => new((x - 180) * (300f / 360), (y - 256) * (422f / 512));

	private void Place(float titleY, float titleWidth, float top, float bottom, float width, float scale,
		float costX, float costY, float costScale)
	{
		_title.Node.Size = new Vector2(titleWidth, _title.Size.Y);
		_title.Node.Position = Point(180, titleY) - _title.Node.Size * .5f;
		var rules = _description.Node;
		rules.Size = new Vector2(width, Point(180, bottom).Y - Point(180, top).Y) / scale;
		rules.Scale = Vector2.One * scale;
		rules.Position = new Vector2(-width * .5f, Point(180, top).Y);
		_energy.Node.Position = Point(costX, costY) - _energy.Size * .5f;
		_energy.Node.Scale = Vector2.One * costScale;
	}

	internal bool Refresh(TextureRect portrait)
	{
		// Full-art cards use a separate AncientPortrait and the game's own mask.
		if (!_ancient)
		{
			portrait.Scale = Vector2.One * 1.2f;
			portrait.Position = new Vector2(-125, -192);
			portrait.Material ??= _mask;
		}
		if (_caption == _type.Text) return false;
		_caption = _type.Text;
		return true;
	}

	// Use the game's resolved color so discounts, insufficient energy and play previews
	// retain their priority without resolving modifiers or running combat hooks a second time.
	internal void RefreshCostColor()
	{
		if (_style != CardFrameStyle.Ink) return;
		var color = _cost.GetThemeColor("font_color");
		_nativeCostColor = _cost.HasThemeColorOverride("font_color") ? color : null;
		_nativeCostOutlineColor = _cost.HasThemeColorOverride("font_outline_color") ? _cost.GetThemeColor("font_outline_color") : null;
		var ink = color == StsColors.green ? InkDiscount
			: color == StsColors.red ? InkInsufficient
			: color == StsColors.energyBlue ? InkIncrease
			: _inkNormal;
		_cost.AddThemeColorOverride("font_color", ink);
		// A thin matching stroke adds weight without changing font metrics or the icon scale.
		_cost.AddThemeColorOverride("font_outline_color", ink);
	}

	internal void Restore(TextureRect portrait)
	{
		if (portrait.Material == _mask) portrait.Material = null;
		var title = (MegaLabel)_title.Node;
		title.MinFontSize = _minTitleSize;
		if (_originalFont != null) title.AddThemeFontOverride("font", _originalFont);
		else title.RemoveThemeFontOverride("font");
		if (_titleShadow is { } shadow) title.AddThemeColorOverride("font_shadow_color", shadow);
		else title.RemoveThemeColorOverride("font_shadow_color");
		if (_titleOutline is { } outline) title.AddThemeConstantOverride("outline_size", outline);
		else title.RemoveThemeConstantOverride("outline_size");
		if (_costOutline is { } costOutline) _cost.AddThemeConstantOverride("outline_size", costOutline);
		else _cost.RemoveThemeConstantOverride("outline_size");
		if (_style == CardFrameStyle.Ink)
		{
			if (_costShadow is { } costShadow) _cost.AddThemeColorOverride("font_shadow_color", costShadow);
			else _cost.RemoveThemeColorOverride("font_shadow_color");
			if (_nativeCostColor is { } color) _cost.AddThemeColorOverride("font_color", color);
			else _cost.RemoveThemeColorOverride("font_color");
			if (_nativeCostOutlineColor is { } edge) _cost.AddThemeColorOverride("font_outline_color", edge);
			else _cost.RemoveThemeColorOverride("font_outline_color");
		}
		_title.Restore();
		title.PivotOffset = _titlePivot;
		title.Rotation = _titleRotation;
		title.ClipText = _clipTitle;
		_description.Restore();
		_energy.Restore();
		_energy.Node.SelfModulate = _energyColor;
		_type.SelfModulate = _typeColor;
	}

	// Vanilla changes the plaque width on a deferred call. Read its localized label
	// and draw inside the frame so that the position is independent of that resize.
	internal void DrawType(CanvasItem canvas, Color tint)
	{
		if (string.IsNullOrEmpty(_caption)) return;
		var font = _type.GetThemeFont("font");
		void Draw(string text, float x, float y, int size, float width, Color color)
		{
			while (size > 7 && font.GetStringSize(text, fontSize: size).X > width) --size;
			var start = Point(x, y) + new Vector2(-width * .5f, (font.GetAscent(size) - font.GetDescent(size)) * .5f);
			canvas.DrawString(font, start, text, HorizontalAlignment.Center, width, size, color);
		}
		if (_style == CardFrameStyle.Ink)
		{
			float x = _ancient ? 318.5f : 309.5f, y = _ancient ? 34 : 252;
			if (NArmourFrame.InkSeal(_caption) is { } seal)
			{
				var topLeft = Point(x - 14, y - 19.5f);
				canvas.DrawTextureRect(seal, new Rect2(topLeft, Point(x + 14, y + 19.5f) - topLeft), false);
			}
			else Draw(_caption, x, y, 12, 30, Colors.White);
		}
		else if (_ancient) Draw(_caption, 311, 35, 15, 54, tint);
		else if (_style == CardFrameStyle.Refraction) Draw(_caption, 286, 464, 15, 74, Colors.White);
		else Draw(_caption, 180, 473, 14, 71, tint);
	}
}
