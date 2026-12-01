using FlexRt.Binary;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Unit.Export;

/// <summary>Форматирование General, Appearance и образца холста символического поля.</summary>
public sealed class SymbolicFieldTextsTests
{
    /// <summary>Код языка English (United States).</summary>
    private const int English = 0x0409;

    /// <summary>Код языка Russian.</summary>
    private const int Russian = 0x0419;

    /// <summary>Подстановка списка в шаблоне TEXTCOMPOSER.</summary>
    private const string Placeholder = "\eT\u0001\u00ff";

    /// <summary>Подтверждённые режимы переводятся в названия TIA, неизвестный — в «?».</summary>
    [Theory]
    [InlineData(SymbolicFieldMode.Input, "Input")]
    [InlineData(SymbolicFieldMode.InputOutput, "Input/output")]
    [InlineData(SymbolicFieldMode.Output, "Output")]
    [InlineData(SymbolicFieldMode.TwoState, "Two states")]
    [InlineData(null, "?")]
    public void Mode_ReturnsTiaName(SymbolicFieldMode? mode, string expected)
    {
        Assert.Equal(expected, SymbolicFieldTexts.Mode(mode));
    }

    /// <summary>Непрочитанная подпись TwoState даёт «?» независимо от индекса строки.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void StateText_Unread_ReturnsQuestionMark(int? index)
    {
        var strings = Strings((English, 1, "Ready"));

        Assert.Equal("?", SymbolicFieldTexts.StateText(strings, English, index, read: false));
    }

    /// <summary>Прочитанная подпись TwoState берёт строку выбранного языка, при null — пусто.</summary>
    [Fact]
    public void StateText_Read_ReturnsLanguageTextOrEmpty()
    {
        var strings = Strings((English, 1, "Off"), (Russian, 1, "Выкл"));

        Assert.Equal("Off", SymbolicFieldTexts.StateText(strings, English, 1, read: true));
        Assert.Equal("Выкл", SymbolicFieldTexts.StateText(strings, Russian, 1, read: true));
        Assert.Equal("", SymbolicFieldTexts.StateText(strings, English, null, read: true));
    }

    /// <summary>Статическая запись списка возвращает текст строки или пустую строку без индекса.</summary>
    [Fact]
    public void EntryText_Static_ReturnsTextOrEmpty()
    {
        var strings = Strings((English, 2, "AUTO"));

        Assert.Equal("AUTO", SymbolicFieldTexts.EntryText(strings, English, new SymbolTextEntry(1, 1, 2)));
        Assert.Equal("", SymbolicFieldTexts.EntryText(strings, English, new SymbolTextEntry(0, 0, null)));
    }

    /// <summary>Динамический шаблон заменяет служебную подстановку на «[динамический текст]».</summary>
    [Fact]
    public void EntryText_DynamicTemplate_ReplacesPlaceholder()
    {
        var strings = Strings((English, 3, $"Step: {Placeholder}!"));
        var entry = new SymbolTextEntry(0, 0, 3, Dynamic: true);

        Assert.Equal("Step: [динамический текст]!", SymbolicFieldTexts.EntryText(strings, English, entry));
    }

    /// <summary>Динамическая запись без текста шаблона возвращает «[динамический текст]».</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void EntryText_DynamicWithoutTemplate_ReturnsFallback(int? index)
    {
        var strings = Strings((English, 4, ""));
        var entry = new SymbolTextEntry(0, 0, index, Dynamic: true);

        Assert.Equal("[динамический текст]", SymbolicFieldTexts.EntryText(strings, English, entry));
    }

    /// <summary>Отсутствующее в FWC имя списка обозначается единообразно.</summary>
    [Fact]
    public void ListNameAbsent_IsUnifiedNotInFile()
    {
        Assert.Equal("Нет в файле", SymbolicFieldTexts.ListNameAbsent);
    }

    /// <summary>Стиль рамки переводит подтверждённые коды 1, 2 и общий пунктир 3; прочие дают «не прочитано».</summary>
    [Theory]
    [InlineData(1, "Solid")]
    [InlineData(2, "Double line")]
    [InlineData(3, "Dash / Dot / DashDot / DashDotDot")]
    [InlineData(0, "не прочитано")]
    [InlineData(null, "не прочитано")]
    public void EdgeStyle_ReturnsExpectedText(int? code, string expected)
    {
        Assert.Equal(expected, SymbolicFieldTexts.EdgeStyle(code));
    }

