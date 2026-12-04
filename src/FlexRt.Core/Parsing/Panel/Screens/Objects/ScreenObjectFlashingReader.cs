using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>
/// Flashing: ссылка на TIMER со словом <see cref="FlashingWord"/>. Для I/O field сверено с TIA на шаге
/// <c>data/real/steps-iofield/50_flashing.fwc</c> (Input/output, Project1, V21) и на Output
/// <c>data/real/iofield-rendering-flashing-20261116/ui/05_output_standard.fwc</c> (TP700 Comfort, TIA V21 Update 1);
/// для кнопок и символических полей — через <see cref="AdapterTable"/>.
/// </summary>
internal static class ScreenObjectFlashingReader
{
    /// <summary>Промежуточная таблица мигания кнопок и символических полей (TP700 Comfort, V21).</summary>
    private const string AdapterTable = "ADAPTCYCLICCHAN";

    /// <summary>Таблица таймеров.</summary>
    private const string Table = "TIMER";

    /// <summary>
    /// Второе слово ссылки на TIMER при Flashing Standard (шаг 50). Другое значение — не мигание: у служебных объектов
    /// <c>HmiScreenItemData</c> VIEW_OUT слово 55, а Flashing в TIA у всех полей A603A0097 — Disabled.
    /// </summary>
    private const int FlashingWord = 105;

    /// <summary>Найти ссылку мигания на TIMER в заголовке I/O field или адаптера ADAPTCYCLICCHAN.</summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="item">Элемент со ссылками.</param>
    /// <param name="body">Смещение конца ссылок от начала элемента.</param>
    /// <param name="links">Ссылки элемента в порядке файла.</param>
    /// <returns><c>true</c> — Flashing Standard, иначе Disabled.</returns>
    public static bool HasStandardTimer(FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links) =>
        FindStandardTimer(doc, item, body, links) is not null;

    /// <summary>Прочитать Standard графического поля, проверив ссылку на элемент TIMER.</summary>
    /// <returns>Standard, Disabled или null с предупреждением при повреждении ссылки.</returns>
    public static bool? ReadDirectTimer(FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links, string owner)
    {
        if (FindStandardTimer(doc, item, body, links) is not { } target)
        {
            return false;
        }
        try
        {
            _ = ElementLink.Item(doc, target.Table, target.Index, owner);
            return true;
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return null;
        }
    }

    /// <summary>Найти прямую ссылку Standard по таблице TIMER и роли ссылки.</summary>
    /// <returns>Таблица и номер элемента или null, если подходящей ссылки нет.</returns>
    private static (TocEntry Table, int Index)? FindStandardTimer(
        FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links)
    {
        if (doc.FindTable(Table) is not { } timer)
        {
            return null;
        }
        for (var index = 0; index < links.Count; index++)
        {
            var link = links[index];
            if (link.Table == timer.Id
                && ReferenceHeader.ReadSecondWord(doc.Binary, item.Offset + body, links.Count - index) == FlashingWord)
            {
                return (timer, link.Index);
            }
        }
        return null;
    }

    /// <summary>Найти Standard по адаптеру ADAPTCYCLICCHAN. Ошибка адаптера не скрывает остальные свойства объекта.</summary>
    /// <returns>Standard, Disabled или null, если ссылка адаптера повреждена.</returns>
    public static bool? ReadViaAdapter(FwxDocument doc, IReadOnlyList<VarReference> links)
    {
        if (doc.FindTable(AdapterTable) is not { } adapters)
        {
            return false;
        }
        try
        {
            foreach (var link in links)
            {
                if (link.Table != adapters.Id)
                {
                    continue;
                }
                var item = ElementLink.Item(doc, adapters, link.Index);
                var (end, references) = ReferenceHeader.Read(doc.Binary, item, adapters.Name);
                if (HasStandardTimer(doc, item, end, references))
                {
                    return true;
                }
            }
            return false;
        }
        catch (FwxFormatException error)
        {
            if (!doc.Warnings.Contains(error.Message))
            {
                doc.Warnings.Add(error.Message);
            }
            return null;
        }
    }
}
