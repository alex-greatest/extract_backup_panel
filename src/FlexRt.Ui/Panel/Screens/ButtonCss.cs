using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Заливка, исходная рамка и текст кнопки из прочитанных стилей FWC.</summary>
public static class ButtonCss
{
    /// <summary>Заливка кнопки в пикселях или образец с видимыми крайними цветами.</summary>
    /// <param name="state">Оформление кнопки.</param>
    /// <param name="preview">Распределить цвета по образцу независимо от ширин переходов.</param>
    /// <returns>CSS background для холста или образца в инспекторе.</returns>
    public static string Background(ButtonStateAppearance state, bool preview = false)
    {
        if (state.Fill is not { } fill || fill.Transparent)
        {
            return "background:transparent;";
        }
        var middle = CssColor.Hex(fill.ColorRgb);
        var first = state.FirstGradient is { Width: > 0 } upper ? upper : null;
        var second = state.SecondGradient is { Width: > 0 } lower ? lower : null;
        if (first is null && second is null)
        {
            return $"background:{middle};";
        }
        var direction = (first ?? second)!.Vertical ? "to bottom" : "to right";
        var start = first is null ? middle : CssColor.Hex(first.ColorRgb);
        var end = second is null ? middle : CssColor.Hex(second.ColorRgb);
        if (preview)
        {
            return $"background:linear-gradient({direction},{start} 0% 12%,{middle} 50%,{end} 88% 100%);";
        }
        return $"background:linear-gradient({direction},{start} 0px,{middle} {first?.Width ?? 0}px,"
            + $"{middle} calc(100% - {second?.Width ?? 0}px),{end} 100%);";
    }

    /// <summary>Основа кнопки: заливка и обрезка по прочитанному радиусу углов.</summary>
    /// <returns>CSS фона и углов.</returns>
    public static string Box(ButtonStateAppearance state) => Background(state)
        + (state.Border is { } border ? $"border-radius:{border.CornerRadius}px;" : "");

    /// <summary>Исходная растягиваемая картинка рамки: углы не масштабируются, стороны и центр растягиваются.</summary>
    /// <returns>CSS девятичастного растягивания TILED_PICTURE.</returns>
    public static string Skin(ButtonFrame frame, string url) =>
        $"border-image-source:url('{url}'); border-image-slice:{frame.Top} {frame.Right} {frame.Bottom} {frame.Left} fill;"
        + $" border-width:{frame.Top}px {frame.Right}px {frame.Bottom}px {frame.Left}px;"
        + $" border-image-width:{frame.Top}px {frame.Right}px {frame.Bottom}px {frame.Left}px;";

    /// <summary>Область графической подписи внутри рамки: поля и выравнивание из PS_Position.</summary>
    /// <returns>CSS положения и flex-выравнивания.</returns>
    public static string PictureArea(ButtonStateAppearance state)
    {
        var border = state.Border?.Width ?? 0;
        var margins = state.Picture?.Margins;
        var top = border + (margins?.Top ?? 0);
        var right = border + (margins?.Right ?? 0);
        var bottom = border + (margins?.Bottom ?? 0);
        var left = border + (margins?.Left ?? 0);
        var horizontal = ScreenObjectCss.Horizontal(state.Picture?.HorizontalAlignment);
        var vertical = ScreenObjectCss.Vertical(state.Picture?.VerticalAlignment);
        return $"inset:{top}px {right}px {bottom}px {left}px;justify-content:{horizontal};align-items:{vertical};";
    }

    /// <summary>Размер графической подписи: растянуть по области или оставить исходные пиксели.</summary>
    /// <returns>CSS размера картинки.</returns>
    public static string Picture(bool? stretch) => stretch == false
        ? "width:auto;height:auto;max-width:none;max-height:none;object-fit:none;"
        : "width:100%;height:100%;max-width:none;max-height:none;object-fit:fill;";

    /// <summary>Рамка без картинки: рисуются только подтверждённые Solid и Double line.</summary>
    /// <returns>CSS внутренних линий; стиль пунктиров без исходной картинки не угадывается.</returns>
    public static string Border(BorderStyle? border) => ScreenObjectCss.Border(border);

    /// <summary>Текст внутри рамки: цвет, шрифт, отступы, выравнивание и угол из PS_Text.</summary>
    /// <returns>CSS области текста кнопки.</returns>
    public static string Text(ButtonStateAppearance state, ScreenRect bounds, PanelFont? font, int? width)
    {
        var border = state.Border?.Width ?? 0;
        return ScreenObjectCss.Text(state.Text, new ScreenTextBox(bounds, border, border), font, width);
    }
}
