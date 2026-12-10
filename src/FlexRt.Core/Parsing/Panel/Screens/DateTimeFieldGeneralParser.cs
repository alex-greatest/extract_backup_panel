using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>
/// Свойства поля даты и времени (<see cref="FwxDocument.DateTimeFields"/>): элементы VIEW_IN и VIEW_OUT с кодами
/// I/O field, отличимые по режиму <c>0x0001</c> в VIEW_IN либо по <c>TIMER (0, 0x37)</c> / <c>Long date/time format</c>
/// в VIEW_OUT. Сверено с TIA V21 Update 1 (TP700 Comfort) на шагах <c>data/real/steps-datetime-general/</c>,
/// <c>data/real/steps-datetime-appearance/</c>, <c>data/real/steps-datetime-layout/</c>,
/// <c>data/real/steps-datetime-props/</c> и <c>data/real/steps-datetime-multilang/</c>.
/// </summary>
internal static class DateTimeFieldGeneralParser
{
    /// <summary>Имя владельца для общих сообщений об ошибках чтения стилей (обеспечивает дедупликацию предупреждений).</summary>
    private const string AppearanceOwner = "поле даты и времени";

    /// <summary>Код отображения только даты (ShowDate = true, ShowTime = false).</summary>
    private const int DateFormat = 4;

    /// <summary>Код отображения только времени (ShowDate = false, ShowTime = true).</summary>
    private const int TimeFormat = 5;

    /// <summary>Код отображения даты и времени (ShowDate = true, ShowTime = true).</summary>
    private const int DateTimeFormat = 6;

    /// <summary>Значение слова режима Date/time field в VIEW_IN (у обычного I/O field — 0 или 0xFFFF).</summary>
    private const int DateTimeInMode = 1;

    /// <summary>u16 флаг Long date/time format в VIEW_OUT от конца ссылок: 1 — включён, 0 — выключен.</summary>
    private const int OutLongFormatOffset = 0x30;

    /// <summary>Значение флага Long date/time format в VIEW_OUT.</summary>
    private const int LongFormatFlag = 1;

    /// <summary>Первое служебное слово ссылки TIMER для System time.</summary>
    private const int SystemTimeFirstWord = 0;

    /// <summary>Второе служебное слово ссылки TIMER для System time (55; у Flashing — 105).</summary>
    private const int SystemTimeSecondWord = 0x37;

    /// <summary>
    /// Прочитать распознаваемые поля даты и времени объектов экранов в <see cref="FwxDocument.DateTimeFields"/>.
    /// Элемент читается один раз; сбой элемента добавляет предупреждение с таблицей и смещением.
    /// </summary>
    public static void Parse(FwxDocument doc)
    {
        var inTable = doc.FindTable(ViewFieldLayout.InTable);
        var outTable = doc.FindTable(ViewFieldLayout.OutTable);
        if (inTable is null && outTable is null)
        {
            return;
        }
        var timerTable = doc.FindTable(TimerLinkReader.Table);
        foreach (var obj in doc.ScreenObjects
                     .Where(o => o.Table is ViewFieldLayout.InTable or ViewFieldLayout.OutTable)
                     .DistinctBy(o => o.Element))
        {
            var table = obj.Table == ViewFieldLayout.InTable ? inTable : outTable;
            if (table is null)
            {
                continue;
            }
            try
            {
                if (Read(doc, obj, table, timerTable) is { } field)
                {
                    doc.DateTimeFields.Add(field);
                }
            }
            catch (FwxFormatException error)
            {
                doc.Warnings.Add(error.Message);
            }
        }
    }

    /// <summary>Проверить признак Date/time field в VIEW_IN: слово режима на +0x2c равно 1 (без чтения ссылок).</summary>
    /// <returns><c>true</c>, если элемент VIEW_IN является Date/time field.</returns>
    public static bool IsDateTimeIn(FwxBinary binary, TableItem item, long body) =>
        body + ViewFieldLayout.InModeOffset + 2 <= item.Length
        && binary.D2(item.Offset + body + ViewFieldLayout.InModeOffset) == DateTimeInMode;

