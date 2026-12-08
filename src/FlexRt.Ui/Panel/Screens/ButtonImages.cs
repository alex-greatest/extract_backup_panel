using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Pictures;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Извлечённые картинки подписей, графических полей и оформления с отложенным созданием адресов для холста.</summary>
public sealed class ButtonImages
{
    /// <summary>Разрешение ссылок PICTURE и языковых вариантов PICTURE_DISPATC.</summary>
    private readonly ButtonTexts _texts;

    /// <summary>Идентификатор таблицы TILED_PICTURE открытой панели; таблицы нет — null.</summary>
    private readonly int? _tiledTableId;

    /// <summary>Картинки по ссылкам TOC открытой панели (PICTURE и TILED_PICTURE).</summary>
    private readonly Dictionary<VarReference, PanelPicture> _pictures;

    /// <summary>Адреса уже показанных картинок; байты не преобразуются заново при выборе объекта.</summary>
    private readonly Dictionary<PanelPicture, string> _urls = new();

    /// <summary>Адреса картинок с применённым прозрачным цветом.</summary>
    private readonly Dictionary<(PanelPicture Picture, int ColorRgb), string> _transparentUrls = new();

    /// <summary>Собрать ссылки после завершения чтения картинок панели.</summary>
    public ButtonImages(FwxDocument document, ButtonTexts texts)
    {
        _texts = texts;
        var pictureTableId = document.FindTable("PICTURE")?.Id;
        _tiledTableId = document.FindTable("TILED_PICTURE")?.Id;
        _pictures = new Dictionary<VarReference, PanelPicture>(document.Pictures.Count);
        foreach (var picture in document.Pictures)
        {
            var tableId = picture.Table switch
            {
                "PICTURE" => pictureTableId,
                "TILED_PICTURE" => _tiledTableId,
                _ => document.FindTable(picture.Table)?.Id
            };
            if (tableId is { } id)
            {
                _pictures.Add(new VarReference(id, picture.Index), picture);
            }
        }
    }

    /// <summary>Адрес картинки ненажатой подписи из PICTURE.</summary>
    /// <returns>Адрес; ссылка или картинка отсутствует — null.</returns>
    public string? Caption(ButtonCaption caption) => Picture(caption.Picture);

    /// <summary>Адрес картинки по прямой ссылке PICTURE или языковому варианту PICTURE_DISPATC.</summary>
    /// <returns>Адрес картинки (при заданном прозрачном цвете — с альфа-каналом); картинка отсутствует — null.</returns>
    public string? Picture(VarReference? reference, int? language = null, int? transparentRgb = null)
    {
        if (_texts.ResolvePicture(reference, language) is not { } link || !_pictures.TryGetValue(link, out var picture))
        {
            return null;
        }
        return transparentRgb is { } color ? TransparentUrl(picture, color) : Url(picture);
    }

    /// <summary>Адрес исходной картинки рамки из TILED_PICTURE.</summary>
    /// <returns>Адрес; картинка не прочитана — null.</returns>
    public string? Frame(ButtonFrame frame) => _tiledTableId is { } id
        && _pictures.TryGetValue(new VarReference(id, frame.PictureIndex), out var picture)
        ? Url(picture) : null;

    /// <summary>Создать адрес PNG или JPEG один раз на открытую картинку.</summary>
    /// <returns>Адрес для CSS и элемента img.</returns>
    private string Url(PanelPicture picture)
    {
        if (_urls.TryGetValue(picture, out var url))
        {
            return url;
        }
        var mime = picture.Extension == "jpg" ? "jpeg" : picture.Extension;
        url = $"data:image/{mime};base64,{Convert.ToBase64String(picture.Data)}";
        _urls.Add(picture, url);
        return url;
    }

    /// <summary>Создать PNG с прозрачностью для точного совпадения RGB; при ошибке декодирования или отсутствии совпадений вернуть исходный адрес.</summary>
    /// <returns>Адрес картинки с применённым прозрачным цветом.</returns>
    private string TransparentUrl(PanelPicture picture, int colorRgb)
    {
        var key = (picture, colorRgb);
        if (_transparentUrls.TryGetValue(key, out var cached))
        {
            return cached;
        }
        var url = ApplyTransparentColor(picture.Data, colorRgb) ?? Url(picture);
        _transparentUrls.Add(key, url);
        return url;
    }

    /// <summary>Обнулить альфа-канал пикселей, совпадающих с <paramref name="colorRgb"/>, и закодировать результат в PNG.</summary>
    /// <returns>Data-URL PNG или null, если ни один пиксель не изменился либо байты не декодируются WPF.</returns>
    private static string? ApplyTransparentColor(byte[] data, int colorRgb)
    {
        try
        {
            using var input = new MemoryStream(data, writable: false);
            var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
            {
                return null;
            }
            var frame = decoder.Frames[0];
            BitmapSource source = frame.Format == PixelFormats.Bgra32
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            var width = source.PixelWidth;
            var height = source.PixelHeight;
            if (width <= 0 || height <= 0)
            {
                return null;
            }
            var stride = width * 4;
            var pixels = new byte[stride * height];
            source.CopyPixels(pixels, stride, 0);
            if (!ClearColorPixels(pixels, (byte)((colorRgb >> 16) & 0xff), (byte)((colorRgb >> 8) & 0xff), (byte)(colorRgb & 0xff)))
            {
                return null;
            }
            var dpiX = source.DpiX > 0 ? source.DpiX : 96;
            var dpiY = source.DpiY > 0 ? source.DpiY : 96;
            var bitmap = BitmapSource.Create(width, height, dpiX, dpiY, PixelFormats.Bgra32, null, pixels, stride);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var output = new MemoryStream(data.Length);
            encoder.Save(output);
            var encoded = output.TryGetBuffer(out var buffer) ? buffer.AsSpan() : output.ToArray();
            return $"data:image/png;base64,{Convert.ToBase64String(encoded)}";
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or InvalidOperationException or COMException)
        {
            return null;
        }
    }

    /// <summary>Обнулить альфа-канал непрозрачных BGRA-пикселей, совпадающих с заданным цветом.</summary>
    /// <returns><c>true</c>, если хотя бы один пиксель стал прозрачным.</returns>
    private static bool ClearColorPixels(byte[] pixels, byte red, byte green, byte blue)
    {
        var changed = false;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 3] != 0 && pixels[i] == blue && pixels[i + 1] == green && pixels[i + 2] == red)
            {
                pixels[i + 3] = 0;
                changed = true;
            }
        }
        return changed;
    }
}
