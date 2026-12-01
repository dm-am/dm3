using System;

namespace DM.Web.API.Shared.Dto;

/// <summary>
/// Where a reader continues in a discussion
/// </summary>
public class FirstUnreadComment
{
    /// <summary>
    /// Comment to open the discussion at: the first one the reader has not read,
    /// or the last comment of the discussion when everything is read.
    /// Null when the discussion has no comments at all
    /// </summary>
    public Guid? CommentId { get; set; }

    /// <summary>
    /// Position of that comment in the discussion (1-based), for paging
    /// </summary>
    public int CommentNumber { get; set; }
}
