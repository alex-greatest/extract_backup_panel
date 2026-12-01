using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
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

    /// <summary>u32 размер блока оформления от начала блока.</summary>
    private const int BlockSizeOffset = 0x14;

    /// <summary>Начало блока оформления от конца ссылок объекта.</summary>
    private const int BlockOffset = 0x18;

    /// <summary>Метка конца блока оформления у VIEW_COMBOBOX и VIEW_OUT; за ней ссылка на FONT.</summary>
    private const long FieldStyleMark = 0x9ffffe00;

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

    /// <summary>Число ссылок в конце блока оформления VIEW_OUT (PS_BorderedShap, PS_Text, PS_Fill_Color).</summary>
    private const int OutputLinkCount = 3;

    /// <summary>Начало TLV-подблоков в записи PS_Combo (после 16-байтного заголовка стиля).</summary>
    private const int ComboTlvOffset = 0x10;

    /// <summary>Тег TLV-подблока рамки внутри PS_Combo (раскладка совпадает с PS_BorderedShap +0x14).</summary>
    private const int BorderTlvTag = 0x0000;

    /// <summary>Прочитать оформление VIEW_COMBOBOX (Input / Input-output): рамка — в подблоке 0x0000 PS_Combo.</summary>
    /// <returns>Оформление; при повреждении блока оформления — null с предупреждением.</returns>
    public static SymbolicFieldAppearance? ReadCombo(FwxDocument doc, TocEntry table, TableItem item, long body) =>
        ReadField(doc, table, item, body, isCombo: true);

    /// <summary>Прочитать оформление VIEW_OUT (Output): три ссылки в конце блока и FONT за меткой 0x9ffffe00.</summary>
    /// <returns>Оформление; при повреждении блока оформления — null с предупреждением.</returns>
    public static SymbolicFieldAppearance? ReadOutput(FwxDocument doc, TocEntry table, TableItem item, long body) =>
        ReadField(doc, table, item, body, isCombo: false);

    /// <summary>Прочитать оформление VIEW_STATEBUTTO (TwoState): ссылки Normal из блока 0x3d и FONT за меткой 0x1ffffe00.</summary>
    /// <returns>Оформление; неподтверждённая форма блока — null.</returns>
    public static SymbolicFieldAppearance? ReadState(FwxDocument doc, TocEntry table, TableItem item, long body)
    {
        var b = doc.Binary;
        if (body + BlockOffset + StateBlockSize > item.Length
            || b.D4(item.Offset + body + BlockSizeOffset) != StateBlockSize
            || b.D4(item.Offset + body + BlockOffset) != StateStreamVersion)
        {
            return null;
        }
        var normal = body + StateNormalOffset;
        return new SymbolicFieldAppearance(
            ReadPart(doc, () => ReadSlot(doc, table, item, normal, BorderStyleReader.Table, BorderStyleReader.Read), null),
            ReadPart(doc, () => ReadSlot(doc, table, item, normal + 4, TextStyleReader.Table, TextStyleReader.Read), null),
            ReadPart(doc, () => ReadSlot(doc, table, item, normal + 8, FillStyleReader.Table, FillStyleReader.ReadWithTransparency), null),
            ReadPart(doc, () => ReadFonts(doc, table, item, body + BlockOffset + StateBlockSize, StateStyleMark), []));
    }

    /// <summary>Прочитать оформление VIEW_COMBOBOX или VIEW_OUT по ссылкам в конце блока и FONT за меткой 0x9ffffe00.</summary>
    /// <returns>Оформление; при повреждении блока оформления — null с предупреждением.</returns>
    private static SymbolicFieldAppearance? ReadField(FwxDocument doc, TocEntry table, TableItem item, long body, bool isCombo)
    {
        var linkCount = isCombo ? ComboLinkCount : OutputLinkCount;
        if (TryStyleEnd(doc, table, item, body, linkCount * 4) is not { } stylesEnd)
        {
            return null;
        }
        var links = ReadLinks(doc.Binary, item, stylesEnd - linkCount * 4, linkCount);
        var borderTable = isCombo ? ComboStyleTable : BorderStyleReader.Table;
        Func<FwxDocument, TocEntry, int, string, BorderStyle> readBorder = isCombo ? ReadComboBorder : BorderStyleReader.Read;
        return new SymbolicFieldAppearance(
            ReadPart(doc, () => ReadRequired(doc, table, item, links, borderTable, readBorder), null),
            ReadPart(doc, () => ReadRequired(doc, table, item, links, TextStyleReader.Table, TextStyleReader.Read), null),
            ReadPart(doc, () => ReadRequired(doc, table, item, links, FillStyleReader.Table, FillStyleReader.ReadWithTransparency), null),
            ReadPart(doc, () => ReadFonts(doc, table, item, stylesEnd, FieldStyleMark), []));
    }

    /// <summary>Проверить размер и границы блока оформления и вернуть его конец от начала записи.</summary>
    /// <returns>Смещение конца блока от начала записи; ошибка формата — null с предупреждением.</returns>
    private static long? TryStyleEnd(FwxDocument doc, TocEntry table, TableItem item, long body, int minSize)
    {
        var p = item.Offset + body;
        if (body + BlockOffset > item.Length)
        {
            AddWarning(doc, new FwxFormatException(table.Name, p + BlockSizeOffset,
                "блок оформления выходит за границы записи символического поля").Message);
            return null;
        }
        var size = doc.Binary.D4(p + BlockSizeOffset);
        var end = body + BlockOffset + size;
        if (size >= minSize && end <= item.Length)
        {
            return end;
        }
        var reason = size < minSize
            ? "блок оформления символического поля короче минимального размера"
            : "блок оформления выходит за границы записи символического поля";
        AddWarning(doc, new FwxFormatException(table.Name, p + BlockSizeOffset, reason).Message);
        return null;
    }

    /// <summary>Прочитать подряд <paramref name="count"/> ссылок на стили (u16 Id таблицы, u16 номер элемента).</summary>
    /// <returns>Ссылки в порядке файла.</returns>
    private static VarReference[] ReadLinks(FwxBinary b, TableItem item, long start, int count)
    {
        var links = new VarReference[count];
        for (var i = 0; i < count; i++)
        {
            var p = item.Offset + start + i * 4L;
            links[i] = new VarReference(b.D2(p), b.D2(p + 2));
        }
        return links;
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
        Func<FwxDocument, TocEntry, int, string, T> read)
    {
        foreach (var link in links)
        {
            if (doc.FindTable(link.Table) is { } target && target.Name == name)
            {
                return read(doc, target, link.Index, Owner);
            }
        }
        throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: у символического поля нет ссылки на {name}");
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
        var link = new VarReference(doc.Binary.D2(p), doc.Binary.D2(p + 2));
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

    /// <summary>Прочитать шрифты по ссылке FONT (u16 индекс, u16 Id таблицы) сразу за выровненной меткой блока.</summary>
    /// <returns>Шрифты по языкам Runtime.</returns>
    /// <exception cref="FwxFormatException">Метка, ссылка или запись FONT повреждены.</exception>
    private static IReadOnlyList<LanguageFont> ReadFonts(FwxDocument doc, TocEntry table, TableItem item, long stylesEnd, long expectedMark)
    {
        var mark = (stylesEnd + 3) / 4 * 4;
        if (mark + 8 > item.Length)
        {
            throw new FwxFormatException(table.Name, item.Offset + mark, "ссылка на FONT выходит за границы записи символического поля");
        }
        var b = doc.Binary;
        var markOffset = item.Offset + mark;
        var found = b.D4(markOffset);
        if (found != expectedMark)
        {
            throw new FwxFormatException(table.Name, markOffset,
                $"метка стилей символического поля 0x{found:X} не совпала с 0x{expectedMark:X}");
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
            ? FontReader.Read(doc, fontTable, index, Owner)
            : throw new FwxFormatException(table.Name, p, $"ссылка за стилями символического поля ведёт не на {FontReader.Table}");
    }

    /// <summary>Прочитать один компонент оформления, записывая ошибку формата в предупреждения без потери остальных.</summary>
    /// <returns>Прочитанный компонент или <paramref name="missing"/> при ошибке формата.</returns>
    private static T ReadPart<T>(FwxDocument doc, Func<T> read, T missing)
    {
        try
        {
            return read();
        }
        catch (FwxFormatException error)
        {
            AddWarning(doc, error.Message);
            return missing;
        }
    }

    /// <summary>Добавить уникальное предупреждение в документ (одна повреждённая запись стиля может разделяться полями).</summary>
    private static void AddWarning(FwxDocument doc, string message)
    {
        if (!doc.Warnings.Contains(message))
        {
            doc.Warnings.Add(message);
        }
    }
}
