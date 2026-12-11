using System;

namespace SkyCD.Plugin.Metadata.Markdown.Exceptions;

/// <summary>
/// Exception thrown when a source claims to be Markdown but cannot be decoded as text.
/// </summary>
public abstract class MarkdownDecodeException : Exception
{
    private const string PredefinedMessage = "The Markdown document could not be read.";

    protected MarkdownDecodeException()
        : base(PredefinedMessage)
    {
    }

    protected MarkdownDecodeException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected MarkdownDecodeException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
