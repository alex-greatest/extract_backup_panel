using System.Xml.Linq;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>General графического поля на шаговых компиляциях Project1 (TIA V21, TP700 Comfort).</summary>
public sealed class GraphicFieldRunTests
{
    /// <summary>Первый файл в PICTURE: Off в паре, единственная картинка на шагах 17 и 18.</summary>
    private const string FirstPicture = "PICTURE_1.png";

    /// <summary>Второй файл в PICTURE: On в контрольных списках и в паре состояний.</summary>
    private const string SecondPicture = "PICTURE_2.png";

    /// <summary>Режим, тег, список, номер бита и картинки состояний совпадают с обратным экспортом TIA.</summary>
    [Theory]
    [InlineData("00_baseline")]
    [InlineData("02_list")]
    [InlineData("03_tag_list")]
    [InlineData("04_input")]
    [InlineData("05_output")]
    [InlineData("06_state")]
    [InlineData("08_state_on")]
    [InlineData("09_state_pictures")]
    [InlineData("14_bit_zero", 0)]
    [InlineData("15_bit_five", 5)]
    [InlineData("17_only_off")]
    [InlineData("18_only_on")]
    [InlineData("19_bit_output", 5)]
    [InlineData("20_bit_input", 5)]
    public void General_MatchesTiaReadback(string step, int? bitNumber = null)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.GraphicGeneral, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);
        var field = Assert.Single(doc.GraphicFields);
        var readback = XDocument.Load(StepCopies.Path(StepCopies.GraphicGeneral, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.GraphicIOField").Single();
        var attrs = readback.Element("AttributeList")!;
        var mode = (string?)attrs.Element("Mode") == "InOutput"
            ? GraphicFieldMode.InputOutput
            : Enum.Parse<GraphicFieldMode>(attrs.Element("Mode")!.Value);

        Assert.Contains(doc.ScreenObjects, obj => obj.Element == field.Element && obj.Name == attrs.Element("ObjectName")!.Value);
        Assert.Equal(mode, field.Mode);
        Assert.Equal(bitNumber, field.BitNumber);
        Assert.Equal(readback.Descendants("PictureList").Any(), field.HasList);
        Assert.Equal(readback.Descendants("Tag").SingleOrDefault()?.Element("Name")?.Value, field.Tag);

        var pictures = new ButtonTexts(doc);
        if (field.HasList)
        {
            CheckList(field, pictures, [(0, 0, FirstPicture), (1, 1, SecondPicture)]);
        }
        else
        {
            Assert.Null(field.Entries);
        }
        CheckStates(field, readback, pictures);
    }

    /// <summary>Список сохраняет картинки отрицательных диапазонов, записи по умолчанию и битов.</summary>
    [Theory]
    [InlineData("29_signed", false)]
    [InlineData("30_fallback", false)]
    [InlineData("31_binary", true)]
    public void General_ReadsGraphicListKeysAndPictures(string step, bool bitNumbers)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.GraphicGeneral, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);
        var field = Assert.Single(doc.GraphicFields);
        Assert.Equal(bitNumbers, field.ListUsesBitNumbers);
        (long? From, long? To, string Picture)[] entries = step switch
        {
            "29_signed" => [(-4, -2, FirstPicture), (1, 1, SecondPicture)],
            "30_fallback" => [(0, 0, FirstPicture), (1, 1, SecondPicture), (null, null, FirstPicture)],
            "31_binary" => [(0, null, FirstPicture), (5, null, SecondPicture)],
            _ => throw new ArgumentException("Неизвестный шаг", nameof(step))
        };
        CheckList(field, new ButtonTexts(doc), entries);
    }

    /// <summary>Проверить ключ и точную извлечённую картинку каждой записи списка.</summary>
    private static void CheckList(GraphicFieldGeneral field, ButtonTexts pictures,
        (long? From, long? To, string Picture)[] expected)
    {
        Assert.NotNull(field.Entries);
        Assert.Equal(expected, field.Entries.Select(entry => (entry.From, entry.To, pictures.Picture(entry.Picture))));
    }

    /// <summary>Сверить значение включения и разрешение отдельных картинок состояний с readback TIA.</summary>
    private static void CheckStates(GraphicFieldGeneral field, XElement readback, ButtonTexts pictures)
    {
        var expectedOn = field.Mode == GraphicFieldMode.TwoState
            ? (long?)readback.Element("AttributeList")!.Element("OnValue")
            : null;
        Assert.Equal(expectedOn, field.OnValue);
        var hasOff = readback.Descendants("PictureOff").Any();
        var hasOn = readback.Descendants("PictureOn").Any();
        var expectedOnPicture = hasOff ? SecondPicture : FirstPicture;
        Assert.Equal(hasOff ? FirstPicture : "", pictures.Picture(field.PictureOff));
        Assert.Equal(hasOn ? expectedOnPicture : "", pictures.Picture(field.PictureOn));
    }

    /// <summary>У Two states с ненулевой рамкой читается TILED_PICTURE, при толщине 0 и у VIEW_OCX рамки нет.</summary>
    [Fact]
    public void StateFrame_ReadsTiledPictureAndClearsWhenBorderZero()
    {
        foreach (var step in new[] { "00_baseline.fwc", "29_thick_3d.fwc" })
        {
            var doc = FwxReader.Read(StepCopies.Path(StepCopies.GraphicAppearance, step));
            Assert.Empty(doc.Warnings);
            Assert.Equal(5, doc.GraphicFields.Count);
            foreach (var field in doc.GraphicFields)
            {
                Assert.NotNull(field.Appearance);
                if (field.Mode == GraphicFieldMode.TwoState)
                {
                    Assert.NotNull(field.Appearance.Frame);
                    var frame = field.Appearance.Frame!;
                    Assert.Contains(doc.Pictures, p => p.Table == "TILED_PICTURE" && p.Index == frame.PictureIndex);
                }
                else
                {
                    Assert.Null(field.Appearance.Frame);
                }
            }
        }
        var borderless = FwxReader.Read(StepCopies.Path(StepCopies.GraphicAppearance, "20_border_none.fwc"));
        Assert.Empty(borderless.Warnings);
        Assert.All(borderless.GraphicFields.Where(field => field.Mode == GraphicFieldMode.TwoState), field =>
        {
            Assert.Equal(0, field.Appearance?.BorderWidth);
            Assert.Null(field.Appearance?.Frame);
        });
    }

    /// <summary>Все 21 графическое поле образца A603A0097 (TP1900 Comfort, TIA V21) читаются без предупреждений.</summary>
    [Fact]
    public void A603_ReadsAllGraphicFieldsWithoutWarnings()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/a603/pdata.fwc"));
        Assert.Empty(doc.Warnings);
        Assert.Equal(21, doc.GraphicFields.Count);
        var outputs = doc.GraphicFields.Where(field => field.Mode == GraphicFieldMode.Output).ToList();
        var states = doc.GraphicFields.Where(field => field.Mode == GraphicFieldMode.TwoState).ToList();
        Assert.Equal(4, outputs.Count);
        Assert.Equal(17, states.Count);
        Assert.All(outputs, field =>
        {
            Assert.True(field.HasList);
            Assert.Equal(4, field.Entries?.Count);
            Assert.True(field.StretchPicture);
            Assert.NotNull(field.Appearance?.Fill);
            Assert.False(field.Appearance!.Border3D);
        });
        var pictures = new ButtonTexts(doc);
        Assert.All(states, field =>
        {
            Assert.True(field.StretchPicture);
            Assert.Equal(0, field.Appearance?.BorderWidth);
            Assert.Null(field.Appearance?.Frame);
            Assert.NotEmpty(pictures.Picture(field.PictureOff));
            Assert.NotEmpty(pictures.Picture(field.PictureOn));
        });
        var housingObj = Assert.Single(doc.ScreenObjects, obj => obj.Name == "Graphic I/O field_3");
        var housing = Assert.Single(doc.GraphicFields, field => field.Element == housingObj.Element);
        Assert.Equal("DB_ST7_Load_HOUSING_Status", housing.Tag);
        Assert.Equal(0xff0000, housing.Appearance?.Fill?.ColorRgb);
        Assert.True(housing.Appearance?.Fill?.Transparent);
    }
}
