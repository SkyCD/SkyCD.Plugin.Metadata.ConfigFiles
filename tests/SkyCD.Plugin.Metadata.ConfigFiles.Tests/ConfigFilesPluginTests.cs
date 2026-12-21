using SkyCD.SDK.Database.Catalog.Properties;
using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.ConfigFiles.Export;
using SkyCD.Plugin.Metadata.ConfigFiles.Exceptions;
using SkyCD.Plugin.Metadata.ConfigFiles.Models;
using SkyCD.SDK.Scanning.Metadata.Gathering;
using Xunit;
using SkyCD.Testing;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.ConfigFiles.Tests;

public sealed class ConfigFilesPluginTests
{

    private const string SingleYaml = """
        # heading
        "quoted key": value
        count: 2
        """;

    private const string MultiYaml = """
        name: one
        ---
        name: two
        """;

    private const string AnchorYaml = """
        base: &base
          a: 1
        copy: *base
        merged:
          <<: *base
          b: 2
        """;

    private const string TomlSample = """
        # root
        title = "demo"

        [owner]
        name = "Ada"

        [database]
        ports = [8000, 8001]
        enabled = true
        "dotted.key" = "quoted"

        [server.connection]
        when = 2024-01-02T03:04:05Z
        note = '''
        line one
        line two
        '''

        [[products]]
        name = "widget"

        [[products]]
        name = "gadget"
        """;

    [Fact]
    public async Task Yaml_PublishesStructureForASingleDocument()
    {
        var values = await ExtractAsync(".yaml", SingleYaml);

        Assert.Equal("yaml", Text(values, ConfigFilesSchema.Format));
        Assert.True(Bool(values, ConfigFilesSchema.Valid));
        Assert.True(Integer(values, ConfigFilesSchema.MappingCount) >= 1);
        Assert.True(Integer(values, ConfigFilesSchema.ScalarCount) >= 2);
        Assert.True(Integer(values, ConfigFilesSchema.CommentCount) >= 1);
        Assert.Contains("quoted key", Text(values, ConfigFilesSchema.TopLevelKeys), StringComparison.Ordinal);
        Assert.DoesNotContain(values, value => value.Key == ConfigFilesSchema.FormatVersion);
    }

    [Fact]
    public async Task Yaml_CountsDocumentsAnchorsAliasesAndMergeKeys()
    {
        var multi = await ExtractAsync(".yml", MultiYaml);
        Assert.Equal(2, Integer(multi, ConfigFilesSchema.DocumentCount));

        var anchored = await ExtractAsync(".yaml", AnchorYaml);
        Assert.True(Integer(anchored, ConfigFilesSchema.AnchorCount) >= 1);
        Assert.True(Integer(anchored, ConfigFilesSchema.AliasCount) >= 1);
        Assert.True(Integer(anchored, ConfigFilesSchema.MergeKeyCount) >= 1);
        Assert.True(Integer(anchored, ConfigFilesSchema.MaxDepth) >= 2);
    }

    [Fact]
    public async Task Yaml_PublishesTheDirectiveVersion()
    {
        var values = await ExtractAsync(".yaml", "%YAML 1.2\n---\nname: demo\n");
        Assert.Equal("1.2", Text(values, ConfigFilesSchema.FormatVersion));
    }

    [Fact]
    public async Task Toml_PublishesTablesArraysOfTablesAndKeys()
    {
        var values = await ExtractAsync(".toml", TomlSample);

        Assert.Equal("toml", Text(values, ConfigFilesSchema.Format));
        Assert.True(Bool(values, ConfigFilesSchema.Valid));
        Assert.True(Integer(values, ConfigFilesSchema.TableCount) >= 3);
        Assert.True(Integer(values, ConfigFilesSchema.ArrayOfTablesCount) >= 1);
        Assert.True(Integer(values, ConfigFilesSchema.KeyCount) >= 8);
        Assert.True(Integer(values, ConfigFilesSchema.CommentCount) >= 1);
        Assert.Contains("owner", Text(values, ConfigFilesSchema.TopLevelTables), StringComparison.Ordinal);
        Assert.Contains("products", Text(values, ConfigFilesSchema.TopLevelTables), StringComparison.Ordinal);
        Assert.DoesNotContain(values, value => value.Key == ConfigFilesSchema.MappingCount);
    }

