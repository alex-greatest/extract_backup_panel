using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;
using FlexRt.Parsing.Panel.Screens.Objects.Animations;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>Анимации полей и кнопок: Appearance (ADAPTDYNATTRIBU → SYMB), условия VIEW_DARK и движения VIEW_MOVE.</summary>
public sealed class ScreenObjectAnimationParser
{
    /// <summary>Минимальная длина тела VIEW_DARK: 4-байтная пара объекта и 4 байта хвоста.</summary>
    private const int DarkBodySize = 0x08;

    /// <summary>Смещение первой ссылки в заголовке обёртки VIEW_DARK.</summary>
    private const int ReferencesOffset = 0x08;

    /// <summary>Размер одной ссылки в заголовке обёртки.</summary>
    private const long LinkSize = 8;

    /// <summary>Смещение второго служебного слова (роли условия) первой ссылки: 0x08 + 0x06.</summary>
    private const int RoleWordOffset = 0x0e;

    /// <summary>Второе служебное слово ссылки условия Visibility в VIEW_DARK.</summary>
    private const int VisibilityRole = 0;

    /// <summary>Второе служебное слово ссылки условия Control enable в VIEW_DARK.</summary>
    private const int ControlEnableRole = 0x19;

    private readonly FwxDocument _doc;
    private readonly TocEntry? _darkTable;
    private readonly TocEntry? _moveTable;
    private readonly HashSet<VarReference> _targets;
    private readonly Dictionary<VarReference, List<FieldCondition>> _conditions = [];
    private readonly Dictionary<VarReference, List<FieldMovement>> _movements = [];
    private readonly Dictionary<VarReference, IReadOnlyList<VarReference>> _collected = [];

    /// <summary>Создать состояние обхода анимаций для одного документа.</summary>
    private ScreenObjectAnimationParser(FwxDocument doc, HashSet<VarReference> targets)
    {
        _doc = doc;
        _targets = targets;
        _darkTable = doc.FindTable(ObjectWrapperReader.DarkTable);
        _moveTable = doc.FindTable(ObjectWrapperReader.MoveTable);
    }

    /// <summary>
    /// Прочитать анимации всех разобранных полей и кнопок в
    /// <see cref="FwxDocument.ObjectAnimations"/>. Ошибка Appearance или отдельной обёртки даёт предупреждение и не
    /// отменяет остальные анимации объекта.
    /// </summary>
    public static void Parse(FwxDocument doc)
    {
        var targets = new HashSet<VarReference>(doc.IoFields.Select(field => field.Element)
            .Concat(doc.Buttons.Select(button => button.Element))
            .Concat(doc.SymbolicFields.Select(field => field.Element))
            .Concat(doc.GraphicFields.Select(field => field.Element)));
        if (targets.Count == 0)
        {
            return;
        }
        new ScreenObjectAnimationParser(doc, targets).Run();
    }

    /// <summary>Собрать обёртки VIEW_DARK/VIEW_MOVE и прочитать Appearance для всех целевых объектов.</summary>
    private void Run()
    {
        if (_darkTable is not null || _moveTable is not null)
        {
            foreach (var element in _doc.Screens.Where(screen => !screen.IsService).SelectMany(screen => screen.Objects))
            {
                if (WrapperTable(element.Table) is not null)
                {
                    Collect(element, 0);
                }
            }
        }
        var dynamicTable = _doc.FindTable(AppearanceAnimationReader.DynamicTable);
        var owners = new Dictionary<int, TocEntry?>();
        foreach (var element in _targets)
        {
            if (!owners.TryGetValue(element.Table, out var owner))
            {
                owners[element.Table] = owner = _doc.FindTable(element.Table);
            }
            var appearance = owner is null ? null : AppearanceAnimationReader.Read(_doc, owner, element.Index, dynamicTable);
            var objectConditions = _conditions.GetValueOrDefault(element);
            var objectMovements = _movements.GetValueOrDefault(element);
            _doc.ObjectAnimations[element] = appearance is null && objectConditions is null && objectMovements is null
                ? ScreenObjectAnimations.Empty
                : new ScreenObjectAnimations(
                    appearance,
                    objectConditions ?? [],
                    objectMovements ?? []);
        }
    }

