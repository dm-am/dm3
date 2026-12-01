using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DM.Domain.Core.Comments;
using DM.Domain.Core.Dto;

namespace DM.Domain.Blog.Features.PublicationComments;

public interface IPublicationCommentRepository
{
    Task<int> Count(Guid publicationId, CommentsQuery query, IReadOnlyCollection<Guid>? excludeUserIds = null, CancellationToken ct = default);

    Task<IEnumerable<Comment>> Get(Guid publicationId, CommentsQuery query, PagingData paging, IReadOnlyCollection<Guid>? excludeUserIds = null, CancellationToken ct = default);

    Task<Comment?> Get(Guid commentId, CancellationToken ct = default);

    /// <summary>
    /// Find the first comment of the publication posted after <paramref name="lastReadUtc" />,
    /// the moment the reader last marked the publication as read
    /// </summary>
    Task<FirstUnreadComment?> FindFirstUnread(Guid publicationId, DateTimeOffset lastReadUtc,
        IReadOnlyCollection<Guid>? excludeUserIds = null);

    Task<FirstUnreadComment?> GetLastComment(Guid publicationId,
        IReadOnlyCollection<Guid>? excludeUserIds = null);

    Task<(Comment comment, Guid commentId)> Create(CreateComment createComment, Guid authorId, Guid publicationId, CancellationToken ct = default);

    Task<Comment> Update(UpdatePublicationCommentEntity entity, CancellationToken ct = default);

    /// <summary>
    /// Get comment for deletion with parent entity info
    /// </summary>
    Task<PublicationCommentToDelete?> GetForDelete(Guid commentId, CancellationToken ct = default);

    /// <summary>
    /// Delete comment (soft delete)
    /// </summary>
    /// <remarks>
    /// The publication's comment count and its last-comment pointer travel with the mark,
    /// and the mark is conditional on the comment still being there: the answer
    /// says whether this call is the removal that happened, so a caller that has
    /// counters or events of its own does not repeat them for a comment somebody
    /// else removed first.
    /// </remarks>
    /// <returns>Whether this call is the one that removed the comment</returns>
    Task<bool> Delete(DeletePublicationCommentEntity entity, CancellationToken ct = default);
}
