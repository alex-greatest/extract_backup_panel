using System.Numerics;
using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens.Objects.Animations;

/// <summary>Appearance: ADAPTDYNATTRIBU → SYMB с первой ссылкой на VAR, VARLIST (слово не 0x10) или ARRAYELEMENT; сверено на A603A0097 и опытах V21.</summary>
internal static class AppearanceAnimationReader
{
    /// <summary>Таблица динамических атрибутов объекта.</summary>
    public const string DynamicTable = "ADAPTDYNATTRIBU";

    /// <summary>Таблица диапазонов и цветов анимации.</summary>
    private const string SymbTable = "SYMB";

    /// <summary>Размер ссылки в заголовке элемента.</summary>
    private const long LinkSize = 8;

    /// <summary>Код режима Range в SYMB.</summary>
    private const int RangeMode = 1;

    /// <summary>Код режима Single bit в SYMB.</summary>
    private const int SingleBitMode = 4;

    /// <summary>Размер инвертированной маски бита Single bit.</summary>
    private const int SingleBitMaskSize = 4;

    /// <summary>Начало диапазонов после u16 количества и u16 режима.</summary>
    private const int RangesOffset = 0x04;

    /// <summary>Размер диапазона Range: два u32.</summary>
    private const int RangeSize = 0x08;

    /// <summary>Размер заголовка перед цветами; на +0x02 размер записи, остальные байты не интерпретируются.</summary>
    private const int ColorsHeaderSize = 0x04;

    /// <summary>Размер записи цвета: RGBA текста, RGBA фона, флаги мигания.</summary>
    private const int ColorSize = 0x09;

    /// <summary>Бит кода типа у тегов ПЛК, не влияющий на знаковость границ.</summary>
    private const int PlcTagFlag = 0x80;

    /// <summary>Найти Appearance объекта; повреждённая ссылка даёт предупреждение и непрочитанные настройки, объект сохраняется.</summary>
    /// <returns>Настройки; ссылки нет — null, сбой — Ranges null.</returns>
    public static AppearanceAnimation? Read(FwxDocument doc, TocEntry owner, int index, TocEntry? dynamicTable)
    {
        try
        {
            var field = ElementLink.Item(doc, owner, index);
            if (NamedElement.TryBodyOffset(doc.Binary, field) is not { } end)
            {
                return null;
            }
            var links = NamedElement.TryReferences(doc.Binary, field) ?? [];
            return ReadCore(doc, owner, field, end, links, dynamicTable);
        }
        catch (FwxFormatException e)
        {
            doc.Warnings.Add($"{e.Message} (Appearance не прочитана)");
            return new AppearanceAnimation(null, null, null);
        }
    }

    /// <summary>Проследить ссылки Appearance; ошибка цепочки не перехватывается.</summary>
    /// <returns>Анимация; цепочки нет — null.</returns>
    /// <exception cref="FwxFormatException">Ссылка или элемент Appearance не сходится.</exception>
    private static AppearanceAnimation? ReadCore(
        FwxDocument doc, TocEntry owner, TableItem field, long fieldEnd, IReadOnlyList<VarReference> links, TocEntry? dynamicTable)
    {
        for (var i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (dynamicTable is not null && link.Table == dynamicTable.Id)
            {
                if (ReadDynamic(doc, dynamicTable, link.Index) is { } animation)
                {
                    return animation;
                }
                continue;
            }
            var source = field.Offset + fieldEnd - (links.Count - i) * LinkSize;
            // Служебные слова (1, 1) — ссылка поля на ADAPTDYNATTRIBU (шаги 01–05, 25): проверяем наличие целевой таблицы в TOC.
            if (link.Table != 0 && doc.Binary.D2(source + 0x04) == 1 && doc.Binary.D2(source + 0x06) == 1)
            {
                _ = AnimationLinkReader.Table(doc, link, owner.Name, source);
            }
        }
        return null;
    }

    /// <summary>Найти в ссылках ADAPTDYNATTRIBU запись SYMB, принадлежащую Appearance.</summary>
    /// <returns>Анимация либо <c>null</c>, если в элементе нет SYMB с тегом Appearance.</returns>
    /// <exception cref="FwxFormatException">Ссылка или элемент SYMB повреждены.</exception>
    private static AppearanceAnimation? ReadDynamic(FwxDocument doc, TocEntry dynamic, int index)
    {
        var dynamicItem = ElementLink.Item(doc, dynamic, index);
        var (_, targets) = ReferenceHeader.Read(doc.Binary, dynamicItem, dynamic.Name);
        for (var j = 0; j < targets.Count; j++)
        {
            var target = targets[j];
            var table = AnimationLinkReader.Table(doc, target, dynamic.Name, dynamicItem.Offset + 0x08 + j * LinkSize);
            if (table.Name != SymbTable)
            {
                continue;
            }
            var item = ElementLink.Item(doc, table, target.Index);
            var (end, references) = ReferenceHeader.Read(doc.Binary, item, table.Name);
            if (references.Count == 0)
            {
                continue;
            }
            var tagTable = AnimationLinkReader.Table(doc, references[0], table.Name, item.Offset + 0x08);
            if (ReadTag(doc, item, tagTable, references[0]) is { } tag)
            {
                return ReadRecord(doc.Binary, table, item, end, tag);
            }
        }
        return null;
    }

