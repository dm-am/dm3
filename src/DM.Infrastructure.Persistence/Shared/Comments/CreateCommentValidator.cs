using DM.Domain.Core.Comments;
using DM.Domain.Core.Content;
using FluentValidation;

namespace DM.Infrastructure.Persistence.Shared.Comments;

internal class CreateCommentValidator : AbstractValidator<CreateComment>
{
    public CreateCommentValidator(IBbCodeNestingLimit nestingLimit, IHidingMarkupCheck hidingMarkup)
    {
        RuleFor(c => c.Text).CommentText(nestingLimit, hidingMarkup);
        RuleFor(c => c.EntityId)
            .NotEmpty();
    }
}
