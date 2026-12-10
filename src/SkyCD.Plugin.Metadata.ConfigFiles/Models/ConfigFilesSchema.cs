using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Media;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Models;

/// <summary>
/// Stable schema identity and field keys for YAML and TOML documents. Keys are part of the cached-data
/// contract: changing a field's meaning requires a new schema version.
/// </summary>
public static class ConfigFilesSchema
{
    public const string MetadataSchemaId = "skycd.yamltoml.metadata";
    public const int MetadataSchemaVersion = 2;

    public const string PreviewSchemaId = "skycd.yamltoml.preview";
    public const int PreviewSchemaVersion = 2;

    public const string Format = "Format";
    public const string Valid = "Valid";
    public const string ByteLength = "ByteLength";

    public const string ErrorCode = "ErrorCode";
    public const string ErrorLine = "ErrorLine";
    public const string ErrorColumn = "ErrorColumn";

    public const string FormatVersion = "FormatVersion";
    public const string DocumentCount = "DocumentCount";
    public const string MappingCount = "MappingCount";
    public const string SequenceCount = "SequenceCount";
    public const string ScalarCount = "ScalarCount";
    public const string MaxDepth = "MaxDepth";
    public const string AnchorCount = "AnchorCount";
    public const string AliasCount = "AliasCount";
    public const string MergeKeyCount = "MergeKeyCount";
    public const string CommentCount = "CommentCount";
    public const string DuplicateKeyCount = "DuplicateKeyCount";
    public const string TopLevelKeys = "TopLevelKeys";

    public const string TableCount = "TableCount";
    public const string ArrayOfTablesCount = "ArrayOfTablesCount";
    public const string SectionCount = "SectionCount";
    public const string RuleCount = "RuleCount";
    public const string KeyCount = "KeyCount";
    public const string TopLevelTables = "TopLevelTables";

    public static readonly IReadOnlyList<string> Extensions = [".yaml", ".yml", ".toml"];

    public static readonly IReadOnlyList<string> ContentTypes =
    [
        "application/yaml",
        "text/yaml",
        "text/x-yaml",
        "application/toml",
        "text/toml",
        "application/x-toml"
    ];

    public static MediaMetadataSchema Metadata { get; } = new(MetadataSchemaId, MetadataSchemaVersion,
    [
        new MediaMetadataField(Format),
        new MediaMetadataField(Valid),
        new MediaMetadataField(ByteLength),
        new MediaMetadataField(ErrorCode),
        new MediaMetadataField(ErrorLine),
        new MediaMetadataField(ErrorColumn),
        new MediaMetadataField(FormatVersion),
        new MediaMetadataField(DocumentCount),
        new MediaMetadataField(MappingCount),
        new MediaMetadataField(SequenceCount),
        new MediaMetadataField(ScalarCount),
        new MediaMetadataField(MaxDepth),
        new MediaMetadataField(AnchorCount),
        new MediaMetadataField(AliasCount),
        new MediaMetadataField(MergeKeyCount),
        new MediaMetadataField(CommentCount),
        new MediaMetadataField(DuplicateKeyCount),
        new MediaMetadataField(TopLevelKeys),
        new MediaMetadataField(TableCount),
        new MediaMetadataField(ArrayOfTablesCount),
        new MediaMetadataField(KeyCount),
        new MediaMetadataField(TopLevelTables),
        new MediaMetadataField(SectionCount),
        new MediaMetadataField(RuleCount)
    ]);

    /// <summary>Preview results carry the rendered page image rather than values.</summary>
    public static MediaMetadataSchema Preview { get; } = new(PreviewSchemaId, PreviewSchemaVersion, [new MediaMetadataField(KnownPropertyKeys.Thumbnail)]);
}
