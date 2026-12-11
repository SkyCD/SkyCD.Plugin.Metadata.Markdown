using System;

namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownTruncatedSourceException(Exception innerException)
    : MarkdownDecodeException("the source ended before its reported length", innerException);
