using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

internal class XmlConfigFormatReader : IConfigFormatReader
{
    public virtual string Format => "xml-config";

    protected virtual bool SupportsRoot(XElement root) => true;

    protected virtual System.Collections.Generic.IEnumerable<string> ReadKeys(XElement root) =>
        root.Elements().Select(element => element.Name.LocalName);

    public ConfigFilesFacts Read(byte[] bytes, ConfigFilesPluginOptions options, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null
        });
        try
        {
            reader.MoveToContent();
            if (reader.NodeType != XmlNodeType.Element)
            {
                return ConfigFilesDocumentReader.Invalid(Format, bytes.LongLength);
            }

            var root = (XElement)XNode.ReadFrom(reader);
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!SupportsRoot(root))
            {
                return ConfigFilesDocumentReader.Invalid(Format, bytes.LongLength);
            }

            var keys = ReadKeys(root);
            var page = new PageBuilder(options);
            AddXmlPreview(page, root, string.Empty, cancellationToken);
            return new ConfigFilesFacts
            {
                Format = Format,
                Valid = true,
                ByteLength = bytes.LongLength,
                KeyCount = keys.Count(),
                TopLevelKeys = keys.Take(options.MaxTopLevelNames).ToArray(),
                Lines = page.Lines
            };
        }
        catch (XmlException exception)
        {
            return ConfigFilesDocumentReader.Invalid(Format, bytes.LongLength, "invalid",
                exception.LineNumber, exception.LinePosition);
        }
    }

    private static void AddXmlPreview(PageBuilder page, XElement element, string indent,
        CancellationToken cancellationToken)
    {
        if (page.IsFull)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (element.Name.LocalName == "key")
        {
            page.AddKeyLine(indent, element.Value.Trim(), null);
            return;
        }

        page.AddKeyLine(indent, "<" + element.Name.LocalName + ">", null);
        foreach (var attribute in element.Attributes())
        {
            page.AddKeyValue(indent + "  ", "@" + attribute.Name.LocalName, attribute.Value, null);
        }

        foreach (var node in element.Nodes())
        {
            if (page.IsFull)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            switch (node)
            {
                case XElement child:
                    AddXmlPreview(page, child, indent + "  ", cancellationToken);
                    break;
                case XComment comment:
                    page.AddCommentLine(indent + "  ", comment.Value);
                    break;
                case XText text when !string.IsNullOrWhiteSpace(text.Value):
                    page.AddValueLine(indent + "  ", text.Value.Trim(), null);
                    break;
            }
        }
    }
}
