using FlexRt.Export.ScreenEvents;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>Повреждённые ссылки на действия и таймеры в шаговых компиляциях Graphic I/O field.</summary>
public sealed class GraphicFieldRuntimeRunTests
{
    /// <summary>Второе служебное слово ссылки OnFinishInput, в том числе через SECURITY_MONITO.</summary>
    private const int FinishInputWord = 0x8141;

    /// <summary>Второе служебное слово ссылки на TIMER при Flashing Standard.</summary>
    private const int FlashingWord = 0x69;

    /// <summary>u16 индекс элемента после u16 идентификатора таблицы в ссылке.</summary>
    private const int LinkIndexOffset = 0x02;

    /// <summary>ID, которого нет в TOC шаговых копий.</summary>
    private const ushort MissingTableId = 0xfffe;

    /// <summary>Отсутствующая таблица OnFinishInput даёт предупреждение и пометку о непрочитанном событии.</summary>
    [Theory]
    [InlineData("29_triple_input.fwc")]
    [InlineData("30_triple_input_auth.fwc")]
    public void MissingFinishInputTable_PreservesOtherEvents(string step)
    {
        var source = StepCopies.RelativePath(StepCopies.GraphicProperties, step);
        var clean = FwxReader.Read(RepositoryPaths.InRepo(source));
        var obj = Assert.Single(clean.ScreenObjects, obj => obj.Name == "Graphic_InOut");
        var table = clean.FindTable(obj.Element.Table)!;
        var item = ElementLink.Item(clean, table, obj.Element.Index);
        var offset = LinkOffset(clean, item, FinishInputWord);
        Assert.Null(clean.FindTable(MissingTableId));
        var expected = new ScreenEventTexts(clean).Of(Field(clean, obj.Element));
        Assert.Equal(["Activate", "Deactivate", "Input finished"], expected.Select(e => e.Name));
        Assert.All(expected, e =>
        {
            Assert.True(e.IsRead);
            Assert.NotEmpty(e.Functions);
        });

        using var dir = new TestDirectory();
        var path = CorruptedCopy.U16(dir, source, item, offset, MissingTableId);
        var broken = FwxReader.Read(path);
        var actual = new ScreenEventTexts(broken).Of(Field(broken, obj.Element));

        Assert.Equal($"{table.Name} @ 0x{item.Offset:X}: запись {item.Index + 1}: таблицы 0x{MissingTableId:x} нет в TOC",
            Assert.Single(broken.Warnings));
        Assert.Equal(expected.Select(e => e.Name), actual.Select(e => e.Name));
        var finishInput = actual[2];
        Assert.False(finishInput.IsRead);
        Assert.Empty(finishInput.Functions);
        foreach (var (before, after) in expected.Take(2).Zip(actual))
        {
            Assert.True(after.IsRead);
            Assert.Equal(before.Functions.Select(ScreenEventsRunTests.Line), after.Functions.Select(ScreenEventsRunTests.Line));
        }
    }

    /// <summary>Индекс за последним элементом TIMER помечает Flashing как непрочитанное, сохраняя поля и свойства.</summary>
    [Theory]
    [InlineData("Graphic_InOut")]
    [InlineData("Graphic_Input")]
    [InlineData("Graphic_Output")]
    public void InvalidFlashingTimerIndex_PreservesOtherProperties(string name)
    {
        var source = StepCopies.RelativePath(StepCopies.GraphicProperties, "01_standard.fwc");
        var clean = FwxReader.Read(RepositoryPaths.InRepo(source));
        var obj = Assert.Single(clean.ScreenObjects, obj => obj.Name == name);
        var table = clean.FindTable(obj.Element.Table)!;
        var item = ElementLink.Item(clean, table, obj.Element.Index);
        var timer = clean.FindTable("TIMER")!;
        var offset = LinkOffset(clean, item, FlashingWord);
        Assert.Equal(timer.Id, clean.Binary.D2(item.Offset + offset));
        var expected = Field(clean, obj.Element);
        Assert.True(expected.Flashing);
        var invalidIndex = checked((ushort)timer.Entries);

        using var dir = new TestDirectory();
        var path = CorruptedCopy.U16(dir, source, item, offset + LinkIndexOffset, invalidIndex);
        var broken = FwxReader.Read(path);
        var actual = Field(broken, obj.Element);

        Assert.Equal($"TIMER @ 0x{timer.Offset:X}: объект {name} ссылается на элемент {invalidIndex + 1}, а элементов {timer.Entries}",
            Assert.Single(broken.Warnings));
        Assert.Equal(expected.Entries?.ToArray(), actual.Entries?.ToArray());
        Assert.Equal(expected with { Flashing = null, Entries = null, Events = null }, actual with { Entries = null, Events = null });
        Assert.Equal(clean.GraphicFields.Count, broken.GraphicFields.Count);
    }

    /// <summary>Найти начало единственной ссылки с заданным вторым служебным словом.</summary>
    /// <returns>Смещение ссылки от начала элемента.</returns>
    private static int LinkOffset(FwxDocument doc, TableItem item, int word)
    {
        var end = NamedElement.TryBodyOffset(doc.Binary, item)!.Value;
        var links = NamedElement.TryReferences(doc.Binary, item)!;
        var remaining = Assert.Single(Enumerable.Range(1, links.Count),
            count => ReferenceHeader.ReadSecondWord(doc.Binary, item.Offset + end, count) == word);
        return checked((int)end - remaining * ReferenceHeader.ReferenceSize);
    }

    /// <summary>Найти распознанное графическое поле по ссылке из экрана.</summary>
    /// <returns>Свойства поля в документе.</returns>
    private static GraphicFieldGeneral Field(FwxDocument doc, VarReference element) =>
        Assert.Single(doc.GraphicFields, field => field.Element == element);
}
