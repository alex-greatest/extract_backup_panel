using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;
using FlexRt.Parsing.Panel.Screens.Styles;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>
/// I/O field: элементы VIEW_IN и VIEW_OUT объектов экранов (<see cref="FwxDocument.ScreenObjects"/>) с кодом I/O field
/// за ссылками. Сверено с TIA на шаговых копиях <c>data/real/steps-iofield/</c> 00–32, 34–56, 58–67 (Project1,
/// V21, TP700 Comfort, одно свойство на шаг, XML шага от Openness рядом, у 63–65 его нет); код типа — ещё на 477 объектах VIEW_IN/VIEW_OUT A603A0097 по
/// именам объектов.
/// </summary>
public static class IoFieldParser
{
    /// <summary>i32 порядок обхода VIEW_IN от конца ссылок; перестановка 1/2 в редакторе TP700 V21, 2026-11-15.</summary>
    private const int TabOrderOffset = 0x0c;

    /// <summary>u16 знаков после запятой (за ним u16, наблюдение: всегда 3).</summary>
    private const int DecimalsOffset = 0x24;

    /// <summary>Начало полей формата у VIEW_IN: за словом режима.</summary>
    private const int InPatternOffset = 0x2e;

    /// <summary>Начало полей формата у VIEW_OUT: слова режима нет.</summary>
    private const int OutPatternOffset = 0x2c;

    /// <summary>u16 знак <c>s</c> в шаблоне (<c>0xFFFF</c>) от начала полей формата; на +0 — u16 длина шаблона.</summary>
    private const int SignedOffset = 4;

    /// <summary>u16 Leading zeros (<c>0xFFFF</c>) от начала полей формата.</summary>
    private const int LeadingZerosOffset = 8;

    /// <summary>
    /// У VIEW_IN: u16 Hidden input (<c>0xFFFF</c>) от начала полей формата (сверено с TIA: шаг
    /// <c>data/real/steps-iofield/47_hidden_input.fwc</c>).
    /// </summary>
    private const int InHiddenOffset = 0x0a;

    /// <summary>u16 длина Units в байтах вместе с нулём от начала полей формата у VIEW_IN.</summary>
    private const int InUnitOffset = 0x0c;

    /// <summary>u16 длина Units в байтах вместе с нулём от начала полей формата у VIEW_OUT.</summary>
    private const int OutUnitOffset = 0x0a;

    /// <summary>Текст Units UTF-16LE от поля его длины: за длиной u16 (наблюдение: 0).</summary>
    private const int UnitTextOffset = 4;

