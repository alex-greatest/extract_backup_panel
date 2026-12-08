using System.Globalization;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Общий CSS оформления объектов экрана из стилей FWC: рамка, шрифт, выравнивание и текст.</summary>
internal static class ScreenObjectCss
{
    /// <summary>Код стиля рамки Solid (<see cref="BorderStyle.EdgeStyle"/>).</summary>
    private const int SolidEdge = 1;

    /// <summary>Код стиля рамки Double line (<see cref="BorderStyle.EdgeStyle"/>).</summary>
    private const int DoubleEdge = 2;

    /// <summary>Общий код пунктирных стилей рамки у кнопок и символических полей.</summary>
    private const int DashedEdge = 3;

    /// <summary>Код выравнивания в PS_Text и PS_Position: по горизонтали Right, по вертикали Top.</summary>
    private const int AlignStart = 0;

    /// <summary>Код выравнивания по центру (Center / Middle).</summary>
    private const int AlignCenter = 1;

    /// <summary>Код выравнивания: по горизонтали Left, по вертикали Bottom.</summary>
    private const int AlignEnd = 2;

    /// <summary>CSS-переменная полупиксельного сдвига центрированной строки глифов.</summary>
    private const string SnapVariable = "--text-snap-x";

    /// <summary>Цвет заливки объекта или прозрачный фон.</summary>
    /// <returns>CSS свойства background.</returns>
    public static string Background(ButtonFill? fill) =>
        fill is null || fill.Transparent ? "background:transparent;" : $"background:{CssColor.Hex(fill.ColorRgb)};";

    /// <summary>Исходная растягиваемая картинка рамки: углы не масштабируются, стороны и центр растягиваются.</summary>
    /// <returns>CSS девятичастного растягивания TILED_PICTURE.</returns>
    public static string Skin(ButtonFrame frame, string url) =>
        $"border-image-source:url('{url}'); border-image-slice:{frame.Top} {frame.Right} {frame.Bottom} {frame.Left} fill;"
        + $" border-width:{frame.Top}px {frame.Right}px {frame.Bottom}px {frame.Left}px;"
        + $" border-image-width:{frame.Top}px {frame.Right}px {frame.Bottom}px {frame.Left}px;";

    /// <summary>Размер картинки: растянуть по области или оставить исходные пиксели.</summary>
    /// <returns>CSS размера картинки.</returns>
    public static string Picture(bool? stretch) => stretch == false
        ? "width:auto;height:auto;max-width:none;max-height:none;object-fit:none;"
        : "width:100%;height:100%;max-width:none;max-height:none;object-fit:fill;";

    /// <summary>Рамка внутри объекта: Solid, Double line и при <paramref name="dashed"/> — пунктир (код 3).</summary>
    /// <returns>CSS рамки; при нулевой ширине или отсутствии рамки — пусто.</returns>
    public static string Border(BorderStyle? border, bool dashed = false)
    {
        if (border is null || border.Width <= 0)
        {
            return "";
        }
        var color = CssColor.Hex(border.ColorRgb);
        if (border is { EdgeStyle: SolidEdge } or { EdgeStyle: DoubleEdge, Width: 1 })
        {
            return $"box-shadow:inset 0 0 0 {border.Width}px {color};";
        }
        if (border.EdgeStyle == DoubleEdge)
        {
            return $"box-shadow:inset 0 0 0 1px {color},inset 0 0 0 {border.Width - 1}px {CssColor.Hex(border.BackColorRgb)},"
                + $"inset 0 0 0 {border.Width}px {color};";
        }
        return dashed && border.EdgeStyle == DashedEdge ? $"border:{border.Width}px dashed {color};" : "";
    }

    /// <summary>Текст внутри рамки: отступы от краёв, цвет, выравнивание, поворот и шрифт из PS_Text и FONT.</summary>
    /// <returns>CSS области текста объекта.</returns>
    public static string Text(TextStyle? text, ScreenTextBox box, PanelFont? font, int? width)
    {
        var css = box.RightInset == box.Border
            ? $"inset:{box.Border}px;"
            : $"inset:{box.Border}px {box.RightInset}px {box.Border}px {box.Border}px;";
        var fontCss = font is null ? "" : Font(font);
        if (text is null)
        {
            return css + fontCss;
        }
        css += $"color:{CssColor.Hex(text.ColorRgb)};";
        css += text.Orientation is 90 or 270
            ? VerticalText(text, box, width)
            : HorizontalText(text, box, width);
        return css + fontCss;
    }

    /// <summary>Выравнивание по горизонтали в кодах PS_Text и PS_Position.</summary>
    /// <returns>Значение CSS justify-content.</returns>
    public static string Horizontal(int? code) => code switch
    {
        AlignStart => "flex-end",
        AlignEnd => "flex-start",
        _ => "center"
    };

