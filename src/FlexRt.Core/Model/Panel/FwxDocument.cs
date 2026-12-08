using FlexRt.Binary;
using FlexRt.Model.Panel.Alarms;
using FlexRt.Model.Panel.Pictures;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Model.Panel;

/// <summary>Разобранный FWX: заголовок, TOC, строки STRINGSTORE, теги VAR и предупреждения.</summary>
public sealed class FwxDocument
{
    /// <summary>Байты файла целиком.</summary>
    public required FwxBinary Binary { get; init; }
    /// <summary>Заголовок файла.</summary>
    public required FwxHeader Header { get; init; }
    /// <summary>Непустые записи Table Of Contents в порядке TOC.</summary>
    public List<TocEntry> Toc { get; } = [];
    /// <summary>Строки всех языков из STRINGSTORE в порядке каталога.</summary>
    public List<LangString> Strings { get; } = [];
    /// <summary>Теги HMI из VAR в порядке каталога.</summary>
    public List<HmiTag> Tags { get; } = [];
    /// <summary>Связи PLC-тегов с ПЛК из DATALINK_READWR в порядке каталога.</summary>
    public List<PlcLink> Links { get; } = [];
    /// <summary>
    /// Элементы DATALINK в порядке каталога: служебные связи соединений и указатели областей
    /// (на них ссылается, например, тег <c>Screen Number</c>).
    /// </summary>
    public List<PlcLink> AreaLinks { get; } = [];
    /// <summary>Соединения панели с ПЛК из CONNECTION_OMSP в порядке каталога.</summary>
    public List<HmiConnection> Connections { get; } = [];
    /// <summary>Сетевые параметры панели из DEVICE_OMSP в порядке каталога (в файлах — один элемент).</summary>
    public List<HmiDevice> Devices { get; } = [];
    /// <summary>Системные события из SYSMSGHANDLER в порядке файла.</summary>
    public List<SystemEvent> SystemEvents { get; } = [];
    /// <summary>Дискретные алармы из MSG_NUMEVENT в порядке файла.</summary>
    public List<DiscreteAlarm> DiscreteAlarms { get; } = [];
    /// <summary>Классы алармов из MSG_NUMHANDLER в порядке файла; на номер в списке ссылается <see cref="DiscreteAlarm.ClassIndex"/>.</summary>
    public List<AlarmClass> AlarmClasses { get; } = [];
    /// <summary>Теги срабатывания и квитирования дискретных алармов из AREAPTR в порядке каталога.</summary>
    public List<AlarmBits> AlarmBits { get; } = [];
    /// <summary>
    /// AREAPTR прочитана целиком (или её нет): аларм без тега какого-то назначения действительно
    /// без тега. <c>false</c> — элементы пропущены или разбор оборвался, отсутствие тега не известно.
    /// </summary>
    public bool AlarmBitsComplete { get; set; }
    /// <summary>Аналоговые алармы из MSG_ANALOGCREAT в порядке файла.</summary>
    public List<AnalogAlarm> AnalogAlarms { get; } = [];
    /// <summary>Классы аналоговых алармов из MSG_ANALOGHANDL в порядке файла; на номер в списке ссылается <see cref="AnalogAlarm.ClassIndex"/>.</summary>
    public List<AlarmClass> AnalogAlarmClasses { get; } = [];
    /// <summary>Пределы аналоговых алармов из MSG_ANALOG_OBSE в порядке каталога.</summary>
    public List<AnalogAlarmLimit> AnalogLimits { get; } = [];
    /// <summary>Списки классов журналов алармов из RECMSG в порядке каталога.</summary>
    public List<AlarmLogClasses> AlarmLogClasses { get; } = [];
    /// <summary>Журналы панели из ARCHIVES в порядке каталога.</summary>
    public List<PanelArchive> Archives { get; } = [];
    /// <summary>Функции классов алармов из MSG_LOGGER в порядке файла.</summary>
    public List<AlarmClassFunction> AlarmClassFunctions { get; } = [];
    /// <summary>Отправки писем из FUNC_SEND_EMAIL в порядке каталога.</summary>
    public List<EmailFunction> EmailFunctions { get; } = [];
    /// <summary>RECMSG прочитана целиком (или её нет); <c>false</c> — разбор оборвался.</summary>
    public bool AlarmLogClassesComplete { get; set; }
    /// <summary>ARCHIVES прочитана целиком (или её нет); <c>false</c> — разбор оборвался.</summary>
    public bool ArchivesComplete { get; set; }
    /// <summary>MSG_LOGGER прочитана целиком (или её нет); <c>false</c> — разбор оборвался.</summary>
    public bool AlarmClassFunctionsComplete { get; set; }
    /// <summary>FUNC_SEND_EMAIL прочитана целиком (или её нет); <c>false</c> — разбор оборвался.</summary>
    public bool EmailFunctionsComplete { get; set; }
    /// <summary>Записи SCREEN в порядке каталога, вместе со служебными записями pop-up.</summary>
    public List<Screen> Screens { get; } = [];
    /// <summary>Visibility экранов из элементов LIMIT, на которые ссылаются записи SCREEN, в порядке <see cref="Screens"/>.</summary>
    public List<ScreenVisibility> ScreenVisibilities { get; } = [];

