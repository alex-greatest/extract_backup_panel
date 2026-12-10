using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens.Objects.Fields;

/// <summary>
/// Общее чтение блока оформления полей экрана: ссылки стилей (<c>PS_BorderedShap</c>, <c>PS_Text</c>,
/// <c>PS_Fill_Color</c>, <c>PS_Combo</c>) в конце блока и <c>FONT</c> за выровненной меткой. Разделяется парсерами
/// I/O field, Symbolic I/O field и Date/time field.
/// </summary>
internal static class FieldStyleBlockReader
{
    /// <summary>u32 размер блока оформления от начала блока.</summary>
    public const int BlockSizeOffset = 0x14;

    /// <summary>Начало блока оформления от конца ссылок объекта.</summary>
    public const int BlockOffset = 0x18;

    /// <summary>Метка конца блока оформления у VIEW_IN, VIEW_OUT и VIEW_COMBOBOX; за ней ссылка на FONT.</summary>
    public const long FieldStyleMark = 0x9ffffe00;

    /// <summary>Число ссылок на стили в стандартном блоке VIEW_IN / VIEW_OUT (PS_BorderedShap, PS_Text, PS_Fill_Color).</summary>
    public const int StandardLinkCount = 3;

    /// <summary>
    /// Прочитать стандартный трёхссылочный блок оформления (<c>PS_BorderedShap</c>, <c>PS_Text</c>,
    /// <c>PS_Fill_Color</c> с прозрачностью и <c>FONT</c> за меткой <see cref="FieldStyleMark"/>).
    /// </summary>
    /// <returns>Оформление; при повреждении границ блока — null с предупреждением.</returns>
    public static FieldAppearance? ReadThreeLinkBlock(
        FwxDocument doc, TocEntry table, TableItem item, long body, string owner) =>
        ReadStyleBlock(doc, table, item, body, StandardLinkCount, BorderStyleReader.Table, BorderStyleReader.Read, owner);

    /// <summary>
    /// Прочитать блок оформления с <paramref name="linkCount"/> ссылками (рамка из <paramref name="borderTable"/>,
    /// <c>PS_Text</c>, <c>PS_Fill_Color</c> с прозрачностью и <c>FONT</c> за меткой <see cref="FieldStyleMark"/>),
    /// изолируя сбой каждого компонента.
    /// </summary>
    /// <returns>Оформление; при повреждении границ блока — null с предупреждением.</returns>
    public static FieldAppearance? ReadStyleBlock(
        FwxDocument doc,
        TocEntry table,
        TableItem item,
        long body,
        int linkCount,
        string borderTable,
        Func<FwxDocument, TocEntry, int, string, BorderStyle> readBorder,
        string owner)
    {
        var stylesEnd = ButtonDataReader.ReadValue<long?>(doc, () => StyleEnd(doc.Binary, table, item, body, linkCount * 4, owner), null);
        if (stylesEnd is not { } end)
        {
            return null;
        }
        var links = ReadLinks(doc.Binary, item, end - linkCount * 4, linkCount);
        return new FieldAppearance(
            ButtonDataReader.ReadValue(doc, () => ReadRequired(doc, table, item, links, borderTable, owner, readBorder), null),
            ButtonDataReader.ReadValue(doc, () => ReadRequired(doc, table, item, links, TextStyleReader.Table, owner, TextStyleReader.Read), null),
            ButtonDataReader.ReadValue(doc, () => ReadRequired(doc, table, item, links, FillStyleReader.Table, owner, FillStyleReader.ReadWithTransparency), null),
            ButtonDataReader.ReadValue(doc, () => ReadFonts(doc, table, item, end, FieldStyleMark, owner), []));
    }

    /// <summary>Прочитать подряд <paramref name="count"/> ссылок на стили (u16 Id таблицы, u16 номер элемента).</summary>
    /// <returns>Ссылки в порядке файла.</returns>
    public static VarReference[] ReadLinks(FwxBinary b, TableItem item, long start, int count)
    {
        var links = new VarReference[count];
        for (var i = 0; i < count; i++)
        {
            links[i] = ReferenceHeader.ReadPair(b, item.Offset + start + i * 4L);
        }
        return links;
    }

