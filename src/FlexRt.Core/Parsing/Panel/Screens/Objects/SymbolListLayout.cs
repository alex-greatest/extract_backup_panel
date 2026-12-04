using System.Numerics;
using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Начало диапазонов SYMB и следующий за ними массив индексов строк или ссылок на картинки.</summary>
internal static class SymbolListLayout
{
    /// <summary>Обычные диапазоны.</summary>
    private const int RangeMode = 1;

    /// <summary>Диапазоны с маской индексов TEXTCOMPOSER за индексами подписей (сверено с XML A603A0097).</summary>
    private const int ExtendedRangeMode = 0x4001;

    /// <summary>Диапазоны с индексом подписи по умолчанию перед обычными индексами (шаг 17).</summary>
    private const int DefaultRangeMode = 0x8001;

    /// <summary>Список номеров битов: по одному u32 с маской бита перед каждой подписью (шаг 19).</summary>
    private const int BitNumberMode = 2;

    /// <summary>Список состояний одного бита (0 и 1).</summary>
    private const int SingleBitMode = 4;

    /// <summary>Заголовок индексов строк.</summary>
    private const long TextHeader = 0x00040100;

    /// <summary>Заголовок ссылок картинок.</summary>
    private const long PictureHeader = 0x00040200;

    /// <summary>Два u32 на диапазон.</summary>
    public const int RangeSize = 8;

    /// <summary>Размер индекса строки или ссылки на картинку.</summary>
    public const int ValueSize = 4;

    /// <summary>Число записей на одно слово маски TEXTCOMPOSER.</summary>
    public const int ComposerBitsPerWord = 32;

    /// <summary>Найти номер бита и массив подписей списка Bit (0, 1) в SYMB.</summary>
    /// <returns>Номер бита и смещение первой подписи либо null.</returns>
    /// <exception cref="FwxFormatException">Маска или подписи выходят за элемент.</exception>
    public static (int Bit, long Values)? ReadSingleBit(FwxBinary binary, TableItem item, long end, bool text = true)
    {
        var source = text ? "символического поля" : "графического поля";
        Check(item, end, 4, source);
        var start = item.Offset + end;
        if (binary.D2(start) != 2 || binary.D2(start + 2) != SingleBitMode)
        {
            return null;
        }
        var values = end + (text ? 0x10 : 0x0c);
        Check(item, end + 4, values - end - 4 + 2 * ValueSize, source);
        // В маске обнулён выбранный бит; у картинок за заголовком сразу идут ссылки.
        var bit = ~(uint)binary.D4(start + 4);
        if (!BitOperations.IsPow2(bit) || binary.D4(start + 8) != (text ? TextHeader : PictureHeader)
            || (text && binary.D4(start + 0x0c) != 0) || item.Length != values + 2 * ValueSize)
        {
            return null;
        }
        return (BitOperations.TrailingZeroCount(bit), values);
    }

    /// <summary>Найти массивы диапазонов и подписей в подтверждённой раскладке SYMB.</summary>
    /// <returns>Количество и смещения внутри элемента, неизвестная раскладка — null.</returns>
    /// <exception cref="FwxFormatException">Поля раскладки выходят за элемент.</exception>
    public static (int Count, long Ranges, long Values, long? DefaultValue, bool BitNumbers, long? ComposerBits)? Read(
        FwxBinary binary, TableItem item, long end, bool text, string source, bool allowAlternateModes = false)
    {
        Check(item, end, 4, source);
        var count = binary.D2(item.Offset + end);
        var mode = binary.D2(item.Offset + end + 2);
        var alternate = mode is DefaultRangeMode or BitNumberMode || (text && mode == ExtendedRangeMode);
        if (mode != RangeMode && (!allowAlternateModes || !alternate))
        {
            return null;
        }
        var ranges = end + 4;
        var bitNumbers = mode == BitNumberMode;
        var header = ranges + count * (long)(bitNumbers ? ValueSize : RangeSize);
        Check(item, header, 4, source);
        if (binary.D4(item.Offset + header) != (text ? TextHeader : PictureHeader))
        {
            return null;
        }
        // Перед индексами строк за TextHeader стоит нулевой u32; у картинок ссылки идут сразу за PictureHeader.
        var firstValue = header + (text ? 8 : 4);
        long? defaultValue = mode == DefaultRangeMode ? firstValue : null;
        var values = defaultValue.HasValue ? firstValue + ValueSize : firstValue;
        var size = count * (long)ValueSize;
        var bitBytes = mode == ExtendedRangeMode ? (count + ComposerBitsPerWord - 1) / ComposerBitsPerWord * ValueSize : 0;
        Check(item, values, size + bitBytes, source);
        if (values + size + bitBytes != item.Length || (text && binary.D4(item.Offset + header + 4) != 0))
        {
            return null;
        }
        return (count, ranges, values, defaultValue, bitNumbers, bitBytes == 0 ? null : values + size);
    }

    /// <summary>Прочитать номер бита из маски с одним установленным битом.</summary>
    /// <returns>Номер бита.</returns>
    /// <exception cref="FwxFormatException">Маска содержит ноль или несколько битов.</exception>
    public static int ReadBitIndex(FwxBinary binary, long offset)
    {
        var mask = (uint)binary.D4(offset);
        return BitOperations.IsPow2(mask)
            ? BitOperations.TrailingZeroCount(mask)
            : throw new FwxFormatException("SYMB", offset, $"маска номера бита 0x{mask:X} не разобрана");
    }

    /// <summary>Проверить, что все байты поля находятся внутри записи SYMB.</summary>
    /// <exception cref="FwxFormatException">Поля раскладки выходят за элемент.</exception>
    private static void Check(TableItem item, long offset, long length, string source)
    {
        if (offset < 0 || length < 0 || offset > item.Length || length > item.Length - offset)
        {
            throw new FwxFormatException("SYMB", item.Offset + offset, $"запись {item.Index + 1}: свойства {source} выходят за границы элемента");
        }
    }
}
