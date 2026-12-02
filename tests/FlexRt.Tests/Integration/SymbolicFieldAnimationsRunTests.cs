using System.Xml.Linq;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Анимации символического поля (Appearance, Visibility, Control enable, Movements), мультиплексированные теги
/// VARLIST и элементы массивов ARRAYELEMENT на реальных сборках TIA V21 (TP700/TP1900 Comfort), а также деградация
/// при повреждённых записях VIEW_DARK, ADAPTDYNATTRIBU и ARRAYELEMENT.
/// </summary>
public sealed class SymbolicFieldAnimationsRunTests
{
    /// <summary>Число ссылок в заголовке элемента для имитации выхода за границы записи.</summary>
    private const uint CorruptReferenceCount = 0x99;

    /// <summary>Смещение роли первой ссылки условия в VIEW_DARK: 0x08 + 0x06.</summary>
    private const int DarkLinkRoleOffset = 0x0e;

    /// <summary>Несуществующий код роли условия в VIEW_DARK для проверки предупреждения.</summary>
    private const ushort InvalidConditionRole = 0x77;

    /// <summary>Смещение счётчика ссылок в заголовке элемента.</summary>
    private const int ReferenceCountOffset = 0x04;

    /// <summary>Смещение Id таблицы первой ссылки в заголовке элемента.</summary>
    private const int FirstLinkTableOffset = 0x08;

    /// <summary>Несуществующий Id таблицы в TOC для имитации битой ссылки.</summary>
    private const ushort InvalidTableId = 0x7fff;

    /// <summary>
    /// A603A0097 (TP1900 Comfort, V21): у 13 из 19 символических полей (<c>VIEW_OUT</c>) читается Appearance
    /// с диапазонами и именем тега без предупреждений; у остальных шести анимаций нет.
    /// </summary>
    [Fact]
    public void A603_ReadsSymbolicFieldAppearanceAnimations()
    {
        var doc = SymbolicFieldSteps.A603.Value;

        Assert.Empty(doc.Warnings);
        Assert.Equal(19, doc.SymbolicFields.Count);
        var allAnimations = doc.SymbolicFields.Select(field => doc.ObjectAnimations[field.Element]).ToList();
        var animated = allAnimations.Where(anim => anim.Appearance is not null).ToList();
        Assert.Equal(13, animated.Count);
        foreach (var anim in animated)
        {
            Assert.NotNull(anim.Appearance!.Tag);
            Assert.NotNull(anim.Appearance.Ranges);
            Assert.NotEmpty(anim.Appearance.Ranges);
        }
        foreach (var anim in allAnimations)
        {
            Assert.Empty(anim.Conditions);
            Assert.Empty(anim.Movements);
        }
    }

    /// <summary>
    /// Сводный экран <c>90_ui_animations.fwc</c>: все 7 символических полей всех четырёх режимов на Root screen
    /// (включая поле без тега, теги ПЛК, Control enable в Output и сочетание с Flash on limit violation) совпадают
    /// с readback XML TIA без предупреждений.
    /// </summary>
    [Fact]
    public void UiScreen_MatchesReadbackXmlAcrossAllFourModes()
    {
        var fwc = StepCopies.Path(StepCopies.SymbolicAnimationsUi, "90_ui_animations.fwc");
        var xml = StepCopies.Path(StepCopies.SymbolicAnimationsUi, "90_ui_animations_readback.xml");
        var doc = FwxReader.Read(fwc);

        Assert.Empty(doc.Warnings);
        var names = ObjectNames(doc);
        var fields = doc.SymbolicFields.ToDictionary(field => names[field.Element]);
        var xmlItems = XDocument.Load(xml).Descendants("Hmi.Screen.SymbolicIOField").ToList();
        Assert.Equal(7, xmlItems.Count);

        foreach (var element in xmlItems)
        {
            var attrs = SymbolicFieldSteps.AttributesOf(element);
            var field = fields[attrs["ObjectName"]];
            var objList = element.Element("ObjectList")!;
            var processProperty = objList.Elements("Hmi.Screen.Property")
                .FirstOrDefault(prop => prop.Element("AttributeList")?.Element("Name")?.Value == "ProcessValue");
            var xmlTag = processProperty is null ? null : SymbolicFieldAnimationXmlAssert.TagName(processProperty);
            Assert.Equal(xmlTag, field.Tag);

            Assert.Equal(attrs["FlashingOnLimitViolation"] == "true", field.FlashOnLimit == LimitFlashing.On);
            var animations = objList.Elements().Where(item => item.Attribute("CompositionName")?.Value == "Animations").ToList();
            var actual = doc.ObjectAnimations[field.Element];
            SymbolicFieldAnimationXmlAssert.AssertAppearance(animations, actual.Appearance);
            SymbolicFieldAnimationXmlAssert.AssertConditions(animations, actual.Conditions);
            SymbolicFieldAnimationXmlAssert.AssertMovements(attrs, animations, actual.Movements);
        }
    }

