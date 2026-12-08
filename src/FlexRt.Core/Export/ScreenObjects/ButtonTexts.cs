using FlexRt.Export.Pictures;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Export.ScreenObjects;

/// <summary>Тексты General и Texts кнопки, управляющие теги и имена файлов извлечённых картинок.</summary>
public sealed class ButtonTexts
{
    /// <summary>Строки панели по языку и номеру.</summary>
    private readonly LanguageStrings _strings;

    /// <summary>Имена файлов картинок по ссылке из General.</summary>
    private readonly Dictionary<VarReference, string> _pictures;

    /// <summary>Ссылки на варианты каждой многоязычной картинки.</summary>
    private readonly Dictionary<VarReference, Dictionary<int, VarReference>> _pictureVariants;

    /// <summary>Имена прямых тегов VAR по ссылке из SYMB.</summary>
    private readonly Dictionary<VarReference, string> _tags;

    /// <summary>Собрать данные отображения один раз на панель после завершения разбора.</summary>
    public ButtonTexts(FwxDocument doc)
    {
        _strings = LanguageStrings.Of(doc);
        _pictureVariants = doc.PictureVariants;
        _pictures = new Dictionary<VarReference, string>();
        foreach (var picture in doc.Pictures)
        {
            if (doc.FindTable(picture.Table) is { } table)
            {
                _pictures.Add(new VarReference(table.Id, picture.Index), PictureArchiveExporter.EntryName(picture));
            }
        }
        var vars = doc.FindTable("VAR");
        _tags = vars is null ? [] : doc.Tags.ToDictionary(t => new VarReference(vars.Id, t.Index - 1), t => t.Name);
    }

    /// <summary>Режим Mode как в TIA; списки выбираются внутри Text или Graphic.</summary>
    /// <returns>Имя режима.</returns>
    public static string Mode(ButtonMode mode) => mode switch
    {
        ButtonMode.Text or ButtonMode.TextList => "Text",
        ButtonMode.Graphic or ButtonMode.GraphicList => "Graphic",
        ButtonMode.GraphicAndText => "Graphics and text",
        ButtonMode.Invisible => "Invisible",
        _ => "Не разобрано"
    };

    /// <summary>Текст подписи на выбранном языке; «Все языки» или отсутствующий язык — первый язык панели.</summary>
    /// <returns>Текст как в STRINGSTORE; текстовой подписи нет — пусто.</returns>
    public string Text(ButtonCaption caption, int? language)
    {
        var selected = SelectedLanguage(language);
        return caption.TextIndex is { } index && selected is { } lcid ? _strings.Text(lcid, index) : "";
    }

    /// <summary>Подписи состояний и Tooltip кнопки на всех языках Runtime.</summary>
    /// <returns>Строки Texts с непустым значением хотя бы на одном языке.</returns>
    public IReadOnlyList<ObjectTextRow> TextRows(ButtonGeneral button, string objectName, ScreenObjectTooltips tooltips)
    {
        var rows = new List<ObjectTextRow>();
        ObjectTextRow.AddStateCaptions(rows, objectName, _strings, button.Off.TextIndex, button.On.TextIndex);
        if (tooltips.TooltipRow(button.Element, objectName) is { } tooltip)
        {
            rows.Add(tooltip);
        }
        return rows;
    }

    /// <summary>Имя файла картинки из General — то же, что в галерее и images.zip.</summary>
    /// <returns>Имя файла; ссылка есть, а картинка не прочитана — сообщение; ссылки нет — пусто.</returns>
    public string Picture(ButtonCaption caption) => Picture(caption.Picture);

    /// <summary>Имя извлечённой картинки по ссылке. Для нескольких вариантов — по выбранному языку или первому языку панели.</summary>
    /// <returns>Имя файла, сообщение для непрочитанной картинки или пустая строка без ссылки.</returns>
    public string Picture(VarReference? picture, int? language = null)
    {
        if (picture is null)
        {
            return "";
        }
        return ResolvePicture(picture, language) is { } target
            ? _pictures.GetValueOrDefault(target, "не прочитано")
            : "не прочитано";
    }

    /// <summary>Разрешить прямую ссылку PICTURE или языковой вариант PICTURE_DISPATC для выбранного языка.</summary>
    /// <returns>Ссылка на запись PICTURE; ссылка отсутствует или вариант языка не найден — null.</returns>
    public VarReference? ResolvePicture(VarReference? picture, int? language = null)
    {
        if (picture is not { } link)
        {
            return null;
        }
        if (!_pictureVariants.TryGetValue(link, out var variants))
        {
            return link;
        }
        var selected = SelectedLanguage(language);
        return selected is { } lcid && variants.TryGetValue(lcid, out var variant) ? variant : null;
    }

    /// <summary>Имя прямого управляющего тега списка.</summary>
    /// <returns>Имя; неизвестная связь — сообщение, списка нет — пусто.</returns>
    public string Tag(ButtonCaptionList? list) => list is null ? "" : list.Tag is { } link
        ? _tags.GetValueOrDefault(link, "не прочитано")
        : "Не разобрано";

    /// <summary>Выбрать указанный язык панели, иначе первый доступный.</summary>
    /// <returns>LCID или null, если языков нет.</returns>
    private int? SelectedLanguage(int? language) =>
        LanguageChoice.Kept(_strings.Languages, language) ?? LanguageChoice.First(_strings.Languages);
}