    /// <summary>Прочитать имя и код типа тега Appearance: VAR, VARLIST (кроме состояния пределов 0x10) или ARRAYELEMENT.</summary>
    /// <returns>Имя и код типа; ссылка ведёт на пределы (LIMIT или VARLIST со словом 0x10) либо другую таблицу — null.</returns>
    /// <exception cref="FwxFormatException">Элемент VAR, VARLIST или ARRAYELEMENT повреждён.</exception>
    private static (string? Name, int? TypeCode)? ReadTag(FwxDocument doc, TableItem symbItem, TocEntry tagTable, VarReference link) =>
        tagTable.Name switch
        {
            IoFieldTagReader.VarTable => ReadVarTag(doc, tagTable, link.Index),
            IoFieldTagReader.VarListTable => ReadVarListTag(doc, symbItem, tagTable, link.Index),
            IoFieldTagReader.ArrayElementTable => ReadArrayElementTag(doc, tagTable, link.Index),
            _ => null
        };

    /// <summary>Прочитать имя и код типа мультиплексированного тега VARLIST, отсекая состояние пределов 0x10.</summary>
    /// <returns>Имя и код типа либо <c>null</c>, если ссылка относится к пределам.</returns>
    /// <exception cref="FwxFormatException">Элемент VARLIST выходит за таблицу.</exception>
    private static (string? Name, int? TypeCode)? ReadVarListTag(FwxDocument doc, TableItem symbItem, TocEntry tagTable, int index)
    {
        if (IoFieldLimitFlashReader.IsLimitStateRole(doc.Binary, symbItem))
        {
            return null;
        }
        var item = ElementLink.Item(doc, tagTable, index);
        // Наблюдение (TIA V21, A603A0097 и опыты VARLIST): на +0x00 тела VARLIST лежит u32 код типа тега.
        var body = NamedElement.TryBodyOffset(doc.Binary, item);
        var type = body is { } offset && offset + 4 <= item.Length ? (int?)doc.Binary.D4(item.Offset + offset) : null;
        return (NamedElement.TryName(doc.Binary, item), type);
    }

    /// <summary>Прочитать имя вида <c>Arr[2]</c> и код типа элемента массива ARRAYELEMENT.</summary>
    /// <returns>Имя элемента массива и код типа VAR массива.</returns>
    /// <exception cref="FwxFormatException">Элемент ARRAYELEMENT или его ссылка на VAR повреждены.</exception>
    private static (string? Name, int? TypeCode) ReadArrayElementTag(FwxDocument doc, TocEntry tagTable, int index)
    {
        var item = ElementLink.Item(doc, tagTable, index);
        var parsed = IoFieldTagReader.ReadArrayElement(doc.Binary, item, tagTable.Name)
            ?? throw new FwxFormatException(tagTable.Name, item.Offset, $"запись {item.Index + 1}: элемент массива Appearance не разобран");
        var varTable = AnimationLinkReader.Table(doc, parsed.Target, tagTable.Name, item.Offset + 0x08);
        if (varTable.Name != IoFieldTagReader.VarTable)
        {
            throw new FwxFormatException(tagTable.Name, item.Offset, $"запись {item.Index + 1}: ссылка элемента массива ведёт не на VAR");
        }
        var (baseName, typeCode) = ReadVarTag(doc, varTable, parsed.Target.Index);
        return (baseName is null ? null : $"{baseName}[{parsed.ElementIndex}]", typeCode);
    }

    /// <summary>Проверить элемент VAR и вернуть его имя и код типа.</summary>
    /// <returns>Имя и код типа тега из таблицы VAR.</returns>
    /// <exception cref="FwxFormatException">Элемент VAR выходит за таблицу.</exception>
    private static (string? Name, int? TypeCode) ReadVarTag(FwxDocument doc, TocEntry varTable, int index)
    {
        ElementLink.Item(doc, varTable, index);
        var info = IoFieldTagReader.FindTag(doc, index);
        return (info?.Name, info?.TypeCode);
    }

