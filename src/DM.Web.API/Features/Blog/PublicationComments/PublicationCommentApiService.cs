using System;
using System.Linq;
using System.Threading.Tasks;
using DM.Domain.Core.Identity;
using DM.Domain.Core.Blacklists;
using DM.Domain.Core.Comments;
using DM.Domain.Blog.Features.PublicationComments;
using DM.Web.API.Shared.Comments;
using DM.Web.API.Shared.Dto;
using Comment = DM.Web.API.Shared.Dto.Comment;
using CommentRequest = DM.Web.API.Shared.Dto.CommentRequest;
using FirstUnreadComment = DM.Web.API.Shared.Dto.FirstUnreadComment;

namespace DM.Web.API.Features.Blog.PublicationComments;

public class PublicationCommentApiService
{
    private readonly IPublicationCommentService _commentService;
    private readonly IIdentityProvider _identityProvider;
    private readonly IUserBlacklistChecker _blacklistChecker;
    private readonly CommentMapper _mapper;

    public PublicationCommentApiService(
        IPublicationCommentService commentService,
        IIdentityProvider identityProvider,
        IUserBlacklistChecker blacklistChecker,
        CommentMapper mapper)
    {
        _commentService = commentService;
        _identityProvider = identityProvider;
        _blacklistChecker = blacklistChecker;
        _mapper = mapper;
    }

    public async Task<ListEnvelope<Comment>> Get(Guid publicationId, CommentsQuery query)
    {
        var excludeUserIds = await CommentReading.HiddenAuthorsAsync(
            _blacklistChecker, _identityProvider.Current);
        var (comments, paging) = await _commentService.GetAsync(publicationId, query, excludeUserIds);
        return new ListEnvelope<Comment>(comments.Select(_mapper.ToComment), new PagingInfo(paging));
    }

    public async Task<Envelope<Comment>> Create(Guid publicationId, CommentRequest request)
    {
        var createComment = _mapper.ToCreateComment(request);
        createComment.EntityId = publicationId;
        var createdComment = await _commentService.CreateAsync(createComment);
        return new Envelope<Comment>(_mapper.ToComment(createdComment));
    }

    public async Task<Envelope<Comment>> Get(Guid commentId)
    {
        var comment = await _commentService.GetAsync(commentId);
        return new Envelope<Comment>(_mapper.ToComment(comment));
    }

    public async Task<Envelope<Comment>> Update(Guid commentId, CommentRequest request)
    {
        var updateComment = _mapper.ToUpdateComment(request);
        updateComment.CommentId = commentId;
        var updatedComment = await _commentService.UpdateAsync(updateComment);
        return new Envelope<Comment>(_mapper.ToComment(updatedComment));
    }

    public Task Delete(Guid commentId) => _commentService.DeleteAsync(commentId);

    public async Task<Envelope<FirstUnreadComment>> GetFirstUnread(Guid publicationId)
    {
        // The same authors the discussion itself hides: the position is counted
        // over the rows the reader is shown.
        var hiddenAuthors = await CommentReading.HiddenAuthorsAsync(_blacklistChecker, _identityProvider.Current);
        var position = await _commentService.GetFirstUnreadAsync(publicationId, hiddenAuthors);
        return new Envelope<FirstUnreadComment>(FirstUnreadCommentMappers.ToFirstUnreadComment(position));
    }

    public Task MarkAsRead(Guid publicationId) => _commentService.MarkAsReadAsync(publicationId);
}
