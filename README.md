[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.Markdown?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.Markdown?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Markdown/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.Markdown/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Markdown/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.Markdown/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Markdown/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Markdown Document Metadata

Markdown is a plain-text formatting format widely used for notes and documentation. Files with a `.md` extension hold ordinary text plus light markup for headings, lists and links. This plugin reads those files into SkyCD: it collects facts the document itself carries, such as title, author, word count and a short text excerpt, so catalog entries are easy to find, and it draws the document's opening page as a thumbnail image. The source file is never modified, and links or image references inside the document are never followed.

## What this plugin supports

Recognized files carry the extensions `.md`, `.markdown`, `.mdown` or `.mkd` (or the content types `text/markdown` and `text/x-markdown`). Sources are read as UTF-8, or UTF-16 when a byte-order mark is present.

### Properties collected from each file

Always collected:

- `Container`: the text `markdown`.
- `HasFrontMatter`: whether the file opens with a front matter block.
- `HeadingCount`, `WordCount`, `CharacterCount`, `LinkCount`, `ImageCount`, `CodeBlockCount`: whole-number counts of headings, words, characters, text links, embedded images and code blocks.
- `FirstHeading`: the text of the first heading, when the document has one.
- `TextExcerpt`: the document's leading plain text, up to 4096 characters; `TextExcerptTruncated` is true when the document is longer.

Collected from the front matter block only, which is a `---`-delimited block of YAML metadata at the top of the file:

- `FrontMatterValid`: whether the block is valid YAML.
- `Title` (from `title`), `Subject` (`subject`, `description`, `summary`), `Author` (`author`, `authors`, `creator`), `Keywords` (`keywords`, `tags`), `Category` (`category`, `categories`), `Language` (`language`, `lang`): text values.
- `PublishedAt` (from `date`, `published`, `created`): a date and time.

Each property takes the value of the first key present and skips the rest, list values are joined with commas, and every value is capped at 2048 characters. A property the document does not carry is omitted, so "unknown" stays distinguishable from "none".

### Page thumbnail

A preview renders the document's leading content as a PNG page image and publishes it as the entry's thumbnail:

- The front matter is metadata, not page content, so the page starts at the document body.
- Headings are drawn larger and bold, so the page reads as a document.
- The rendered content is bounded: 6000 characters and 200 blocks.
- The page width defaults to 768 pixels and the height follows the A-series aspect ratio.
- The thumbnail wins over the text excerpt in the entry list, because the preview outranks the excerpt.

### Not supported

- The plugin is read-only: files are never modified and properties are not written back.
- Links and image references are counted but never fetched, so remote images are not downloaded.
- Front matter over 64 KB is treated as damaged: `FrontMatterValid` is false and none of its fields are published, while the body is still catalogued. An opening `---` with no closing delimiter is a thematic break in Markdown, not front matter.
- Files over 64 MB are skipped, and files that are not valid text, such as a binary renamed to `.md`, are reported as a decode error instead of being parsed.
- Empty or text-less documents produce no thumbnail.
- The thumbnail is a text page: nested structure is flattened without indentation, and HTML blocks carry no drawable text.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Markdown Document Metadata" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.Markdown` `.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Markdown/releases).
2. A `.nupkg` file is a zip archive. Extract it and copy the files under `lib/net10.0/` into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

Open a catalog that contains Markdown files with **File → Open…** (Ctrl+O). The collected properties appear on each entry in **Properties** (Alt+Enter), and the page thumbnail replaces the plain-text excerpt on the entry.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [Markdig](third-party-licenses/Markdig) (BSD-2-Clause)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Markdown/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; restore requires access to the SkyCD GitHub Packages feed configured in `NuGet.Config`. The plugin builds against the `SkyCD.SDK` package pinned by the `SkyCdSdkVersion` property in `Directory.Build.props`, and `packages.lock.json` files lock the resolved versions.
- There is no solution file; build and test each project:
  - `dotnet build src/SkyCD.Plugin.Metadata.Markdown/SkyCD.Plugin.Metadata.Markdown.csproj -c Release`
  - `dotnet test tests/SkyCD.Plugin.Metadata.Markdown.Tests/SkyCD.Plugin.Metadata.Markdown.Tests.csproj -c Release`
- Tests build their Markdown sources in memory (`MarkdownFixtures`), including UTF-16 input, invalid byte sequences and oversized documents, so decode and bound behavior is covered without touching disk.