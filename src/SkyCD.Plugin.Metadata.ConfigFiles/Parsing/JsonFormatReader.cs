using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

internal sealed class JsonFormatReader(bool allowComments = false) : IConfigFormatReader
{
    public string Format => allowComments ? "jsonc" : "json";

    public ConfigFilesFacts Read(byte[] bytes, ConfigFilesPluginOptions options, CancellationToken cancellationToken)
    {
        ReadOnlyMemory<byte> source = bytes;
        if (source.Span.StartsWith("\uFEFF"u8))
        {
            source = source[3..];
        }

        try
        {
            using var document = JsonDocument.Parse(source, new JsonDocumentOptions
            {
                CommentHandling = allowComments ? JsonCommentHandling.Skip : JsonCommentHandling.Disallow,
                AllowTrailingCommas = allowComments
            });
            cancellationToken.ThrowIfCancellationRequested();
            var root = document.RootElement;
            return new ConfigFilesFacts
            {
                Format = Format,
                Valid = true,
                ByteLength = bytes.LongLength,
                CommentCount = allowComments ? CountComments(source.Span, cancellationToken) : 0,
                KeyCount = root.ValueKind == JsonValueKind.Object ? root.EnumerateObject().Count() : 0,
                TopLevelKeys = root.ValueKind == JsonValueKind.Object
                    ? root.EnumerateObject().Take(options.MaxTopLevelNames).Select(property => property.Name).ToArray()
                    : [],
                Lines = BuildPreview(source.Span, options, allowComments, cancellationToken)
            };
        }
        catch (JsonException exception)
        {
            return ConfigFilesDocumentReader.Invalid(Format, bytes.LongLength, "invalid",
                (int)(exception.LineNumber.GetValueOrDefault() + 1),
                (int)(exception.BytePositionInLine.GetValueOrDefault() + 1));
        }
    }

    private static IReadOnlyList<ConfigFilesPreviewLine> BuildPreview(ReadOnlySpan<byte> source,
        ConfigFilesPluginOptions options, bool allowComments, CancellationToken cancellationToken)
    {
        var page = new PageBuilder(options);
        var reader = new Utf8JsonReader(source, new JsonReaderOptions
        {
            CommentHandling = allowComments ? JsonCommentHandling.Allow : JsonCommentHandling.Disallow,
            AllowTrailingCommas = allowComments
        });
        var containers = new Stack<bool>();
        string? pendingKey = null;
        JsonTokenType? rootContainer = null;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (page.IsFull)
            {
                break;
            }

            switch (reader.TokenType)
            {
                case JsonTokenType.Comment:
                    page.AddComment(Indent(Math.Max(0, containers.Count - 1)), reader.GetComment() ?? string.Empty);
                    break;
                case JsonTokenType.PropertyName:
                    pendingKey = Sanitize(reader.GetString() ?? string.Empty);
                    break;
                case JsonTokenType.StartObject:
                case JsonTokenType.StartArray:
                    AddContainerStart(page, reader.TokenType, ref pendingKey, containers, ref rootContainer);
                    containers.Push(reader.TokenType == JsonTokenType.StartObject);
                    break;
                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    if (containers.Count > 0)
                    {
                        containers.Pop();
                    }

                    break;
                default:
                    var value = FormatValue(ref reader);
                    var indent = Indent(Math.Max(0, containers.Count - 1));
                    if (pendingKey is not null)
                    {
                        page.AddKeyValue(indent, pendingKey, value, null);
                        pendingKey = null;
                    }
                    else if (containers.Count > 0 && !containers.Peek())
                    {
                        page.AddValueLine(indent, "- " + value, null);
                    }
                    else
                    {
                        page.AddValueLine(indent, value, null);
                    }

                    break;
            }
        }

        if (page.Lines.Count == 0 && rootContainer is { } container)
        {
            page.AddValueLine(string.Empty, container == JsonTokenType.StartObject ? "{}" : "[]", null);
        }

        return page.Lines;
    }

    private static void AddContainerStart(PageBuilder page, JsonTokenType tokenType, ref string? pendingKey,
        Stack<bool> containers, ref JsonTokenType? rootContainer)
    {
        var isObject = tokenType == JsonTokenType.StartObject;
        var kind = isObject ? "{}" : "[]";
        if (pendingKey is not null)
        {
            page.AddKeyValue(Indent(Math.Max(0, containers.Count - 1)), pendingKey, kind, null);
            pendingKey = null;
        }
        else if (containers.Count == 0)
        {
            rootContainer ??= tokenType;
        }
        else if (!containers.Peek())
        {
            page.AddValueLine(Indent(Math.Max(0, containers.Count - 1)), "- " + kind, null);
        }
    }

    private static string FormatValue(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return "\"" + Sanitize(reader.GetString() ?? string.Empty) + "\"";
            case JsonTokenType.Number:
                return Encoding.UTF8.GetString(reader.ValueSpan);
            case JsonTokenType.True:
                return "true";
            case JsonTokenType.False:
                return "false";
            case JsonTokenType.Null:
                return "null";
            default:
                return string.Empty;
        }
    }

    private static string Sanitize(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);

    private static string Indent(int depth) => new(' ', depth * 2);

    private static int CountComments(ReadOnlySpan<byte> source, CancellationToken cancellationToken)
    {
        var reader = new Utf8JsonReader(source, new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Allow,
            AllowTrailingCommas = true
        });
        var count = 0;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.TokenType == JsonTokenType.Comment)
            {
                count++;
            }
        }

        return count;
    }
}
