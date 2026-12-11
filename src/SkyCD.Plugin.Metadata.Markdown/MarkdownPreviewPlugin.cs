using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Markdig;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Markdown.Exceptions;
using SkyCD.Plugin.Metadata.Markdown.Export;
using SkyCD.Plugin.Metadata.Markdown.Models;
using SkyCD.Plugin.Metadata.Markdown.Parsing;

namespace SkyCD.Plugin.Metadata.Markdown;

/// <summary>
/// Renders the document's leading content as a page image and publishes it as <c>image/png</c>.
/// </summary>
public sealed class MarkdownPreviewPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Markdown Preview";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private const string ThumbnailContentType = "image/png";

    /// <summary>Above the text plugin's default, so the Markdown page wins the list thumbnail over its excerpt.</summary>
    internal const int PreviewPriority = 10;

    private static readonly MarkdownPipeline Pipeline =
        new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    private readonly MarkdownPluginOptions options;
    private readonly IMarkdownThumbnailRenderer renderer;

    public MarkdownPreviewPlugin()
        : this(MarkdownPluginOptions.Default, new SkiaMarkdownThumbnailRenderer())
    {
    }

    public MarkdownPreviewPlugin(MarkdownPluginOptions options)
        : this(options, new SkiaMarkdownThumbnailRenderer())
    {
    }

    /// <summary>Hosts and tests may supply their own renderer.</summary>
    public MarkdownPreviewPlugin(MarkdownPluginOptions options, IMarkdownThumbnailRenderer renderer)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
    }

    public string OutputSchemaId => MarkdownSchema.PreviewSchemaId;
    public int OutputSchemaVersion => MarkdownSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => MarkdownSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => MarkdownSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => MarkdownSchema.ContentTypes;
    public int GatheringPriority => PreviewPriority;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        string text;
        try
        {
            text = await MarkdownSourceReader
                .ReadTextAsync(input, properties, options.MaxSourceBytes, cancellationToken, allowEmpty: true)
                .ConfigureAwait(false);
        }
        catch (MarkdownSourceTooLargeException)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        if (text.Length == 0)
            return MetadataGatheringResult.Skip(SourceId);

        input.Progress?.Report(new MediaProgress(0.4));

        var lines = MarkdownPreviewContentReader.Build(text, Pipeline, options);
        cancellationToken.ThrowIfCancellationRequested();

        if (lines.Count == 0)
        {
            // An empty or textless document has no page to draw; absence is the honest empty state.
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        input.Progress?.Report(new MediaProgress(0.8));

        var png = renderer.IsAvailable
            ? await renderer.RenderAsync(lines, options.MaxThumbnailDimension, cancellationToken).ConfigureAwait(false)
            : null;

        input.Progress?.Report(new MediaProgress(1));

        if (png is null || png.Length == 0)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        properties[KnownPropertyKeys.Thumbnail] = new MediaPreviewArtifact(ThumbnailContentType, png);
        return MetadataGatheringResult.Success(SourceId);
    }
}
