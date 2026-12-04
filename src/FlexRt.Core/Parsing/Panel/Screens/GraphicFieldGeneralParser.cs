using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>Свойства графических полей TP700 Comfort (шаговые FWC V21) и TP1900 Comfort (A603A0097).</summary>
internal static class GraphicFieldGeneralParser
{
    /// <summary>Таблица полей в режимах Input, Input/output и Output.</summary>
    private const string OcxTable = "VIEW_OCX";

    /// <summary>u32 тип графического поля от конца ссылок в VIEW_OCX.</summary>
    private const int OcxKindOffset = 0x14;

    /// <summary>u32 тип графического поля от конца ссылок в VIEW_STATEBUTTO.</summary>
    private const int StateKindOffset = 0x10;

    /// <summary>Смещение пары u32 (длина, версия) от конца внешних ссылок у Two states.</summary>
    private const int StateHeaderOffset = 0x14;

    /// <summary>Смещение пары u32 (длина, версия) от конца внешних ссылок в остальных режимах.</summary>
    private const int OcxHeaderOffset = 0x18;

    /// <summary>Длина и версия блока FwdButtonLean у Two states.</summary>
    private static readonly (long Size, long Version) StateHeader = (0x3d, 0x8000000a);

    /// <summary>Длина и версия потока VIEW_OCX у Output.</summary>
    private static readonly (long Size, long Version) OutputHeader = (0x1c, 0x80000008);

    /// <summary>Длина и версия потока VIEW_OCX у Input и Input/output.</summary>
    private static readonly (long Size, long Version) InputHeader = (0x2c, 0x80000009);

    /// <summary>Код поля в режиме только вывода.</summary>
    private const long OutputKind = 0x5e9000;

    /// <summary>Код поля с вводом значения.</summary>
    private const long InputKind = 0xac9000;

    /// <summary>Код двухпозиционного поля без картинок.</summary>
    private const long EmptyStateKind = 0xaa9000;

    /// <summary>Код двухпозиционного поля с одной или двумя картинками.</summary>
    private const long GraphicStateKind = 0xaad000;

    /// <summary>u16 в VIEW_OCX: 0 — Input, 0xffff — Input/output, шаги 00, 03–04, 10–11.</summary>
    private const int InputModeOffset = 0x36;

    /// <summary>Роль ссылки на SYMB у поля с вводом.</summary>
    private const int InputListRole = 0x71;

    /// <summary>Роль ссылки на SYMB у поля только вывода.</summary>
    private const int OutputListRole = 0x52;

    /// <summary>Прочитать подтверждённые виды полей один раз на элемент объекта.</summary>
    public static void Parse(FwxDocument doc)
    {
        foreach (var obj in doc.ScreenObjects.Where(obj => obj.Table is OcxTable or GraphicFieldStateReader.Table)
                     .DistinctBy(obj => obj.Element))
        {
            try
            {
                if (Read(doc, obj) is { } field)
                {
                    doc.GraphicFields.Add(field);
                }
            }
            catch (FwxFormatException error)
            {
                doc.Warnings.Add(error.Message);
            }
        }
    }

    /// <summary>Распознать графическое поле и прочитать его свойства.</summary>
    /// <returns>Свойства графического поля или null для другого объекта.</returns>
    /// <exception cref="FwxFormatException">Элемент объекта повреждён.</exception>
    private static GraphicFieldGeneral? Read(FwxDocument doc, ScreenObject obj)
    {
        var table = doc.FindTable(obj.Element.Table)!;
        var item = ElementLink.Item(doc, table, obj.Element.Index);
        var binary = doc.Binary;
        var ocx = obj.Table == OcxTable;
        var kindOffset = ocx ? OcxKindOffset : StateKindOffset;
        if (NamedElement.TryBodyOffset(binary, item) is not { } body || body + kindOffset + 4 > item.Length)
        {
            return null;
        }
        var kind = binary.D4(item.Offset + body + kindOffset);
        var mode = (ocx, kind) switch
        {
            (true, OutputKind) => GraphicFieldMode.Output,
            (true, InputKind) => ReadInputMode(binary, item, body),
            (false, EmptyStateKind or GraphicStateKind) => GraphicFieldMode.TwoState,
            _ => null
        };
        if (mode is not { } fieldMode)
        {
            return null;
        }
        var knownStream = HasKnownStream(binary, item, body, fieldMode);
        var field = new GraphicFieldGeneral(obj.Element, fieldMode)
        {
            Appearance = knownStream ? GraphicFieldAppearanceReader.Read(doc, table, item, body, fieldMode) : null,
            StretchPicture = knownStream ? GraphicFieldLayoutReader.ReadStretch(doc, table, item, body, fieldMode) : null
        };
        var links = NamedElement.TryReferences(binary, item) ?? [];
        var owner = $"объект {obj.Name}";
        field = GraphicFieldRuntimeReader.Read(doc, item, body, links, field, owner);
        if (fieldMode is GraphicFieldMode.Input or GraphicFieldMode.InputOutput)
        {
            field = field with { Events = IoFieldEventReader.Read(doc, table, item, body, links, owner) };
        }
        return fieldMode == GraphicFieldMode.TwoState
            ? GraphicFieldStateReader.Read(doc, item, body, links, field, kind == GraphicStateKind)
            : ReadList(doc, item, body, links, field, fieldMode == GraphicFieldMode.Output ? OutputListRole : InputListRole);
    }

    /// <summary>Проверить версию потока перед чтением Appearance и Layout.</summary>
    /// <returns>Подтверждена ли раскладка потока для данного режима.</returns>
    private static bool HasKnownStream(FwxBinary binary, TableItem item, long body, GraphicFieldMode mode)
    {
        var offset = body + (mode == GraphicFieldMode.TwoState ? StateHeaderOffset : OcxHeaderOffset);
        if (offset > item.Length - 8)
        {
            return false;
        }
        var position = item.Offset + offset;
        var header = (binary.D4(position), binary.D4(position + 4));
        return mode switch
        {
            GraphicFieldMode.TwoState => header == StateHeader,
            GraphicFieldMode.Output => header == OutputHeader,
            GraphicFieldMode.Input or GraphicFieldMode.InputOutput => header == InputHeader,
            _ => false
        };
    }

    /// <summary>Прочитать режим поля с вводом.</summary>
    /// <returns>Режим или null для неподтверждённого кода.</returns>
    /// <exception cref="FwxFormatException">Слово режима выходит за элемент.</exception>
    private static GraphicFieldMode? ReadInputMode(FwxBinary binary, TableItem item, long body)
    {
        var offset = body + InputModeOffset;
        if (offset + 2 > item.Length)
        {
            throw new FwxFormatException(OcxTable, item.Offset + offset, "режим графического поля выходит за границы элемента");
        }
        return binary.D2(item.Offset + offset) switch
        {
            0 => GraphicFieldMode.Input,
            0xffff => GraphicFieldMode.InputOutput,
            _ => null
        };
    }

    /// <summary>Найти ссылку на Graphic list, у поля с вводом пропустив пустые служебные ссылки.</summary>
    /// <returns>General и свойства найденного списка.</returns>
    private static GraphicFieldGeneral ReadList(FwxDocument doc, TableItem item, long body,
        IReadOnlyList<VarReference> links, GraphicFieldGeneral field, int role)
    {
        for (var index = 0; index < links.Count; index++)
        {
            var link = links[index];
            if (link.Table != 0 && ReferenceHeader.ReadRole(doc.Binary, item.Offset + body, links.Count - index) == role)
            {
                return GraphicFieldListReader.Read(doc, item, link, field with { HasList = true });
            }
        }
        return field;
    }
}
