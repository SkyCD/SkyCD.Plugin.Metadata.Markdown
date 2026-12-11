using System;

namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

public sealed class MarkdownInvalidUtf8Exception(Exception innerException)
    : MarkdownDecodeException("the source is not valid UTF-8 text", innerException);