    /// <summary>
    /// Проверить признак Date/time field в VIEW_OUT: ссылка <c>TIMER (0, 0x37)</c> либо флаг длинного формата
    /// при формате <c>4..6</c>. Используется <see cref="IoFieldParser"/>, чтобы не классифицировать запись как I/O field.
    /// </summary>
    /// <returns><c>true</c>, если элемент VIEW_OUT содержит подтверждённый признак Date/time field.</returns>
    public static bool IsDateTimeOut(
        FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links, TocEntry? timerTable) =>
        TryMatchOut(doc, item, body, links, timerTable) is not null;

    /// <summary>Распознать и прочитать General элемента Date/time field без повторных проверок.</summary>
    /// <returns>Свойства General или <c>null</c>, если элемент не является распознаваемым Date/time field.</returns>
    /// <exception cref="FwxFormatException">Элемент распознан как Date/time field, но его формат повреждён.</exception>
    private static DateTimeFieldGeneral? Read(FwxDocument doc, ScreenObject obj, TocEntry table, TocEntry? timerTable)
    {
        var item = ElementLink.Item(doc, table, obj.Element.Index);
        var binary = doc.Binary;
        if (NamedElement.TryBodyOffset(binary, item) is not { } body || body + ViewFieldLayout.KindOffset + 4 > item.Length)
        {
            return null;
        }
        var isIn = obj.Table == ViewFieldLayout.InTable;
        if (binary.D4(item.Offset + body + ViewFieldLayout.KindOffset) != (isIn ? ViewFieldLayout.InKind : ViewFieldLayout.OutKind))
        {
            return null;
        }
        if (isIn)
        {
            if (!IsDateTimeIn(binary, item, body))
            {
                return null;
            }
            var inLinks = NamedElement.TryReferences(binary, item) ?? [];
            var inTimer = TimerLinkReader.Find(
                doc, item, body, inLinks, SystemTimeSecondWord, SystemTimeFirstWord, timerTable);
            return BuildGeneral(doc, obj, table, item, body, inLinks, false, inTimer);
        }
        var outLinks = NamedElement.TryReferences(binary, item) ?? [];
        if (TryMatchOut(doc, item, body, outLinks, timerTable) is not { } match)
        {
            return null;
        }
        return BuildGeneral(doc, obj, table, item, body, outLinks, match.LongFormat, match.Timer);
    }

    /// <summary>
    /// Проверить VIEW_OUT на признаки Date/time field: сначала <c>TIMER (0, 0x37)</c> (безусловно, чтобы битый формат
    /// не просочился в I/O field), затем флаг длинного формата при формате <c>4..6</c>.
    /// </summary>
    /// <returns>Признак длинного формата и найденная ссылка TIMER, либо <c>null</c> для I/O field.</returns>
    private static (bool LongFormat, (TocEntry Table, int Index)? Timer)? TryMatchOut(
        FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links, TocEntry? timerTable)
    {
        var binary = doc.Binary;
        var longFormat = HasLongFormat(binary, item, body);
        var timer = TimerLinkReader.Find(doc, item, body, links, SystemTimeSecondWord, SystemTimeFirstWord, timerTable);
        if (timer is not null)
        {
            return (longFormat, timer);
        }
        if (!longFormat || body + ViewFieldLayout.FormatOffset + 4 > item.Length)
        {
            return null;
        }
        var format = (int)binary.D4(item.Offset + body + ViewFieldLayout.FormatOffset);
        return format is DateFormat or TimeFormat or DateTimeFormat ? (true, null) : null;
    }

