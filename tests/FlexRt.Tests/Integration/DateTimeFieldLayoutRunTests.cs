using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Xml.Linq;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Layout поля даты и времени (<see cref="ScreenObject.Bounds"/> и <see cref="TextStyle.Margins"/>):
/// 14 шаговых компиляций <c>data/real/steps-datetime-layout/results/</c>, пары <c>FitToLargest</c>,
/// образец <c>samples/screens/05_popup.fwc</c> и повреждённый/усечённый <c>PS_Text</c>.
/// </summary>
public sealed class DateTimeFieldLayoutRunTests
{
    /// <summary>Шаговые компиляции Date/time field Layout (Output 00–07 и Input/output 10–15).</summary>
    private static readonly string[] LayoutSteps =
    [
        "00_out_base", "01_out_pos_size", "02_out_margins", "03_out_margins_zero",
        "04_out_fit_true", "05_out_fit_true_long", "06_out_fit_false_same_size", "07_out_fit_false_long_same_size",
        "10_inout_base", "11_inout_pos_size", "12_inout_margins", "13_inout_margins_zero",
        "14_inout_fit_true", "15_inout_fit_false_same_size"
    ];

    /// <summary>Контрольные пары шагов с противоположным <c>FitToLargest</c> и одинаковым размером в XML.</summary>
    private static readonly (string FitTrue, string FitFalse)[] FitPairs =
    [
        ("04_out_fit_true", "06_out_fit_false_same_size"),
        ("05_out_fit_true_long", "07_out_fit_false_long_same_size"),
        ("14_inout_fit_true", "15_inout_fit_false_same_size")
    ];

    /// <summary>
    /// Все 14 шаговых компиляций (Output и Input/output, включая нулевые отступы и пары FitToLargest) совпадают
    /// с обратным XML TIA по координатам, размерам и четырём отступам Margins без предупреждений.
    /// </summary>
    [Fact]
    public void Steps_MatchReadbackXmlForOutputAndInputOutput()
    {
        var folder = StepCopies.Folder(StepCopies.DateTimeLayout);
        var failures = new ConcurrentQueue<string>();
        Parallel.ForEach(LayoutSteps, step =>
        {
            try
            {
                VerifyStep(folder, step);
            }
            catch (Exception error)
            {
                failures.Enqueue($"{step}: {error.Message}");
            }
        });
        Assert.Empty(failures);
    }

    /// <summary>
    /// В парах с <c>FitToLargest = true</c> и <c>false</c> при одинаковых размерах обратный XML сохраняет оба
    /// значения флажка, а разобранные <see cref="ScreenObject.Bounds"/>, <see cref="TextMargins"/> и
    /// <see cref="DateTimeFieldGeneral"/> совпадают.
    /// </summary>
    [Fact]
    public void FitToLargestPairs_ProduceIdenticalParsedLayoutAndGeneral()
    {
        var folder = StepCopies.Folder(StepCopies.DateTimeLayout);
        foreach (var (fitTrue, fitFalse) in FitPairs)
        {
            var attrsTrue = ReadbackAttributes(folder, fitTrue);
            var attrsFalse = ReadbackAttributes(folder, fitFalse);
            Assert.Equal("true", attrsTrue.Element("FitToLargest")!.Value);
            Assert.Equal("false", attrsFalse.Element("FitToLargest")!.Value);
            Assert.Equal((int)attrsTrue.Element("Width")!, (int)attrsFalse.Element("Width")!);
            Assert.Equal((int)attrsTrue.Element("Height")!, (int)attrsFalse.Element("Height")!);

            var docTrue = FwxReader.Read(Path.Combine(folder, $"{fitTrue}.fwc"));
            var docFalse = FwxReader.Read(Path.Combine(folder, $"{fitFalse}.fwc"));
            var name = attrsTrue.Element("ObjectName")!.Value;
            var objTrue = DateTimeFieldRunTests.ScreenObject(docTrue, "Screen_2", name);
            var objFalse = DateTimeFieldRunTests.ScreenObject(docFalse, "Screen_2", name);
            var fieldTrue = docTrue.DateTimeFields.Single(f => f.Element == objTrue.Element);
            var fieldFalse = docFalse.DateTimeFields.Single(f => f.Element == objFalse.Element);

            Assert.Equal(objTrue.Bounds, objFalse.Bounds);
            Assert.Equal(fieldTrue.Appearance?.Text?.Margins, fieldFalse.Appearance?.Text?.Margins);
            Assert.Equal(fieldTrue.Mode, fieldFalse.Mode);
            Assert.Equal(fieldTrue.LongFormat, fieldFalse.LongFormat);
            Assert.Equal(fieldTrue.SystemTime, fieldFalse.SystemTime);
        }
    }

    /// <summary>
    /// В образце <c>samples/screens/05_popup.fwc</c> оба поля системного времени Permanent area читают положение,
    /// размеры и отступы (Left 3, Right 2, Top 2, Bottom 2) без предупреждений.
    /// </summary>
    [Fact]
    public void PopupSample_OverviewDateTimeFieldsReadBoundsAndMargins()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/screens/05_popup.fwc"));
        Assert.Empty(doc.Warnings);

