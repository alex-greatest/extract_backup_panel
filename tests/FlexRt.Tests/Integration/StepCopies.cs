using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Шаговые копии <c>pdata.fwc</c>, сверенные с TIA, в <c>data/real/</c> (вне git): папки и путь к копии; копии нет — тест
/// падает.
/// </summary>
public static class StepCopies
{
    /// <summary>Внутренние теги (TIA V17): в каждой следующей копии добавлен один тег.</summary>
    public const string Tags = "data/real/steps";

    /// <summary>Свойства экранов и подсказки Project1 (TIA V21, TP700 Comfort, один язык).</summary>
    public const string ScreenProps = "data/real/steps-screen-props";

    /// <summary>Подсказка экрана A603A0097 (TIA V21, TP1900 Comfort) на трёх языках.</summary>
    public const string TooltipLangs = "data/real/steps-tooltip-langs";

    /// <summary>Анимация Visibility экрана <c>Screen_2</c> Project1 (TIA V21, TP700 Comfort): по одной настройке на шаг.</summary>
    public const string Animations = "data/real/steps-animations";

    /// <summary>
    /// События экранов Loaded и Cleared Project1 (TIA V21, TP700 Comfort): 09–13 — одна правка на шаг, 20–23 — все
    /// системные функции экрана с картой функций из TIA (<c>*.json</c>: экран, функция, параметры, таблица, байты),
    /// 24 — SetTag на член DB.
    /// </summary>
    public const string Events = "data/real/steps-events";

    /// <summary>
    /// Положение объектов Project1 (TIA V21, TP700 Comfort): 01–03 — Trend view на Screen_2, Screen_1 и Root screen,
    /// 04 — f(x) trend view на Root screen; значения Layout — со снимков TIA.
    /// </summary>
    public const string Objects = "data/real/steps-objects";

    /// <summary>
    /// Свойства I/O field <c>I/O field_1</c> на Screen_2 Project1 (TIA V21, TP700 Comfort): 00–32 и 34–36 — одно свойство
    /// на шаг через Openness, рядом с копией — XML экрана из TIA (<c>*.xml</c>), значения свойств.
    /// </summary>
    public const string IoField = "data/real/steps-iofield";

    /// <summary>
    /// General символического поля на Root screen Project1 (TIA V21, TP700 Comfort): режимы, число видимых записей,
    /// список одного бита, TwoState, запись по умолчанию, номера битов и отрицательные диапазоны.
    /// </summary>
    public const string SymbolicGeneral = "data/real/steps-symbolic-general/results";

    /// <summary>
    /// Appearance символического поля Project1 (TIA V21, TP700 Comfort): цвета фона/текста/рамки, толщина,
    /// все варианты EdgeStyle, Transparent и CornerRadius для InOutput, Input, Output и TwoState.
    /// </summary>
    public const string SymbolicAppearance = "data/real/steps-symbolic-appearance/results";

    /// <summary>
    /// Text format символического поля Project1 (TIA V21, TP700 Comfort): шрифты (семейство, размер, Regular/Bold/Italic/
    /// Underline/Strikeout), выравнивание (Horizontal/Vertical) и TextOrientation для InOutput, Input, Output и TwoState.
    /// </summary>
    public const string SymbolicTextFormat = "data/real/steps-symbolic-text-format/results";

    /// <summary>
    /// Flashing, Limits, Styles/Designs, Miscellaneous и Security символического поля Project1 (TIA V21, TP700 Comfort):
    /// 30 шаговых компиляций для InOutput, Input, Output и TwoState.
    /// </summary>
    public const string SymbolicProperties = "data/real/steps-symbolic-props/results";

    /// <summary>
    /// Сводный экран анимаций символического поля Project1 (TIA V21, TP700 Comfort): 7 полей всех четырёх режимов
    /// на Root screen (Appearance, Visibility, Control enable, Movements, теги ПЛК, без тега, Flash on limit).
    /// </summary>
    public const string SymbolicAnimationsUi = "data/real/steps-symbolic-animations/ui";

    /// <summary>
    /// Анимации с мультиплексированными тегами <c>MuxDInt</c> и <c>MuxUInt</c> (VARLIST) для Symbolic I/O field,
    /// I/O field и Button (TIA V21, TP700 Comfort).
    /// </summary>
    public const string MultiplexAnimations = "data/real/steps-mux-animations";

    /// <summary>Одноосевые движения Direct movement на мультиплексированных тегах VARLIST (TIA V21, TP700 Comfort).</summary>
    public const string AnimationLimits = "data/real/steps-anim-limits/results";

    /// <summary>Элементы массива ARRAYELEMENT (<c>ArrInt[2..4]</c>) в ProcessValue и всех анимациях (TIA V21, TP700 Comfort).</summary>
    public const string ArrayElementAnimations = "data/real/steps-anim-limits2/results";

    /// <summary>Совместные Appearance и Flash on limit violation I/O field с мультиплексированным тегом VARLIST (TIA V21).</summary>
    public const string IoFieldMuxAppearance = "data/real/iofield-rendering-flashing-20261116/ui";

