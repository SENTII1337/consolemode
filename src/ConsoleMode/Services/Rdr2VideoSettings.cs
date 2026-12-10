using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace ConsoleMode.Services;

/// <summary>Edits only RDR2's video section; graphics, DLSS and the rendering API are shared untouched.</summary>
public static class Rdr2VideoSettings
{
    public static string CaptureVideo(string xml) => ReadVideo(Parse(xml)).ToString(SaveOptions.DisableFormatting);

    public static string Apply(string xml, int width, int height, int frequency)
    {
        if (width <= 0 || height <= 0 || frequency <= 0) throw Invalid();
        var document = Parse(xml);
        var video = ReadVideo(document);
        Set(video, "screenWidth", width);
        Set(video, "screenHeight", height);
        Set(video, "screenWidthWindowed", width);
        Set(video, "screenHeightWindowed", height);
        Set(video, "refreshRateNumerator", frequency);
        Set(video, "refreshRateDenominator", 1);
        Set(video, "windowed", 2); // RDR2: borderless, using the prepared desktop's output mode.
        return Serialize(document);
    }

    public static string Restore(string currentXml, string originalVideo)
    {
        var document = Parse(currentXml);
        var current = ReadVideo(document);
        current.ReplaceWith(ParseVideo(originalVideo));
        return Serialize(document);
    }

    public static void ValidateVideoBackup(string originalVideo) => _ = ParseVideo(originalVideo);

    private static XElement ParseVideo(string originalVideo)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(originalVideo), ReaderSettings());
            var original = XElement.Load(reader, LoadOptions.PreserveWhitespace);
            if (original.Name != "video") throw Invalid();
            Validate(original);
            return original;
        }
        catch (XmlException ex) { throw Invalid(ex); }
    }

    private static XDocument Parse(string xml)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), ReaderSettings());
            var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            if (document.Root?.Name != "rage__fwuiSystemSettingsCollection") throw Invalid();
            return document;
        }
        catch (XmlException ex) { throw Invalid(ex); }
    }

    private static XElement ReadVideo(XDocument document)
    {
        var sections = document.Root!.Elements("video").ToArray();
        if (sections.Length != 1) throw Invalid();
        Validate(sections[0]);
        return sections[0];
    }

    private static void Validate(XElement video)
    {
        foreach (var name in new[] { "screenWidth", "screenHeight", "screenWidthWindowed", "screenHeightWindowed",
                     "refreshRateNumerator", "refreshRateDenominator", "windowed" })
        {
            var nodes = video.Elements(name).ToArray();
            if (nodes.Length == 0 && name is ("screenWidthWindowed" or "screenHeightWindowed")) continue;
            if (nodes.Length != 1 || !int.TryParse((string?)nodes[0].Attribute("value"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var value) || value < (name == "windowed" ? 0 : 1))
                throw Invalid();
        }
    }

    private static void Set(XElement video, string name, int value)
    {
        var element = video.Element(name);
        if (element is null)
        {
            element = new XElement(name);
            video.Add(element);
        }
        element.SetAttributeValue("value", value.ToString(CultureInfo.InvariantCulture));
    }

    private static XmlReaderSettings ReaderSettings() => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    private static string Serialize(XDocument document) =>
        (document.Declaration is { } declaration ? declaration + Environment.NewLine : "")
        + document.ToString(SaveOptions.DisableFormatting);

    private static Rdr2SettingsException Invalid(Exception? inner = null) => new("Rdr2SettingsInvalid", inner);
}

public sealed class Rdr2SettingsException(string messageKey, Exception? inner = null) : Exception(messageKey, inner)
{
    public string MessageKey { get; } = messageKey;
}
