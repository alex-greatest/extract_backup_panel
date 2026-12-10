using System.Xml.Linq;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// General поля даты и времени (<see cref="FwxDocument.DateTimeFields"/>) на шаговых компиляциях Project1
/// (TIA V21 Update 1, TP700 Comfort), образце <c>samples/screens/05_popup.fwc</c> и повреждённых копиях.
/// </summary>
public sealed class DateTimeFieldRunTests
{
    /// <summary>
    /// Распознаваемые шаги Date/time field (VIEW_IN с режимом 1, VIEW_OUT с System time или Long format):
    /// Mode, ShowDate, ShowTime, LongFormat, SystemTime и Tag совпадают с обратным экспортом TIA; при System time = true
    /// тег в FWC не записывается (шаг 18); элемент не дублируется в <see cref="FwxDocument.IoFields"/>.
    /// </summary>
    [Theory]
    [InlineData("00_sys_output_datetime")]
    [InlineData("01_sys_output_date")]
    [InlineData("02_sys_output_time")]
    [InlineData("03_sys_output_long")]
    [InlineData("04_sys_output_long_date")]
    [InlineData("05_sys_output_long_time")]
    [InlineData("07_sys_inoutput")]
    [InlineData("11_nosys_output_tag_long")]
    [InlineData("12_nosys_inoutput_tag")]
    [InlineData("15_nosys_inoutput_date_plc")]
    [InlineData("16_nosys_inoutput_tod_plc")]
    [InlineData("17_nosys_inoutput_notag")]
    [InlineData("18_sys_with_tag")]
    [InlineData("22_sys_inoutput_date")]
    [InlineData("23_sys_inoutput_time")]
    public void General_MatchesTiaReadback(string step)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.DateTimeGeneral, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);

        var readback = XDocument.Load(StepCopies.Path(StepCopies.DateTimeGeneral, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.DateTimeField").Single();
        var attrs = readback.Element("AttributeList")!;
        var name = attrs.Element("ObjectName")!.Value;
        var field = Field(doc, "Screen_2", name);
        var systemTime = bool.Parse(attrs.Element("DisplaySystemTime")!.Value);
        var expectedMode = attrs.Element("Mode")!.Value == "InOutput"
            ? DateTimeFieldMode.InputOutput
            : DateTimeFieldMode.Output;
        var expectedTag = systemTime ? null : ProcessTag(readback);

        Assert.Equal(expectedMode, field.Mode);
        Assert.Equal(bool.Parse(attrs.Element("ShowDate")!.Value), field.ShowDate);
        Assert.Equal(bool.Parse(attrs.Element("ShowTime")!.Value), field.ShowTime);
        Assert.Equal(bool.Parse(attrs.Element("LongDateTimeFormat")!.Value), field.LongFormat);
        Assert.Equal(systemTime, field.SystemTime);
        Assert.Equal(expectedTag, field.Tag);
        Assert.Null(field.TagVia);
        Assert.DoesNotContain(doc.IoFields, io => io.Element == field.Element);
    }

    /// <summary>
    /// VIEW_OUT без System time и без Long format при Solid-заливке побайтно совпадает с I/O field Output того же
    /// формата и остаётся в <see cref="FwxDocument.IoFields"/>; контрольный I/O field Input/output формата DateTime
    /// (шаг 20) также не классифицируется как Date/time field.
    /// </summary>
    [Theory]
    [InlineData("09_nosys_output_notag", IoFieldMode.Output, 6, null)]
    [InlineData("10_nosys_output_tag", IoFieldMode.Output, 6, "DateTime")]
    [InlineData("26_nosys_output_date_tag", IoFieldMode.Output, 4, "Date_IW4")]
    [InlineData("27_nosys_output_time_tag", IoFieldMode.Output, 5, "Time_Of_Day_MD144")]
    [InlineData("19_iofield_output_dt_cmp", IoFieldMode.Output, 6, "DateTime")]
    [InlineData("20_iofield_inoutput_dt_cmp", IoFieldMode.InputOutput, 6, "DateTime")]
    [InlineData("24_iofield_output_date_cmp", IoFieldMode.Output, 4, "Date_IW4")]
    [InlineData("25_iofield_output_time_cmp", IoFieldMode.Output, 5, "Time_Of_Day_MD144")]
    public void IndistinguishableOutputAndControlIoFields_RemainIoFields(
        string step, IoFieldMode mode, int displayFormat, string? tag)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.DateTimeGeneral, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);

        var element = Element(doc, "Screen_2", "DateTimeTest_1");
        Assert.DoesNotContain(doc.DateTimeFields, field => field.Element == element);
        var io = Assert.Single(doc.IoFields, field => field.Element == element);
        Assert.Equal(mode, io.Mode);
        Assert.Equal(displayFormat, io.DisplayFormat);
        Assert.Equal(tag, io.Tag);
    }

    /// <summary>
    /// В образце <c>samples/screens/05_popup.fwc</c> два поля системного времени Permanent area (<c>HmiScreenItemData</c>
    /// и <c>HmiScreenItemData_1</c>) попадают в <see cref="FwxDocument.DateTimeFields"/>, а два I/O field остаются в
    /// <see cref="FwxDocument.IoFields"/>.
    /// </summary>
    [Fact]
    public void PopupSample_OverviewDateTimeFieldsSeparatedFromIoFields()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/screens/05_popup.fwc"));
        Assert.Empty(doc.Warnings);
        Assert.Equal(2, doc.IoFields.Count);
        Assert.Equal(2, doc.DateTimeFields.Count);

        var timeField = Field(doc, "Overview", "HmiScreenItemData");
        Assert.Equal(DateTimeFieldMode.Output, timeField.Mode);
        Assert.False(timeField.ShowDate);
        Assert.True(timeField.ShowTime);
        Assert.False(timeField.LongFormat);
        Assert.True(timeField.SystemTime);
        Assert.Null(timeField.Tag);

        var dateField = Field(doc, "Overview", "HmiScreenItemData_1");
        Assert.Equal(DateTimeFieldMode.Output, dateField.Mode);
        Assert.True(dateField.ShowDate);
        Assert.False(dateField.ShowTime);
        Assert.False(dateField.LongFormat);
        Assert.True(dateField.SystemTime);
        Assert.Null(dateField.Tag);
    }

    /// <summary>
    /// Повреждённый индекс TIMER у <c>HmiScreenItemData</c> (+0x2e в VIEW_OUT[0] образца 05_popup) даёт предупреждение
    /// с таблицей TIMER и <c>SystemTime = null</c>, сохраняя остальные свойства и не возвращая объект в I/O field.
    /// </summary>
    [Fact]
    public void BrokenSystemTimeTimerLink_WarningAndNullSystemTime()
    {
        using var dir = new TestDirectory();
        var (input, _) = CorruptedCopy.U16(dir, "samples/screens/05_popup.fwc", "VIEW_OUT", 0, 0x2e, 0x7FFF);
        var doc = FwxReader.Read(input);

        var warning = Assert.Single(doc.Warnings);
        Assert.StartsWith("TIMER @ 0x", warning);
        Assert.Contains("HmiScreenItemData", warning);
        var field = Field(doc, "Overview", "HmiScreenItemData");
        Assert.Null(field.SystemTime);
        Assert.False(field.ShowDate);
        Assert.True(field.ShowTime);
        Assert.Null(field.Tag);
        Assert.Null(field.TagVia);
        Assert.DoesNotContain(doc.IoFields, io => io.Element == field.Element);
    }

    /// <summary>
    /// Неизвестный код формата (+0x54 в VIEW_OUT[0] образца 05_popup) у поля системного времени даёт предупреждение
    /// и не утекает в <see cref="FwxDocument.IoFields"/>.
    /// </summary>
    [Fact]
    public void BrokenOutSystemTimeFormat_WarningAndNotInIoFields()
    {
        using var dir = new TestDirectory();
        var (input, item) = CorruptedCopy.U32(dir, "samples/screens/05_popup.fwc", "VIEW_OUT", 0, 0x54, 99);
        var doc = FwxReader.Read(input);

        Assert.Equal(
            [$"VIEW_OUT @ 0x{item.Offset:X}: запись 1: объект HmiScreenItemData: неизвестный код формата Date/time field 99"],
            doc.Warnings);
        var element = Element(doc, "Overview", "HmiScreenItemData");
        Assert.DoesNotContain(doc.DateTimeFields, field => field.Element == element);
        Assert.DoesNotContain(doc.IoFields, field => field.Element == element);
    }

    /// <summary>
    /// Не-теговая ссылка (+0x24 в VIEW_IN[2] шага 12 заменена на TIMER id 108 с ролью 0x60) при снятом System time
    /// не превращается в ложный <c>TagVia</c>: тег остаётся пустым, остальные свойства поля сохраняются.
    /// </summary>
    [Fact]
    public void NonTagLinkWithoutSystemTime_DoesNotProduceFalseTagVia()
    {
        using var dir = new TestDirectory();
        var relative = StepCopies.RelativePath(StepCopies.DateTimeGeneral, "12_nosys_inoutput_tag.fwc");
        var (input, _) = CorruptedCopy.U16(dir, relative, "VIEW_IN", 2, 0x24, 108);
        var doc = FwxReader.Read(input);

        Assert.Empty(doc.Warnings);
        var field = Field(doc, "Screen_2", "DateTimeTest_1");
        Assert.Equal(DateTimeFieldMode.InputOutput, field.Mode);
        Assert.False(field.SystemTime);
        Assert.Null(field.Tag);
        Assert.Null(field.TagVia);
    }

    /// <summary>
    /// Неизвестный код формата (+0x4c в VIEW_IN[2] шага 07) у распознанного Date/time field даёт предупреждение и не
    /// пропускает повреждённую запись ни в <see cref="FwxDocument.DateTimeFields"/>, ни в <see cref="FwxDocument.IoFields"/>.
    /// </summary>
    [Fact]
    public void BrokenInOutputFormat_WarningAndNotInIoFields()
    {
        using var dir = new TestDirectory();
        var relative = StepCopies.RelativePath(StepCopies.DateTimeGeneral, "07_sys_inoutput.fwc");
        var (input, item) = CorruptedCopy.U32(dir, relative, "VIEW_IN", 2, 0x4c, 99);
        var doc = FwxReader.Read(input);

        Assert.Equal(
            [$"VIEW_IN @ 0x{item.Offset:X}: запись 3: объект DateTimeTest_1: неизвестный код формата Date/time field 99"],
            doc.Warnings);
        var element = Element(doc, "Screen_2", "DateTimeTest_1");
        Assert.DoesNotContain(doc.DateTimeFields, field => field.Element == element);
        Assert.DoesNotContain(doc.IoFields, field => field.Element == element);
    }

    /// <summary>Найти разобранное поле даты и времени по имени экрана и объекта.</summary>
    /// <returns>Запись General поля даты и времени.</returns>
    internal static DateTimeFieldGeneral Field(FwxDocument doc, string screen, string name)
    {
        var element = Element(doc, screen, name);
        return doc.DateTimeFields.Single(field => field.Element == element);
    }

    /// <summary>Найти объект экрана по имени экрана и объекта.</summary>
    /// <returns>Объект экрана с рамкой и ссылкой на элемент.</returns>
    internal static ScreenObject ScreenObject(FwxDocument doc, string screen, string name)
    {
        var index = doc.Screens.Single(s => s.Name == screen).Index;
        return doc.ScreenObjects.Single(o => o.ScreenIndex == index && o.Name == name);
    }

    /// <summary>Найти элемент объекта экрана по имени экрана и объекта.</summary>
    /// <returns>Ссылка на элемент таблицы VIEW_*.</returns>
    private static VarReference Element(FwxDocument doc, string screen, string name) =>
        ScreenObject(doc, screen, name).Element;

    /// <summary>Имя тега ProcessValue из XML TIA.</summary>
    /// <returns>Имя тега или <c>null</c>, если привязки нет.</returns>
    private static string? ProcessTag(XElement field) =>
        field.Descendants("Hmi.Screen.Property")
            .FirstOrDefault(p => p.Element("AttributeList")?.Element("Name")?.Value == "ProcessValue")
            ?.Descendants("Tag").Single().Element("Name")!.Value;
}