    /// <summary>События Symbolic I/O field (все 4 режима, списки, Authorization, VB и системные функции; TIA V21, TP700).</summary>
    public const string SymbolicEvents = "data/real/steps-symbolic-events/results";

    /// <summary>Крайние случаи событий Symbolic I/O field (Authorization без событий/тега, TabIndex, анимации, SingleBit).</summary>
    public const string SymbolicEventsEdge = "data/real/steps-symbolic-events/func-probe/results/edge";

    /// <summary>VB-скрипты в событиях Symbolic I/O field (OnFinishInput, SmartTags, Authorization).</summary>
    public const string SymbolicEventsVb = "data/real/steps-symbolic-events/func-probe-2/results/vb";

    /// <summary>Проверенные функции OnFinishInput и PLC-функции (SetPLCMode/GetPLCMode/SetPLCDateTime) на Symbolic I/O field.</summary>
    public const string SymbolicEventsFunctions = "data/real/steps-symbolic-events/func-probe-3/results";

    /// <summary>Layout (Margins, ShowDropDownButton, FitToLargest) и Texts (TwoState Text OFF/ON + Tooltip) Symbolic I/O field (TIA V21, TP700).</summary>
    public const string SymbolicLayoutTexts = "data/real/steps-symbolic-layout-texts/results";

    /// <summary>Graphic I/O field, General: режимы, теги, списки, номер бита и картинки состояний (TIA V21, TP700).</summary>
    public const string GraphicGeneral = "data/real/steps-graphic-general/results";

    /// <summary>Graphic I/O field, Appearance: фон, рамка, 3D, TILED_PICTURE, прозрачный цвет и фокус (TIA V21, TP700).</summary>
    public const string GraphicAppearance = "data/real/steps-graphic-appearance/results";

    /// <summary>Graphic I/O field, Layout: координаты, размеры и варианты Fit to size (TIA V21, TP700).</summary>
    public const string GraphicLayout = "data/real/steps-graphic-layout/results";

    /// <summary>Шаговые компиляции свойств Runtime и событий Graphic I/O field (TIA V21, TP700).</summary>
    public const string GraphicProperties = "data/real/steps-graphic-properties/retry";

    /// <summary>Анимации Graphic I/O field во всех режимах и обратный XML TIA V21, TP700 Comfort.</summary>
    public const string GraphicAnimations = "data/real/steps-graphic-animations/retry";

    /// <summary>General поля даты и времени и контрольные I/O field того же формата (TIA V21, TP700 Comfort).</summary>
    public const string DateTimeGeneral = "data/real/steps-datetime-general/results";

    /// <summary>Appearance поля даты и времени в режимах Output и Input/output (TIA V21, TP700 Comfort).</summary>
    public const string DateTimeAppearance = "data/real/steps-datetime-appearance/results";

    /// <summary>Layout поля даты и времени (Position &amp; size, Margins, FitToLargest) в Output и Input/output (TIA V21, TP700 Comfort).</summary>
    public const string DateTimeLayout = "data/real/steps-datetime-layout/results";

    /// <summary>Text format, Flashing, Styles/Designs, Miscellaneous и Security поля даты и времени в Output и Input/output (TIA V21, TP700 Comfort).</summary>
    public const string DateTimeProperties = "data/real/steps-datetime-props/results";

    /// <summary>Трёхъязычные шрифты и подсказки поля даты и времени (en-US, de-DE, ru-RU; TIA V21, TP700 Comfort).</summary>
    public const string DateTimeMultilang = "data/real/steps-datetime-multilang/results";

    /// <summary>Папка шаговых копий; её нет — провал теста с сообщением, что копии вне git.</summary>
    /// <param name="folder">Папка копий относительно корня репозитория.</param>
    /// <returns>Абсолютный путь к папке.</returns>
    public static string Folder(string folder)
    {
        var path = RepositoryPaths.InRepo(folder);
        Assert.True(Directory.Exists(path), $"нет {folder} (шаговые копии вне git): проверка невозможна");
        return path;
    }

    /// <summary>Путь к шаговой копии; файла нет — провал теста с сообщением, что копии вне git.</summary>
    /// <param name="folder">Папка копий относительно корня репозитория.</param>
    /// <param name="step">Имя файла копии.</param>
    /// <returns>Абсолютный путь к копии.</returns>
    public static string Path(string folder, string step)
    {
        var path = RepositoryPaths.InRepo($"{folder}/{step}");
        Assert.True(File.Exists(path), $"нет {folder}/{step} (шаговые копии вне git): проверка невозможна");
        return path;
    }

    /// <summary>Проверить наличие шаговой копии и вернуть путь относительно корня репозитория (для <see cref="CorruptedCopy"/>).</summary>
    /// <param name="folder">Папка копий относительно корня репозитория.</param>
    /// <param name="step">Имя файла копии.</param>
    /// <returns>Относительный путь <c>folder/step</c>.</returns>
    public static string RelativePath(string folder, string step)
    {
        Path(folder, step);
        return $"{folder}/{step}";
    }
}
