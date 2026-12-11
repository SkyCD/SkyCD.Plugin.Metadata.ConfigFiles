using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;
using SkyCD.Plugin.Metadata.ConfigFiles.Parsing;

namespace SkyCD.Plugin.Metadata.ConfigFiles;

/// <summary>
/// Publishes the structure of a configuration document. Invalid input is <c>Valid = false</c> with an error
/// code and position, and no invented tree.
/// </summary>
public sealed class ConfigFilesMetadataPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Config Files Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => ConfigFilesDocumentReader.Resolve(input, properties) is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly ConfigFilesPluginOptions options;

    public ConfigFilesMetadataPlugin()
        : this(ConfigFilesPluginOptions.Default)
    {
    }

    public ConfigFilesMetadataPlugin(ConfigFilesPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => ConfigFilesSchema.MetadataSchemaId;
    public int OutputSchemaVersion => ConfigFilesSchema.MetadataSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => ConfigFilesSchema.MetadataPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => ConfigFilesDocumentReader.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => ConfigFilesDocumentReader.MediaTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reader = ConfigFilesDocumentReader.Resolve(input, properties);
        if (reader is null)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        var bytes = await ConfigFilesSourceReader
            .ReadAsync(input, properties, options.MaxSourceBytes, cancellationToken)
            .ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.4));

        var facts = bytes.Length == 0
            ? new ConfigFilesFacts
            {
                Format = reader.Format,
                Valid = false,
                ByteLength = 0,
                ErrorCode = "empty"
            }
            : reader.Read(bytes, options, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        input.Progress?.Report(new MediaProgress(1));
        WriteProperties(properties, facts);
        return MetadataGatheringResult.Success(SourceId);
    }

    private void WriteProperties(IDictionary<string, object> properties, ConfigFilesFacts facts)
    {
        properties[ConfigFilesSchema.Format] = facts.Format;
        properties[ConfigFilesSchema.Valid] = facts.Valid;
        properties[ConfigFilesSchema.ByteLength] = facts.ByteLength;

        if (!facts.Valid)
        {
            AddText(properties, ConfigFilesSchema.ErrorCode, facts.ErrorCode);
            AddInteger(properties, ConfigFilesSchema.ErrorLine, facts.ErrorLine);
            AddInteger(properties, ConfigFilesSchema.ErrorColumn, facts.ErrorColumn);
            return;
        }

        if (facts.Format == "toml")
        {
            properties[ConfigFilesSchema.TableCount] = facts.TableCount;
            properties[ConfigFilesSchema.ArrayOfTablesCount] = facts.ArrayOfTablesCount;
            properties[ConfigFilesSchema.KeyCount] = facts.KeyCount;
            properties[ConfigFilesSchema.MaxDepth] = facts.MaxDepth;
            properties[ConfigFilesSchema.CommentCount] = facts.CommentCount;
            properties[ConfigFilesSchema.DuplicateKeyCount] = facts.DuplicateKeyCount;
            AddText(properties, ConfigFilesSchema.TopLevelTables, Join(facts.TopLevelTables));
            return;
        }

        if (facts.Format != "yaml")
        {
            AddInteger(properties, ConfigFilesSchema.KeyCount, facts.KeyCount);
            AddInteger(properties, ConfigFilesSchema.CommentCount, facts.CommentCount);
            AddInteger(properties, ConfigFilesSchema.SectionCount, facts.SectionCount);
            AddInteger(properties, ConfigFilesSchema.RuleCount, facts.RuleCount);
            AddText(properties, ConfigFilesSchema.TopLevelKeys, Join(facts.TopLevelKeys));
            return;
        }

        AddText(properties, ConfigFilesSchema.FormatVersion, facts.FormatVersion);
        properties[ConfigFilesSchema.DocumentCount] = facts.DocumentCount;
        properties[ConfigFilesSchema.MappingCount] = facts.MappingCount;
        properties[ConfigFilesSchema.SequenceCount] = facts.SequenceCount;
        properties[ConfigFilesSchema.ScalarCount] = facts.ScalarCount;
        properties[ConfigFilesSchema.MaxDepth] = facts.MaxDepth;
        properties[ConfigFilesSchema.AnchorCount] = facts.AnchorCount;
        properties[ConfigFilesSchema.AliasCount] = facts.AliasCount;
        properties[ConfigFilesSchema.MergeKeyCount] = facts.MergeKeyCount;
        properties[ConfigFilesSchema.CommentCount] = facts.CommentCount;
        properties[ConfigFilesSchema.DuplicateKeyCount] = facts.DuplicateKeyCount;
        AddText(properties, ConfigFilesSchema.TopLevelKeys, Join(facts.TopLevelKeys));
    }

    private void AddText(IDictionary<string, object> properties, string key, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var value = text.Trim();
        if (value.Length > options.MaxMetadataValueCharacters)
        {
            value = value[..options.MaxMetadataValueCharacters];
        }

        properties[key] = value;
    }

    private static void AddInteger(IDictionary<string, object> properties, string key, int? number)
    {
        if (number is { } value)
        {
            properties[key] = value;
        }
    }

    private string? Join(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return null;
        }

        return string.Join(", ", names);
    }
}
