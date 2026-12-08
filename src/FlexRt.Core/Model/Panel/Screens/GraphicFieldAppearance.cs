namespace FlexRt.Model.Panel.Screens;

/// <summary>Прочитанные свойства Appearance графического поля.</summary>
public sealed record GraphicFieldAppearance
{
    /// <summary>Цвет и прозрачность заливки фона.</summary>
    public ButtonFill? Fill { get; init; }

    /// <summary>Толщина рамки в пикселях.</summary>
    public int? BorderWidth { get; init; }

    /// <summary>Трёхмерная рамка; false — сплошная рамка, null — стиль не прочитан.</summary>
    public bool? Border3D { get; init; }

    /// <summary>Цвет рамки <c>0xRRGGBB</c>.</summary>
    public int? BorderColorRgb { get; init; }

    /// <summary>Цвет и ширина рамки фокуса.</summary>
    public ButtonFocus? Focus { get; init; }

    /// <summary>Использовать заданный цвет как прозрачный при показе картинки.</summary>
    public bool? UseTransparentColor { get; init; }

    /// <summary>Цвет прозрачности картинки <c>0xRRGGBB</c>.</summary>
    public int? TransparentColorRgb { get; init; }

    /// <summary>Горизонтальная ориентация полосы прокрутки, если направление сохранено.</summary>
    public bool? ScrollBarHorizontal { get; init; }

    /// <summary>Растягиваемая картинка рамки TILED_PICTURE в режиме Two states.</summary>
    public ButtonFrame? Frame { get; init; }
}
