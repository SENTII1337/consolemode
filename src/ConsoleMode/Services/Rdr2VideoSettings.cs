using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace ConsoleMode.Services;

/// <summary>Edits only RDR2's video section; graphics, DLSS and the rendering API are shared untouched.</summary>
public static class Rdr2VideoSettings
{
    public static string CaptureVideo(string xml) => ReadVideo(Parse(xml)).ToString(SaveOptions.DisableFormatting);

    public static string Apply(string xml, int width, int height, int frequency, DisplayRate? exactRate = null)
    {
        if (width <= 0 || height <= 0 || frequency <= 0) throw Invalid();
        var numerator = frequency;
        var denominator = 1;
        if (exactRate is { } rate)
        {
            if (!rate.Valid || rate.Numerator > int.MaxValue || rate.Denominator > int.MaxValue
                || Math.Abs(rate.Hertz - frequency) >= 1) throw Invalid();
            numerator = (int)rate.Numerator;
            denominator = (int)rate.Denominator;
        }
        var document = Parse(xml);
        var video = ReadVideo(document);
        var changed = Set(video, "screenWidth", width) | Set(video, "screenHeight", height);
        // Some installations have no windowed fields. Don't invent them or change the window mode.
        changed |= Set(video, "screenWidthWindowed", width) | Set(video, "screenHeightWindowed", height);
        if ((long)denominator * Number(video, Numerator) != (long)numerator * Number(video, Denominator))
        {
            Set(video, Numerator, numerator);
            Set(video, Denominator, denominator);
            changed = true;
        }
        return changed ? Serialize(document) : xml;
    }

    private const string Numerator = "refreshRateNumerator";
    private const string Denominator = "refreshRateDenominator";
    private static readonly string[] Dimensions =
        ["screenWidth", "screenHeight", "screenWidthWindowed", "screenHeightWindowed"];

    public static string Restore(string currentXml, string originalVideo, string? appliedVideo = null)
    {
        var document = Parse(currentXml);
        var current = ReadVideo(document);
        var original = ParseVideo(originalVideo);
        var applied = appliedVideo is null ? null : ParseVideo(appliedVideo);
        // Version 1 recorded only the original. It always forced borderless, a single size
        // and integer Hz. Do not roll back an unrecognizable or subsequently edited layout.
        var legacy = applied is null;
        if (legacy && (Number(current, "windowed") != 2 || Number(current, Denominator) != 1
            || Number(current, "screenWidthWindowed") != Number(current, "screenWidth")
            || Number(current, "screenHeightWindowed") != Number(current, "screenHeight")))
            return currentXml;

        bool StillOurs(string field) => legacy || Number(current, field) == Number(applied!, field);
        bool RestoreField(string field)
        {
            var before = Number(original, field);
            if (!StillOurs(field) || before == Number(current, field)) return false;
            if (before is { } value) return Set(current, field, value);
            if (!legacy) return false;
            current.Element(field)?.Remove(); // v1 inserted missing windowed dimensions
            return true;
        }

        bool changed = false;
        foreach (var field in Dimensions) changed |= RestoreField(field);
        // Never mix the numerator the game chose with an old denominator (or vice versa).
        if (StillOurs(Numerator) && StillOurs(Denominator))
        {
            changed |= RestoreField(Numerator);
            changed |= RestoreField(Denominator);
        }
        if (legacy) changed |= RestoreField("windowed");
        return changed ? Serialize(document) : currentXml;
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

    private static int? Number(XElement video, string field) => (int?)video.Element(field)?.Attribute("value");

    private static bool Set(XElement video, string name, int value)
    {
        if (video.Element(name) is not { } element || Number(video, name) == value) return false;
        element.SetAttributeValue("value", value.ToString(CultureInfo.InvariantCulture));
        return true;
    }

    private static XmlReaderSettings ReaderSettings() => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    private static string Serialize(XDocument document) =>
        (document.Declaration is { } declaration ? declaration.ToString() : "")
        + document.ToString(SaveOptions.DisableFormatting);

    private static Rdr2SettingsException Invalid(Exception? inner = null) => new("Rdr2SettingsInvalid", inner);
}

public sealed class Rdr2SettingsException(string messageKey, Exception? inner = null) : Exception(messageKey, inner)
{
    public string MessageKey { get; } = messageKey;
}
