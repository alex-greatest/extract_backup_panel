using System.Globalization;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Functions;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Export.ScreenEvents;

/// <summary>
/// Тексты вкладки Events окна: события Loaded и Cleared экрана, функции и параметры, как на вкладке Events экрана в
/// TIA (решения пользователя 2026-10-29). Только для окна: в Excel и текст чтения события не идут.
/// </summary>
public sealed class ScreenEventTexts
{
    /// <summary>Имя функции или значение, которое не прочитано.</summary>
    public const string NotRead = "не прочитано";

    /// <summary>Значение параметра, которое не удалось определить.</summary>
    private const string UnknownValue = "?";

    /// <summary>Разделитель имён функций с одинаковыми байтами.</summary>
    private const string NameSeparator = " / ";

    /// <summary>Порядок событий I/O field на вкладке Events.</summary>
    private static readonly ObjectEventKind[] FieldKinds =
        [ObjectEventKind.Activate, ObjectEventKind.Deactivate, ObjectEventKind.OnFinishInput];

    /// <summary>Порядок событий Button на вкладке Events в TIA.</summary>
    private static readonly ObjectEventKind[] ButtonKinds =
    [
        ObjectEventKind.Click, ObjectEventKind.Press, ObjectEventKind.Release,
        ObjectEventKind.Activate, ObjectEventKind.Deactivate, ObjectEventKind.Change
    ];

    /// <summary>Порядок событий Symbolic I/O field на вкладке Events в TIA.</summary>
    private static readonly ObjectEventKind[] SymbolicFieldKinds =
        [ObjectEventKind.Activate, ObjectEventKind.Deactivate, ObjectEventKind.Change, ObjectEventKind.OnFinishInput];

    /// <summary>Имя объекта проекта по виду (VARIANT тип 0x12; таблицы объектов не разобраны, имён нет).</summary>
    private static readonly Dictionary<long, string> ProjectObjectNames = new()
    {
        [0x44] = "журнал",
        [0xe0] = "отчёт",
        [0x34] = "текстовый список"
    };

    /// <summary>События по номеру записи SCREEN и виду.</summary>
    private readonly Dictionary<(int Screen, ScreenEventKind Kind), ScreenEvent> _events;

    /// <summary>Имена тегов документа по ссылке на запись VAR.</summary>
    private readonly TagNames _tagNames;

    /// <summary>Имена экранов по номеру из ADAPTVALUECHANG; при повторе номера берётся первая найденная пара.</summary>
    private readonly Dictionary<long, string> _screenNames;

    /// <summary>Собрать события, имена тегов и экранов документа один раз на панель.</summary>
    public ScreenEventTexts(FwxDocument doc)
    {
        // повтор (экран, событие) не должен ронять открытие панели: берётся первое
        _events = doc.ScreenEvents.DistinctBy(e => (e.ScreenIndex, e.Kind)).ToDictionary(e => (e.ScreenIndex, e.Kind));
        _tagNames = new TagNames(doc);
        var screens = doc.Screens.Where(s => s is { IsService: false, Name.Length: > 0 })
            .DistinctBy(s => s.Index).ToDictionary(s => s.Index, s => s.Name);
        _screenNames = doc.ScreenNumbers.Where(n => screens.ContainsKey(n.ScreenIndex))
            .DistinctBy(n => n.Number).ToDictionary(n => (long)n.Number, n => screens[n.ScreenIndex]);
    }

    /// <summary>События экрана: всегда Loaded и Cleared (события нет — без функций).</summary>
    /// <param name="screen">Запись SCREEN экрана.</param>
    /// <returns>Loaded, затем Cleared.</returns>
    public IReadOnlyList<ScreenEventView> Of(Screen screen) =>
        [.. Enum.GetValues<ScreenEventKind>().Select(kind => View(screen, kind))];

    /// <summary>
    /// События I/O field: всегда Activate, Deactivate и OnFinishInput (имена Openness; события нет — без функций).
    /// Click в файл не попадает (шаг <c>data/real/steps-iofield/</c> 81) и не показывается.
    /// </summary>
    /// <param name="field">Поле.</param>
    /// <returns>События в порядке <see cref="ObjectEventKind"/>.</returns>
    public IReadOnlyList<ScreenEventView> Of(IoField field) => ObjectViews(FieldKinds, field.Events);

    /// <summary>События графического поля с вводом в порядке вкладки Events.</summary>
    /// <returns>Activate, Deactivate и Input finished; в режимах без событий — пусто.</returns>
    public IReadOnlyList<ScreenEventView> Of(GraphicFieldGeneral field) =>
        field.Events is null ? [] : ObjectViews(FieldKinds, field.Events, title: FieldEventTitle);

    /// <summary>События Button в порядке TIA, в том числе события без назначений.</summary>
    /// <returns>Шесть событий кнопки.</returns>
    public IReadOnlyList<ScreenEventView> Of(ButtonGeneral button, int screenIndex) =>
        ObjectViews(ButtonKinds, button.Events, button.DirectKeys?[screenIndex]);

    /// <summary>События Symbolic I/O field в порядке и подписях TIA (Activate, Deactivate, Change, Input finished).</summary>
    /// <returns>Четыре события символического поля.</returns>
    public IReadOnlyList<ScreenEventView> Of(SymbolicFieldGeneral field) =>
        ObjectViews(SymbolicFieldKinds, field.Events, title: FieldEventTitle);

