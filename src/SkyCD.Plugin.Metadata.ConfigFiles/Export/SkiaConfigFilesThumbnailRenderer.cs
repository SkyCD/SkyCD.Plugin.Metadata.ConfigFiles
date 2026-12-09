using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Imaging;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Export;

/// <summary>
/// Draws keys in bold, values in the regular face and comments in italic on one shared page.
/// A missing rasterizer returns null so metadata is still published.
/// </summary>
public sealed class SkiaConfigFilesThumbnailRenderer : IConfigFilesThumbnailRenderer
{
    public bool IsAvailable => true;

    public Task<byte[]?> RenderAsync(
        IReadOnlyList<ConfigFilesPreviewLine> lines,
        int maxDimension,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDimension);

        try
        {
            return Task.FromResult(RenderCore(lines, maxDimension, cancellationToken));
        }
        catch (Exception exception) when (exception is DllNotFoundException
            or TypeInitializationException
            or EntryPointNotFoundException
            or InvalidOperationException
            or ArgumentException
            or NotSupportedException)
        {
            return Task.FromResult<byte[]?>(null);
        }
    }

    private static byte[]? RenderCore(
        IReadOnlyList<ConfigFilesPreviewLine> lines,
        int maxDimension,
        CancellationToken cancellationToken)
    {
        using var page = DocumentThumbnailRenderer.TryCreate(maxDimension, beginAtMargin: true);
        if (page is null)
        {
            return null;
        }

        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            page.AdvanceLine();
            if (page.IsFinished)
            {
                break;
            }

            foreach (var span in line.Spans)
            {
                var style = span.Kind switch
                {
                    ConfigFilesSpanKind.Key => DocumentTextStyle.Bold,
                    ConfigFilesSpanKind.Comment => DocumentTextStyle.Italic,
                    _ => DocumentTextStyle.Regular
                };

                if (!page.TryDrawText(span.Text, style, cancellationToken: cancellationToken))
                {
                    return page.EncodePng();
                }
            }
        }

        return page.EncodePng();
    }
}