    [Theory]
    [InlineData(".yaml", "name: [unterminated")]
    [InlineData(".toml", "name = \"unterminated")]
    [InlineData(".yaml", "name: \"unterminated")]
    public async Task InvalidInput_ReportsCodeAndPositionWithoutATree(string extension, string text)
    {
        var values = await ExtractAsync(extension, text);

        Assert.False(Bool(values, ConfigFilesSchema.Valid));
        Assert.False(string.IsNullOrWhiteSpace(Text(values, ConfigFilesSchema.ErrorCode)));
        Assert.True(Integer(values, ConfigFilesSchema.ErrorLine) >= 1);
        Assert.DoesNotContain(values, value => value.Key is ConfigFilesSchema.MappingCount
            or ConfigFilesSchema.ScalarCount
            or ConfigFilesSchema.TableCount
            or ConfigFilesSchema.KeyCount
            or ConfigFilesSchema.TopLevelKeys
            or ConfigFilesSchema.TopLevelTables);
    }

    [Fact]
    public async Task Preview_IsDeterministicAndOmittedWhenTheRasterizerIsUnavailable()
    {
        var bytes = Encoding.UTF8.GetBytes(SingleYaml);
        var first = await PreviewAsync(bytes, new ConfigFilesPreviewPlugin());
        var second = await PreviewAsync(bytes, new ConfigFilesPreviewPlugin());
        Assert.Equal(first, second);
        Assert.True(first.Length > 8);

        var metadata = await ExtractAsync(".yaml", SingleYaml);
        Assert.True(Bool(metadata, ConfigFilesSchema.Valid));

        var omitted = await GatherAsync(
            new ConfigFilesPreviewPlugin(ConfigFilesPluginOptions.Default, new UnavailableRenderer()),
            ".yaml", "application/yaml", new ByteArrayMetadataStream(bytes), CancellationToken.None);
        Assert.DoesNotContain(KnownPropertyKeys.Thumbnail, omitted.Keys);
    }

    [Fact]
    public async Task Source_IsReadOnceAndOversizedInputIsRejected()
    {
        var bytes = Encoding.UTF8.GetBytes("name: demo\n");
        var source = new ByteArrayMetadataStream(bytes);
        await GatherAsync(new ConfigFilesMetadataPlugin(new RecordingTranslationService()), ".yaml", null, source, CancellationToken.None);
        Assert.Equal(1, source.ReadCount);

        var limited = new ConfigFilesMetadataPlugin(new RecordingTranslationService(), new ConfigFilesPluginOptions(maxSourceBytes: 4));
        await Assert.ThrowsAsync<ConfigFilesSourceTooLargeException>(() => GatherAsync(limited, ".yaml", null, new ByteArrayMetadataStream(bytes), CancellationToken.None));
    }

