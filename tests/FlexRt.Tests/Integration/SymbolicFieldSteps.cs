using System.Xml.Linq;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using FlexRt.Parsing.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Общие загрузки образца A603A0097 и шаговых компиляций шаблона <c>Template_Symbolic I/O field_1</c>
/// для интеграционных тестов оформления и Text format символического поля.
/// </summary>
internal static class SymbolicFieldSteps
{
    /// <summary>Образец A603A0097 с тремя языками Runtime и тремя подтверждёнными режимами символических полей.</summary>
    public const string A603Sample = "samples/a603/pdata.fwc";

    /// <summary>Имя объекта шаблона в шаговых компиляциях Appearance и Text format.</summary>
    private const string StepObjectName = "Template_Symbolic I/O field_1";

    /// <summary>Однократно прочитанный неизменяемый документ образца A603A0097 для всех тестов.</summary>
    public static readonly Lazy<FwxDocument> A603 = new(() => FwxReader.Read(RepositoryPaths.InRepo(A603Sample)));

    /// <summary>Найти символическое поле по имени объекта и режиму.</summary>
    /// <returns>Первое совпавшее поле.</returns>
    public static SymbolicFieldGeneral ByName(FwxDocument doc, string name, SymbolicFieldMode mode) =>
        doc.SymbolicFields.First(field =>
            field.Mode == mode
            && doc.ScreenObjects.Any(obj => obj.Element == field.Element && obj.Name == name));

    /// <summary>Смещение тела именованной записи элемента от начала записи.</summary>
    /// <returns>Смещение конца ссылок заголовка в байтах.</returns>
    public static int BodyOffset(FwxDocument doc, VarReference element)
    {
        var item = ElementLink.Item(doc, doc.FindTable(element.Table)!, element.Index);
        return (int)NamedElement.TryBodyOffset(doc.Binary, item)!.Value;
    }

    /// <summary>Получить отсортированные файлы <c>*.fwc</c> папки шагов и проверить их ожидаемое количество.</summary>
    /// <returns>Массив путей к файлам шагов.</returns>
    public static string[] StepFiles(string folder, int expectedCount)
    {
        var files = Directory.GetFiles(folder, "*.fwc").OrderBy(path => path, StringComparer.Ordinal).ToArray();
        Assert.Equal(expectedCount, files.Length);
        return files;
    }

    /// <summary>Прочитать элемент <c>Hmi.Screen.SymbolicIOField</c> и словарь его <c>AttributeList</c> из readback XML TIA.</summary>
    /// <returns>Элемент поля и словарь его атрибутов.</returns>
    public static (XElement Element, Dictionary<string, string> Attributes) ReadSymbolicXml(string xmlPath)
    {
        var element = XDocument.Load(xmlPath).Descendants("Hmi.Screen.SymbolicIOField").First();
        return (element, AttributesOf(element));
    }

    /// <summary>Прочитать дочерний <c>AttributeList</c> XML-элемента Openness в словарь имя → значение.</summary>
    /// <returns>Словарь атрибутов.</returns>
    public static Dictionary<string, string> AttributesOf(XElement element) =>
        element.Element("AttributeList")!
            .Elements()
            .ToDictionary(item => item.Name.LocalName, item => item.Value);

    /// <summary>
    /// Прочитать оформление шагового объекта <see cref="StepObjectName"/> из <paramref name="fwcPath"/> для режима
    /// <paramref name="mode"/> и убедиться в отсутствии предупреждений.
    /// </summary>
    /// <returns>Прочитанное оформление объекта шаблона.</returns>
    public static SymbolicFieldAppearance ReadTemplateAppearance(string fwcPath, string mode)
    {
        var tableName = mode switch
        {
            "Output" => "VIEW_OUT",
            "TwoState" => "VIEW_STATEBUTTO",
            _ => "VIEW_COMBOBOX"
        };
        var doc = FwxReader.Read(fwcPath);
        var element = FindNamedElement(doc, tableName, StepObjectName);
        doc.ScreenObjects.Add(new ScreenObject(0, element, tableName, StepObjectName, new ScreenRect(0, 0, 170, 32)));
        doc.SymbolicFields.Clear();
        SymbolicFieldGeneralParser.Parse(doc);

        Assert.Empty(doc.Warnings);
        var appearance = doc.SymbolicFields.Single(field => field.Element == element).Appearance;
        Assert.NotNull(appearance);
        return appearance;
    }

    /// <summary>Найти именованный элемент в таблице FWC по точному имени (включая элементы шаблона вне SCREEN).</summary>
    /// <returns>Ссылка на найденный элемент.</returns>
    /// <exception cref="InvalidOperationException">Элемент с указанным именем отсутствует в таблице.</exception>
    private static VarReference FindNamedElement(FwxDocument doc, string tableName, string name)
    {
        var table = doc.FindTable(tableName)!;
        for (var i = 0; i < table.Entries; i++)
        {
            var item = ElementLink.Item(doc, table, i);
            if (NamedElement.TryName(doc.Binary, item) == name)
            {
                return new VarReference(table.Id, i);
            }
        }
        throw new InvalidOperationException($"Элемент {name} не найден в {tableName}");
    }
}