    /// <summary>Выравнивание по вертикали в кодах PS_Text и PS_Position.</summary>
    /// <returns>Значение CSS align-items.</returns>
    public static string Vertical(int? code) => code switch
    {
        AlignStart => "flex-start",
        AlignEnd => "flex-end",
        _ => "center"
    };

    /// <summary>Выравнивание, отступы и центрирование горизонтального текста.</summary>
    /// <returns>CSS положения текста.</returns>
    private static string HorizontalText(TextStyle text, ScreenTextBox box, int? width)
    {
        var css = $"justify-content:{Horizontal(text.HorizontalAlignment)};"
            + $"align-items:{Vertical(text.VerticalAlignment)};";
        var margins = text.Margins;
        if (margins is not null)
        {
            var edges = $"{margins.Top}px {margins.Right}px {margins.Bottom}px {margins.Left}px";
            css += box.ClipHorizontal ? $"padding:{edges};clip-path:inset({edges});" : $"padding:{edges};";
        }
        var available = Math.Max(0, box.Bounds.Width - box.Border - box.RightInset - (margins?.Left ?? 0) - (margins?.Right ?? 0));
        return css + Snap(text.HorizontalAlignment, available, width);
    }

    /// <summary>Повернуть область текста на 90° или 270° и перевести отступы и выравнивание в её координаты.</summary>
    /// <returns>CSS поворота, положения и обрезки текста внутри рамки.</returns>
    private static string VerticalText(TextStyle text, ScreenTextBox box, int? width)
    {
        var leftRotation = text.Orientation == 270;
        var innerWidth = Math.Max(0, box.Bounds.Width - box.Border - box.RightInset);
        var innerHeight = Math.Max(0, box.Bounds.Height - 2 * box.Border);
        var origin = box.RightInset == box.Border
            ? "left:50%;top:50%;"
            : $"left:{(box.Border + innerWidth / 2.0).ToString(CultureInfo.InvariantCulture)}px;"
                + $"top:{(box.Border + innerHeight / 2.0).ToString(CultureInfo.InvariantCulture)}px;";
        var horizontal = leftRotation ? Horizontal(text.VerticalAlignment) : Vertical(text.VerticalAlignment);
        var vertical = leftRotation ? Horizontal(text.HorizontalAlignment) : Vertical(text.HorizontalAlignment);
        var css = $"inset:auto;{origin}width:{innerHeight}px;height:{innerWidth}px;"
            + $"transform:translate(-50%,-50%) rotate({text.Orientation}deg);"
            + $"justify-content:{horizontal};align-items:{vertical};";
        var margins = text.Margins;
        if (margins is not null)
        {
            var edges = leftRotation
                ? $"{margins.Left}px {margins.Top}px {margins.Right}px {margins.Bottom}px"
                : $"{margins.Right}px {margins.Bottom}px {margins.Left}px {margins.Top}px";
            css += $"padding:{edges};clip-path:inset({edges});";
        }
        var available = Math.Max(0, innerHeight - (margins?.Top ?? 0) - (margins?.Bottom ?? 0));
        return css + Snap(text.VerticalAlignment, available, width);
    }

    /// <summary>Шрифт объекта в пикселях панели с учётом начертания и высоты строки.</summary>
    /// <returns>Безопасная строка CSS шрифта.</returns>
    private static string Font(PanelFont font)
    {
        var name = font.Name.Replace(@"\", @"\\").Replace("'", @"\'").Replace('\r', ' ').Replace('\n', ' ');
        var decoration = (font.Underline, font.Strikeout) switch
        {
            (true, true) => "underline line-through",
            (true, false) => "underline",
            (false, true) => "line-through",
            _ => "none"
        };
        return $"font-family:'{name}';font-size:{font.Size.ToString(CultureInfo.InvariantCulture)}px;"
            + $"font-weight:{(font.Bold ? "bold" : "normal")};font-style:{(font.Italic ? "italic" : "normal")};"
            + $"text-decoration:{decoration};"
            + (ScreenTextGlyphs.LineHeight(font) is { } height ? $"line-height:{height}px;" : "");
    }

    /// <summary>Сдвиг центрированной строки вдоль оси текста на полпикселя к целому пикселю.</summary>
    /// <returns>CSS сдвига глифов; измеренной ширины нет или остаток чётный — пусто.</returns>
    private static string Snap(int alignment, int available, int? width)
    {
        if (alignment != AlignCenter || width is not { } measured || (available - measured) % 2 == 0)
        {
            return "";
        }
        return $"{SnapVariable}:{(available < measured ? "0.5" : "-0.5")}px;";
    }
}