    [Fact]
    public async Task Cancellation_IsHonoured()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(new ConfigFilesMetadataPlugin(new RecordingTranslationService()), ".yaml", null, new ByteArrayMetadataStream("a: 1"u8.ToArray()), source.Token));
    }

    [Fact]
    public void AssemblyDiscovery_FindsBothCapabilities()
    {
        var assembly = typeof(ConfigFilesMetadataPlugin).Assembly;
        var id = Assert.Single(assembly.GetCustomAttributesData(),
            attribute => attribute.AttributeType == typeof(SkyCD.SDK.Attributes.PluginIdAttribute));
        Assert.Equal(assembly.GetName().Name, Assert.Single(id.ConstructorArguments).Value);

        Assert.IsAssignableFrom<IMetadataGathererCapability>(new ConfigFilesMetadataPlugin(new RecordingTranslationService()));
        Assert.IsAssignableFrom<IMetadataGathererCapability>(new ConfigFilesPreviewPlugin());
    }


    [Theory]
    [InlineData("package.json", null, "{\"name\":\"private-value\"}", "json", 1)]
    [InlineData("settings.jsonc", null, "{/* comment */\"name\":\"private-value\",}", "jsonc", 1)]
    [InlineData("WIN.INI", null, "[section]\nname=private-value", "ini", 1)]
    [InlineData(".git/config", "text/x-git-config", "[remote \"origin\"]\nurl = private-value", "git-config", 1)]
    [InlineData(".gitmodules", null, "[submodule \"one\"]\npath = private-value", "git-config", 1)]
    [InlineData(".gitattributes", null, "*.txt text", "gitattributes", 0)]
    [InlineData(".gitignore", null, "# comment\nprivate-value", "ignore", 0)]
    [InlineData(".editorconfig", null, "[*.cs]\nindent_style = private-value", "editorconfig", 1)]
    [InlineData(".npmrc", null, "//registry/:_authToken=private-value", "npmrc", 1)]
    [InlineData("app.properties", null, "name=private-value", "java-properties", 1)]
    [InlineData("app.desktop", null, "[Desktop Entry]\nName=private-value", "desktop-entry", 1)]
    [InlineData("app.service", null, "[Service]\nExecStart=private-value", "systemd", 1)]
    [InlineData("fstab", "text/x-fstab", "private-value /media cd9660 ro 0 0", "fstab", 0)]
    [InlineData("printcap", "text/x-bsd-capability", "private-value:lp=/dev/lp:", "bsd-capability", 0)]
    [InlineData(".ssh/config", "text/x-ssh-config", "Host private-value\nUser private-value", "ssh-config", 1)]
    [InlineData("rc.conf", "text/x-rc-conf", "name=private-value", "rc-conf", 1)]
    [InlineData("autorun.inf", null, "[autorun]\nopen=private-value", "inf", 1)]
    [InlineData("web.config", "application/x-skycd-xml-config", "<configuration><setting value=\"private-value\"/></configuration>", "xml-config", 1)]
    [InlineData("Info.plist", null, "<plist><dict><key>Name</key><string>private-value</string></dict></plist>", "plist", 1)]
    public async Task ExtractsStructuralMetadata(string name, string? contentType, string content, string format, int keyCount)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var plugin = new ConfigFilesMetadataPlugin(new RecordingTranslationService());
        using var applicability = new MetadataGatheringInput
        {
            FileName = name,
            MimeType = contentType
        };
        Assert.True(plugin.IsSupported(applicability));
        var values = await GatherAsync(plugin, name, contentType, new ByteArrayMetadataStream(bytes), CancellationToken.None);
        Assert.True(Bool(values, ConfigFilesSchema.Valid));
        Assert.Equal(format, Text(values, ConfigFilesSchema.Format));
        Assert.Equal(keyCount, Integer(values, ConfigFilesSchema.KeyCount));
        Assert.DoesNotContain(values, value => value.Value is string text && text.Contains("private-value", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(".jsonc", null, "{ // line comment\n \"url\": \"https://example.invalid/path\", /* block comment */ \"note\": \"literal /* text */\" }", 2, 2)]
    [InlineData(".json", "application/jsonc", "\uFEFF{ // editor comment\n \"editor.tabSize\": 4, }", 1, 1)]
    [InlineData(".jsonc", null, "/* before */{\"nested\": [1, /* one\nblock */ 2]} // after", 1, 3)]
    [InlineData(".jsonc", null, "{\"note\": \"escaped quote \\\" // still in string\"}", 1, 0)]
    public async Task JsoncMetadataCountsCommentTokens(string extension, string? contentType, string content, int keyCount, int commentCount)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var result = await GatherAsync(new ConfigFilesMetadataPlugin(new RecordingTranslationService()), extension, contentType, new ByteArrayMetadataStream(bytes), CancellationToken.None);

        Assert.True(Bool(result, ConfigFilesSchema.Valid));
        Assert.Equal("jsonc", Text(result, ConfigFilesSchema.Format));
        Assert.Equal(keyCount, Integer(result, ConfigFilesSchema.KeyCount));
        Assert.Equal(commentCount, Integer(result, ConfigFilesSchema.CommentCount));
    }

    [Fact]
    public async Task StrictJsonStillRejectsComments()
    {
        var values = await ExtractAsync(".json", "{ /* comment */ \"key\": true }");

        Assert.False(Bool(values, ConfigFilesSchema.Valid));
    }

    [Theory]
    [InlineData("single.yaml", "application/yaml", "# comment\nname: value")]
    [InlineData("single.toml", "application/toml", "# comment\ntitle = \"demo\"")]
    [InlineData("package.json", null, "{\"name\":\"value\",\"nested\":{\"enabled\":true}}")]
    [InlineData("settings.jsonc", null, "// comment\n{\"name\":\"value\",\"items\":[1,2],/* block */}")]
    [InlineData("WIN.INI", null, "; comment\n[section]\nname=value")]
    [InlineData(".gitconfig", null, "# comment\n[user]\nname = value")]
    [InlineData(".gitmodules", null, "[submodule \"one\"]\npath = value")]
    [InlineData(".gitattributes", null, "# comment\n*.txt text")]
    [InlineData(".gitignore", null, "# comment\nprivate-value")]
    [InlineData(".editorconfig", null, "# comment\nroot = true\n[*.cs]\nindent_style = space")]
    [InlineData("app.properties", null, "# comment\nname=value")]
    [InlineData("app.desktop", null, "# comment\n[Desktop Entry]\nName=value")]
    [InlineData("app.service", null, "# comment\n[Service]\nExecStart=value")]
    [InlineData("autorun.inf", null, "; comment\n[autorun]\nopen=value")]
    [InlineData(".npmrc", null, "# comment\nregistry=https://example.invalid")]
    [InlineData(".ssh/config", "text/x-ssh-config", "# comment\nHost example.com\nUser value")]
    [InlineData("fstab", "text/x-fstab", "# comment\n/dev/sda1 /mnt ext4 defaults 0 0")]
    [InlineData("printcap", "text/x-bsd-capability", "# comment\nprinter:lp=/dev/lp:")]
    [InlineData("rc.conf", "text/x-rc-conf", "# comment\nname=value")]
    [InlineData("web.config", "application/x-skycd-xml-config", "<!-- comment --><configuration><setting name=\"value\"/></configuration>")]
    [InlineData("Info.plist", null, "<?xml version=\"1.0\"?><plist><dict><key>Name</key><string>value</string></dict></plist>")]
    public async Task Preview_RendersEveryRecognizedFormat(string name, string? contentType, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var result = await GatherAsync(new ConfigFilesPreviewPlugin(), name, contentType,
            new ByteArrayMetadataStream(bytes), CancellationToken.None);

        var png = Assert.IsType<byte[]>(result[KnownPropertyKeys.Thumbnail]);
        Assert.True(png.Length > 8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
    }

    [Theory]
    [InlineData("broken.json", null, "{ /* unmatched */ \"key\": ")]
    [InlineData("broken.jsonc", null, "{ // line\n \"key\": [1, }")]
    [InlineData("broken.service", null, "not-a-service-entry")]
    [InlineData("broken.ini", null, "[unterminated")]
    [InlineData("broken.plist", null, "<plist><dict><key>Name</key>")]
    [InlineData("empty.json", null, "")]
    public async Task Preview_IsOmittedForInvalidOrEmptyInput(string name, string? contentType, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var result = await GatherAsync(new ConfigFilesPreviewPlugin(), name, contentType,
            new ByteArrayMetadataStream(bytes), CancellationToken.None);

        Assert.DoesNotContain(KnownPropertyKeys.Thumbnail, result.Keys);
    }

    [Theory]
    [InlineData("package.json", null, "{\"name\":\"value\"}")]
    [InlineData("WIN.INI", null, "[section]\nname=value")]
    [InlineData("app.properties", null, "name=value")]
    [InlineData("Info.plist", null, "<plist><dict><key>Name</key><string>value</string></dict></plist>")]
    [InlineData(".gitignore", null, "private-value")]
    public async Task Preview_IsOmittedWhenRendererIsUnavailable(string name, string? contentType, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var plugin = new ConfigFilesPreviewPlugin(ConfigFilesPluginOptions.Default, new UnavailableRenderer());
        var result = await GatherAsync(plugin, name, contentType, new ByteArrayMetadataStream(bytes),
            CancellationToken.None);

        Assert.DoesNotContain(KnownPropertyKeys.Thumbnail, result.Keys);
    }

    [Fact]
    public async Task Preview_RespectsRenderedBoundsAndRendererOptions()
    {
        var renderer = new RecordingRenderer();
        var options = new ConfigFilesPluginOptions(maxThumbnailDimension: 17, maxRenderedCharacters: 24,
            maxRenderedLines: 3);
        var content = "{\"first\":1,\"second\":\"a long value\",\"third\":true}";
        var result = await GatherAsync(new ConfigFilesPreviewPlugin(options, renderer), "package.json", null,
            new ByteArrayMetadataStream(Encoding.UTF8.GetBytes(content)), CancellationToken.None);

        Assert.True(result.ContainsKey(KnownPropertyKeys.Thumbnail));
        Assert.Equal(17, renderer.MaxDimension);
        Assert.InRange(renderer.Lines.Count, 1, 3);
        Assert.True(renderer.Lines.Sum(line => line.Spans.Sum(span => span.Text.Length)) <= 24);
    }

    [Fact]
    public async Task Preview_Cancellation_IsHonoured()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(new ConfigFilesPreviewPlugin(),
            "package.json", null, new ByteArrayMetadataStream("{\"name\":\"value\"}"u8.ToArray()), source.Token));
    }

    private static async Task<Dictionary<string, object>> ExtractAsync(
        string extension, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var result = await GatherAsync(new ConfigFilesMetadataPlugin(new RecordingTranslationService()), extension, null, new ByteArrayMetadataStream(bytes), CancellationToken.None);
        return result;
    }

    private static async Task<byte[]> PreviewAsync(byte[] bytes, ConfigFilesPreviewPlugin plugin)
    {
        var result = await GatherAsync(plugin, ".yaml", "application/yaml", new ByteArrayMetadataStream(bytes), CancellationToken.None);
        return Assert.IsType<byte[]>(result[KnownPropertyKeys.Thumbnail]);
    }

    private static string Text(Dictionary<string, object> values, string key) =>
        Assert.IsType<string>(values[key]);

    private static bool Bool(Dictionary<string, object> values, string key) =>
        Assert.IsType<bool>(values[key]);

    private static long Integer(Dictionary<string, object> values, string key) =>
        Convert.ToInt64(values[key]);

    private static async Task<Dictionary<string, object>> GatherAsync(IMetadataGathererCapability gatherer, string name,
        string? contentType, ByteArrayMetadataStream source, CancellationToken token)
    {
        using (source)
        using (var input = new MetadataGatheringInput(name, source))
        {
            var properties = new Dictionary<string, object>();
            if (contentType is not null) properties[KnownPropertyKeys.MimeType] = contentType;
            await gatherer.GatherAsync(input, properties, token);
            properties.Remove(KnownPropertyKeys.MimeType);
            return properties;
        }
    }

    private sealed class RecordingRenderer : IConfigFilesThumbnailRenderer
    {
        public bool IsAvailable => true;
        public IReadOnlyList<ConfigFilesPreviewLine> Lines { get; private set; } = [];
        public int MaxDimension { get; private set; }

        public Task<byte[]?> RenderAsync(IReadOnlyList<ConfigFilesPreviewLine> lines, int maxDimension,
            CancellationToken cancellationToken)
        {
            Lines = lines;
            MaxDimension = maxDimension;
            return Task.FromResult<byte[]?>([0x89, 0x50, 0x4E, 0x47]);
        }
    }
}
