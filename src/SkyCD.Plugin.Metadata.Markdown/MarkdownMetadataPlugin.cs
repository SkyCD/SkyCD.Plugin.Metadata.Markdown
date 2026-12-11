using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MarkdigMarkdown = Markdig.Markdown;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Markdown.Models;
using SkyCD.Plugin.Metadata.Markdown.Parsing;

namespace SkyCD.Plugin.Metadata.Markdown;

/// <summary>
/// Extracts YAML front matter, document structure and a bounded text excerpt from a Markdown file.
/// </summary>
/// <remarks>
/// The source is never modified and external references are never followed: the plugin holds bytes rather
/// than a path, and the parser turns links into counts and labels instead of fetching anything. Metadata the
/// document does not carry is omitted rather than published as an empty string, so "unknown" stays
/// distinguishable from "none". Markdown has no protection mechanism; an encrypted container that happens to
/// end in <c>.md</c> is simply not valid text and is reported as a decode error.
/// </remarks>
public sealed class MarkdownMetadataPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Markdown Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    private readonly MarkdownPluginOptions options;

    public MarkdownMetadataPlugin()
        : this(MarkdownPluginOptions.Default)
    {
    }

    public MarkdownMetadataPlugin(MarkdownPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => MarkdownSchema.MetadataSchemaId;
    public int OutputSchemaVersion => MarkdownSchema.MetadataSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => MarkdownSchema.MetadataPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => MarkdownSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => MarkdownSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        var text = await MarkdownSourceReader
            .ReadTextAsync(input, properties, options.MaxSourceBytes, cancellationToken)
            .ConfigureAwait(false);

        input.Progress?.Report(new MediaProgress(0.4));

        var frontMatter = MarkdownFrontMatterReader.Read(
            text, options.MaxFrontMatterCharacters, options.MaxMetadataValueCharacters);
        var document = MarkdigMarkdown.Parse(frontMatter.Body, Pipeline);
        var plainText = CondensePlainText(MarkdigMarkdown.ToPlainText(frontMatter.Body, Pipeline));

        cancellationToken.ThrowIfCancellationRequested();
        input.Progress?.Report(new MediaProgress(0.7));

        var headings = document.Descendants<HeadingBlock>().ToList();
        var links = document.Descendants<LinkInline>().ToList();

        properties[MarkdownSchema.Container] = "markdown";
        properties[MarkdownSchema.HasFrontMatter] = frontMatter.Present;
        properties[MarkdownSchema.HeadingCount] = headings.Count;
        properties[MarkdownSchema.WordCount] = CountWords(plainText);
        properties[MarkdownSchema.CharacterCount] = plainText.Length;
        properties[MarkdownSchema.LinkCount] = links.Count(link => !link.IsImage);
        properties[MarkdownSchema.ImageCount] = links.Count(link => link.IsImage);
        properties[MarkdownSchema.CodeBlockCount] = document.Descendants<CodeBlock>().Count();

        if (frontMatter.Present)
        {
            properties[MarkdownSchema.FrontMatterValid] = frontMatter.Valid;

            AddText(properties, MarkdownSchema.Title, frontMatter.First("title"));
            AddText(properties, MarkdownSchema.Subject, frontMatter.First("subject", "description", "summary"));
            AddText(properties, MarkdownSchema.Author, frontMatter.First("author", "authors", "creator"));
            AddText(properties, MarkdownSchema.Keywords, frontMatter.First("keywords", "tags"));
            AddText(properties, MarkdownSchema.Category, frontMatter.First("category", "categories"));
            AddText(properties, MarkdownSchema.Language, frontMatter.First("language", "lang"));
            AddTimestamp(properties, MarkdownSchema.PublishedAt,
                ParseTimestamp(frontMatter.First("date", "published", "created")));
        }

        if (headings.Count > 0)
        {
            AddText(properties, MarkdownSchema.FirstHeading, InlineText.Extract(headings[0].Inline));
        }

        AddTextExcerpt(properties, plainText, cancellationToken);

        input.Progress?.Report(new MediaProgress(1));
        return MetadataGatheringResult.Success(SourceId);
    }

    private static int CountWords(string text)
    {
        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                count++;
                inWord = true;
            }
        }

        return count;
    }

    /// <summary>Normalizes line endings, drops leading/trailing blank lines and collapses internal runs.</summary>
    private static string CondensePlainText(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var builder = new StringBuilder(text.Length);
        var pendingBlankLine = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (line.Length == 0)
            {
                pendingBlankLine = builder.Length > 0;
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(pendingBlankLine ? "\n\n" : "\n");
            }

            builder.Append(line);
            pendingBlankLine = false;
        }

        return builder.ToString();
    }

    private void AddTextExcerpt(IDictionary<string, object> properties, string text, CancellationToken cancellationToken)
    {
        if (text.Length == 0)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var truncated = text.Length > options.MaxTextExcerptCharacters;
        var length = truncated ? options.MaxTextExcerptCharacters : text.Length;
        if (truncated && char.IsHighSurrogate(text[length - 1]))
        {
            // Do not split a surrogate pair; a lone surrogate is not a valid stored string.
            length--;
        }

        var excerpt = text[..length];
        if (excerpt.Length == 0)
        {
            return;
        }

        properties[MarkdownSchema.TextExcerpt] = excerpt;
        properties[MarkdownSchema.TextExcerptTruncated] = truncated;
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

    private static void AddTimestamp(IDictionary<string, object> properties, string key, DateTimeOffset? timestamp)
    {
        if (timestamp is { } value)
        {
            properties[key] = value;
        }
    }

    private static DateTimeOffset? ParseTimestamp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : null;
    }
}
