namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownBinarySourceException()
    : MarkdownDecodeException("the source contains binary data");
