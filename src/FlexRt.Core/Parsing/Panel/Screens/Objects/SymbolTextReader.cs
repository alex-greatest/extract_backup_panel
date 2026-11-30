using System.Numerics;
using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Подписи и записи текстового списка символического поля из STRINGSTORE и шаблонов TEXTCOMPOSER.</summary>
internal static class SymbolTextReader
{
    /// <summary>Таблица шаблонов динамического текста.</summary>
    private const string ComposerTable = "TEXTCOMPOSER";

    /// <summary>u32 индекс STRINGSTORE после заголовка без ссылок (сверено с экспортом A603A0097).</summary>
    private const int TemplateOffset = 0x08;

    /// <summary>Число подстановок в шаблоне (подтверждена одна, таблица SYMB).</summary>
    private const int PartCountOffset = 0x0c;

    /// <summary>Идентификатор таблицы записи подстановки.</summary>
    private const int PartTableOffset = 0x10;

    /// <summary>Длина записи с одной подстановкой SYMB.</summary>
    private const int SinglePartSize = 0x1c;

    /// <summary>Прочитать и проверить индекс STRINGSTORE.</summary>
    /// <returns>Номер строки или null при нулевом индексе.</returns>
    /// <exception cref="FwxFormatException">Индекс строки недействителен.</exception>
    public static int? ReadIndex(FwxDocument doc, long offset, string section = "SYMB")
    {
        var index = doc.Binary.D4(offset);
        if (index != 0 && (index > int.MaxValue || doc.Strings.All(s => s.Idx != index)))
        {
            throw new FwxFormatException(section, offset, $"строка символического поля {index} отсутствует в STRINGSTORE");
        }
        return index == 0 ? null : (int)index;
    }

    /// <summary>Прочитать диапазоны или номера битов и индексы строк подтверждённой раскладки SYMB.</summary>
    /// <returns>Записи списка и признак номеров битов; неизвестная раскладка — null.</returns>
    /// <exception cref="FwxFormatException">Диапазоны выходят за элемент, маска бита или индекс строки недействителен.</exception>
    public static (IReadOnlyList<SymbolTextEntry> Entries, bool BitNumbers)? ReadEntries(
        FwxDocument doc, TableItem item, long end)
    {
        var b = doc.Binary;
        if (SymbolListLayout.Read(b, item, end, text: true, "символического поля", allowAlternateModes: true) is not { } layout)
        {
            return null;
        }
        var entries = new List<SymbolTextEntry>(layout.Count);
        var rangeSize = layout.BitNumbers ? SymbolListLayout.ValueSize : SymbolListLayout.RangeSize;
        for (var i = 0; i < layout.Count; i++)
        {
            var range = item.Offset + layout.Ranges + i * (long)rangeSize;
            var value = item.Offset + layout.Values + i * (long)SymbolListLayout.ValueSize;
            var composed = layout.ComposerBits is { } bits && IsComposed(b, item.Offset + bits, i);
            var text = composed ? ReadTemplate(doc, value) : ReadIndex(doc, value);
            entries.Add(layout.BitNumbers
                ? new SymbolTextEntry(ReadBitIndex(b, range), null, text)
                : new SymbolTextEntry(unchecked((int)b.D4(range)), unchecked((int)b.D4(range + 4)), text, composed));
        }
        if (layout.DefaultValue is { } fallback)
        {
            entries.Add(new SymbolTextEntry(null, null, ReadIndex(doc, item.Offset + fallback)));
        }
        return (entries, layout.BitNumbers);
    }

    /// <summary>Прочитать ссылку на шаблон TEXTCOMPOSER с одной подстановкой списка.</summary>
    /// <returns>Индекс строки шаблона; другая раскладка — null.</returns>
    /// <exception cref="FwxFormatException">Цель ссылки отсутствует или недействительна.</exception>
    private static int? ReadTemplate(FwxDocument doc, long offset)
    {
        var b = doc.Binary;
        var index = b.D4(offset);
        if (doc.FindTable(ComposerTable) is not { } table || index >= table.Entries)
        {
            throw new FwxFormatException("SYMB", offset, $"запись TEXTCOMPOSER {index + 1} не найдена");
        }
        var (_, p, length) = ElementLink.Item(doc, table, (int)index, "символическое поле");
        return length == SinglePartSize && b.D4(p) == 1 && b.D4(p + 4) == 0
            && b.D4(p + PartCountOffset) == 1 && doc.FindTable(b.D2(p + PartTableOffset))?.Name == "SYMB"
            ? ReadIndex(doc, p + TemplateOffset, ComposerTable)
            : null;
    }

    /// <summary>Прочитать номер бита из маски с одним установленным битом.</summary>
    /// <returns>Номер бита.</returns>
    /// <exception cref="FwxFormatException">Маска содержит ноль или несколько битов.</exception>
    private static int ReadBitIndex(FwxBinary b, long offset)
    {
        var mask = (uint)b.D4(offset);
        return BitOperations.IsPow2(mask)
            ? BitOperations.TrailingZeroCount(mask)
            : throw new FwxFormatException("SYMB", offset, $"маска номера бита 0x{mask:X} не разобрана");
    }

    /// <summary>Проверить бит записи в маске индексов TEXTCOMPOSER.</summary>
    /// <returns>Установленный бит означает динамический текст.</returns>
    private static bool IsComposed(FwxBinary b, long offset, int index)
    {
        var word = index / SymbolListLayout.ComposerBitsPerWord;
        var bit = index % SymbolListLayout.ComposerBitsPerWord;
        return (b.D4(offset + word * (long)SymbolListLayout.ValueSize) & (1L << bit)) != 0;
    }
}
