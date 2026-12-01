using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Parsing.Panel.Screens.Objects.Fields;

/// <summary>
/// Совместное чтение цветов Limits и флажка Flash on limit violation у I/O field и Symbolic I/O field:
/// сначала проверяется цепочка мигания по пределам (<see cref="IoFieldLimitFlashReader"/>), при её отсутствии —
/// цвета из ADAPTVALUECHANG (<see cref="IoFieldLimitReader"/>, для Symbolic I/O field также через ADAPTPROPERTY).
/// </summary>
internal static class FieldLimitsReader
{
    /// <summary>
    /// Прочитать цвета Limits и состояние Flash on limit violation. Сбой элемента ADAPTDYNATTRIBU, SYMB, ADAPTPROPERTY
    /// или ADAPTVALUECHANG добавляет предупреждение в <see cref="FwxDocument.Warnings"/>, не отменяя чтение объекта.
    /// </summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="links">Ссылки элемента объекта.</param>
    /// <param name="who">Описание объекта для предупреждений.</param>
    /// <param name="includePropertyAdapter">Искать ли ADAPTVALUECHANG также через промежуточный ADAPTPROPERTY.</param>
    /// <returns>Цвета (нет в файле — <c>null</c>, не прочитаны — оба цвета <c>null</c>) и состояние флажка.</returns>
    public static (LimitColors? Colors, LimitFlashing Flash) Read(
        FwxDocument doc,
        IReadOnlyList<VarReference> links,
        string who,
        bool includePropertyAdapter = false)
    {
        // элементы мигания и цветов могут быть общими у нескольких полей — в сообщениях поле
        var flash = LimitFlashing.NotInFile;
        try
        {
            if (IoFieldLimitFlashReader.Read(doc, links, who) is { } flashing)
            {
                return flashing;
            }
        }
        catch (FwxFormatException e)
        {
            doc.Warnings.Add($"{e.Message} ({who}: Flash on limit violation не прочитан)");
            flash = LimitFlashing.Unread;
        }
        try
        {
            var colors = includePropertyAdapter
                ? IoFieldLimitReader.ReadIncludingProperty(doc, links, who)
                : IoFieldLimitReader.Read(doc, links, who);
            // у поля с миганием цветов в ADAPTVALUECHANG нет — тогда они «не прочитано», а не «нет Range»
            return flash == LimitFlashing.Unread
                ? (colors ?? new LimitColors(null, null), flash)
                : (colors, colors is null ? LimitFlashing.NotInFile : LimitFlashing.Off);
        }
        catch (FwxFormatException e)
        {
            doc.Warnings.Add($"{e.Message} ({who}: цвета Limits не прочитаны)");
            return (new LimitColors(null, null), flash == LimitFlashing.Unread ? flash : LimitFlashing.Off);
        }
    }
}