    /// <summary>
    /// Прочитать I/O field всех объектов экранов в <see cref="FwxDocument.IoFields"/>. Разбирается после
    /// <see cref="ScreenObjectParser"/> и <see cref="DateTimeFieldGeneralParser"/>; элемент читается один раз (объект
    /// шаблона — на многих экранах). Элементы VIEW_IN и VIEW_OUT с другим кодом типа (Text field и т. п.) и распознанные
    /// Date/time field пропускаются без сообщения. Сбой элемента поля или его стиля — предупреждение с таблицей и
    /// смещением, поля нет (объект остаётся рамкой).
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
        var dateTimeElements = doc.DateTimeFields.Count > 0
            ? doc.DateTimeFields.Select(f => f.Element).ToHashSet()
            : null;
        foreach (var o in doc.ScreenObjects
                     .Where(o => o.Table is ViewFieldLayout.InTable or ViewFieldLayout.OutTable)
                     .DistinctBy(o => o.Element))
        {
            if (dateTimeElements?.Contains(o.Element) == true)
            {
                continue;
            }
            var table = o.Table == ViewFieldLayout.InTable ? inTable : outTable;
            if (table is null)
            {
                continue;
            }
            try
            {
                if (ReadRecord(doc, o, table, timerTable) is { } field)
                {
                    doc.IoFields.Add(field);
                }
            }
            catch (FwxFormatException e)
            {
                doc.Warnings.Add(e.Message);
            }
        }
    }

    /// <summary>Прочитать элемент объекта: I/O field или <c>null</c>, если код типа другой либо это Date/time field.</summary>
    /// <returns>Поле; не I/O field — <c>null</c>.</returns>
    /// <exception cref="FwxFormatException">Элемент или его стиль не сходятся.</exception>
    private static IoField? ReadRecord(FwxDocument doc, ScreenObject o, TocEntry table, TocEntry? timerTable)
    {
        var item = ElementLink.Item(doc, table, o.Element.Index);
        var b = doc.Binary;
        var body = NamedElement.TryBodyOffset(b, item);
        if (body is not { } e || e + FieldStyleBlockReader.BlockOffset > item.Length)
        {
            return null;
        }
        var isIn = o.Table == ViewFieldLayout.InTable;
        if (b.D4(item.Offset + e + ViewFieldLayout.KindOffset) != (isIn ? ViewFieldLayout.InKind : ViewFieldLayout.OutKind))
        {
            return null;
        }
        if (isIn && DateTimeFieldGeneralParser.IsDateTimeIn(b, item, e))
        {
            return null;
        }
        var links = NamedElement.TryReferences(b, item) ?? [];
        if (!isIn && DateTimeFieldGeneralParser.IsDateTimeOut(doc, item, e, links, timerTable))
        {
            return null;
        }
        return ReadField(doc, o, table, item, e, links);
    }

    /// <summary>Прочитать свойства распознанного I/O field.</summary>
    /// <returns>Поле с форматированием, стилями и ссылками.</returns>
    /// <exception cref="FwxFormatException">Элемент или его стиль не сходятся.</exception>
    private static IoField ReadField(
        FwxDocument doc, ScreenObject o, TocEntry table, TableItem item, long e, IReadOnlyList<VarReference> links)
    {
        var b = doc.Binary;
        var isIn = o.Table == ViewFieldLayout.InTable;
        var who = $"запись {item.Index + 1}: объект {o.Name}";
        var pattern = e + (isIn ? InPatternOffset : OutPatternOffset);
        var unit = pattern + (isIn ? InUnitOffset : OutUnitOffset);
        var stylesEnd = e + FieldStyleBlockReader.BlockOffset + b.D4(item.Offset + e + FieldStyleBlockReader.BlockSizeOffset);
        var styles = stylesEnd - FieldStyleBlockReader.StandardLinkCount * 4;
        var mark = (stylesEnd + 3) / 4 * 4;
        if (unit + 2 > styles || mark + 8 > item.Length || b.D4(item.Offset + mark) != FieldStyleBlockReader.FieldStyleMark)
        {
            throw new FwxFormatException(table.Name, item.Offset, $"{who}: метка стилей I/O field не на месте");
        }
        var styleLinks = FieldStyleBlockReader.ReadLinks(b, item, styles, FieldStyleBlockReader.StandardLinkCount);
        var p = item.Offset;
        var tag = IoFieldTagReader.Read(doc, links);
        var (limits, flashOnLimit) = FieldLimitsReader.Read(doc, links, who);
        return new IoField(
            o.Element,
            !isIn ? IoFieldMode.Output : b.D2(p + e + ViewFieldLayout.InModeOffset) != 0 ? IoFieldMode.InputOutput : IoFieldMode.Input,
            tag.Name,
            tag.Via,
            tag.Type,
            (int)b.D4(p + e + ViewFieldLayout.FormatOffset),
            b.D2(p + e + DecimalsOffset),
            b.D2(p + pattern),
            b.D2(p + pattern + SignedOffset) != 0,
            b.D2(p + pattern + LeadingZerosOffset) != 0,
            isIn && b.D2(p + pattern + InHiddenOffset) != 0,
            Unit(b, table, item, unit, styles, who),
            Read(doc, table, item, styleLinks, BorderStyleReader.Table, who, BorderStyleReader.Read),
            Read(doc, table, item, styleLinks, TextStyleReader.Table, who, TextStyleReader.Read),
            Read(doc, table, item, styleLinks, FillStyleReader.Table, who, FillStyleReader.Read),
            Font(doc, table, item, mark, who, out var fonts),
            limits,
            ScreenObjectSecurityReader.AllowsOperatorControl(b.D4(p + e)),
            ScreenObjectSecurityReader.ReadAuthorization(doc, links),
            ScreenObjectFlashingReader.HasStandardTimer(doc, item, e, links),
            flashOnLimit,
            IoFieldEventReader.Read(doc, table, item, e, links, who),
            TabOrder: isIn ? (int)b.D4(p + e + TabOrderOffset) : null)
        {
            Fonts = fonts
        };
    }

    /// <summary>Units: u16 длина в байтах вместе с нулём, u16, текст UTF-16LE.</summary>
    /// <returns>Текст; длина 2 (только ноль) — пустая строка.</returns>
    /// <exception cref="FwxFormatException">Длина нечётная, меньше 2 или текст заходит на ссылки на стили.</exception>
    private static string Unit(FwxBinary b, TocEntry table, TableItem item, long unit, long end, string who)
    {
        var bytes = b.D2(item.Offset + unit);
        if (bytes < 2 || bytes % 2 != 0 || unit + UnitTextOffset + bytes > end)
        {
            throw new FwxFormatException(table.Name, item.Offset, $"{who}: длина Units {bytes} байт не сходится");
        }
        return b.GetNameLen(item.Offset + unit + UnitTextOffset, bytes / 2 - 1);
    }

    /// <summary>
    /// Прочитать стиль: среди ссылок блока <paramref name="styleLinks"/> — та, что ведёт в таблицу с этим именем
    /// (по Id таблицы из TOC), элемент читает <paramref name="read"/>.
    /// </summary>
    /// <returns>Стиль.</returns>
    /// <exception cref="FwxFormatException">Ни одна ссылка не ведёт в таблицу с этим именем или элемент стиля не сходится.</exception>
    private static T Read<T>(
        FwxDocument doc,
        TocEntry table,
        TableItem item,
        IReadOnlyList<VarReference> styleLinks,
        string name,
        string who,
        Func<FwxDocument, TocEntry, int, string, T> read) =>
        FieldStyleBlockReader.FindTableLink(doc, styleLinks, name) is { } match
            ? read(doc, match.Table, match.Index, who)
            : throw new FwxFormatException(table.Name, item.Offset, $"{who}: нет ссылки на {name}");

    /// <summary>Шрифт: ссылка за меткой — u16 номер элемента, u16 Id таблицы FONT.</summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="table">Таблица элемента поля.</param>
    /// <param name="item">Элемент поля.</param>
    /// <param name="mark">Смещение метки после ссылок на стили от начала элемента.</param>
    /// <param name="who">Описание поля для сообщения об ошибке.</param>
    /// <param name="fonts">Шрифты всех прочитанных языков в порядке FONT.</param>
    /// <returns>Первый шрифт для прежних вызовов.</returns>
    /// <exception cref="FwxFormatException">Ссылка не на FONT или элемент шрифта не сходится.</exception>
    private static PanelFont Font(FwxDocument doc, TocEntry table, TableItem item, long mark, string who, out IReadOnlyList<LanguageFont> fonts)
    {
        var p = item.Offset + mark + 4;
        var font = doc.FindTable(doc.Binary.D2(p + 2));
        fonts = font?.Name == FontReader.Table
            ? FontReader.Read(doc, font, doc.Binary.D2(p), who)
            : throw new FwxFormatException(table.Name, item.Offset, $"{who}: ссылка за стилями ведёт не на {FontReader.Table}");
        return fonts[0].Font;
    }
}
