using FlexRt.Export;
using FlexRt.Export.ScreenEvents;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Общие для всех экранов открытой панели справочники разобранных объектов, их событий, анимаций и ресурсов.</summary>
/// <param name="Fields">I/O field панели по элементу объекта (<see cref="FwxDocument.IoFields"/>).</param>
/// <param name="Tooltips">Подсказки полей и кнопок панели.</param>
/// <param name="ObjectEvents">События полей и кнопок по паре «экран, элемент» для вкладки Events.</param>
/// <param name="Buttons">Подтверждённые свойства General кнопок по элементу объекта.</param>
/// <param name="ButtonTexts">Тексты и картинки General кнопок открытой панели.</param>
/// <param name="ButtonImages">Исходные картинки оформления и графических подписей кнопок.</param>
/// <param name="SymbolicFields">Свойства General символических полей по элементу объекта.</param>
/// <param name="GraphicFields">Свойства General графических полей по элементу объекта.</param>
/// <param name="DateTimeFields">Свойства General полей даты и времени по элементу объекта.</param>
/// <param name="ObjectAnimations">Анимации разобранных объектов экрана по элементу объекта.</param>
/// <param name="Strings">Строки подписей символических полей на языках панели.</param>
public sealed record ScreenObjectCatalog(
    IReadOnlyDictionary<VarReference, IoField> Fields,
    ScreenObjectTooltips Tooltips,
    IReadOnlyDictionary<(int ScreenIndex, VarReference Element), IReadOnlyList<ScreenEventView>> ObjectEvents,
    IReadOnlyDictionary<VarReference, ButtonGeneral> Buttons,
    ButtonTexts ButtonTexts,
    ButtonImages ButtonImages,
    IReadOnlyDictionary<VarReference, SymbolicFieldGeneral> SymbolicFields,
    IReadOnlyDictionary<VarReference, GraphicFieldGeneral> GraphicFields,
    IReadOnlyDictionary<VarReference, DateTimeFieldGeneral> DateTimeFields,
    IReadOnlyDictionary<VarReference, ScreenObjectAnimations> ObjectAnimations,
    LanguageStrings Strings)
{
    /// <summary>Имя распознанного типа объекта или таблицы его записи для заголовка инспектора.</summary>
    /// <returns>Название типа объекта в TIA либо имя таблицы.</returns>
    public string ObjectType(ScreenObject obj) => obj.Element switch
    {
        var element when DateTimeFields.ContainsKey(element) => "Date/time field",
        var element when GraphicFields.ContainsKey(element) => "Graphic I/O field",
        var element when SymbolicFields.ContainsKey(element) => "Symbolic I/O field",
        var element when Fields.ContainsKey(element) => "I/O field",
        _ => obj.Table
    };
}
