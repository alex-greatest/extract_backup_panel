using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>
/// Тег поля (Process → Tag) по ссылкам элемента: прямая ссылка на VAR, VARLIST или ARRAYELEMENT (сверено с TIA на
/// шаговых копиях <c>data/real/steps-iofield/</c> и <c>data/real/steps-anim-limits2/</c>) или первая ссылка на
/// ADAPTVALUECHANG, первая ссылка которого ведёт на VAR или элемент VARLIST (сверено с TIA через Openness:
/// <c>IO Field_2</c> A603A0097 → <c>Step_Number</c>).
/// </summary>
internal static class IoFieldTagReader
{
    /// <summary>Таблица тегов.</summary>
    public const string VarTable = "VAR";

    /// <summary>Таблица с именованными элементами-тегами (начало — как у VAR: u16 3, u16 длина имени, имя).</summary>
    public const string VarListTable = "VARLIST";

    /// <summary>Таблица элементов массива: первая ссылка ведёт на VAR массива, за ссылками — u32 индекс элемента.</summary>
    public const string ArrayElementTable = "ARRAYELEMENT";

    /// <summary>Является ли таблица источником тега: VAR, VARLIST или ARRAYELEMENT.</summary>
    /// <returns><c>true</c> для поддерживаемых таблиц тегов.</returns>
    public static bool IsTagTable(string? name) => name is VarTable or VarListTable or ArrayElementTable;

    /// <summary>Найти запись VAR по 0-based номеру элемента (O(1) при непрерывной нумерации с резервным поиском).</summary>
    /// <returns>Найденный тег или <c>null</c>.</returns>
    public static HmiTag? FindTag(FwxDocument doc, int index)
    {
        var number = index + 1;
        return (uint)index < (uint)doc.Tags.Count && doc.Tags[index].Index == number
            ? doc.Tags[index]
            : doc.Tags.FirstOrDefault(t => t.Index == number);
    }

    /// <summary>Разобрать элемент ARRAYELEMENT: ссылка на VAR массива и u32 индекс за заголовком ссылок.</summary>
    /// <returns>Ссылка на массив и индекс элемента; заголовок короче или ссылок нет — <c>null</c>.</returns>
    /// <exception cref="FwxFormatException">Заголовок ссылок элемента не сходится.</exception>
    public static (VarReference Target, long ElementIndex)? ReadArrayElement(FwxBinary b, TableItem item, string tableName)
    {
        var (end, links) = ReferenceHeader.Read(b, item, tableName);
        return links.Count > 0 && end + 4 <= item.Length
            ? (links[0], b.D4(item.Offset + end))
            : null;
    }

    /// <summary>
    /// Тег поля: прямая ссылка на VAR / VARLIST / ARRAYELEMENT, иначе — через ADAPTVALUECHANG первой ссылки. Тип — код
    /// типа записи VAR (<see cref="HmiTag.TypeCode"/>; номер записи у тега — с единицы); у тега из VARLIST типа нет.
    /// </summary>
    /// <param name="doc">Документ панели (теги VAR уже прочитаны).</param>
    /// <param name="links">Ссылки элемента поля (<see cref="NamedElement.TryReferences"/>; не прочитаны — пусто).</param>
    /// <returns>
    /// Имя и тип тега; тег не найден, а ссылки есть — <c>Via</c>: таблица и номер элемента первой ссылки с единицы
    /// (<c>RECVAR 4</c>; таблицы нет в TOC — <c>?</c> вместо имени); ссылок нет — всё <c>null</c>.
    /// </returns>
    /// <exception cref="FwxFormatException">Элемент посредника или тега не сходится.</exception>
    public static (string? Name, int? Type, string? Via) Read(FwxDocument doc, IReadOnlyList<VarReference> links)
    {
        if (links.Count == 0)
        {
            return (null, null, null);
        }
        TocEntry? firstTable = null;
        for (var i = 0; i < links.Count; i++)
        {
            if (links[i].Table == 0)
            {
                continue;
            }
            var table = doc.FindTable(links[i].Table);
            if (i == 0)
            {
                firstTable = table;
            }
            if (table is not null && IsTagTable(table.Name))
            {
                return Resolve(doc, table, links[i].Index, firstTable, links[0].Index);
            }
        }
        return ResolveThrough(doc, firstTable, links[0].Index);
    }

    /// <summary>Прочитать тег по одной ссылке без промежуточного массива.</summary>
    /// <returns>Имя, код типа и <c>Via</c>, как в <see cref="Read(FwxDocument, IReadOnlyList{VarReference})"/>.</returns>
    /// <exception cref="FwxFormatException">Элемент посредника или тега не сходится.</exception>
    public static (string? Name, int? Type, string? Via) ReadSingle(FwxDocument doc, VarReference link)
    {
        var table = doc.FindTable(link.Table);
        return table is not null && IsTagTable(table.Name)
            ? Resolve(doc, table, link.Index, table, link.Index)
            : ResolveThrough(doc, table, link.Index);
    }