        var expected = new (string Name, ScreenRect Bounds)[]
        {
            ("HmiScreenItemData", new ScreenRect(695, 30, 105, 30)),
            ("HmiScreenItemData_1", new ScreenRect(695, 0, 105, 30))
        };
        foreach (var (name, bounds) in expected)
        {
            var obj = DateTimeFieldRunTests.ScreenObject(doc, "Overview", name);
            Assert.Equal(bounds, obj.Bounds);
            var margins = doc.DateTimeFields.Single(field => field.Element == obj.Element).Appearance?.Text?.Margins;
            Assert.Equal(new TextMargins(Top: 2, Bottom: 2, Left: 3, Right: 2), margins);
        }
    }

    /// <summary>
    /// Усечённая запись <c>PS_Text</c> (длина <c>0x1c &lt; 0x20</c>) сохраняет цвет/выравнивание текста и положение,
    /// оставляет <see cref="TextStyle.Margins"/> равным <c>null</c> («не прочитано») и добавляет одно сводное
    /// предупреждение на оба поля Permanent area, делящие этот стиль.
    /// </summary>
    [Fact]
    public void TruncatedTextStyle_LeavesMarginsNullWithDeduplicatedWarning()
    {
        using var dir = new TestDirectory();
        var input = dir.CopyFromRepo("samples/screens/05_popup.fwc", "pdata.fwc");
        TruncateTextStyleEntry(input, entryIndex: 1, newLength: 0x1c);

        var doc = FwxReader.Read(input);
        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("PS_Text", warning, StringComparison.Ordinal);
        Assert.Contains("Margins не прочитаны", warning, StringComparison.Ordinal);

        foreach (var name in new[] { "HmiScreenItemData", "HmiScreenItemData_1" })
        {
            var obj = DateTimeFieldRunTests.ScreenObject(doc, "Overview", name);
            var field = doc.DateTimeFields.Single(f => f.Element == obj.Element);
            Assert.NotNull(field.Appearance?.Text);
            Assert.Equal(0x000000, field.Appearance.Text.ColorRgb);
            Assert.Null(field.Appearance.Text.Margins);
            Assert.Equal("не прочитано", IoFieldTexts.Margin(field.Appearance.Text.Margins?.Left).Display);
        }
    }

    /// <summary>
    /// Повреждённая ссылка PS_Text (+0x76 в VIEW_OUT[0] образца 05_popup) оставляет Text и Margins не прочитанными,
    /// сохраняя положение, размеры, рамку, заливку, шрифты и General.
    /// </summary>
    [Fact]
    public void DamagedTextStyleLink_LeavesMarginsNullAndPreservesBounds()
    {
        using var dir = new TestDirectory();
        var (corrupted, _) = CorruptedCopy.U16(dir, "samples/screens/05_popup.fwc", "VIEW_OUT", 0, 0x76, 0x7FFF);

        var doc = FwxReader.Read(corrupted);
        var obj = DateTimeFieldRunTests.ScreenObject(doc, "Overview", "HmiScreenItemData");
        var field = doc.DateTimeFields.Single(f => f.Element == obj.Element);

        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("PS_Text", warning, StringComparison.Ordinal);
        Assert.Equal(new ScreenRect(695, 30, 105, 30), obj.Bounds);
        Assert.NotNull(field.Appearance);
        Assert.Null(field.Appearance.Text);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Fill);
        Assert.NotEmpty(field.Appearance.Fonts);
    }

    /// <summary>Сверить один шаг Date/time field Layout против обратного XML TIA.</summary>
    private static void VerifyStep(string folder, string step)
    {
        var doc = FwxReader.Read(Path.Combine(folder, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);

        var attrs = ReadbackAttributes(folder, step);
        var obj = DateTimeFieldRunTests.ScreenObject(doc, "Screen_2", attrs.Element("ObjectName")!.Value);
        var field = doc.DateTimeFields.Single(f => f.Element == obj.Element);
        var margins = field.Appearance?.Text?.Margins;
        Assert.NotNull(margins);

        Assert.Equal(
            new ScreenRect((int)attrs.Element("Left")!, (int)attrs.Element("Top")!, (int)attrs.Element("Width")!, (int)attrs.Element("Height")!),
            obj.Bounds);
        Assert.Equal(
            new TextMargins((int)attrs.Element("TopMargin")!, (int)attrs.Element("BottomMargin")!, (int)attrs.Element("LeftMargin")!, (int)attrs.Element("RightMargin")!),
            margins);
    }

    /// <summary>Прочитать <c>AttributeList</c> единственного <c>DateTimeField</c> из обратного XML шага.</summary>
    /// <returns>Элемент <c>AttributeList</c>.</returns>
    private static XElement ReadbackAttributes(string folder, string step) =>
        XDocument.Load(Path.Combine(folder, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.DateTimeField").Single()
            .Element("AttributeList")!;

    /// <summary>
    /// Уменьшить длину элемента <c>PS_Text</c> до <paramref name="newLength"/>, сдвинув его начало вперёд и скопировав
    /// префикс записи, чтобы соседние записи таблицы остались нетронутыми.
    /// </summary>
    private static void TruncateTextStyleEntry(string fwcPath, int entryIndex, int newLength)
    {
        var doc = FwxReader.Read(fwcPath);
        var table = doc.FindTable("PS_Text")!;
        var item = FwxReader.Items(doc.Binary, table).ElementAt(entryIndex);
        var shift = (int)(item.Length - newLength);
        var bytes = File.ReadAllBytes(fwcPath);
        var catalogPos = (int)table.Offset + 0x34 + entryIndex * 4;
        var currentRel = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(catalogPos, 4));
        Array.Copy(bytes, (int)item.Offset, bytes, (int)item.Offset + shift, newLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(catalogPos, 4), currentRel + (uint)shift);
        File.WriteAllBytes(fwcPath, bytes);
    }
}
