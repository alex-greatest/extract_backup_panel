using FlexRt.Export.ScreenEvents;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// События Symbolic I/O field против обратного XML TIA (Project1, V21, TP700 Comfort): все 4 режима, списки,
/// Authorization (различение SECURITY_MONITO → SYMB и Change), VB-скрипты, функции OnFinishInput, PLC-функции,
/// образец <c>samples/pdata.fwc</c> и повреждённые записи.
/// </summary>
public sealed class SymbolicFieldEventsRunTests
{
    /// <summary>Индекс события Activate в списке событий Symbolic I/O field.</summary>
    private const int ActivateIndex = 0;

    /// <summary>Индекс события Deactivate в списке событий Symbolic I/O field.</summary>
    private const int DeactivateIndex = 1;

    /// <summary>Индекс события Change в списке событий Symbolic I/O field.</summary>
    private const int ChangeIndex = 2;

    /// <summary>Индекс события Input finished в списке событий Symbolic I/O field.</summary>
    private const int InputFinishedIndex = 3;

    /// <summary>Ожидаемые подписи четырёх событий Symbolic I/O field, как в интерфейсе TIA.</summary>
    private static readonly string[] ExpectedTitles = ["Activate", "Deactivate", "Change", "Input finished"];

    /// <summary>Шаги InOutput и Input: события, порядок функций, повторы, Authorization и крайние случаи совпадают с XML.</summary>
    [Theory]
    [InlineData(StepCopies.SymbolicEvents, "00_combo_base")]
    [InlineData(StepCopies.SymbolicEvents, "01_combo_activate")]
    [InlineData(StepCopies.SymbolicEvents, "02_combo_deactivate")]
    [InlineData(StepCopies.SymbolicEvents, "03_combo_change")]
    [InlineData(StepCopies.SymbolicEvents, "04_combo_finishinput")]
    [InlineData(StepCopies.SymbolicEvents, "05_combo_all4_single")]
    [InlineData(StepCopies.SymbolicEvents, "06_combo_all4_lists")]
    [InlineData(StepCopies.SymbolicEvents, "07_combo_all4_auth")]
    [InlineData(StepCopies.SymbolicEvents, "08_combo_all4_disabled")]
    [InlineData(StepCopies.SymbolicEvents, "09_combo_empty_events")]
    [InlineData(StepCopies.SymbolicEvents, "10_combo_no_tag_all4")]
    [InlineData(StepCopies.SymbolicEvents, "20_input_base")]
    [InlineData(StepCopies.SymbolicEvents, "21_input_all4")]
    [InlineData(StepCopies.SymbolicEvents, "22_input_all4_auth")]
    [InlineData(StepCopies.SymbolicEventsEdge, "E1_auth_no_events")]
    [InlineData(StepCopies.SymbolicEventsEdge, "E2_auth_no_tag_all4")]
    [InlineData(StepCopies.SymbolicEventsEdge, "E3_tabindex_neg1")]
    [InlineData(StepCopies.SymbolicEventsEdge, "E4_combined_anim_limits_flash_auth_events")]
    [InlineData(StepCopies.SymbolicEventsEdge, "E5_singlebit_all4")]
    public void ComboAndInputSteps_EventsMatchTiaXml(string folder, string step)
    {
        var (doc, field) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(folder, $"{step}.fwc"), "InOutput");
        var (tia, _) = SymbolicFieldSteps.ReadSymbolicXml(StepCopies.Path(folder, $"{step}_readback.xml"));
        var events = new ScreenEventTexts(doc).Of(field);

