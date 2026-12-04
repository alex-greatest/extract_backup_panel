using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Pictures;

/// <summary>PICTURE_DISPATC: выбор записи PICTURE по LCID языка панели.</summary>
internal static class PictureDispatchParser
{
    /// <summary>Таблица ссылок на варианты картинки.</summary>
    public const string TableName = "PICTURE_DISPATC";

    /// <summary>u32 число языков за заголовком из двух u32 (1 и 0).</summary>
    private const int CountOffset = 0x08;

    /// <summary>Начало пар LCID и номер элемента PICTURE.</summary>
    private const int EntriesOffset = 0x0c;

    /// <summary>Размер пары u16 LCID и u16 индекс картинки с нуля.</summary>
    private const int EntrySize = 4;

    /// <summary>Добавить варианты каждой записи PICTURE_DISPATC, если таблица есть в файле.</summary>
    /// <exception cref="FwxFormatException">Раскладка элемента таблицы повреждена или язык повторяется среди допустимых ссылок.</exception>
    public static void Parse(FwxDocument doc)
    {
        if (doc.FindTable(TableName) is not { } table)
        {
            return;
        }
        var pictures = doc.FindTable("PICTURE");
        foreach (var item in FwxReader.CheckedItems(doc.Binary, table))
        {
            var variants = ReadRecord(doc, item, pictures);
            doc.PictureVariants.Add(new VarReference(table.Id, item.Index), variants);
        }
    }

    /// <summary>Прочитать пары язык–картинка, пропуская недействительные индексы картинок с предупреждением.</summary>
    /// <returns>Ссылки по LCID с допустимыми индексами в PICTURE.</returns>
    /// <exception cref="FwxFormatException">Неверный заголовок, число вариантов или повторяющийся язык среди допустимых ссылок.</exception>
    private static Dictionary<int, VarReference> ReadRecord(FwxDocument doc, TableItem item, TocEntry? pictures)
    {
        var binary = doc.Binary;
        var start = item.Offset;
        if (item.Length < EntriesOffset || binary.D4(start) != 1 || binary.D4(start + 4) != 0)
        {
            throw new FwxFormatException(TableName, start, "не разобран заголовок вариантов картинки");
        }
        var count = binary.D4(start + CountOffset);
        if (EntriesOffset + count * EntrySize != item.Length)
        {
            throw new FwxFormatException(TableName, start + CountOffset, "число вариантов картинки не совпадает с длиной элемента");
        }
        var variants = new Dictionary<int, VarReference>();
        for (var index = 0; index < count; index++)
        {
            var position = start + EntriesOffset + index * (long)EntrySize;
            var language = binary.D2(position);
            var picture = binary.D2(position + 2);
            if (pictures is null || picture >= pictures.Entries)
            {
                doc.Warnings.Add(new FwxFormatException(TableName, position + 2,
                    $"вариант языка 0x{language:X} ссылается на отсутствующую запись PICTURE").Message);
                continue;
            }
            if (!variants.TryAdd(language, new VarReference(pictures.Id, picture)))
            {
                throw new FwxFormatException(TableName, position, $"повторный язык картинки 0x{language:X}");
            }
        }
        return variants;
    }
}