    /// <summary>
    /// Мультиплексированные теги VARLIST (<c>MuxDInt</c> со знаковыми границами и <c>MuxUInt</c> с беззнаковыми):
    /// Appearance (Range и Single bit), Visibility, Control enable, Direct (двух- и одноосевой) и Diagonal movement
    /// читаются для Symbolic I/O field, I/O field и Button; сосуществование с Flash on limit violation сохраняется.
    /// </summary>
    [Fact]
    public void MultiplexedTags_ReadAppearanceConditionsAndMovements()
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.MultiplexAnimations, "mux_animations.fwc"));
        Assert.Empty(doc.Warnings);

        var names = ObjectNames(doc);
        var sym = doc.SymbolicFields
            .Where(field => names[field.Element].StartsWith("Mux", StringComparison.Ordinal))
            .ToDictionary(field => names[field.Element]);
        var io = doc.IoFields.Single(field => names[field.Element] == "MuxIo_DInt");
        var button = doc.Buttons.Single(item => names[item.Element] == "MuxBtn_UInt");

        var inOut = sym["MuxSym_InOut_DInt"];
        var inOutAnim = doc.ObjectAnimations[inOut.Element];
        Assert.Equal("MuxDInt", inOut.Tag);
        Assert.Equal("MuxDInt", inOutAnim.Appearance?.Tag);
        Assert.Equal((-20L, -5L, 1), (inOutAnim.Appearance!.Ranges![0].From, inOutAnim.Appearance.Ranges[0].To, inOutAnim.Appearance.Ranges[0].Flashing));
        Assert.Contains(inOutAnim.Conditions, c => c is { Kind: FieldConditionKind.Visibility, Tag: "MuxDInt", From: -10, To: 25, Active: true });
        Assert.Contains(inOutAnim.Conditions, c => c is { Kind: FieldConditionKind.ControlEnable, Tag: "MuxUInt", Bit: 3, Active: false });
        Assert.Single(inOutAnim.Movements, m => m is { Direct: false, TagX: "MuxDInt", From: -5, To: 50 });

        var outputAnim = doc.ObjectAnimations[sym["MuxSym_Output_UInt"].Element];
        Assert.Equal("MuxUInt", outputAnim.Appearance?.Tag);
        Assert.Equal((40000L, 65000L, 2), (outputAnim.Appearance!.Ranges![1].From, outputAnim.Appearance.Ranges[1].To, outputAnim.Appearance.Ranges[1].Flashing));
        Assert.Single(outputAnim.Movements, m => m is { Direct: true, TagX: "MuxDInt", TagY: "MuxUInt" });

        var stateAnim = doc.ObjectAnimations[sym["MuxSym_State_Bit"].Element];
        Assert.Equal(("MuxDInt", 4, 2), (stateAnim.Appearance?.Tag, stateAnim.Appearance?.Bit, stateAnim.Appearance?.Ranges?.Count));

        var ioAnim = doc.ObjectAnimations[io.Element];
        Assert.Equal(("MuxDInt", -15L), (ioAnim.Appearance?.Tag, ioAnim.Appearance?.Ranges?[0].From));
        Assert.Single(ioAnim.Conditions, c => c is { Kind: FieldConditionKind.Visibility, Tag: "MuxUInt", Active: false });
        var buttonAnim = doc.ObjectAnimations[button.Element];
        Assert.Equal(("MuxUInt", 10L), (buttonAnim.Appearance?.Tag, buttonAnim.Appearance?.Ranges?[0].From));
        Assert.Single(buttonAnim.Movements, m => m is { Direct: true, TagX: "MuxUInt", TagY: "MuxDInt" });

        var singleAxis = FwxReader.Read(StepCopies.Path(StepCopies.AnimationLimits, "05_mux_single_axis_direct.fwc"));
        Assert.Empty(singleAxis.Warnings);
        var axisNames = ObjectNames(singleAxis);
        var byAxis = singleAxis.SymbolicFields.ToDictionary(field => axisNames[field.Element]);
        Assert.Single(singleAxis.ObjectAnimations[byAxis["Sym_MuxDirect_X"].Element].Movements, m => m is { Direct: true, TagX: "MuxDInt", TagY: null });
        Assert.Single(singleAxis.ObjectAnimations[byAxis["Sym_MuxDirect_Y"].Element].Movements, m => m is { Direct: true, TagX: null, TagY: "MuxUInt" });

        AssertMuxAppearanceWithLimitFlash("08_mux_appearance.fwc", LimitFlashing.Off);
        AssertMuxAppearanceWithLimitFlash("09b_mux_appearance_on.fwc", LimitFlashing.On);
    }

    /// <summary>
    /// Элементы массива ARRAYELEMENT (<c>ArrInt[2..4]</c>): читаются в ProcessValue, Appearance, Visibility,
    /// Control enable, Direct movement и Diagonal movement без предупреждений.
    /// </summary>
    [Fact]
    public void ArrayElements_ReadProcessValueAndAllAnimations()
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.ArrayElementAnimations, "03_arr_elements.fwc"));
        Assert.Empty(doc.Warnings);

        var names = ObjectNames(doc);
        var fields = doc.SymbolicFields.ToDictionary(field => names[field.Element]);
        var inOut = fields["Sym_Arr_InOut"];
        var inOutAnim = doc.ObjectAnimations[inOut.Element];
        Assert.Equal("ArrInt[2]", inOut.Tag);
        Assert.Equal(("ArrInt[2]", -5L, 5L, 1),
            (inOutAnim.Appearance?.Tag, inOutAnim.Appearance?.Ranges?[0].From, inOutAnim.Appearance?.Ranges?[0].To, inOutAnim.Appearance?.Ranges?[0].Flashing));
        Assert.Contains(inOutAnim.Conditions, c => c is { Kind: FieldConditionKind.Visibility, Tag: "ArrInt[2]", From: 0, To: 10, Active: true });
        Assert.Contains(inOutAnim.Conditions, c => c is { Kind: FieldConditionKind.ControlEnable, Tag: "ArrInt[4]", From: 1, To: 5, Active: false });
        Assert.Single(inOutAnim.Movements, m => m is { Direct: true, TagX: "ArrInt[2]", TagY: "ArrInt[4]" });

        var diag = fields["Sym_Arr_Out_Diag"];
        Assert.Equal("ArrInt[4]", diag.Tag);
        Assert.Single(doc.ObjectAnimations[diag.Element].Movements, m => m is { Direct: false, TagX: "ArrInt[3]", From: 0, To: 50, EndX: 80, EndY: 100 });
    }

    /// <summary>
    /// Повреждённые записи VIEW_DARK, ADAPTDYNATTRIBU и ARRAYELEMENT дают предупреждение с таблицей и смещением
    /// и сохраняют символическое поле и его остальные свойства.
    /// </summary>
    [Fact]
    public void DamagedAnimationRecords_WarnAndPreserveSymbolicFields()
    {
        var uiStep = StepCopies.RelativePath(StepCopies.SymbolicAnimationsUi, "90_ui_animations.fwc");
        using (var dir = new TestDirectory())
        {
            var (badDark, _) = CorruptedCopy.U16(dir, uiStep, "VIEW_DARK", 6, DarkLinkRoleOffset, InvalidConditionRole);
            var darkDoc = FwxReader.Read(badDark);
            Assert.Contains(darkDoc.Warnings, w => w.Contains("VIEW_DARK", StringComparison.Ordinal) && w.Contains("0x77", StringComparison.Ordinal));
            Assert.Equal(8, darkDoc.SymbolicFields.Count);
        }
        using (var dir = new TestDirectory())
        {
            var (badDyn, _) = CorruptedCopy.U32(dir, uiStep, "ADAPTDYNATTRIBU", 0, ReferenceCountOffset, CorruptReferenceCount);
            var affected = AssertUnreadAppearance(FwxReader.Read(badDyn), "ADAPTDYNATTRIBU", "SymAnim_InOut_All");
            Assert.Equal(2, affected.Conditions.Count);
            Assert.Single(affected.Movements);
        }
        var arrStep = StepCopies.RelativePath(StepCopies.ArrayElementAnimations, "03_arr_elements.fwc");
        using (var dir = new TestDirectory())
        {
            var (badArr, _) = CorruptedCopy.U16(dir, arrStep, "ARRAYELEMENT", 0, FirstLinkTableOffset, InvalidTableId);
            AssertUnreadAppearance(FwxReader.Read(badArr), "ARRAYELEMENT", "Sym_Arr_InOut");
        }
    }

    /// <summary>Проверить предупреждение о повреждённой Appearance и состояние <c>Ranges == null</c> у выбранного поля.</summary>
    /// <returns>Анимации затронутого символического поля.</returns>
    private static ScreenObjectAnimations AssertUnreadAppearance(FwxDocument doc, string tableName, string fieldName)
    {
        Assert.Contains(doc.Warnings, w =>
            w.Contains(tableName, StringComparison.Ordinal) && w.Contains("Appearance не прочитана", StringComparison.Ordinal));
        var names = ObjectNames(doc);
        var anim = doc.ObjectAnimations[doc.SymbolicFields.Single(field => names[field.Element] == fieldName).Element];
        Assert.NotNull(anim.Appearance);
        Assert.Null(anim.Appearance.Ranges);
        return anim;
    }

    /// <summary>Проверить совместное чтение Appearance (VARLIST) и Flash on limit violation у I/O field <c>MuxFlash</c>.</summary>
    private static void AssertMuxAppearanceWithLimitFlash(string stepFile, LimitFlashing expectedFlash)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.IoFieldMuxAppearance, stepFile));
        Assert.Empty(doc.Warnings);
        var names = ObjectNames(doc);
        var field = doc.IoFields.Single(item => names[item.Element] == "MuxFlash");
        var anim = doc.ObjectAnimations[field.Element];
        Assert.Equal("MuxProbe", field.Tag);
        Assert.Equal(expectedFlash, field.FlashOnLimit);
        Assert.Equal("MuxProbe", anim.Appearance?.Tag);
        Assert.Equal(2, anim.Appearance?.Ranges?.Count);
        Assert.Equal((0L, 5L), (anim.Appearance!.Ranges![0].From, anim.Appearance.Ranges[0].To));
        Assert.Equal((10L, 15L), (anim.Appearance.Ranges[1].From, anim.Appearance.Ranges[1].To));
    }

    /// <summary>Построить словарь имён объектов экрана по ссылке на элемент без повторных линейных поисков.</summary>
    /// <returns>Словарь ссылка на элемент → имя объекта.</returns>
    private static Dictionary<VarReference, string> ObjectNames(FwxDocument doc) =>
        doc.ScreenObjects.DistinctBy(obj => obj.Element).ToDictionary(obj => obj.Element, obj => obj.Name);
}
