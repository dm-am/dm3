using DM.Domain.Core.Enums;
using DM.Domain.Core.UnreadCounters;

namespace DM.Domain.Core.Comments;

/// <summary>
/// Where a reader continues a discussion marked read by its own counter: the
/// topic and the publication answer their counters by this one rule.
/// </summary>
public static class FirstUnreadComments
{
    /// <summary>
    /// The first comment after the reader's marker, the last comment when
    /// everything is read, and no comment for an empty discussion.
    /// </summary>
    /// <param name="counters">Unread counters, read for the reader's marker</param>
    /// <param name="readerId">The reader, null for a guest</param>
    /// <param name="discussionId">The entity the discussion hangs on</param>
    /// <param name="findFirstUnread">The discussion's first comment after a moment</param>
    /// <param name="findLast">The discussion's last comment</param>
    public static async Task<FirstUnreadComment> LocateAsync(
        IUnreadCountersRepository counters,
        Guid? readerId,
        Guid discussionId,
        Func<DateTimeOffset, Task<FirstUnreadComment?>> findFirstUnread,
        Func<Task<FirstUnreadComment?>> findLast)
    {
        // A guest has no marker of his own; no marker at all means everything is
        // unread, and the reader starts at the top.
        var lastRead = readerId is { } userId
            ? await counters.GetLastReadTimeAsync(userId, discussionId, UnreadEntryType.Message)
            : null;
        var lastReadUtc = lastRead.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(lastRead.Value, DateTimeKind.Utc))
            : DateTimeOffset.MinValue;

        // Nothing unread is the ordinary state after opening the discussion flushes
        // the marker, and the reader wants the end of the discussion then.
        return await findFirstUnread(lastReadUtc)
               ?? await findLast()
               ?? new FirstUnreadComment();
    }
}
