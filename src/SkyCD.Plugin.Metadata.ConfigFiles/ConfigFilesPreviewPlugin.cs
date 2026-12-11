using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.ConfigFiles.Exceptions;
using SkyCD.Plugin.Metadata.ConfigFiles.Export;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;
using SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

namespace SkyCD.Plugin.Metadata.ConfigFiles;

/// <summary>
/// Draws a structure-aware first page at index time. The priority sits above the text plugin's plain page so
/// the list thumbnail uses this image. A missing rasterizer omits the artifact and leaves metadata intact.
/// </summary>
public sealed class ConfigFilesPreviewPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Configuration Preview";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => ConfigFilesDocumentReader.Resolve(input, properties) is YamlFormatReader or TomlFormatReader;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));


    private const string ThumbnailContentType = "image/png";

    /// <summary>Above the text plugin's default, so this page wins the list thumbnail.</summary>
    internal const int PreviewPriority = 10;

    private readonly ConfigFilesPluginOptions options;
    private readonly IConfigFilesThumbnailRenderer renderer;

    public ConfigFilesPreviewPlugin()
        : this(ConfigFilesPluginOptions.Default, new SkiaConfigFilesThumbnailRenderer())
    {
    }

    public ConfigFilesPreviewPlugin(ConfigFilesPluginOptions options)
        : this(options, new SkiaConfigFilesThumbnailRenderer())
    {
    }

    /// <summary>Hosts and tests may supply their own renderer.</summary>
    public ConfigFilesPreviewPlugin(ConfigFilesPluginOptions options, IConfigFilesThumbnailRenderer renderer)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
    }

    public string OutputSchemaId => ConfigFilesSchema.PreviewSchemaId;
    public int OutputSchemaVersion => ConfigFilesSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => ConfigFilesSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => ConfigFilesSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => ConfigFilesSchema.ContentTypes;
    public int GatheringPriority => PreviewPriority;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var reader = ConfigFilesDocumentReader.Resolve(input, properties);
        if (reader is not (YamlFormatReader or TomlFormatReader))
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        byte[] bytes;
        try
        {
            bytes = await ConfigFilesSourceReader
                .ReadAsync(input, properties, options.MaxSourceBytes, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ConfigFilesSourceTooLargeException)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        if (bytes.Length == 0)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        input.Progress?.Report(new MediaProgress(0.4));
        var facts = reader.Read(bytes, options, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (!facts.Valid || facts.Lines.Count == 0 || !renderer.IsAvailable)
        {
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        input.Progress?.Report(new MediaProgress(0.8));
        var png = await renderer.RenderAsync(facts.Lines, options.MaxThumbnailDimension, cancellationToken)
            .ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(1));

        if (png is null || png.Length == 0)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        properties[KnownPropertyKeys.Thumbnail] = new MediaPreviewArtifact(ThumbnailContentType, png);
        return MetadataGatheringResult.Success(SourceId);
    }
}
