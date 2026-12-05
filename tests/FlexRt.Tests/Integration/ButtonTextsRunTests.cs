using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>Строки вкладки Texts кнопки в шаговых компиляциях Project1 и образце A603A0097.</summary>
public sealed class ButtonTextsRunTests
{
    /// <summary>Шаговые компиляции кнопок Project1 (TIA V21, TP700 Comfort).</summary>
    private const string ButtonSteps = "data/real/steps-buttons";

    /// <summary>У VIEW_STATEBUTTO читаются обе разные подписи и Tooltip, привязанный к записи кнопки.</summary>
    [Fact]
    public void Texts_ReadsBothCaptionsAndStateButtonTooltip()
    {
        var doc = FwxReader.Read(StepCopies.Path(ButtonSteps, "texts/00_graphic_and_text_tooltip.fwc"));
        var (obj, button) = FindButton(doc, "Root screen");
        var tooltips = new ScreenObjectTooltips(doc);
        var rows = new ButtonTexts(doc).TextRows(button, obj.Name, tooltips);

        Assert.Equal("VIEW_STATEBUTTO", obj.Table);
        Assert.Equal(["Button_1\\Text OFF", "Button_1\\Text ON", "Button_1\\Tooltip"], rows.Select(row => row.Reference));
        Assert.Equal(["BTN_RELEASED_01"], rows[0].Values);
        Assert.Equal(["BTN_PRESSED_02"], rows[1].Values);
        Assert.Equal(["TextsProbe_GraphicAndText_HelpText_571"], rows[2].Values);
        Assert.Equal("", tooltips.Text(button.Element, 0x409));
    }

    /// <summary>Общая подпись обоих состояний даёт две отдельные строки с переводами в порядке языков Runtime.</summary>
    [Fact]
    public void Texts_KeepsBothReferencesForSharedMultilingualCaption()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/a603/pdata.fwc"));
        var (obj, button) = FindButton(doc, "002_NEXT_STEP");
        var rows = new ButtonTexts(doc).TextRows(button, obj.Name, new ScreenObjectTooltips(doc));

        Assert.NotNull(button.Off.TextIndex);
        Assert.Equal(button.Off.TextIndex, button.On.TextIndex);
        Assert.Equal(["Button_1\\Text OFF", "Button_1\\Text ON"], rows.Select(row => row.Reference));
        Assert.All(rows, row => Assert.Equal(["NEXT STEP", "СЛЕДУЮЩИЙ ШАГ", "NASTĘPNY KROK"], row.Values));
    }

    /// <summary>Для невидимой кнопки и кнопки со списком без подсказки строки отсутствуют.</summary>
    [Theory]
    [InlineData("batch/14_invisible.fwc", ButtonMode.Invisible)]
    [InlineData("batch2/23_textlist_two.fwc", ButtonMode.TextList)]
    [InlineData("batch3/30_graphiclist.fwc", ButtonMode.GraphicList)]
    public void Texts_OmitsAbsentRows(string step, ButtonMode mode)
    {
        var doc = FwxReader.Read(StepCopies.Path(ButtonSteps, step));
        var (obj, button) = FindButton(doc, "Root screen");

        Assert.Equal(mode, button.Mode);
        Assert.Empty(new ButtonTexts(doc).TextRows(button, obj.Name, new ScreenObjectTooltips(doc)));
    }

    /// <summary>Найти Button_1 на указанном экране и получить прочитанную модель кнопки.</summary>
    /// <returns>Объект экрана и его настройки.</returns>
    private static (ScreenObject Object, ButtonGeneral Button) FindButton(FwxDocument doc, string screenName)
    {
        var screen = Assert.Single(doc.Screens, screen => screen.Name == screenName);
        var obj = Assert.Single(doc.ScreenObjects, obj => obj.ScreenIndex == screen.Index && obj.Name == "Button_1");
        var button = Assert.Single(doc.Buttons, button => button.Element == obj.Element);
        return (obj, button);
    }
}
