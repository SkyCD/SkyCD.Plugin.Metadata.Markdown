namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownEmptySourceException()
    : MarkdownDecodeException("the source is empty");