    /// <summary>Подпись события поля на вкладке Events.</summary>
    /// <returns>Имя события как в TIA.</returns>
    private static string FieldEventTitle(ObjectEventKind kind) =>
        kind == ObjectEventKind.OnFinishInput ? "Input finished" : kind.ToString();

    /// <summary>Подготовить события заданного объекта для вкладки Events.</summary>
    /// <returns>События с функциями в порядке <paramref name="kinds"/>.</returns>
    private IReadOnlyList<ScreenEventView> ObjectViews(
        ObjectEventKind[] kinds,
        IReadOnlyList<ObjectEvent>? events,
        IEnumerable<FunctionCall>? directKeys = null,
        Func<ObjectEventKind, string>? title = null) =>
        [.. kinds.Select(kind =>
            View(title?.Invoke(kind) ?? kind.ToString(),
                events?.FirstOrDefault(e => e.Kind == kind) is { } found ? found.Functions : [],
                kind == ObjectEventKind.Press ? directKeys : null))];

    /// <summary>Одно событие экрана.</summary>
    /// <returns>Событие для окна.</returns>
    private ScreenEventView View(Screen screen, ScreenEventKind kind) =>
        View(kind.ToString(), _events.TryGetValue((screen.Index, kind), out var screenEvent) ? screenEvent.Functions : []);

    /// <summary>Событие для окна по списку функций.</summary>
    /// <param name="name">Имя события.</param>
    /// <param name="functions">Функции; <c>null</c> — список не прочитан.</param>
    /// <param name="directKeys">Аппаратные клавиши экрана, отображаемые перед функциями Press.</param>
    /// <returns>Событие для окна.</returns>
    private ScreenEventView View(string name, IReadOnlyList<FunctionCall>? functions, IEnumerable<FunctionCall>? directKeys = null) =>
        new(name, functions is not null, [.. (directKeys ?? []).Concat(functions ?? []).Select((f, i) => Function(f, i + 1))]);

    /// <summary>Функция: имя и параметры; не прочитана — <see cref="NotRead"/> без параметров.</summary>
    /// <returns>Функция для окна.</returns>
    private FunctionView Function(FunctionCall call, int number)
    {
        var element = $"{call.Table} {call.Element.Index + 1}";
        if (call.Arguments is null)
        {
            return new FunctionView(number, NotRead, false, element, []);
        }
        var parameters = call.Arguments.Select((a, k) => new ParameterView(ParameterName(call, k), Value(call, k, a))).ToList();
        return new FunctionView(number, FunctionName(call), true, element, parameters);
    }

    /// <summary>Имя функции: имена словаря через « / »; не опознана — <c>FUNC_X (подкод 0x3)</c>.</summary>
    /// <returns>Имя.</returns>
    private static string FunctionName(FunctionCall call) =>
        call.Names.Count > 0 ? string.Join(NameSeparator, call.Names) : $"{call.Table} (подкод 0x{call.Subcode:x})";

    /// <summary>Имя параметра из словаря; не известно — <c>Параметр k</c>.</summary>
    /// <returns>Имя.</returns>
    private static string ParameterName(FunctionCall call, int index) =>
        call.ParameterNames.ElementAtOrDefault(index) is { Length: > 0 } name ? name : $"Параметр {index + 1}";

    /// <summary>Первый числовой параметр системной активации экрана или контрола — имя экрана.</summary>
    /// <returns>Имя найденного экрана; сопоставления нет — исходное значение параметра.</returns>
    private string Value(FunctionCall call, int index, FunctionArgument argument)
    {
        if (index == 0 && call.Table != "FUNC_SCRIPT"
            && call.Names is ["ActivateScreen" or "ActivatePLCCodeView" or "ActivateSystemDiagnosticsView"]
            && argument.Kind is FunctionArgumentKind.Integer or FunctionArgumentKind.UInt32
            && _screenNames.TryGetValue(argument.Number, out var name))
        {
            return name;
        }
        return Value(argument);
    }

    /// <summary>Значение параметра текстом.</summary>
    /// <returns>Текст; не известно — <c>?</c>.</returns>
    private string Value(FunctionArgument argument) => argument.Kind switch
    {
        FunctionArgumentKind.Tag => _tagNames.Of(argument.Reference) ?? UnknownValue,
        FunctionArgumentKind.Integer or FunctionArgumentKind.UInt32 => argument.Number.ToString(CultureInfo.InvariantCulture),
        FunctionArgumentKind.Real => RealText(argument.Real),
        FunctionArgumentKind.Text or FunctionArgumentKind.ScreenObject => argument.Text,
        FunctionArgumentKind.ProjectObject =>
            $"{ProjectObjectNames.GetValueOrDefault(argument.ObjectKind, $"объект 0x{argument.ObjectKind:x}")} #{argument.Number}",
        FunctionArgumentKind.Reference => $"{argument.Text} {argument.Number + 1}",
        _ => UnknownValue
    };

    /// <summary>Число f64: целое — без дробной части, дробное — в инвариантной культуре.</summary>
    /// <returns>Текст числа.</returns>
    private static string RealText(double value) =>
        double.IsInteger(value) && value is >= long.MinValue and <= long.MaxValue
            ? ((long)value).ToString(CultureInfo.InvariantCulture)
            : value.ToString("R", CultureInfo.InvariantCulture);
}