        Assert.Equal(ExpectedTitles, events.Select(e => e.Name));
        foreach (var actual in events)
        {
            var xmlName = actual.Name == "Input finished" ? "OnFinishInput" : actual.Name;
            var expectedEvent = tia.Element("ObjectList")!.Elements("Hmi.Event.Event")
                .SingleOrDefault(e => e.Element("AttributeList")!.Element("Name")!.Value == xmlName);
            Assert.True(actual.IsRead, $"{step}: {actual.Name}");
            Assert.Equal(IoFieldEventsRunTests.ExpectedFunctions(expectedEvent), actual.Functions.Select(IoFieldEventsRunTests.Line));
        }
    }

    /// <summary>Click сохраняется в XML, но в FWC не попадает и не показывается.</summary>
    [Fact]
    public void ClickProbe_NotCompiledIntoFwc()
    {
        var (doc, field) = SymbolicFieldSteps.ReadTemplateField(
            StepCopies.Path(StepCopies.SymbolicEvents, "11_combo_probe_click.fwc"), "InOutput");

        Assert.Empty(field.Events ?? []);
        Assert.All(new ScreenEventTexts(doc).Of(field), e => Assert.Empty(e.Functions));
    }

    /// <summary>Режимы Output и TwoState: события остаются в XML, но компилятор TIA их в FWC не записывает.</summary>
    [Theory]
    [InlineData("30_output_base", "Output", SymbolicFieldMode.Output)]
    [InlineData("31_output_all4", "Output", SymbolicFieldMode.Output)]
    [InlineData("32_output_all4_auth", "Output", SymbolicFieldMode.Output)]
    [InlineData("40_state_base", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("41_state_activate", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("42_state_deactivate", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("43_state_change", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("44_state_finishinput", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("45_state_all4_lists", "TwoState", SymbolicFieldMode.TwoState)]
    [InlineData("46_state_all4_auth", "TwoState", SymbolicFieldMode.TwoState)]
    public void OutputAndTwoState_HaveNoEventsInFwc(string step, string xmlMode, SymbolicFieldMode expectedMode)
    {
        var (_, field) = SymbolicFieldSteps.ReadTemplateField(
            StepCopies.Path(StepCopies.SymbolicEvents, $"{step}.fwc"), xmlMode);

        Assert.Equal(expectedMode, field.Mode);
        Assert.Null(field.Events);
    }

    /// <summary>VB-скрипты читаются на всех событиях, включая Input finished (w1 = 0x5f) и под Authorization.</summary>
    [Fact]
    public void VbScripts_OnFinishInputAndAuthorization_ReadByCatalogName()
    {
        var onFinishEvents = TemplateEvents(StepCopies.SymbolicEventsVb, "VB02_onfinish_vb.fwc");
        Assert.Equal(["SymProbeSub"], onFinishEvents[InputFinishedIndex].Functions.Select(IoFieldEventsRunTests.Line));

        var authEvents = TemplateEvents(StepCopies.SymbolicEventsVb, "VB03_auth_vb.fwc");
        Assert.Equal(["SymProbeSmartTag"], authEvents[ActivateIndex].Functions.Select(IoFieldEventsRunTests.Line));
        Assert.Equal(["SymProbeSub"], authEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));
    }

    /// <summary>Все 19 проверенных системных функций Input finished и общие PLC-функции (SetPLCMode, GetPLCMode, SetPLCDateTime).</summary>
    [Fact]
    public void OnFinishInputAndPlcFunctions_ReadWithNamesAndParameters()
    {
        var ofAEvents = TemplateEvents(StepCopies.SymbolicEventsFunctions, "onfinish/OF01a_10.fwc");
        Assert.Equal(
        [
            "ActivateScreen", "ActivateScreenByNumber", "ActivatePreviousScreen",
            "ShowPopupScreen", "ShowPopupScreenSizable", "ShowSlideInScreen",
            "SetBitInTag", "ResetBitInTag", "InvertBitInTag", "SetBit"
        ], ofAEvents[InputFinishedIndex].Functions.Select(f => f.Name));

        var ofBEvents = TemplateEvents(StepCopies.SymbolicEventsFunctions, "onfinish/OF01b_09.fwc");
        Assert.Equal(
        [
            "ResetBit", "InvertBit", "SetTag", "IncreaseTag", "DecreaseTag",
            "SetBrightness", "GetBrightness", "ShiftAndMask", "LookupText"
        ], ofBEvents[InputFinishedIndex].Functions.Select(f => f.Name));

        var setModeEvents = TemplateEvents(StepCopies.SymbolicEventsFunctions, "candidates/C01_SetPlcMode.fwc");
        Assert.Equal(["SetPLCMode Connection=HMI_Connection_1 Mode=4"],
            setModeEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));

        var getModeEvents = TemplateEvents(StepCopies.SymbolicEventsFunctions, "candidates/C02_GetPlcMode.fwc");
        Assert.Equal(["GetPLCMode Connection=HMI_Connection_1 Mode (Output)=Tag_Int"],
            getModeEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));

        var setTimeEvents = TemplateEvents(StepCopies.SymbolicEventsFunctions, "candidates/C03_SetPlcDateTime.fwc");
        Assert.Equal(["SetPLCDateTime Connection=HMI_Connection_1 Time=0"],
            setTimeEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));
    }

    /// <summary>Реальный образец <c>samples/pdata.fwc</c>: Symbolic_IO_Field_Screen имеет Change → ActivateScreenByNumber.</summary>
    [Fact]
    public void SamplePdata_SymbolicScreenSelector_ReadsChangeEvent()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/pdata.fwc"));
        Assert.Empty(doc.Warnings);
        var field = SymbolicFieldSteps.ByName(doc, "Symbolic_IO_Field_Screen", SymbolicFieldMode.InputOutput);
        var events = new ScreenEventTexts(doc).Of(field);

        Assert.Equal(ExpectedTitles, events.Select(e => e.Name));
        Assert.Empty(events[ActivateIndex].Functions);
        Assert.Empty(events[DeactivateIndex].Functions);
        Assert.Equal(["ActivateScreenByNumber Screen number=Tag_ScreenNumber Object number=0"],
            events[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));
        Assert.Empty(events[InputFinishedIndex].Functions);
    }

    /// <summary>Повреждение одной функции или ADAPTDEMULTIPLE сохраняет поле и остальные события.</summary>
    [Fact]
    public void CorruptedFunctionAndAdapter_PreserveOtherEvents()
    {
        const string listStep = "06_combo_all4_lists.fwc";
        var (_, sourceListField) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(StepCopies.SymbolicEvents, listStep), "InOutput");
        var firstChange = sourceListField.Events!.Single(e => e.Kind == ObjectEventKind.Change).Functions![0].Element;
        using var dir = new TestDirectory();
        var (brokenFuncFile, funcItem) = CorruptedCopy.U32(dir, StepCopies.RelativePath(StepCopies.SymbolicEvents, listStep), "FUNC_BIT", firstChange.Index, 0x00, 7);
        var (brokenFuncDoc, brokenFuncField) = SymbolicFieldSteps.ReadTemplateField(brokenFuncFile, "InOutput", allowWarnings: true);
        var brokenFuncEvents = new ScreenEventTexts(brokenFuncDoc).Of(brokenFuncField);

        Assert.Equal([$"FUNC_BIT @ 0x{funcItem.Offset:X}: запись {firstChange.Index + 1}: первое слово 7, ожидалось 1"], brokenFuncDoc.Warnings);
        Assert.Equal([ScreenEventTexts.NotRead, "ResetBit Tag=Bool_I0_0", "InvertBit Tag=Bool_I0_0"], brokenFuncEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));
        Assert.Equal(3, brokenFuncEvents[ActivateIndex].Functions.Count);
        Assert.Equal(2, brokenFuncEvents[DeactivateIndex].Functions.Count);
        Assert.Equal(2, brokenFuncEvents[InputFinishedIndex].Functions.Count);

        const string singleStep = "05_combo_all4_single.fwc";
        var (singleDoc, singleField) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(StepCopies.SymbolicEvents, singleStep), "InOutput");
        var demuxTable = singleDoc.FindTable("ADAPTDEMULTIPLE")!;
        var comboTable = singleDoc.FindTable("VIEW_COMBOBOX")!;
        var item = FwxReader.Item(singleDoc.Binary, comboTable, singleField.Element.Index);
        var demuxLink = NamedElement.TryReferences(singleDoc.Binary, item)!.First(r => r.Table == demuxTable.Id);
        var demuxItem = FwxReader.Item(singleDoc.Binary, demuxTable, demuxLink.Index);
        var (demuxEnd, _) = ReferenceHeader.Read(singleDoc.Binary, demuxItem, demuxTable.Name);
        using var demuxDir = new TestDirectory();
        var (brokenDemuxFile, _) = CorruptedCopy.U32(demuxDir, StepCopies.RelativePath(StepCopies.SymbolicEvents, singleStep), "ADAPTDEMULTIPLE", demuxLink.Index, (int)demuxEnd, 7);
        var (brokenDemuxDoc, brokenDemuxField) = SymbolicFieldSteps.ReadTemplateField(brokenDemuxFile, "InOutput", allowWarnings: true);
        var brokenDemuxEvents = new ScreenEventTexts(brokenDemuxDoc).Of(brokenDemuxField);

        Assert.Single(brokenDemuxDoc.Warnings);
        Assert.Contains("значение 7 не 0 и не 1", brokenDemuxDoc.Warnings[0]);
        Assert.Equal(["InvertBit Tag=Bool_I0_0"], brokenDemuxEvents[ChangeIndex].Functions.Select(IoFieldEventsRunTests.Line));
        Assert.Equal(["SetBit Tag=Bool_I1_5"], brokenDemuxEvents[InputFinishedIndex].Functions.Select(IoFieldEventsRunTests.Line));
    }

    /// <summary>Прочитать события поля InOutput в шаблоне по папке и относительному имени шага.</summary>
    /// <returns>Четыре события в порядке интерфейса TIA.</returns>
    private static IReadOnlyList<ScreenEventView> TemplateEvents(string folder, string stepFile)
    {
        var (doc, field) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(folder, stepFile), "InOutput");
        return new ScreenEventTexts(doc).Of(field);
    }
}
