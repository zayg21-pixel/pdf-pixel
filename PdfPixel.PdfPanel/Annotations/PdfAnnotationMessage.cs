using PdfPixel.Text.RichText;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// Contains information about a single annotation message and the messages that reply to it.
/// </summary>
public sealed class PdfAnnotationMessage
{
    /// <summary>
    /// Initializes a message with the given date, title, body text with and without styles, and replies.
    /// </summary>
    public PdfAnnotationMessage(DateTimeOffset? date, string? title, string contents, PdfRichText? richContents, PdfAnnotationMessage[] replies)
    {
        CreationDate = date;
        Title = title;
        Contents = contents;
        RichContents = richContents;
        Replies = replies ?? throw new ArgumentNullException(nameof(replies));
    }

    /// <summary>
    /// Date when the message was created.
    /// </summary>
    public DateTimeOffset? CreationDate { get; }

    /// <summary>
    /// Title of the message.
    /// </summary>
    public string? Title { get; }

    /// <summary>
    /// Contents of the message.
    /// </summary>
    public string Contents { get; }

    /// <summary>
    /// Contents of the message with styles, or <see langword="null"/> when it has none.
    /// </summary>
    public PdfRichText? RichContents { get; }

    /// <summary>
    /// Messages replying to this one, in document order.
    /// </summary>
    public IReadOnlyList<PdfAnnotationMessage> Replies { get; }
}
