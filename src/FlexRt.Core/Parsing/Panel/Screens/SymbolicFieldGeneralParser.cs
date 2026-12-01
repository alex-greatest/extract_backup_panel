using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;

namespace FlexRt.Parsing.Panel.Screens;

/// <summary>Symbolic I/O field: General (режим, тег, число видимых строк, список из SYMB) и Appearance.</summary>
public static class SymbolicFieldGeneralParser
{
    /// <summary>Таблица двухпозиционных символических полей.</summary>
    private const string StateTable = "VIEW_STATEBUTTO";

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

    /// <summary>u16 Visible entries у VIEW_COMBOBOX (шаги 03 и 04).</summary>
    private const int ComboEntriesOffset = 0x1c;

    /// <summary>u32 OnValue у TwoState (шаг 15).</summary>
    private const int StateOnValueOffset = 0x20;

    /// <summary>u32 длина блока оформления от начала блока.</summary>
    private const int StyleSizeOffset = 0x14;

    /// <summary>Начало блока оформления.</summary>
    private const int StyleOffset = 0x18;

    /// <summary>Метка после блока оформления TwoState; за ней ссылка FONT и подписи.</summary>
    private const long StateStyleMark = 0x1ffffe00;

    /// <summary>От метки после оформления до дескрипторов Text off и Text on и их индексов.</summary>
    private const int StateTextOffset = 0x08;

    /// <summary>Длина блока дескрипторов и индексов Text off и Text on (четыре u32).</summary>
    private const int StateTextBlockSize = 0x10;

    /// <summary>Дескриптор Text off в TwoState.</summary>
    private const long StateOffText = 4;

    /// <summary>Дескриптор Text on в TwoState.</summary>
    private const long StateOnText = 0x80000003;

    /// <summary>Длина ссылки в заголовке именованного элемента.</summary>
    private const int LinkSize = 8;

    /// <summary>Смещение роли в ссылке заголовка.</summary>
    private const int LinkRoleOffset = 0x04;

    /// <summary>Роль ссылки выпадающего списка на SYMB.</summary>
    private const int ComboListRole = 0x71;

    /// <summary>Роль ссылки Output на SYMB.</summary>
    private const int OutputListRole = 0x52;

    /// <summary>Прочитать подтверждённые виды символических полей, один раз на элемент.</summary>
    public static void Parse(FwxDocument doc)
    {
        foreach (var obj in doc.ScreenObjects.Where(o => o.Table is "VIEW_COMBOBOX" or "VIEW_OUT" or StateTable)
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

    /// <summary>Разобрать General по таблице и коду вида.</summary>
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
        if (kind == StateKind && table.Name == StateTable)
        {
            return ReadState(doc, table, obj.Element, item, body, NamedElement.TryReferences(b, item) ?? []);
        }
        var output = kind == OutputKind && table.Name == "VIEW_OUT";
        if (!output && (kind != ComboKind || table.Name != "VIEW_COMBOBOX"))
        {
            return null;
        }
        var links = NamedElement.TryReferences(b, item) ?? [];
        var mode = output ? SymbolicFieldMode.Output : ReadComboMode(b, table, item, body);
        var visible = output ? null : (int?)ReadWord(b, table, item, body + ComboEntriesOffset);
        var symbol = ListLink(b, item, body, links, output ? OutputListRole : ComboListRole);
        var appearance = output
            ? SymbolicFieldAppearanceReader.ReadOutput(doc, table, item, body)
            : SymbolicFieldAppearanceReader.ReadCombo(doc, table, item, body);
        var field = new SymbolicFieldGeneral(obj.Element, mode, null, false, null, visible, symbol is not null, null)
        {
            Appearance = appearance
        };
        return symbol is { } link ? ReadSymbol(doc, table, item, field, link) : field;
    }

    /// <summary>Прочитать тег, OnValue, оформление и подписи выключенного и включённого состояния.</summary>
    /// <returns>General режима TwoState; повреждённые части пропускаются с предупреждением.</returns>
    private static SymbolicFieldGeneral ReadState(
        FwxDocument doc, TocEntry table, VarReference element, TableItem item, long body, IReadOnlyList<VarReference> links)
    {
        var field = ReadTag(doc, links,
            new SymbolicFieldGeneral(element, SymbolicFieldMode.TwoState, null, false, null, null, false, null)
            {
                Appearance = SymbolicFieldAppearanceReader.ReadState(doc, table, item, body)
            });
        var p = item.Offset + body;
        if (body + StateOnValueOffset + 4 <= item.Length)
        {
            return ReadStateTexts(doc, item, body, field with { OnValue = doc.Binary.D4(p + StateOnValueOffset) });
        }
        doc.Warnings.Add(new FwxFormatException(StateTable, p + StateOnValueOffset,
            "On value выходит за границы записи символического поля").Message);
        return field;
    }

    /// <summary>Прочитать подписи выключенного и включённого состояния TwoState после блока оформления.</summary>
    /// <returns>General с подписями или прежними полями при их отсутствии или ошибке.</returns>
    private static SymbolicFieldGeneral ReadStateTexts(FwxDocument doc, TableItem item, long body, SymbolicFieldGeneral field)
    {
        var b = doc.Binary;
        var p = item.Offset + body;
        var styleEnd = body + StyleOffset + b.D4(p + StyleSizeOffset);
        if (styleEnd > item.Length)
        {
            doc.Warnings.Add(new FwxFormatException(StateTable, p + StyleSizeOffset,
                "блок оформления выходит за границы записи символического поля").Message);
            return field;
        }
        var mark = (styleEnd + 3) / 4 * 4;
        if (mark + 4 > item.Length || b.D4(item.Offset + mark) != StateStyleMark)
        {
            return field;
        }
        var text = item.Offset + mark + StateTextOffset;
        if (mark + StateTextOffset + StateTextBlockSize > item.Length)
        {
            doc.Warnings.Add(new FwxFormatException(StateTable, item.Offset + mark,
                "подписи состояний выходят за границы записи символического поля").Message);
            return field;
        }
        if (b.D4(text) != StateOffText || b.D4(text + 0x08) != StateOnText)
        {
            return field;
        }
        try
        {
            return field with
            {
                OffTextIndex = SymbolTextReader.ReadIndex(doc, text + 0x04, StateTable),
                OnTextIndex = SymbolTextReader.ReadIndex(doc, text + 0x0c, StateTable),
                StateTextsRead = true
            };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field;
        }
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
        var first = item.Offset + body - links.Count * LinkSize;
        for (var i = 0; i < links.Count; i++)
        {
            if (b.D2(first + i * LinkSize + LinkRoleOffset) == role)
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
        var tagLinks = links.Where(link => IsTagLink(doc, link)).ToArray();
        if (tagLinks.Length == 0)
        {
            return field;
        }
        try
        {
            var tag = IoFieldTagReader.Read(doc, tagLinks);
            return field with { Tag = tag.Name, TagUnread = tag.Via is not null };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field with { TagUnread = true };
        }
    }

    /// <summary>Ссылка, которую существующий разбор тегов может разрешить.</summary>
    /// <returns>Ссылка на тег либо на ADAPTVALUECHANG.</returns>
    private static bool IsTagLink(FwxDocument doc, VarReference link) =>
        doc.FindTable(link.Table)?.Name is "VAR" or "VARLIST" or "ADAPTVALUECHANG";
}
