using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>Symbolic I/O field: General (режим, тег, число видимых строк, список из SYMB), Appearance, Layout, Flashing, Limits, Security и Events.</summary>
public static class SymbolicFieldGeneralParser
{
    /// <summary>Таблица выпадающих символических полей (Input и Input/output).</summary>
    private const string ComboTable = "VIEW_COMBOBOX";

    /// <summary>Таблица символических полей Output.</summary>
    private const string OutputTable = "VIEW_OUT";

    /// <summary>u32 вид объекта от конца ссылок.</summary>
    private const int KindOffset = 0x10;

    /// <summary>Выпадающий список (Input или Input/output) в VIEW_COMBOBOX.</summary>
    private const long ComboKind = 0x6bc000;

    /// <summary>Символическое поле Output в VIEW_OUT.</summary>
    private const long OutputKind = 0x88c000;

    /// <summary>Символическое поле TwoState в VIEW_STATEBUTTO.</summary>
    private const long StateKind = 0xaac000;

    /// <summary>u16 у VIEW_COMBOBOX: 0 — Input, 0xffff — Input/output (шаги 03 и 05).</summary>
    private const int ComboModeOffset = 0x24;

    /// <summary>u16 у VIEW_COMBOBOX: 0 — Button for selection list включена, 1 — выключена (шаги 00 и 02 layout-texts).</summary>
    private const int ComboDropDownButtonOffset = 0x28;

    /// <summary>u16 Visible entries у VIEW_COMBOBOX (шаги 03 и 04).</summary>
    private const int ComboEntriesOffset = 0x1c;

    /// <summary>Роль ссылки выпадающего списка на SYMB.</summary>
    private const int ComboListRole = 0x71;

    /// <summary>Роль ссылки Output на SYMB.</summary>
    private const int OutputListRole = 0x52;

    /// <summary>Прочитать подтверждённые виды символических полей, один раз на элемент.</summary>
    public static void Parse(FwxDocument doc)
    {
        foreach (var obj in doc.ScreenObjects.Where(o => o.Table is ComboTable or OutputTable or SymbolicFieldStateReader.Table)
                     .DistinctBy(o => o.Element))
        {
            try
            {
                if (ReadRecord(doc, obj) is { } field)
                {
                    doc.SymbolicFields.Add(field);
                }
            }
            catch (FwxFormatException error)
            {
                doc.Warnings.Add(error.Message);
            }
        }
    }

    /// <summary>Разобрать свойства символического поля по таблице и коду вида.</summary>
    /// <returns>Свойства или null для объекта другого вида.</returns>
    /// <exception cref="FwxFormatException">Запись объекта повреждена.</exception>
    private static SymbolicFieldGeneral? ReadRecord(FwxDocument doc, ScreenObject obj)
    {
        var table = doc.FindTable(obj.Element.Table)!;
        var item = ElementLink.Item(doc, table, obj.Element.Index);
        var b = doc.Binary;
        if (NamedElement.TryBodyOffset(b, item) is not { } body || body + KindOffset + 4 > item.Length)
        {
            return null;
        }
        var kind = b.D4(item.Offset + body + KindOffset);
        var state = kind == StateKind && table.Name == SymbolicFieldStateReader.Table;
        var output = kind == OutputKind && table.Name == OutputTable;
        if (!state && !output && (kind != ComboKind || table.Name != ComboTable))
        {
            return null;
        }
        var links = NamedElement.TryReferences(b, item) ?? [];
        var field = state
            ? SymbolicFieldStateReader.Read(doc, table, item, body,
                ReadTag(doc, links, new SymbolicFieldGeneral(obj.Element, SymbolicFieldMode.TwoState, null, false, null, null, false, null)))
            : ReadListField(doc, table, item, body, links, obj.Element, output);
        var who = $"запись {item.Index + 1}: объект {obj.Name}";
        var (authorization, authorizationRead) = ScreenObjectSecurityReader.TryReadAuthorization(doc, links);
        var (limits, flashOnLimit) = FieldLimitsReader.Read(doc, links, who, includePropertyAdapter: true);
        var events = !state && !output
            ? SymbolicFieldEventReader.Read(doc, table, item, body, links, who)
            : null;
        return field with
        {
            AllowOperatorControl = ScreenObjectSecurityReader.AllowsOperatorControl(b.D4(item.Offset + body)),
            Authorization = authorization,
            AuthorizationRead = authorizationRead,
            Flashing = ScreenObjectFlashingReader.ReadViaAdapter(doc, links),
            Limits = limits,
            FlashOnLimit = flashOnLimit,
            Events = events
        };
    }

    /// <summary>Прочитать General, флаг кнопки списка Layout, оформление и текстовый список для режимов Input, Input/output и Output.</summary>
    /// <returns>Поле со считанными режимом, оформлением и записями SYMB.</returns>
    /// <exception cref="FwxFormatException">Поля General выходят за границы записи.</exception>
    private static SymbolicFieldGeneral ReadListField(
        FwxDocument doc, TocEntry table, TableItem item, long body, IReadOnlyList<VarReference> links, VarReference element, bool output)
    {
        var b = doc.Binary;
        var mode = output ? SymbolicFieldMode.Output : ReadComboMode(b, table, item, body);
        var visible = output ? null : (int?)ReadWord(b, table, item, body + ComboEntriesOffset);
        var showDropDownButton = output ? null : ReadDropDownButton(doc, table, item, body);
        var symbol = ListLink(b, item, body, links, output ? OutputListRole : ComboListRole);
        var appearance = output
            ? SymbolicFieldAppearanceReader.ReadOutput(doc, table, item, body)
            : SymbolicFieldAppearanceReader.ReadCombo(doc, table, item, body);
        var field = new SymbolicFieldGeneral(element, mode, null, false, null, visible, symbol is not null, null)
        {
            Appearance = appearance,
            ShowDropDownButton = showDropDownButton
        };
        return symbol is { } link ? ReadSymbol(doc, table, item, field, link) : field;
    }

