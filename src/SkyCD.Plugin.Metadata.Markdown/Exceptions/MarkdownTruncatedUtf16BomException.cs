namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownTruncatedUtf16BomException()
    : MarkdownDecodeException("the source has a truncated UTF-16 byte-order mark");
