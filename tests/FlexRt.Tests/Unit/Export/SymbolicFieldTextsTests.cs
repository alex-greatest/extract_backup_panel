using FlexRt.Binary;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Unit.Export;

/// <summary>Форматирование General символического поля: режим, подписи TwoState и записи списка.</summary>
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