    /// <summary>Режим объекта VIEW_COMBOBOX.</summary>
    /// <returns>Режим или null для неподтверждённого кода.</returns>
    /// <exception cref="FwxFormatException">Код режима выходит за запись.</exception>
    private static SymbolicFieldMode? ReadComboMode(FwxBinary b, TocEntry table, TableItem item, long body) =>
        ReadWord(b, table, item, body + ComboModeOffset) switch
        {
            0 => SymbolicFieldMode.Input,
            0xffff => SymbolicFieldMode.InputOutput,
            _ => null
        };

    /// <summary>Прочитать флаг кнопки списка и предупредить, если он выходит за границы записи.</summary>
    /// <returns><c>true</c>, <c>false</c> или <c>null</c>, если флаг недоступен.</returns>
    private static bool? ReadDropDownButton(FwxDocument doc, TocEntry table, TableItem item, long body)
    {
        var offset = body + ComboDropDownButtonOffset;
        if (offset + 2 > item.Length)
        {
            doc.Warnings.Add(new FwxFormatException(table.Name, item.Offset + offset,
                "свойство Show drop-down button выходит за границы записи символического поля").Message);
            return null;
        }
        return doc.Binary.D2(item.Offset + offset) switch
        {
            0 => true,
            1 => false,
            _ => null
        };
    }

    /// <summary>Прочитать u16 в границах элемента.</summary>
    /// <returns>Значение поля.</returns>
    /// <exception cref="FwxFormatException">Поле выходит за запись.</exception>
    private static int ReadWord(FwxBinary b, TocEntry table, TableItem item, long offset) =>
        offset + 2 <= item.Length
            ? b.D2(item.Offset + offset)
            : throw new FwxFormatException(table.Name, item.Offset + offset, "поле General выходит за границы записи");

    /// <summary>Найти ссылку на список по её роли в заголовке объекта.</summary>
    /// <returns>Ссылка или null.</returns>
    private static VarReference? ListLink(FwxBinary b, TableItem item, long body, IReadOnlyList<VarReference> links, int role)
    {
        for (var i = 0; i < links.Count; i++)
        {
            if (ReferenceHeader.ReadRole(b, item.Offset + body, links.Count - i) == role)
            {
                return links[i];
            }
        }
        return null;
    }

    /// <summary>Прочитать управляющий тег и список отдельно, сохраняя уже прочитанные свойства при ошибке формата.</summary>
    /// <returns>General с найденным тегом и записями списка.</returns>
    private static SymbolicFieldGeneral ReadSymbol(FwxDocument doc, TocEntry owner, TableItem source, SymbolicFieldGeneral field, VarReference link)
    {
        try
        {
            if (doc.FindTable(link.Table) is not { Name: "SYMB" } table)
            {
                throw new FwxFormatException(owner.Name, source.Offset, "ссылка текстового списка символического поля ведёт не на SYMB");
            }
            var item = ElementLink.Item(doc, table, link.Index, "символическое поле");
            var (end, links) = ReferenceHeader.Read(doc.Binary, item, table.Name);
            field = ReadTag(doc, links, field);
            if (SymbolListLayout.ReadSingleBit(doc.Binary, item, end) is not { } bit)
            {
                return SymbolTextReader.ReadEntries(doc, item, end) is { } list
                    ? field with { Entries = list.Entries, ListUsesBitNumbers = list.BitNumbers }
                    : field;
            }
            field = field with { BitNumber = bit.Bit };
            var values = item.Offset + bit.Values;
            return field with
            {
                Entries = [new SymbolTextEntry(0, 0, SymbolTextReader.ReadIndex(doc, values)),
                    new SymbolTextEntry(1, 1, SymbolTextReader.ReadIndex(doc, values + SymbolListLayout.ValueSize))]
            };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field;
        }
    }

    /// <summary>Прочитать управляющий тег, сохраняя уже разобранные свойства при ошибке формата.</summary>
    /// <returns>Свойства с именем тега или отметкой, что тег не прочитан.</returns>
    private static SymbolicFieldGeneral ReadTag(FwxDocument doc, IReadOnlyList<VarReference> links, SymbolicFieldGeneral field)
    {
        VarReference? chosen = null;
        foreach (var candidate in links)
        {
            if (candidate.Table == 0)
            {
                continue;
            }
            var name = doc.FindTable(candidate.Table)?.Name;
            if (IoFieldTagReader.IsTagTable(name))
            {
                chosen = candidate;
                break;
            }
            if (name == ValueChangeList.Table)
            {
                chosen ??= candidate;
            }
        }
        if (chosen is not { } link)
        {
            return field;
        }
        try
        {
            var tag = IoFieldTagReader.ReadSingle(doc, link);
            return field with { Tag = tag.Name, TagUnread = tag.Via is not null };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field with { TagUnread = true };
        }
    }
}