    /// <summary>Объекты экранов с положением, по экранам в порядке <see cref="Screens"/>, внутри — в порядке списка объектов записи.</summary>
    public List<ScreenObject> ScreenObjects { get; } = [];
    /// <summary>I/O field объектов экранов (VIEW_IN, VIEW_OUT), по элементу один раз, в порядке <see cref="ScreenObjects"/>.</summary>
    public List<IoField> IoFields { get; } = [];

    /// <summary>Свойства General полей даты и времени (VIEW_IN, VIEW_OUT), по одному на элемент объекта.</summary>
    public List<DateTimeFieldGeneral> DateTimeFields { get; } = [];

    /// <summary>Свойства General символических полей по элементам объектов экранов.</summary>
    public List<SymbolicFieldGeneral> SymbolicFields { get; } = [];

    /// <summary>General графических полей, по одному на элемент объекта.</summary>
    public List<GraphicFieldGeneral> GraphicFields { get; } = [];
    /// <summary>Свойства General кнопок, по элементу один раз; неподтверждённые виды не включаются.</summary>
    public List<ButtonGeneral> Buttons { get; } = [];
    /// <summary>
    /// Анимации разобранных объектов экранов (I/O field, Button, Symbolic I/O field) по элементу объекта:
    /// Appearance, условия Visibility/Control enable и движения.
    /// </summary>
    public Dictionary<VarReference, ScreenObjectAnimations> ObjectAnimations { get; } = [];
    /// <summary>Имена VB-скриптов из FUNC_COMMONSCRI в порядке номеров из FUNC_SCRIPT.</summary>
    internal IReadOnlyList<string> ScriptNames { get; set; } = [];
    /// <summary>События экранов Loaded и Cleared из FUNC_LIST и ADAPTDEMULTIPLE, в порядке <see cref="Screens"/>, Loaded перед Cleared.</summary>
    public List<ScreenEvent> ScreenEvents { get; } = [];
    /// <summary>Номера экранов из элемента ADAPTVALUECHANG со ссылкой на GUI, в порядке файла.</summary>
    public List<ScreenNumber> ScreenNumbers { get; } = [];
    /// <summary>ADAPTVALUECHANG прочитана целиком (или её нет); <c>false</c> — разбор оборвался, номер экрана без пары не известен.</summary>
    public bool ScreenNumbersComplete { get; set; }
    /// <summary>Номер стартового экрана из GUI; <c>null</c> — таблицы нет или разбор оборвался.</summary>
    public int? StartScreenNumber { get; set; }
    /// <summary>Высота Permanent area в пикселях из VIEW_DYN (0 — Permanent area нет); <c>null</c> — таблицы нет или разбор оборвался.</summary>
    public int? PermanentAreaHeight { get; set; }
    /// <summary>Тексты-подсказки элементов других таблиц (экранов, объектов, алармов) из INFO_HANDLER в порядке файла.</summary>
    public List<InfoText> InfoTexts { get; } = [];

    /// <summary>Группы пользователей из SECURITY_UNIT в порядке файла.</summary>
    public List<UserGroup> UserGroups { get; } = [];
    /// <summary>Картинки из PICTURE, затем из TILED_PICTURE, в порядке каталога.</summary>
    public List<PanelPicture> Pictures { get; } = [];
    /// <summary>Ссылки на записи PICTURE по языкам каждой записи PICTURE_DISPATC.</summary>
    internal Dictionary<VarReference, Dictionary<int, VarReference>> PictureVariants { get; } = [];
    /// <summary>Таблицы, которые не удалось разобрать (остальное при этом читается).</summary>
    public List<string> Warnings { get; } = [];

    /// <summary>Таблица по имени из TOC (<c>VAR</c>, <c>STRINGSTORE</c>, …) или <c>null</c>.</summary>
    public TocEntry? FindTable(string name) => Toc.FirstOrDefault(t => t.Name == name);

    /// <summary>Таблица по Id из TOC (Id из ссылки другой таблицы) или <c>null</c>.</summary>
    public TocEntry? FindTable(int id) => Toc.FirstOrDefault(t => t.Id == id);
}
