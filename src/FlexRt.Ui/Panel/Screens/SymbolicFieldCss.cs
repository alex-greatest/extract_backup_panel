using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>CSS символического поля на холсте: фон, рамка, стрелка списка и текст из стилей FWC.</summary>
public static class SymbolicFieldCss
{
    /// <summary>Наименьшая ширина области стрелки выпадающего списка в пикселях экрана.</summary>
    private const int MinArrowWidth = 14;

    /// <summary>Наибольшая ширина области стрелки выпадающего списка в пикселях экрана.</summary>
    private const int MaxArrowWidth = 24;

    /// <summary>Цвет стрелки выпадающего списка по умолчанию, если PS_Text не прочитан.</summary>
    private const string DefaultArrowColor = "#31344a";

    /// <summary>Выбрать шрифт на текущем языке Runtime либо первую доступную запись FONT.</summary>
    /// <returns>Шрифт поля; оформление не прочитано или записей FONT нет — null.</returns>
    public static PanelFont? Font(SymbolicFieldAppearance? appearance, int? language) =>
        appearance?.Fonts is [var first, ..]
            ? appearance.Fonts.FirstOrDefault(font => font.Language == language)?.Font ?? first.Font
            : null;

    /// <summary>Цвет заливки символического поля или прозрачный фон.</summary>
    /// <returns>CSS свойства background.</returns>
    public static string Background(ButtonFill? fill) =>
        fill is null || fill.Transparent ? "background:transparent;" : $"background:{CssColor.Hex(fill.ColorRgb)};";

    /// <summary>Рамка символического поля: Solid, Double line и пунктирный вариант (код 3).</summary>
    /// <returns>CSS рамки; при нулевой ширине или отсутствии рамки — пусто.</returns>
    public static string Border(BorderStyle? border) => ScreenObjectCss.Border(border, dashed: true);

    /// <summary>Положение области стрелки выпадающего списка внутри рамки справа.</summary>
    /// <returns>CSS области стрелки.</returns>
    public static string ArrowArea(SymbolicFieldAppearance appearance, ScreenRect bounds)
    {
        var border = appearance.Border?.Width ?? 0;
        var width = DropDownWidth(bounds, border);
        var color = appearance.Text is { } text ? CssColor.Hex(text.ColorRgb) : DefaultArrowColor;
        return $"top:{border}px;right:{border}px;bottom:{border}px;width:{width}px;color:{color};";
    }

    /// <summary>Текст внутри рамки: цвет, шрифт, отступы, выравнивание и угол из PS_Text.</summary>
    /// <returns>CSS области текста символического поля.</returns>
    public static string Text(
        SymbolicFieldAppearance appearance,
        ScreenRect bounds,
        PanelFont? font,
        int? width,
        bool hasDropDown)
    {
        var border = appearance.Border?.Width ?? 0;
        var rightInset = border + (hasDropDown ? DropDownWidth(bounds, border) : 0);
        return ScreenObjectCss.Text(appearance.Text, new ScreenTextBox(bounds, border, rightInset, ClipHorizontal: true), font, width);
    }

    /// <summary>Ширина области стрелки выпадающего списка внутри рамки, ограниченная внутренней шириной поля.</summary>
    /// <returns>Ширина в пикселях экрана.</returns>
    private static int DropDownWidth(ScreenRect bounds, int border) =>
        Math.Min(Math.Max(0, bounds.Width - 2 * border), Math.Clamp(bounds.Height - 2 * border, MinArrowWidth, MaxArrowWidth));
}
