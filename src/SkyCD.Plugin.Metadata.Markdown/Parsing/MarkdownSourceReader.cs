using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Markdown.Exceptions;

namespace SkyCD.Plugin.Metadata.Markdown.Parsing;

/// <summary>
/// Reads a bounded source into memory and decodes it as text before any parser sees it.
/// </summary>
/// <remarks>
/// Markdown is defined over text, so a source that is not valid text is reported as a decode error rather
/// than parsed into mojibake. UTF-8 is the default; a UTF-16 byte-order mark selects UTF-16. Reading in one
/// pass keeps the host's budget accounting simple: the charge equals the document size, once. Because the
/// plugin only ever holds bytes and never a path, it cannot follow an external file reference.
/// </remarks>
internal static class MarkdownSourceReader
{
    private const int ChunkBytes = 256 * 1024;

    public static async Task<string> ReadTextAsync(
        MetadataGatheringInput input,
        IDictionary<string, object> properties,
        long maxSourceBytes,
        CancellationToken cancellationToken,
        bool allowEmpty = false)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = input.Stream;
        var length = source.CanSeek ? source.Length :
            properties.TryGetValue("Length", out var value) && value is long knownLength ? knownLength : (long?)null;
        var limit = Math.Min(maxSourceBytes, int.MaxValue);
        if (length > limit)
            throw new MarkdownSourceTooLargeException(length.Value, maxSourceBytes);

        byte[] bytes;
        if (length is >= 0)
        {
            bytes = new byte[length.Value];
            try
            {
                await source.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
            }
            catch (EndOfStreamException exception)
            {
                throw new MarkdownDecodeException("the source ended before its reported length", exception);
            }
        }
        else
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[(int)Math.Min(ChunkBytes, limit + 1)];
            while (true)
            {
                var count = (int)Math.Min(chunk.Length, limit - buffer.Length + 1);
                var read = await source.ReadAsync(chunk.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;
                if (read > limit - buffer.Length)
                    throw new MarkdownSourceTooLargeException(buffer.Length + read, maxSourceBytes);

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0 && !allowEmpty)
            throw new MarkdownDecodeException("the source is empty");

        var text = Decode(bytes);
        if (text.Contains('\0'))
        {
            throw new MarkdownDecodeException("the source contains binary data");
        }

        return text;
    }

    private static string Decode(byte[] data)
    {
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
        {
            return DecodeUnicode(data, 2, new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true));
        }

        if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
        {
            return DecodeUnicode(data, 2, new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true));
        }

        var offset = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(data, offset, data.Length - offset);
        }
        catch (DecoderFallbackException exception)
        {
            throw new MarkdownDecodeException("the source is not valid UTF-8 text", exception);
        }
    }

    private static string DecodeUnicode(byte[] data, int offset, Encoding encoding)
    {
        if ((data.Length - offset) % 2 != 0)
        {
            throw new MarkdownDecodeException("the source has a truncated UTF-16 byte-order mark");
        }

        try
        {
            return encoding.GetString(data, offset, data.Length - offset);
        }
        catch (DecoderFallbackException exception)
        {
            throw new MarkdownDecodeException("the source is not valid UTF-16 text", exception);
        }
    }
}