    /// <summary>Заливка различает Solid, Transparent и отсутствие прочитанного стиля.</summary>
    [Fact]
    public void FillPattern_ReturnsSolidTransparentOrNotRead()
    {
        Assert.Equal("не прочитано", SymbolicFieldTexts.FillPattern(null));
        Assert.Equal("Solid", SymbolicFieldTexts.FillPattern(new ButtonFill(0xffffff, Transparent: false)));
        Assert.Equal("Transparent", SymbolicFieldTexts.FillPattern(new ButtonFill(0xffffff, Transparent: true)));
    }

    /// <summary>Образец TwoState берёт Text off на выбранном языке либо пустую строку при непрочитанных подписях.</summary>
    [Fact]
    public void Sample_TwoState_ReturnsOffTextOrEmpty()
    {
        var strings = Strings((English, 1, "Off"), (Russian, 1, "Выкл"));
        var read = Field(SymbolicFieldMode.TwoState) with { OffTextIndex = 1, StateTextsRead = true };
        var unread = Field(SymbolicFieldMode.TwoState) with { OffTextIndex = 1, StateTextsRead = false };

        Assert.Equal("Off", SymbolicFieldTexts.Sample(read, strings, English));
        Assert.Equal("Выкл", SymbolicFieldTexts.Sample(read, strings, Russian));
        Assert.Equal("Off", SymbolicFieldTexts.Sample(read, strings, null));
        Assert.Equal("", SymbolicFieldTexts.Sample(unread, strings, English));
    }

    /// <summary>Образец списка выбирает диапазон, покрывающий 0, затем запись по умолчанию, затем первую запись.</summary>
    [Fact]
    public void Sample_List_PrefersZeroThenDefaultThenFirst()
    {
        var strings = Strings((English, 1, "First"), (English, 2, "Zero"), (English, 3, "Default"));
        var withZero = Field(SymbolicFieldMode.InputOutput, [new SymbolTextEntry(5, 10, 1), new SymbolTextEntry(-2, 2, 2), new SymbolTextEntry(null, null, 3)]);
        var withDefault = Field(SymbolicFieldMode.Output, [new SymbolTextEntry(5, 10, 1), new SymbolTextEntry(null, null, 3)]);
        var firstOnly = Field(SymbolicFieldMode.Input, [new SymbolTextEntry(5, 10, 1), new SymbolTextEntry(11, 20, 2)]);
        var bitNumbers = Field(SymbolicFieldMode.InputOutput, [new SymbolTextEntry(0, null, 1), new SymbolTextEntry(5, null, 2)]) with { ListUsesBitNumbers = true };
        var bitNumbersDefault = Field(SymbolicFieldMode.InputOutput, [new SymbolTextEntry(0, null, 1), new SymbolTextEntry(null, null, 3)]) with { ListUsesBitNumbers = true };

        Assert.Equal("Zero", SymbolicFieldTexts.Sample(withZero, strings, English));
        Assert.Equal("Default", SymbolicFieldTexts.Sample(withDefault, strings, English));
        Assert.Equal("First", SymbolicFieldTexts.Sample(firstOnly, strings, English));
        Assert.Equal("First", SymbolicFieldTexts.Sample(bitNumbers, strings, English));
        Assert.Equal("Default", SymbolicFieldTexts.Sample(bitNumbersDefault, strings, English));
        Assert.Equal("", SymbolicFieldTexts.Sample(Field(SymbolicFieldMode.Output), strings, English));
        Assert.Equal("", SymbolicFieldTexts.Sample(withZero, Strings(), English));
    }

    /// <summary>Собрать минимальное <see cref="SymbolicFieldGeneral"/> для проверки форматирования образца.</summary>
    /// <returns>Модель символического поля.</returns>
    private static SymbolicFieldGeneral Field(SymbolicFieldMode mode, IReadOnlyList<SymbolTextEntry>? entries = null) =>
        new(new VarReference(0, 0), mode, null, false, null, null, entries is not null, entries);

    /// <summary>Собрать <see cref="LanguageStrings"/> из набора строк без двоичного файла.</summary>
    /// <returns>Индекс строк по языку и номеру.</returns>
    private static LanguageStrings Strings(params (int Language, int Index, string Text)[] rows)
    {
        var doc = new FwxDocument
        {
            Binary = new FwxBinary([]),
            Header = new FwxHeader(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
        };
        foreach (var (language, index, text) in rows)
        {
            doc.Strings.Add(new LangString(index, language, text, 0));
        }
        return LanguageStrings.Of(doc);
    }
}
