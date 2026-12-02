using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Functions;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>
/// События символического поля <c>VIEW_COMBOBOX</c> (Input и Input/output; сверено с TIA на шаговых копиях
/// <c>data/real/steps-symbolic-events/</c>, Project1, V21, TP700 Comfort): Activate и Deactivate — по
/// <c>ADAPTDEMULTIPLE</c> (слово <c>0x8039</c>, значение 1 и 0), Change — по слову <c>0x8000</c> (исключая базовую
/// ссылку с Id 0 и обёртку права записи <c>SECURITY_MONITO → SYMB</c>), OnFinishInput — по слову <c>0x8141</c>.
/// У режимов Output и TwoState события в файл не попадают.
/// </summary>
internal static class SymbolicFieldEventReader
{
    /// <summary>Таблица событий Activate и Deactivate.</summary>
    private const string DemultiplexerTable = "ADAPTDEMULTIPLE";

    /// <summary>Таблица обёртки права доступа Authorization.</summary>
    private const string SecurityMonitorTable = "SECURITY_MONITO";

    /// <summary>Таблица текстового списка, обёрнутого в SECURITY_MONITO при Authorization.</summary>
    private const string SymbolTable = "SYMB";

    /// <summary>Второе слово ссылки на ADAPTDEMULTIPLE у Activate и Deactivate.</summary>
    private const int FocusWord = 0x8039;

    /// <summary>Второе слово ссылки на Change (также встречается у ссылки на SYMB под SECURITY_MONITO).</summary>
    private const int ChangeWord = 0x8000;

    /// <summary>Второе слово ссылки на OnFinishInput (включая вызовы VB-скриптов со словом w1 = 0x5f).</summary>
    private const int FinishInputWord = 0x8141;

    /// <summary>Значение ADAPTDEMULTIPLE у Activate.</summary>
    private const long ActivateValue = 1;

    /// <summary>Значение ADAPTDEMULTIPLE у Deactivate.</summary>
    private const long DeactivateValue = 0;

    /// <summary>
    /// Прочитать события символического поля: на событие — первая подходящая ссылка. Ошибка одной цепочки сохраняет
    /// остальные события; повреждённый ADAPTDEMULTIPLE с неопределённым видом даёт предупреждение без добавления события.
    /// </summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="table">Таблица поля (<c>VIEW_COMBOBOX</c>).</param>
    /// <param name="item">Элемент поля.</param>
    /// <param name="end">Смещение конца ссылок поля от начала элемента.</param>
    /// <param name="links">Ссылки поля в порядке файла.</param>
    /// <param name="who">Чьи ссылки — для сообщений (<c>запись 2: объект Symbolic I/O field_1</c>).</param>
    /// <returns>События в порядке ссылок; событий нет — пусто.</returns>
    public static IReadOnlyList<ObjectEvent> Read(
        FwxDocument doc, TocEntry table, TableItem item, long end, IReadOnlyList<VarReference> links, string who)
    {
        var events = new Dictionary<ObjectEventKind, ObjectEvent>();
        var seenSymbolSecurity = false;
        for (var k = 0; k < links.Count; k++)
        {
            var word = ReferenceHeader.ReadSecondWord(doc.Binary, item.Offset + end, links.Count - k);
            if (ReadEvent(doc, table, item, links[k], word, who, ref seenSymbolSecurity) is { } read)
            {
                events.TryAdd(read.Kind, read);
            }
        }
        return [.. events.Values];
    }

    /// <summary>Определить событие по второму слову и целевой таблице ссылки.</summary>
    /// <returns>Событие или <c>null</c>, если ссылка не относится к событию либо вид не определён.</returns>
    private static ObjectEvent? ReadEvent(
        FwxDocument doc, TocEntry table, TableItem item, VarReference link, int word, string who, ref bool seenSymbolSecurity)
    {
        switch (word)
        {
            case FinishInputWord:
                return Action(doc, table, item, link, ObjectEventKind.OnFinishInput, who);
            case FocusWord:
                return doc.FindTable(link.Table) is { Name: DemultiplexerTable } demux
                    ? Focus(doc, demux, link.Index, who)
                    : null;
            case ChangeWord when link.Table != 0:
                var target = doc.FindTable(link.Table);
                if (target is { Name: SecurityMonitorTable })
                {
                    return IsSymbolWriteWrapper(doc, target, link.Index, who, ref seenSymbolSecurity)
                        ? null
                        : Action(doc, table, item, link, ObjectEventKind.Change, who);
                }
                return target is null || FunctionListReader.IsFunctionTable(target.Name)
                    ? Action(doc, table, item, link, ObjectEventKind.Change, who)
                    : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Определить, является ли ссылка на <c>SECURITY_MONITO</c> обёрткой права записи <c>SECURITY_MONITO → SYMB</c>,
    /// а не событием Change.
    /// </summary>
    /// <returns><c>true</c> для обёртки записи (или первой повреждённой обёртки до подтверждения <c>SYMB</c>).</returns>
    private static bool IsSymbolWriteWrapper(
        FwxDocument doc, TocEntry securityTable, int index, string who, ref bool seenSymbolSecurity)
    {
        try
        {
            var security = ElementLink.Item(doc, securityTable, index, who);
            var (_, securityLinks) = ReferenceHeader.Read(doc.Binary, security, securityTable.Name);
            if (securityLinks.All(child => doc.FindTable(child.Table)?.Name != SymbolTable))
            {
                return false;
            }
            seenSymbolSecurity = true;
            return true;
        }
        catch (FwxFormatException)
        {
            // При Authorization обёртка права записи SYMB идёт раньше Change; повреждённую первую обёртку не трактуем как Change.
            return !seenSymbolSecurity;
        }
    }

    /// <summary>Прочитать Activate или Deactivate по значению посредника ADAPTDEMULTIPLE (1 или 0).</summary>
    /// <returns>Распознанное событие (даже если список повреждён); <c>null</c>, если вид определить нельзя.</returns>
    private static ObjectEvent? Focus(FwxDocument doc, TocEntry table, int index, string who)
    {
        try
        {
            var (item, target, value) = FunctionListReader.DemultiplexedTarget(doc, table, index, who);
            var kind = value switch
            {
                ActivateValue => ObjectEventKind.Activate,
                DeactivateValue => ObjectEventKind.Deactivate,
                _ => throw new FwxFormatException(table.Name, item.Offset,
                    $"запись {index + 1}: значение {value} не 0 и не 1 ({who}: событие не прочитано)")
            };
            return Action(doc, table, item, target, kind, who);
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return null;
        }
    }

    /// <summary>Прочитать функции события, включая обёртку права SECURITY_MONITO.</summary>
    /// <returns>Событие с вызовами или с <c>Functions = null</c> при повреждении цепочки.</returns>
    private static ObjectEvent Action(
        FwxDocument doc, TocEntry table, TableItem item, VarReference link, ObjectEventKind kind, string who)
    {
        try
        {
            var functions = FunctionListReader.AuthorizedFunctions(doc, table, item, link, who, $" ({who})");
            return new ObjectEvent(kind, [.. FunctionReader.ReadCalls(doc, functions)]);
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return new ObjectEvent(kind, null);
        }
    }
}
