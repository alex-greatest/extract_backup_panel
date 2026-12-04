using FlexRt.Export;
using FlexRt.Export.ScreenEvents;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Экран для окна: запись SCREEN, вид и значения свойств — те же, что в строке листа «Экраны».</summary>
/// <param name="Screen">Запись SCREEN: ширина и цвет фона для холста.</param>
/// <param name="Name">Имя, как на листе «Экраны» (у Permanent area — <c>Permanent area</c>).</param>
/// <param name="Kind">Вид экрана, как в колонке Вид листа: обычно одно из значений <see cref="ScreenKind"/>, иначе <c>?</c> или новый вид ядра.</param>
/// <param name="IsStart">Стартовый экран.</param>
/// <param name="Properties">Свойства для панели Properties: заголовок колонки листа, значение ячейки и язык колонки.</param>
/// <param name="Height">
/// Высота экрана на холсте — та же, что в колонке Height листа (у Permanent area — её высота из VIEW_DYN, запись
/// <c>Overview</c> — вся панель); не известна (<c>?</c> у Permanent area) — <c>null</c>.
/// </param>
/// <param name="Strip">
/// Полоса Permanent area над экраном: у обычного экрана и экрана неопознанного вида, при высоте Permanent area больше нуля.
/// </param>
/// <param name="Events">События экрана для вкладки Events: Loaded и Cleared (тексты из <see cref="ScreenEventTexts"/>).</param>
/// <param name="Objects">
/// Объекты экрана с положением для холста (<see cref="FlexRt.Model.Panel.FwxDocument.ScreenObjects"/>), с объектами
/// шаблона; у Permanent area — объекты записи <c>Overview</c>.
/// </param>
/// <param name="Fields">
/// I/O field панели по элементу объекта (<see cref="FlexRt.Model.Panel.FwxDocument.IoFields"/>, один словарь на все
/// экраны): объект с полем рисуется как поле, остальные — рамкой.
/// </param>
/// <param name="Tooltips">Подсказки полей и кнопок панели (один набор на все экраны).</param>
/// <param name="ObjectEvents">События полей, кнопок и символических полей по паре «экран, элемент» для вкладки Events.</param>
/// <param name="Buttons">Подтверждённые свойства General кнопок по элементу объекта.</param>
/// <param name="ButtonTexts">Тексты и картинки General кнопок открытой панели.</param>
/// <param name="ButtonImages">Исходные картинки оформления и графических подписей кнопок.</param>
/// <param name="SymbolicFields">Свойства General символических полей по элементу объекта.</param>
/// <param name="GraphicFields">Свойства General графических полей по элементу объекта.</param>
/// <param name="ObjectAnimations">Анимации разобранных объектов экрана по элементу объекта.</param>
/// <param name="Strings">Строки подписей символических полей на языках панели.</param>
public sealed record ScreenItem(
    Screen Screen,
    string Name,
    string Kind,
    bool IsStart,
    IReadOnlyList<ScreenProperty> Properties,
    int? Height,
    PermanentStrip? Strip,
    IReadOnlyList<ScreenEventView> Events,
    IReadOnlyList<ScreenObject> Objects,
    IReadOnlyDictionary<VarReference, IoField> Fields,
    ScreenObjectTooltips Tooltips,
    IReadOnlyDictionary<(int ScreenIndex, VarReference Element), IReadOnlyList<ScreenEventView>> ObjectEvents,
    IReadOnlyDictionary<VarReference, ButtonGeneral> Buttons,
    ButtonTexts ButtonTexts,
    ButtonImages ButtonImages,
    IReadOnlyDictionary<VarReference, SymbolicFieldGeneral> SymbolicFields,
    IReadOnlyDictionary<VarReference, GraphicFieldGeneral> GraphicFields,
    IReadOnlyDictionary<VarReference, ScreenObjectAnimations> ObjectAnimations,
    LanguageStrings Strings);
