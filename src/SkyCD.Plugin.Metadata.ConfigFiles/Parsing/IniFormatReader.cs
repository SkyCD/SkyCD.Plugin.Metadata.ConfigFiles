using System.IO;
using System.Linq;
using System.Threading;
using IniParser.Exceptions;
using IniParser.Parser;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

internal sealed class IniFormatReader : IConfigFormatReader
{
    public string Format => "ini";

    public ConfigFilesFacts Read(byte[] bytes, ConfigFilesPluginOptions options, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new StreamReader(stream);
        try
        {
            var parser = new IniDataParser();
            parser.Configuration.AllowDuplicateKeys = true;
            parser.Configuration.AllowDuplicateSections = true;
            var text = reader.ReadToEnd();
            var data = parser.Parse(text);
            cancellationToken.ThrowIfCancellationRequested();
            return new ConfigFilesFacts
            {
                Format = Format,
                Valid = true,
                ByteLength = bytes.LongLength,
                KeyCount = data.Global.Count + data.Sections.Sum(section => section.Keys.Count),
                SectionCount = data.Sections.Count,
                TopLevelKeys = data.Sections.Select(section => section.SectionName)
                    .Concat(data.Global.Select(key => key.KeyName)).Take(options.MaxTopLevelNames).ToArray(),
                Lines = LinePreviewBuilder.Build(text, options, cancellationToken, Classify)
            };
        }
        catch (ParsingException)
        {
            return ConfigFilesDocumentReader.Invalid(Format, bytes.LongLength);
        }
    }

    private static ConfigLineKind Classify(string line) =>
        line[0] is ';' or '#' ? ConfigLineKind.Comment
            : line[0] == '[' && line.Contains(']') ? ConfigLineKind.Section
            : line.Contains('=') || line.Contains(':') ? ConfigLineKind.Key : ConfigLineKind.Rule;
}
