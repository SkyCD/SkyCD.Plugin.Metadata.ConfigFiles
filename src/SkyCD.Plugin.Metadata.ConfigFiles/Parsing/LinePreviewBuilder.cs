using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

internal static class LinePreviewBuilder
{
    public static IReadOnlyList<ConfigFilesPreviewLine> Build(
        string text,
        ConfigFilesPluginOptions options,
        CancellationToken cancellationToken,
        Func<string, ConfigLineKind> classify,
        bool recognizeContinuation = false)
    {
        var page = new PageBuilder(options);
        using var reader = new StringReader(text);
        var continuation = false;
        while (reader.ReadLine() is { } raw)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var kind = continuation ? ConfigLineKind.Continuation : classify(line);
            continuation = recognizeContinuation && kind is not (ConfigLineKind.Invalid or ConfigLineKind.Comment)
                && EndsWithUnescapedBackslash(line);
            Add(page, kind, line);
            if (page.IsFull)
            {
                break;
            }
        }

        return page.Lines;
    }

    public static void Add(PageBuilder page, ConfigLineKind kind, string line)
    {
        switch (kind)
        {
            case ConfigLineKind.Comment:
                page.AddCommentLine(string.Empty, line);
                break;
            case ConfigLineKind.Section:
                page.AddKeyLine(string.Empty, line, null);
                break;
            case ConfigLineKind.Key:
                if (TrySplitKeyValue(line, out var key, out var value))
                {
                    page.AddKeyValue(string.Empty, key, value, null);
                }
                else
                {
                    page.AddKeyLine(string.Empty, line, null);
                }

                break;
            case ConfigLineKind.Continuation:
                page.AddValueLine("  ", line, null);
                break;
            default:
                page.AddValueLine(string.Empty, line, null);
                break;
        }
    }

    public static bool EndsWithUnescapedBackslash(string line)
    {
        var index = line.Length;
        while (index > 0 && line[index - 1] == '\\')
        {
            index--;
        }

        return (line.Length - index) % 2 != 0;
    }

    private static bool TrySplitKeyValue(string line, out string key, out string value)
    {
        var separator = line.IndexOfAny(['=', ':']);
        if (separator <= 0)
        {
            separator = line.IndexOfAny([' ', '\t']);
        }

        if (separator <= 0)
        {
            key = string.Empty;
            value = string.Empty;
            return false;
        }

        key = line[..separator].Trim();
        value = line[(separator + 1)..].Trim();
        return key.Length > 0;
    }
}