    /// <summary>Прочитать тег через посредника ADAPTVALUECHANG или вернуть <c>Via</c> исходной ссылки.</summary>
    /// <returns>Кортеж результата чтения тега.</returns>
    /// <exception cref="FwxFormatException">Элемент посредника или тега не сходится.</exception>
    private static (string? Name, int? Type, string? Via) ResolveThrough(FwxDocument doc, TocEntry? table, int index) =>
        Through(doc, table, index) is { } nested
        && doc.FindTable(nested.Table) is { } nestedTable
        && Tag(doc, nestedTable, nested.Index) is { } found
            ? (found.Name, found.Type, null)
            : (null, null, Via(table, index));

    /// <summary>Вернуть имя и тип тега из прямой таблицы или <c>Via</c> первой ссылки при неудаче.</summary>
    /// <returns>Кортеж результата чтения тега.</returns>
    /// <exception cref="FwxFormatException">Элемент вне таблицы или заголовок ссылок ARRAYELEMENT не сходится.</exception>
    private static (string? Name, int? Type, string? Via) Resolve(
        FwxDocument doc, TocEntry table, int index, TocEntry? firstTable, int firstIndex) =>
        Tag(doc, table, index) is { } found
            ? (found.Name, found.Type, null)
            : (null, null, Via(firstTable, firstIndex));

    /// <summary>Отформатировать ссылку на неразобранную таблицу посредника для поля <c>Via</c>.</summary>
    /// <returns>Имя таблицы и номер элемента с единицы.</returns>
    private static string Via(TocEntry? table, int index) => $"{table?.Name ?? "?"} {index + 1}";

    /// <summary>Первая ссылка элемента ADAPTVALUECHANG, на который ведёт <paramref name="table"/>/<paramref name="index"/>.</summary>
    /// <returns>
    /// Ссылка; таблица не ADAPTVALUECHANG, ссылка за последний элемент или у элемента нет ссылок — <c>null</c> (тег
    /// тогда не найден, остальные свойства поля читаются).
    /// </returns>
    /// <exception cref="FwxFormatException">Элемент посредника вне таблицы или не сходится.</exception>
    private static VarReference? Through(FwxDocument doc, TocEntry? table, int index)
    {
        if (table is not { Name: ValueChangeList.Table } || index >= table.Entries)
        {
            return null;
        }
        var (_, links) = ReferenceHeader.Read(doc.Binary, ElementLink.Item(doc, table, index), table.Name);
        return links.Count > 0 ? links[0] : null;
    }

    /// <summary>Имя и тип тега по ссылке на VAR, VARLIST или ARRAYELEMENT.</summary>
    /// <returns>
    /// Имя и тип (у VARLIST — <c>null</c>); таблица другая, ссылка за последний элемент или имя не читается — <c>null</c>
    /// (тег не найден, остальные свойства поля читаются).
    /// </returns>
    /// <exception cref="FwxFormatException">Элемент вне таблицы или заголовок ссылок ARRAYELEMENT не сходится.</exception>
    private static (string Name, int? Type)? Tag(FwxDocument doc, TocEntry table, int index)
    {
        if (!IsTagTable(table.Name) || index >= table.Entries)
        {
            return null;
        }
        if (table.Name == ArrayElementTable)
        {
            return ArrayElement(doc, table, index);
        }
        if (NamedElement.TryName(doc.Binary, ElementLink.Item(doc, table, index)) is not { Length: > 0 } name)
        {
            return null;
        }
        return (name, table.Name == VarTable ? FindTag(doc, index)?.TypeCode : null);
    }

    /// <summary>Элемент массива ARRAYELEMENT: первая ссылка ведёт на VAR массива, за ссылками лежит u32 индекс.</summary>
    /// <returns>Имя вида <c>Arr[2]</c> и код типа VAR массива; структура не подходит — <c>null</c>.</returns>
    /// <exception cref="FwxFormatException">Элемент ARRAYELEMENT вне таблицы или его заголовок ссылок не сходится.</exception>
    private static (string Name, int? Type)? ArrayElement(FwxDocument doc, TocEntry table, int index)
    {
        var item = ElementLink.Item(doc, table, index);
        if (ReadArrayElement(doc.Binary, item, table.Name) is not { } parsed
            || doc.FindTable(parsed.Target.Table) is not { Name: VarTable } varTable)
        {
            return null;
        }
        return Tag(doc, varTable, parsed.Target.Index) is { } array
            ? ($"{array.Name}[{parsed.ElementIndex}]", array.Type)
            : null;
    }
}
