using Riok.Mapperly.Abstractions;
using DomainFirstUnreadComment = DM.Domain.Core.Comments.FirstUnreadComment;

namespace DM.Web.API.Shared.Dto;

/// <summary>
/// Compile-time mapper of where a reader continues a discussion, shared by the
/// topic and the publication
/// </summary>
[Mapper]
internal static partial class FirstUnreadCommentMappers
{
    /// <summary>
    /// Domain first-unread position to its response DTO
    /// </summary>
    [MapperRequiredMapping(RequiredMappingStrategy.Target)]
    public static partial FirstUnreadComment ToFirstUnreadComment(DomainFirstUnreadComment position);
}
