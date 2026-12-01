using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens.Objects.Fields;

/// <summary>
/// Цвета Limits у I/O field и Symbolic I/O field: список <see cref="ValueChangeList"/> вида 3 в элементе
/// ADAPTVALUECHANG (прямая ссылка у I/O field и TwoState, либо через промежуточный ADAPTPROPERTY у
/// Input/output, Input и Output символического поля). Сверено с TIA на шаговых копиях
/// <c>data/real/steps-iofield/</c> 66–67, <c>data/real/steps-symbolic-props/</c> (Project1, V21, Range у тега DInt)
/// и на A603A0097 (9 полей). Без Range у тега ссылки нет.
/// </summary>
internal static class IoFieldLimitReader
{
    /// <summary>Промежуточный адаптер цветов Limits у Symbolic I/O field (VIEW_COMBOBOX и VIEW_OUT, TP700 Comfort, V21).</summary>
    private const string PropertyAdapterTable = "ADAPTPROPERTY";

    /// <summary>Вид списка с цветами (наблюдение: у всех полей со ссылкой на ADAPTVALUECHANG).</summary>
    private const long ColorsKind = 3;

    /// <summary>Размер пары: u32 ключ, R, G, B, 0.</summary>
    private const int PairSize = 8;

    /// <summary>Смещение цвета R, G, B в паре: за u32 ключом.</summary>
    private const int ColorOffset = 4;

    /// <summary>Ключ цвета выше верхнего предела. Ключ 0 — цвет фона поля (шаг 67), не читается.</summary>
    private const long AboveUpperKey = 4;

    /// <summary>Ключ цвета ниже нижнего предела.</summary>
    private const long BelowLowerKey = 5;

    /// <summary>
    /// Цвета Limits по первой прямой ссылке элемента поля на ADAPTVALUECHANG (у поля с тегом через VARLIST это та же
    /// ссылка, по которой <see cref="IoFieldTagReader"/> ищет тег).
    /// </summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="links">Ссылки элемента поля.</param>
    /// <param name="who">Чьё поле — для сообщения.</param>
    /// <returns>
    /// Цвета; ссылки на ADAPTVALUECHANG нет или список другого вида (не цвета) — <c>null</c>. Ключа нет — цвет <c>null</c>.
    /// </returns>
    /// <exception cref="FwxFormatException">Ссылка за последний элемент, элемент вне таблицы или пары не помещаются.</exception>
    public static LimitColors? Read(FwxDocument doc, IReadOnlyList<VarReference> links, string who) =>
        doc.FindTable(ValueChangeList.Table) is { } table ? Read(doc, table, links, who) : null;

    /// <summary>
    /// Цвета Limits по прямой ссылке на ADAPTVALUECHANG (TwoState) либо через промежуточную ссылку на ADAPTPROPERTY
    /// (Input/output, Input и Output у Symbolic I/O field).
    /// </summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="links">Ссылки элемента объекта.</param>
    /// <param name="who">Описание объекта для предупреждений.</param>
    /// <returns>Цвета; подходящей ссылки нет — <c>null</c>.</returns>
    /// <exception cref="FwxFormatException">Ссылка за последний элемент, элемент вне таблицы или пары не помещаются.</exception>
    public static LimitColors? ReadIncludingProperty(FwxDocument doc, IReadOnlyList<VarReference> links, string who)
    {
        if (doc.FindTable(ValueChangeList.Table) is not { } table)
        {
            return null;
        }
        if (Read(doc, table, links, who) is { } direct)
        {
            return direct;
        }
        if (doc.FindTable(PropertyAdapterTable) is not { } adapter)
        {
            return null;
        }
        foreach (var link in links)
        {
            if (link.Table != adapter.Id)
            {
                continue;
            }
            var element = ElementLink.Item(doc, adapter, link.Index, who);
            var (_, adapterLinks) = ReferenceHeader.Read(doc.Binary, element, adapter.Name);
            if (Read(doc, table, adapterLinks, who) is { } colors)
            {
                return colors;
            }
        }
        return null;
    }

    /// <summary>Прочитать цвета по первой ссылке на уже найденную таблицу ADAPTVALUECHANG.</summary>
    /// <returns>Цвета; ссылки нет или вид списка не цвета — <c>null</c>.</returns>
    /// <exception cref="FwxFormatException">Ссылка за последний элемент, элемент вне таблицы или пары не помещаются.</exception>
    private static LimitColors? Read(FwxDocument doc, TocEntry table, IReadOnlyList<VarReference> links, string who)
    {
        foreach (var link in links)
        {
            if (link.Table != table.Id)
            {
                continue;
            }
            var element = ElementLink.Item(doc, table, link.Index, who);
            var b = doc.Binary;
            var (end, _) = ReferenceHeader.Read(b, element, table.Name);
            // список другого вида — не цвета, его пары другого размера и не проверяются
            if (ValueChangeList.TryKind(b, element, end) is { } kind && kind != ColorsKind)
            {
                return null;
            }
            var (pairs, count, _) = ValueChangeList.Read(b, element, end, PairSize, table.Name);
            var offsets = Enumerable.Range(0, count).Select(i => pairs + i * PairSize).ToList();
            return new LimitColors(Color(b, offsets, AboveUpperKey), Color(b, offsets, BelowLowerKey));
        }
        return null;
    }

    /// <summary>Цвет пары с ключом <paramref name="key"/>: u32 ключ, за ним R, G, B.</summary>
    /// <returns>Цвет <c>0xRRGGBB</c>; пары с таким ключом нет — <c>null</c>.</returns>
    private static int? Color(FwxBinary b, IEnumerable<long> pairs, long key) =>
        pairs.Where(q => b.D4(q) == key).Select(q => (int?)StyleElement.Rgb(b, q + ColorOffset)).FirstOrDefault();
}