    /// <summary>Range: N пар u32; Single bit: инвертированная маска бита. Далее обычный вид и N записей цветов.</summary>
    /// <returns>Настройки Appearance.</returns>
    /// <exception cref="FwxFormatException">Неизвестный режим или диапазоны и цвета не помещаются в элемент.</exception>
    private static AppearanceAnimation ReadRecord(FwxBinary b, TocEntry table, TableItem item, long end, (string? Name, int? TypeCode) tag)
    {
        Check(table, item, end, RangesOffset);
        var p = item.Offset + end;
        var count = b.D2(p);
        var mode = b.D2(p + 0x02);
        if (mode is not (RangeMode or SingleBitMode) || (mode == SingleBitMode && count != 2))
        {
            throw new FwxFormatException(table.Name, p, $"Appearance: режим {mode}, число диапазонов {count} не разобраны");
        }
        var rangesBytes = mode == RangeMode ? count * (long)RangeSize : SingleBitMaskSize;
        var header = end + RangesOffset + rangesBytes;
        Check(table, item, header, ColorsHeaderSize + (count + 1L) * ColorSize);
        if (b.D1(item.Offset + header + 0x02) != ColorSize)
        {
            throw new FwxFormatException(table.Name, item.Offset + header, "Appearance: размер записи цвета не равен 9");
        }
        var bit = mode == SingleBitMode ? Bit(table, item, p + RangesOffset, b.D4(p + RangesOffset)) : (int?)null;
        var colors = item.Offset + header + ColorsHeaderSize;
        // У Real и LReal границы целые i32: нативный редактор TP1900 V21, опыты 2026-11-15.
        var tagType = tag.TypeCode & ~HmiTag.ArrayFlag & ~PlcTagFlag;
        if (mode == RangeMode && !IsSignedRangeType(tagType) && !IsUnsignedRangeType(tagType))
        {
            throw new FwxFormatException(table.Name, p, "Appearance: границы Range для этого типа тега не разобраны");
        }
        var rows = Enumerable.Range(0, count)
            .Select(index => ReadRange(b, p + RangesOffset, colors, index, mode == SingleBitMode, tagType)).ToArray();
        return new AppearanceAnimation(tag.Name, bit, rows);
    }

    /// <summary>Прочитать диапазон или состояние бита и соответствующую запись цветов после обычного вида поля.</summary>
    /// <returns>Диапазон Appearance с цветами и кодом мигания.</returns>
    private static AppearanceRange ReadRange(FwxBinary b, long ranges, long colors, int index, bool singleBit, int? tagType)
    {
        var range = ranges + index * RangeSize;
        var color = colors + (index + 1L) * ColorSize;
        return new AppearanceRange(
            singleBit ? index : Bound(b, range, tagType),
            singleBit ? index : Bound(b, range + 0x04, tagType),
            StyleElement.Rgb(b, color),
            StyleElement.Rgb(b, color + 0x04),
            b.D1(color + 0x08));
    }

    /// <summary>Целая знаковая граница у Int, DInt, SInt, Real и LReal; бит 0x80 ПЛК и бит массива не участвуют в коде типа.</summary>
    /// <returns>Граница Range; Real и LReal сверены с нативным редактором TP1900 V21, 2026-11-15.</returns>
    private static long Bound(FwxBinary b, long offset, int? tagType) =>
        IsSignedRangeType(tagType) ? (int)b.D4(offset) : b.D4(offset);

    /// <summary>Типы тегов со знаковыми целыми границами Range: Int (0x02), DInt (0x03), Real (0x04), LReal (0x05), SInt (0x10).</summary>
    /// <returns><c>true</c>, если u32 границы читается как знаковый <c>i32</c>.</returns>
    private static bool IsSignedRangeType(int? tagType) => tagType is 0x02 or 0x03 or 0x04 or 0x05 or 0x10;

    /// <summary>Типы тегов с беззнаковыми границами Range: Bool (0x0b), USInt (0x11), UInt (0x12), UDInt (0x13).</summary>
    /// <returns><c>true</c>, если u32 границы читается без знака.</returns>
    private static bool IsUnsignedRangeType(int? tagType) => tagType is 0x0b or 0x11 or 0x12 or 0x13;

    /// <summary>Единственный нулевой бит инвертированной маски Single bit.</summary>
    /// <returns>Номер бита 0…31.</returns>
    /// <exception cref="FwxFormatException">Маска не задаёт один бит.</exception>
    private static int Bit(TocEntry table, TableItem item, long offset, long mask)
    {
        var bits = ~(uint)mask;
        return BitOperations.IsPow2(bits)
            ? BitOperations.TrailingZeroCount(bits)
            : throw new FwxFormatException(table.Name, offset, $"запись {item.Index + 1}: маска Appearance не задаёт один бит");
    }

    /// <summary>Проверить границы диапазона внутри элемента SYMB.</summary>
    /// <exception cref="FwxFormatException">Диапазон выходит за элемент.</exception>
    private static void Check(TocEntry table, TableItem item, long offset, long length)
    {
        if (offset < 0 || length < 0 || offset + length > item.Length)
        {
            throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: данные Appearance не помещаются в {item.Length} байт");
        }
    }
}
