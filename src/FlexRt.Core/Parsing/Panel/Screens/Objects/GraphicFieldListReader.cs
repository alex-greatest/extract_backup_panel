using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>SYMB графического поля: тег, диапазоны, запись по умолчанию и списки битов.</summary>
internal static class GraphicFieldListReader
{
    /// <summary>Таблица записей графических списков.</summary>
    private const string Table = "SYMB";

    /// <summary>Прочитать тег и список, сохраняя известные поля при ошибке формата.</summary>
    /// <returns>General с прочитанными свойствами списка.</returns>
    public static GraphicFieldGeneral Read(FwxDocument doc, TableItem source, VarReference link, GraphicFieldGeneral field)
    {
        try
        {
            var table = doc.FindTable(link.Table);
            if (table is not { Name: Table })
            {
                throw new FwxFormatException("VIEW_OCX", source.Offset, "ссылка графического списка ведёт не на SYMB");
            }
            var item = ElementLink.Item(doc, table, link.Index, "графическое поле");
            var (end, links) = ReferenceHeader.Read(doc.Binary, item, Table);
            field = ReadTag(doc, links, field);
            if (SymbolListLayout.ReadSingleBit(doc.Binary, item, end, text: false) is not { } bit)
            {
                return ReadRanges(doc, item, end, field);
            }
            field = field with { BitNumber = bit.Bit };
            var firstPicture = item.Offset + bit.Values;
            return field with
            {
                Entries =
                [
                    new GraphicListEntry(0, 0, TryReadPicture(doc, firstPicture)),
                    new GraphicListEntry(1, 1, TryReadPicture(doc, firstPicture + SymbolListLayout.ValueSize))
                ]
            };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field;
        }
    }

    /// <summary>Прочитать имя тега по прямой ссылке, пропуская остальные служебные ссылки SYMB.</summary>
    /// <returns>General с прочитанным тегом либо без привязки.</returns>
    /// <exception cref="FwxFormatException">Запись тега повреждена.</exception>
    public static GraphicFieldGeneral ReadTag(FwxDocument doc, IReadOnlyList<VarReference> links, GraphicFieldGeneral field)
    {
        foreach (var link in links)
        {
            if (link.Table == 0 || !IoFieldTagReader.IsTagTable(doc.FindTable(link.Table)?.Name))
            {
                continue;
            }
            var (name, _, via) = IoFieldTagReader.ReadSingle(doc, link);
            return field with { Tag = name, TagVia = via };
        }
        return field;
    }

    /// <summary>Прочитать диапазоны или номера битов и картинки, включая вариант по умолчанию.</summary>
    /// <returns>General с записями или прежними значениями для другой раскладки.</returns>
    /// <exception cref="FwxFormatException">Раскладка или ключ списка повреждены.</exception>
    private static GraphicFieldGeneral ReadRanges(FwxDocument doc, TableItem item, long end, GraphicFieldGeneral field)
    {
        var binary = doc.Binary;
        if (SymbolListLayout.Read(binary, item, end, text: false, "графического поля", allowAlternateModes: true) is not { } layout)
        {
            return field;
        }
        var entries = new List<GraphicListEntry>(layout.Count + (layout.DefaultValue.HasValue ? 1 : 0));
        var rangeSize = layout.BitNumbers ? SymbolListLayout.ValueSize : SymbolListLayout.RangeSize;
        for (var index = 0; index < layout.Count; index++)
        {
            var range = item.Offset + layout.Ranges + index * (long)rangeSize;
            var picture = TryReadPicture(doc, item.Offset + layout.Values + index * (long)SymbolListLayout.ValueSize);
            entries.Add(layout.BitNumbers
                ? new GraphicListEntry(SymbolListLayout.ReadBitIndex(binary, range), null, picture)
                : new GraphicListEntry(unchecked((int)binary.D4(range)), unchecked((int)binary.D4(range + 4)), picture));
        }
        if (layout.DefaultValue is { } fallback)
        {
            entries.Add(new GraphicListEntry(null, null, TryReadPicture(doc, item.Offset + fallback)));
        }
        return field with { Entries = entries, ListUsesBitNumbers = layout.BitNumbers };
    }

    /// <summary>Прочитать ссылку на картинку, при ошибке сохранить предупреждение и продолжить чтение списка.</summary>
    /// <returns>Ссылка на картинку или null при повреждённой ссылке.</returns>
    private static VarReference? TryReadPicture(FwxDocument doc, long offset)
    {
        try
        {
            return ButtonDataReader.Picture(doc, offset, Table, "графический список", allowDispatch: true);
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return null;
        }
    }
}
