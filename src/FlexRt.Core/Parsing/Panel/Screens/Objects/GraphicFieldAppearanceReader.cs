using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;
using FlexRt.Parsing.Panel.Screens.Buttons.Appearance;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Оформление Graphic I/O field, сверенное с шаговыми компиляциями TIA V21 на TP700 Comfort.</summary>
internal static class GraphicFieldAppearanceReader
{
    /// <summary>Владелец ссылок для сообщений об ошибках формата.</summary>
    private const string Owner = "графическое поле";

    /// <summary>Цвет рамки Input и Input/output: три байта RGB.</summary>
    private const int InputBorderColor = 0x3a;

    /// <summary>RGB прозрачного цвета и следующий байт его включения в VIEW_OCX.</summary>
    private const int OcxTransparentColor = 0x2c;

    /// <summary>Байт стиля рамки в VIEW_OCX: 0 — Solid, 1 — 3D.</summary>
    private const int OcxBorderStyle = 0x22;

    /// <summary>Байт направления полосы прокрутки у поля с вводом: 0 — Vertical, 1 — Horizontal.</summary>
    private const int InputScrollOrientation = 0x32;

    /// <summary>Прочитать секцию Appearance после проверки версии потока этого режима.</summary>
    /// <returns>Независимо прочитанные компоненты оформления.</returns>
    public static GraphicFieldAppearance Read(FwxDocument doc, TocEntry table, TableItem item, long body, GraphicFieldMode mode) =>
        mode == GraphicFieldMode.TwoState
            ? ReadState(doc, table, item, body)
            : ReadOcx(doc, table, item, body, hasInput: mode != GraphicFieldMode.Output);

    /// <summary>Прочитать заливку, прозрачный цвет и стиль рамки; у Input и Input/output также фокус, направление и цвет рамки.</summary>
    /// <returns>Оформление VIEW_OCX с доступными в режиме компонентами.</returns>
    private static GraphicFieldAppearance ReadOcx(FwxDocument doc, TocEntry table, TableItem item, long body, bool hasInput)
    {
        var fillOffset = hasInput ? 0x40 : 0x34; // PS_Fill_Color в конце потока VIEW_OCX.
        return new GraphicFieldAppearance
        {
            Fill = ReadStyle(doc, table, item, body + fillOffset, FillStyleReader.Table, FillStyleReader.ReadWithTransparency),
            Focus = hasInput ? ReadStyle(doc, table, item, body + fillOffset + 4, ButtonFocusReader.Table, ButtonFocusReader.Read) : null,
            Border3D = ReadByte(doc.Binary, item, body + OcxBorderStyle) switch { 0 => false, 1 => true, _ => null },
            BorderColorRgb = hasInput ? ReadRgb(doc.Binary, item, body + InputBorderColor) : null,
            TransparentColorRgb = ReadRgb(doc.Binary, item, body + OcxTransparentColor),
            UseTransparentColor = ReadByte(doc.Binary, item, body + OcxTransparentColor + 3) switch { 0 => true, 0xff => false, _ => null },
            ScrollBarHorizontal = hasInput
                ? ReadByte(doc.Binary, item, body + InputScrollOrientation) switch { 0 => false, 1 => true, _ => null }
                : null
        };
    }

    /// <summary>Прочитать RGB, если три байта цвета находятся внутри записи.</summary>
    /// <returns>Цвет или null для короткой записи.</returns>
    private static int? ReadRgb(FwxBinary binary, TableItem item, long offset) =>
        offset + 3 <= item.Length ? StyleElement.Rgb(binary, item.Offset + offset) : null;

    /// <summary>Прочитать байт свойства, если он находится внутри записи.</summary>
    /// <returns>Код свойства или null для короткой записи.</returns>
    private static int? ReadByte(FwxBinary binary, TableItem item, long offset) =>
        offset < item.Length ? binary.D1(item.Offset + offset) : null;

    /// <summary>Прочитать рамку и заливку выключенного состояния TwoState и общий фокус.</summary>
    /// <returns>Независимо прочитанные компоненты оформления.</returns>
    private static GraphicFieldAppearance ReadState(FwxDocument doc, TocEntry table, TableItem item, long body)
    {
        // Слоты FwdButtonLean: +0x31 рамка Normal, +0x39 заливка Normal, +0x51 общий фокус.
        var borderLink = ReadStyleLink(doc, table, item, body + 0x31, BorderStyleReader.Table);
        var border = borderLink is { } link
            ? ButtonDataReader.ReadValue(doc, () => BorderStyleReader.Read(doc, link.Target, link.Index, Owner), null)
            : null;
        var frame = borderLink is { } frameLink && border is { Width: > 0 }
            ? ButtonDataReader.ReadValue(doc, () => ButtonAppearanceStyleReader.ReadFrame(doc, frameLink.Target, frameLink.Index, Owner), null)
            : null;
        return new GraphicFieldAppearance
        {
            BorderWidth = border?.Width,
            Border3D = border?.EdgeStyle switch { 1 => false, 3 => true, _ => null },
            BorderColorRgb = border?.ColorRgb,
            Fill = ReadStyle(doc, table, item, body + 0x39, FillStyleReader.Table, FillStyleReader.ReadWithTransparency),
            Focus = ReadStyle(doc, table, item, body + 0x51, ButtonFocusReader.Table, ButtonFocusReader.Read),
            Frame = frame
        };
    }

    /// <summary>Прочитать один компонент по паре ClassId / InstanceId с сохранением остальных при ошибке.</summary>
    /// <returns>Прочитанный стиль или null при повреждении ссылки или элемента.</returns>
    private static T? ReadStyle<T>(FwxDocument doc, TocEntry table, TableItem item, long offset, string name,
        Func<FwxDocument, TocEntry, int, string, T> read) where T : class =>
        ReadStyleLink(doc, table, item, offset, name) is { } link
            ? ButtonDataReader.ReadValue<T?>(doc, () => read(doc, link.Target, link.Index, Owner), null)
            : null;

    /// <summary>Прочитать и проверить ссылку на таблицу стиля; при ошибке сохранить предупреждение.</summary>
    /// <returns>Целевая таблица и индекс элемента либо null при повреждении ссылки.</returns>
    private static (TocEntry Target, int Index)? ReadStyleLink(FwxDocument doc, TocEntry table, TableItem item, long offset, string name) =>
        ButtonDataReader.ReadValue<(TocEntry Target, int Index)?>(doc, () =>
        {
            var position = item.Offset + offset;
            if (offset > item.Length - 4)
            {
                throw new FwxFormatException(table.Name, position, $"ссылка на {name} графического поля выходит за границы элемента");
            }
            var link = ReferenceHeader.ReadPair(doc.Binary, position);
            var target = doc.FindTable(link.Table);
            if (target is null || target.Name != name)
            {
                throw new FwxFormatException(table.Name, position, $"ссылка на {name} графического поля не разобрана (Id 0x{link.Table:X})");
            }
            return (target, link.Index);
        }, null);
}