    /// <summary>Найти объекты внутри обёртки; сбой её настройки не скрывает объекты от внешних обёрток.</summary>
    /// <returns>Ссылки на поля, кнопки и символические поля в поддереве.</returns>
    private IReadOnlyList<VarReference> Collect(VarReference element, int depth)
    {
        if (_targets.Contains(element))
        {
            return [element];
        }
        if (depth > ObjectWrapperReader.MaxDepth || WrapperTable(element.Table) is not { } table)
        {
            return [];
        }
        if (_collected.TryGetValue(element, out var previous))
        {
            return previous;
        }
        _collected[element] = [];
        try
        {
            var item = ElementLink.Item(_doc, table, element.Index);
            var (end, links) = ReferenceHeader.Read(_doc.Binary, item, table.Name);
            var inner = ObjectWrapperReader.Read(_doc.Binary, table, item, end);
            var nested = CollectChildren(inner, depth + 1);
            _collected[element] = nested;
            if (nested.Count == 0)
            {
                return nested;
            }
            if (table == _darkTable && (links.Count == 0 || end + DarkBodySize > item.Length))
            {
                throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: назначение условия поля не прочитано");
            }
            Apply(table, item, links, nested);
            return nested;
        }
        catch (FwxFormatException e)
        {
            if (!_doc.Warnings.Contains(e.Message))
            {
                _doc.Warnings.Add(e.Message);
            }
            return _collected[element];
        }
    }

    /// <summary>Собрать целевые объекты из дочерних ссылок обёртки без лишних выделений на одиночных обёртках.</summary>
    /// <returns>Уникальные ссылки целевых объектов в поддереве.</returns>
    private IReadOnlyList<VarReference> CollectChildren(List<VarReference> inner, int depth) => inner.Count switch
    {
        0 => [],
        1 => Collect(inner[0], depth),
        _ => [.. inner.SelectMany(child => Collect(child, depth)).Distinct()]
    };

    /// <summary>Добавить настройки обёртки всем прочитанным объектам внутри неё.</summary>
    private void Apply(TocEntry table, TableItem item, IReadOnlyList<VarReference> links, IReadOnlyList<VarReference> objects)
    {
        if (table != _moveTable)
        {
            ApplyConditions(table, item, links, objects);
            return;
        }
        if (FieldMovementReader.Read(_doc, item, links) is not { } movement)
        {
            return;
        }
        foreach (var element in objects)
        {
            AddSetting(_movements, element, movement);
        }
    }

    /// <summary>Прочитать условия по порядку; неизвестная роль даёт предупреждение, остальные ссылки продолжаются.</summary>
    private void ApplyConditions(TocEntry table, TableItem item, IReadOnlyList<VarReference> links, IReadOnlyList<VarReference> objects)
    {
        for (var i = 0; i < links.Count; i++)
        {
            // Второе служебное слово: 0 — Visibility, 0x19 — Control enable; оба в одной обёртке на шаге 25.
            var role = _doc.Binary.D2(item.Offset + RoleWordOffset + i * LinkSize);
            if (role is not (VisibilityRole or ControlEnableRole))
            {
                _doc.Warnings.Add(new FwxFormatException(table.Name, item.Offset,
                    $"запись {item.Index + 1}: назначение ссылки условия 0x{role:X} не разобрано").Message);
                continue;
            }
            var condition = FieldConditionReader.Read(_doc, links[i],
                role == ControlEnableRole ? FieldConditionKind.ControlEnable : FieldConditionKind.Visibility,
                item.Offset + ReferencesOffset + i * LinkSize);
            foreach (var element in objects)
            {
                AddSetting(_conditions, element, condition);
            }
        }
    }

    /// <summary>Вернуть таблицу обёртки анимаций (<c>VIEW_DARK</c> или <c>VIEW_MOVE</c>) по её Id.</summary>
    /// <returns>Запись TOC обёртки либо <c>null</c> для прочих таблиц.</returns>
    private TocEntry? WrapperTable(int tableId)
    {
        if (tableId == _darkTable?.Id)
        {
            return _darkTable;
        }
        return tableId == _moveTable?.Id ? _moveTable : null;
    }

    /// <summary>Лениво добавить настройку анимации в список объекта.</summary>
    private static void AddSetting<T>(Dictionary<VarReference, List<T>> map, VarReference element, T value)
    {
        if (!map.TryGetValue(element, out var list))
        {
            list = [];
            map[element] = list;
        }
        list.Add(value);
    }
}
