using System.Xml.Linq;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>Layout графического поля по компиляциям Project1 (TIA V21, TP700 Comfort) и повреждённым копиям.</summary>
public sealed class GraphicFieldLayoutRunTests
{
    /// <summary>X, Y, Width, Height и AutoSizing совпадают с XML TIA для всех полей контрольного экрана.</summary>
    [Theory]
    [InlineData("00_stretch")]
    [InlineData("01_none")]
    [InlineData("02_none_largest")]
    [InlineData("03_stretch_largest")]
    [InlineData("04_left")]
    [InlineData("05_top")]
    [InlineData("06_width")]
    [InlineData("07_height")]
    [InlineData("08_none_width")]
    [InlineData("09_none_height")]
    public void Layout_MatchesTiaReadback(string step)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.GraphicLayout, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);
        var fields = doc.GraphicFields.ToDictionary(field => field.Element);
        var attributes = XDocument.Load(StepCopies.Path(StepCopies.GraphicLayout, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.GraphicIOField").Select(item => item.Element("AttributeList")!).ToArray();

        Assert.Equal(5, attributes.Length);
        Assert.Equal(attributes.Length, fields.Count);
        foreach (var attrs in attributes)
        {
            var obj = Assert.Single(doc.ScreenObjects, item => fields.ContainsKey(item.Element) && item.Name == (string?)attrs.Element("ObjectName"));
            var bounds = new ScreenRect((int)attrs.Element("Left")!, (int)attrs.Element("Top")!,
                (int)attrs.Element("Width")!, (int)attrs.Element("Height")!);
            bool? stretch = attrs.Element("AutoSizing")!.Value switch
            {
                "StretchPicture" => true,
                "None" => false,
                var value => throw new InvalidOperationException($"Неизвестное значение AutoSizing в XML: {value}")
            };
            Assert.Equal(bounds, obj.Bounds);
            Assert.Equal(stretch, fields[obj.Element].StretchPicture);
        }
    }

    /// <summary>Неверный полный код AutoSizing даёт предупреждение, даже когда часть его байтов образует допустимый код.</summary>
    [Theory]
    [InlineData("Graphic_Output", "VIEW_OCX", 0x30, 0x00ffu)]
    [InlineData("Graphic_Output", "VIEW_OCX", 0x30, 0xff00u)]
    [InlineData("Graphic_State", "VIEW_STATEBUTTO", 0x28, 0x00010001u)]
    public void InvalidAutoSizing_PreservesObjectsAndReportsOffset(string name, string table, int slot, uint invalidCode)
    {
        var source = StepCopies.RelativePath(StepCopies.GraphicLayout, "00_stretch.fwc");
        var clean = FwxReader.Read(RepositoryPaths.InRepo(source));
        var obj = Assert.Single(clean.ScreenObjects, obj => obj.Name == name);
        var item = ElementLink.Item(clean, clean.FindTable(table)!, obj.Element.Index);
        var offset = checked((int)NamedElement.TryBodyOffset(clean.Binary, item)!.Value + slot);
        using var dir = new TestDirectory();
        var (path, _) = table == "VIEW_OCX"
            ? CorruptedCopy.U16(dir, source, table, obj.Element.Index, offset, checked((ushort)invalidCode))
            : CorruptedCopy.U32(dir, source, table, obj.Element.Index, offset, invalidCode);

        var broken = FwxReader.Read(path);
        Assert.Equal(obj, Assert.Single(broken.ScreenObjects, obj => obj.Name == name));
        var expected = Assert.Single(clean.GraphicFields, field => field.Element == obj.Element);
        var actual = Assert.Single(broken.GraphicFields, field => field.Element == obj.Element);
        Assert.Equal(expected.Entries?.ToArray(), actual.Entries?.ToArray());
        Assert.Equal(expected with { Entries = null, StretchPicture = null }, actual with { Entries = null });
        Assert.Equal(clean.GraphicFields.Count, broken.GraphicFields.Count);
        Assert.All(broken.GraphicFields.Where(field => field.Element != obj.Element), field => Assert.True(field.StretchPicture));
        Assert.Equal($"{table} @ 0x{item.Offset + offset:X}: код AutoSizing графического поля 0x{invalidCode:X} не разобран",
            Assert.Single(broken.Warnings));
    }
}
