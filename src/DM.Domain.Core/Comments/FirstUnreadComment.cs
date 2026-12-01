namespace DM.Domain.Core.Comments;

/// <summary>
/// Where a reader continues in a discussion: a comment and its place in the
/// order the discussion is paged by, so the caller can open the page holding it
/// and scroll to the comment itself
/// </summary>
public class FirstUnreadComment
{
    /// <summary>
    /// Absent when the discussion has no comments at all
    /// </summary>
    public Guid? CommentId { get; set; }

    /// <summary>
    /// Position of that comment in the discussion (1-based), for paging
    /// </summary>
    public int CommentNumber { get; set; }
}