    /// <summary>Собрать свойства уже распознанного Date/time field: General, Appearance, Flashing и Security.</summary>
    /// <returns>Запись поля с проверенным System time, тегом процесса, оформлением, миганием и безопасностью.</returns>
    /// <exception cref="FwxFormatException">Код отображения даты и времени отсутствует или неизвестен.</exception>
    private static DateTimeFieldGeneral BuildGeneral(
        FwxDocument doc,
        ScreenObject obj,
        TocEntry table,
        TableItem item,
        long body,
        IReadOnlyList<VarReference> links,
        bool longFormat,
        (TocEntry Table, int Index)? timer)
    {
        var binary = doc.Binary;
        var owner = $"запись {item.Index + 1}: объект {obj.Name}";
        if (body + ViewFieldLayout.FormatOffset + 4 > item.Length)
        {
            throw new FwxFormatException(table.Name, item.Offset, $"{owner}: формат Date/time field не помещается в элемент");
        }
        var format = (int)binary.D4(item.Offset + body + ViewFieldLayout.FormatOffset);
        if (format is not (DateFormat or TimeFormat or DateTimeFormat))
        {
            throw new FwxFormatException(table.Name, item.Offset, $"{owner}: неизвестный код формата Date/time field {format}");
        }
        var systemTime = TimerLinkReader.Validate(doc, timer, $"объект {obj.Name}");
        var (tagName, tagVia) = systemTime == false ? ReadTag(doc, links) : (null, null);
        var appearance = FieldStyleBlockReader.ReadThreeLinkBlock(doc, table, item, body, AppearanceOwner);
        var (authorization, authorizationRead) = ScreenObjectSecurityReader.TryReadAuthorization(doc, links);
        return new DateTimeFieldGeneral(
            obj.Element,
            obj.Table == ViewFieldLayout.InTable ? DateTimeFieldMode.InputOutput : DateTimeFieldMode.Output,
            format is DateFormat or DateTimeFormat,
            format is TimeFormat or DateTimeFormat,
            longFormat,
            systemTime)
        {
            Tag = tagName,
            TagVia = tagVia,
            Appearance = appearance,
            Flashing = ScreenObjectFlashingReader.ReadViaAdapter(doc, links),
            Authorization = authorization,
            AuthorizationRead = authorizationRead,
            AllowOperatorControl = ScreenObjectSecurityReader.AllowsOperatorControl(binary.D4(item.Offset + body))
        };
    }

    /// <summary>
    /// Прочитать управляющий тег только из теговых ссылок (VAR, VARLIST, ARRAYELEMENT, ADAPTVALUECHANG),
    /// игнорируя служебные/пустые ссылки и сохраняя остальные свойства поля при ошибке формата.
    /// </summary>
    /// <returns>Имя тега и отметка неразобранной связи; при отсутствии тега — оба <c>null</c>.</returns>
    private static (string? Name, string? Via) ReadTag(FwxDocument doc, IReadOnlyList<VarReference> links)
    {
        VarReference? chosen = null;
        string? chosenTable = null;
        foreach (var candidate in links)
        {
            if (candidate.Table == 0)
            {
                continue;
            }
            var name = doc.FindTable(candidate.Table)?.Name;
            if (IoFieldTagReader.IsTagTable(name))
            {
                chosen = candidate;
                chosenTable = name;
                break;
            }
            if (name == ValueChangeList.Table && chosen is null)
            {
                chosen = candidate;
                chosenTable = name;
            }
        }
        if (chosen is not { } link)
        {
            return (null, null);
        }
        try
        {
            var tag = IoFieldTagReader.ReadSingle(doc, link);
            return (tag.Name, tag.Via);
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return (null, $"{chosenTable ?? "?"} {link.Index + 1}");
        }
    }

    /// <summary>Проверить флаг Long date/time format в записи VIEW_OUT.</summary>
    /// <returns><c>true</c>, если флаг длинного формата установлен.</returns>
    private static bool HasLongFormat(FwxBinary binary, TableItem item, long body) =>
        body + OutLongFormatOffset + 2 <= item.Length
        && binary.D2(item.Offset + body + OutLongFormatOffset) == LongFormatFlag;
}
