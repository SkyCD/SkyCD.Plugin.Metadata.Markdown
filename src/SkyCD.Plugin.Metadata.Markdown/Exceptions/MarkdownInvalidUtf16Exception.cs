using System;

namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownInvalidUtf16Exception(Exception innerException)
    : MarkdownDecodeException("the source is not valid UTF-16 text", innerException);