    /// <summary>Найти среди ссылок блока первую ссылку на таблицу TOC с именем <paramref name="name"/> (по Id из ссылки).</summary>
    /// <returns>Целевая таблица и индекс элемента либо <c>null</c>, если ссылка не найдена.</returns>
    public static (TocEntry Table, int Index)? FindTableLink(
        FwxDocument doc, IReadOnlyList<VarReference> links, string name)
    {
        foreach (var link in links)
        {
            if (doc.FindTable(link.Table) is { } target && target.Name == name)
            {
                return (target, link.Index);
            }
        }
        return null;
    }

    /// <summary>Прочитать шрифты по ссылке FONT (u16 индекс, u16 Id таблицы) сразу за выровненной меткой блока.</summary>
    /// <returns>Шрифты по языкам Runtime.</returns>
    /// <exception cref="FwxFormatException">Метка, ссылка или запись FONT повреждены.</exception>
    public static IReadOnlyList<LanguageFont> ReadFonts(
        FwxDocument doc, TocEntry table, TableItem item, long stylesEnd, long expectedMark, string owner)
    {
        var mark = (stylesEnd + 3) / 4 * 4;
        if (mark + 8 > item.Length)
        {
            throw new FwxFormatException(table.Name, item.Offset + mark, $"ссылка на FONT ({owner}) выходит за границы записи");
        }
        var b = doc.Binary;
        var markOffset = item.Offset + mark;
        var found = b.D4(markOffset);
        if (found != expectedMark)
        {
            throw new FwxFormatException(table.Name, markOffset,
                $"метка стилей ({owner}) 0x{found:X} не совпала с 0x{expectedMark:X}");
        }
        var p = markOffset + 4;
        var index = b.D2(p);
        var tableId = b.D2(p + 2);
        if (tableId == 0 && index == 0xffff)
        {
            return [];
        }
        var fontTable = doc.FindTable(tableId);
        return fontTable?.Name == FontReader.Table
            ? FontReader.Read(doc, fontTable, index, owner)
            : throw new FwxFormatException(table.Name, p, $"ссылка за стилями ({owner}) ведёт не на {FontReader.Table}");
    }

    /// <summary>Проверить размер и границы блока оформления и вернуть его конец от начала записи.</summary>
    /// <returns>Смещение конца блока от начала записи.</returns>
    /// <exception cref="FwxFormatException">Блок короче минимального размера или выходит за границы записи.</exception>
    private static long StyleEnd(FwxBinary binary, TocEntry table, TableItem item, long body, int minSize, string owner)
    {
        var p = item.Offset + body;
        if (body + BlockOffset > item.Length)
        {
            throw new FwxFormatException(table.Name, item.Offset,
                $"блок оформления ({owner}) выходит за границы записи");
        }
        var size = binary.D4(p + BlockSizeOffset);
        var end = body + BlockOffset + size;
        if (size >= minSize && end <= item.Length)
        {
            return end;
        }
        var reason = size < minSize
            ? $"блок оформления ({owner}) короче минимального размера"
            : $"блок оформления ({owner}) выходит за границы записи";
        throw new FwxFormatException(table.Name, p + BlockSizeOffset, reason);
    }

    /// <summary>Найти среди ссылок блока запись таблицы <paramref name="name"/> и прочитать её.</summary>
    /// <returns>Прочитанный стиль.</returns>
    /// <exception cref="FwxFormatException">Ссылка на таблицу отсутствует или элемент стиля повреждён.</exception>
    private static T ReadRequired<T>(
        FwxDocument doc,
        TocEntry table,
        TableItem item,
        IReadOnlyList<VarReference> links,
        string name,
        string owner,
        Func<FwxDocument, TocEntry, int, string, T> read) =>
        FindTableLink(doc, links, name) is { } match
            ? read(doc, match.Table, match.Index, owner)
            : throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: нет ссылки на {name} ({owner})");
}
