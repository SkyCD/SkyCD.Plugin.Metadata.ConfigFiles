[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Config File Metadata

Programs keep their settings in plain-text configuration files in formats such as
INI, YAML, TOML, and JSON. This plugin reads those files when SkyCD indexes them and
publishes a summary of the file's structure to the Properties window: whether the file
is well formed, how many keys, sections, and comments it contains, and the names of its
top-level entries. Recognized configuration files also get a small rendered picture of
the first page, which SkyCD shows as the file's thumbnail. Only structure is published,
never the values inside the file, so secrets in a config file stay out of your catalog.

## What this plugin supports

Every recognized file produces the same base properties: `Format` (the detected type),
`Valid` (true or false), and `ByteLength` (the file size). A file that cannot be parsed
instead reports `ErrorCode`, `ErrorLine`, and `ErrorColumn`, and no other structure.

Recognized files, by extension:

| Files | Detected as | Structure published |
| --- | --- | --- |
| `.yaml`, `.yml` | YAML | `FormatVersion`, `DocumentCount`, `MappingCount`, `SequenceCount`, `ScalarCount`, `MaxDepth`, `AnchorCount`, `AliasCount`, `MergeKeyCount`, `CommentCount`, `DuplicateKeyCount`, `TopLevelKeys` |
| `.toml` | TOML | `TableCount`, `ArrayOfTablesCount`, `KeyCount`, `MaxDepth`, `CommentCount`, `DuplicateKeyCount`, `TopLevelTables` |
| `.json`, `.jsonc` | JSON, JSONC | `KeyCount`, `CommentCount` (JSONC), `TopLevelKeys` |
| `.ini`, `.gitconfig`, `.gitmodules`, `.editorconfig`, `.desktop`, `.directory`, `.inf`, `.npmrc` | INI, git config, editorconfig, desktop entry, INF, npm config | `KeyCount`, `CommentCount`, `SectionCount`, `TopLevelKeys` |
| `.service`, `.timer`, `.socket`, `.mount`, `.target`, `.path`, `.automount`, `.slice`, `.scope`, `.swap` | systemd units | `KeyCount`, `CommentCount`, `SectionCount`, `TopLevelKeys` |
| `.gitignore`, `.dockerignore`, `.npmignore`, `.gitattributes` | ignore and attribute rule lists | `RuleCount`, `CommentCount` |
| `.properties` | Java properties | `KeyCount`, `TopLevelKeys` |
| `.plist` | XML property list | `KeyCount`, `TopLevelKeys` |

SkyCD also recognizes configuration files whose name carries no useful extension,
by matching the file name and its parent folder: `.git/config` (git config),
`.ssh/config` and `ssh_config` (SSH client configuration), `fstab`,
`termcap` and `printcap`, `rc.conf` and `rc.conf.local`, and `web.config`,
`app.config`, or `nuget.config` (generic XML configuration). The JSON files
`settings.json`, `launch.json`, and `tasks.json` inside a `.vscode` folder are read as
JSONC, so their comments count.

Counts are whole numbers. `TopLevelKeys` and `TopLevelTables` list the names found at
the top of the file, separated by commas.

### Preview images

Every recognized configuration format gets a preview. The plugin renders the leading
page of the document, up to 200 lines and 6000 characters, as a PNG image up to 768
pixels wide, with keys drawn bold and comments italic. The image becomes the file's
thumbnail in the catalog list. Files that are empty, invalid, or larger than the size
limit get no image.

### Not supported

- The plugin is read-only. It never modifies a configuration file and adds no export
  format, so nothing appears under File → Export.
- Property lists are read only in their XML form. Binary `.plist` files are not parsed.
- Comments make a strict `.json` file invalid; use `.jsonc` for JSON with comments.
- Files larger than 16 MiB are skipped.
- Published text values are capped at 2048 characters and the top-level name lists at
  32 entries, so very large files report truncated name lists.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Config File Metadata" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.ConfigFiles.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/releases).
2. A `.nupkg` file is a zip archive. Extract it and copy the contents of its
   `lib/net10.0` folder into a new folder under your SkyCD plugin folder (set under
   **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

The plugin works automatically during indexing. Add a folder that contains configuration
files to a catalog, and after indexing select a file and open Properties
(**Alt+Enter**) to see the `Format`, `Valid`, and structure properties above. Recognized
entries show the rendered page image as their thumbnail.

## Contributing

- Report bugs and request features through
  [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.ConfigFiles/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK. Restore requires access to the SkyCD GitHub
  Packages feed; `NuGet.Config` routes `SkyCD.*` packages there. The SDK version is pinned
  through the `SkyCdSdkVersion` property in `Directory.Build.props`, and the committed
  lock files must be refreshed after a pin change.
- The repository has no solution file. Build and test the two projects directly:
  `dotnet build src/SkyCD.Plugin.Metadata.ConfigFiles/SkyCD.Plugin.Metadata.ConfigFiles.csproj -c Release`
  and
  `dotnet test tests/SkyCD.Plugin.Metadata.ConfigFiles.Tests/SkyCD.Plugin.Metadata.ConfigFiles.Tests.csproj -c Release`.
- Tests build their sample files from inline strings, so no fixture files are needed.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [ini-parser-netstandard](third-party-licenses/ini-parser-netstandard) (MIT)
- [Kajabity.Tools.Java](third-party-licenses/Kajabity.Tools.Java) (Apache-2.0)