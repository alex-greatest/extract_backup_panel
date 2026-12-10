using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens.Objects.Fields;

/// <summary>
/// Оформление Symbolic I/O field (рамка, текст, заливка, шрифты) для VIEW_COMBOBOX, VIEW_OUT и VIEW_STATEBUTTO.
/// Подтверждено на шаговых компиляциях <c>data/real/steps-symbolic-appearance/</c> (TP700 Comfort, TIA V21).
/// </summary>
internal static class SymbolicFieldAppearanceReader
{
    /// <summary>Имя таблицы составного стиля выпадающего списка.</summary>
    private const string ComboStyleTable = "PS_Combo";

    /// <summary>Имя владельца для сообщений об ошибках чтения стилей.</summary>
    private const string Owner = "символическое поле";

    /// <summary>Метка конца блока оформления у VIEW_STATEBUTTO (TwoState); за ней ссылка на FONT.</summary>
    private const long StateStyleMark = 0x1ffffe00;

    /// <summary>Подтверждённая длина блока оформления FwdButtonLean у TwoState.</summary>
    private const int StateBlockSize = 0x3d;

    /// <summary>Подтверждённая версия потока FwdButtonLean у TwoState.</summary>
    private const long StateStreamVersion = 0x8000000a;

    /// <summary>Начало четырёх ссылок Normal в блоке FwdButtonLean у TwoState.</summary>
    private const int StateNormalOffset = 0x31;

    /// <summary>Число ссылок в конце блока оформления VIEW_COMBOBOX (PS_Fill_Color, PS_Text, PS_Combo, PS_ScrollIndica).</summary>
    private const int ComboLinkCount = 4;

    /// <summary>Начало TLV-подблоков в записи PS_Combo (после 16-байтного заголовка стиля).</summary>
    private const int ComboTlvOffset = 0x10;

    /// <summary>Тег TLV-подблока рамки внутри PS_Combo (раскладка совпадает с PS_BorderedShap +0x14).</summary>
    private const int BorderTlvTag = 0x0000;

    /// <summary>Прочитать оформление VIEW_COMBOBOX (Input / Input-output): рамка — в подблоке 0x0000 PS_Combo.</summary>
    /// <returns>Оформление; при повреждении блока оформления — null с предупреждением.</returns>
    public static FieldAppearance? ReadCombo(FwxDocument doc, TocEntry table, TableItem item, long body) =>
        FieldStyleBlockReader.ReadStyleBlock(doc, table, item, body, ComboLinkCount, ComboStyleTable, ReadComboBorder, Owner);

    /// <summary>Прочитать оформление VIEW_OUT (Output): три ссылки в конце блока и FONT за меткой 0x9ffffe00.</summary>
    /// <returns>Оформление; при повреждении блока оформления — null с предупреждением.</returns>
    public static FieldAppearance? ReadOutput(FwxDocument doc, TocEntry table, TableItem item, long body) =>
        FieldStyleBlockReader.ReadThreeLinkBlock(doc, table, item, body, Owner);

    /// <summary>Прочитать оформление VIEW_STATEBUTTO (TwoState): ссылки Normal из блока 0x3d и FONT за меткой 0x1ffffe00.</summary>
    /// <returns>Оформление; неподтверждённая форма блока — null.</returns>
    public static FieldAppearance? ReadState(FwxDocument doc, TocEntry table, TableItem item, long body)
    {
        var b = doc.Binary;
        if (body + FieldStyleBlockReader.BlockOffset + StateBlockSize > item.Length
            || b.D4(item.Offset + body + FieldStyleBlockReader.BlockSizeOffset) != StateBlockSize
            || b.D4(item.Offset + body + FieldStyleBlockReader.BlockOffset) != StateStreamVersion)
        {
            return null;
        }
        var normal = body + StateNormalOffset;
        return new FieldAppearance(
            ButtonDataReader.ReadValue(doc, () => ReadSlot(doc, table, item, normal, BorderStyleReader.Table, BorderStyleReader.Read), null),
            ButtonDataReader.ReadValue(doc, () => ReadSlot(doc, table, item, normal + 4, TextStyleReader.Table, TextStyleReader.Read), null),
            ButtonDataReader.ReadValue(doc, () => ReadSlot(doc, table, item, normal + 8, FillStyleReader.Table, FillStyleReader.ReadWithTransparency), null),
            ButtonDataReader.ReadValue(doc, () => FieldStyleBlockReader.ReadFonts(doc, table, item, body + FieldStyleBlockReader.BlockOffset + StateBlockSize, StateStyleMark, Owner), []));
    }

    /// <summary>Прочитать фиксированный слот ссылки Normal у TwoState; пара (0, 0xffff) означает отсутствие стиля.</summary>
    /// <returns>Стиль или null при пустом слоте.</returns>
    /// <exception cref="FwxFormatException">Ссылка ведёт на другую таблицу или элемент стиля повреждён.</exception>
    private static T? ReadSlot<T>(
        FwxDocument doc,
        TocEntry table,
        TableItem item,
        long offset,
        string name,
        Func<FwxDocument, TocEntry, int, string, T> read) where T : class
    {
        var p = item.Offset + offset;
        var link = ReferenceHeader.ReadPair(doc.Binary, p);
        if (link is { Table: 0, Index: 0xffff })
        {
            return null;
        }
        if (doc.FindTable(link.Table) is not { } target || target.Name != name)
        {
            throw new FwxFormatException(table.Name, p, $"ссылка оформления символического поля на {name} не разобрана (Id 0x{link.Table:X})");
        }
        return read(doc, target, link.Index, Owner);
    }

    /// <summary>Прочитать рамку из TLV-подблока 0x0000 записи PS_Combo.</summary>
    /// <returns>Параметры рамки.</returns>
    /// <exception cref="FwxFormatException">Запись PS_Combo повреждена или подблок рамки отсутствует.</exception>
    private static BorderStyle ReadComboBorder(FwxDocument doc, TocEntry table, int index, string owner)
    {
        var item = StyleElement.Item(doc, table, index, ComboTlvOffset, owner);
        var b = doc.Binary;
        for (long pos = ComboTlvOffset; pos + 4 <= item.Length;)
        {
            var tag = b.D2(item.Offset + pos);
            var size = b.D2(item.Offset + pos + 2);
            if (size < 4 || pos + size > item.Length)
            {
                throw new FwxFormatException(table.Name, item.Offset + pos,
                    $"запись {item.Index + 1}: подблок PS_Combo (тег 0x{tag:X}, длина 0x{size:X}) выходит за границы");
            }
            if (tag == BorderTlvTag)
            {
                return size - 4 >= BorderStyleReader.PayloadMinLength
                    ? BorderStyleReader.ReadPayload(b, item.Offset + pos + 4)
                    : throw new FwxFormatException(table.Name, item.Offset + pos,
                        $"запись {item.Index + 1}: подблок рамки PS_Combo короче 0x{BorderStyleReader.PayloadMinLength + 4:X} байт");
            }
            pos += size;
        }
        throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: в PS_Combo не найден подблок рамки 0x0000");
    }
}
