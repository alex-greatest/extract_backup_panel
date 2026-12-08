using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>CSS и выбор образца картинки графического поля ввода-вывода на холсте.</summary>
public static class GraphicFieldCss
{
    /// <summary>Ширина сплошной рамки VIEW_OCX в пикселях экрана (в файле не хранится, по умолчанию в TIA — 1 px).</summary>
    private const int OcxSolidBorderWidth = 1;

    /// <summary>Ширина трёхмерной рамки VIEW_OCX в пикселях экрана.</summary>
    private const int OcxThreeDimensionalBorderWidth = 2;

    /// <summary>Выбрать картинку для показа на холсте: Off у Two states или запись для 0 / по умолчанию / первую.</summary>
    /// <returns>Ссылка на PICTURE или PICTURE_DISPATC; картинки нет — null.</returns>
    public static VarReference? SamplePicture(GraphicFieldGeneral field)
    {
        if (field.Mode == GraphicFieldMode.TwoState)
        {
            return field.PictureOff;
        }
        if (field.Entries is not { Count: > 0 } entries)
        {
            return null;
        }
        var chosen = (!field.ListUsesBitNumbers ? entries.FirstOrDefault(entry => entry is { From: <= 0, To: >= 0 }) : null)
            ?? entries.FirstOrDefault(entry => entry.From is null)
            ?? entries[0];
        return chosen.Picture;
    }

    /// <summary>Прозрачный цвет картинки, если флажок прозрачности включён.</summary>
    /// <returns>Цвет RGB или null, если прозрачный цвет выключен или не прочитан.</returns>
    public static int? TransparentRgb(GraphicFieldAppearance appearance) =>
        appearance.UseTransparentColor == true ? appearance.TransparentColorRgb : null;

    /// <summary>CSS рамки графического поля без TILED_PICTURE: сплошная или 3D.</summary>
    /// <returns>CSS рамки; при нулевой толщине или отсутствии оформления — пусто.</returns>
    public static string Border(GraphicFieldGeneral field)
    {
        if (field.Appearance is not { } appearance)
        {
            return "";
        }
        var width = BorderWidth(field);
        if (width <= 0)
        {
            return "";
        }
        if (appearance.Border3D == true)
        {
            return width == 2
                ? "box-shadow:inset 1px 1px 0 #808080,inset -1px -1px 0 #ffffff,inset 2px 2px 0 #404040,inset -2px -2px 0 #d4d0c8;"
                : $"border:{width}px inset #d4d0c8;";
        }
        var color = CssColor.Hex(appearance.BorderColorRgb ?? 0);
        return $"box-shadow:inset 0 0 0 {width}px {color};";
    }

    /// <summary>Внутренний отступ области картинки от краёв поля на толщину рамки.</summary>
    /// <returns>CSS свойства inset.</returns>
    public static string PictureArea(GraphicFieldGeneral field)
    {
        var inset = BorderWidth(field);
        return $"inset:{inset}px;";
    }

    /// <summary>Толщина рамки графического поля в пикселях экрана.</summary>
    /// <returns>Ширина рамки; для VIEW_OCX — 1 px (Solid) или 2 px (3D), для Two states — из PS_BorderedShap.</returns>
    private static int BorderWidth(GraphicFieldGeneral field)
    {
        if (field.Appearance is not { } appearance)
        {
            return 0;
        }
        if (field.Mode == GraphicFieldMode.TwoState)
        {
            return Math.Max(0, appearance.BorderWidth ?? 0);
        }
        return appearance.Border3D == true ? OcxThreeDimensionalBorderWidth : OcxSolidBorderWidth;
    }
}
