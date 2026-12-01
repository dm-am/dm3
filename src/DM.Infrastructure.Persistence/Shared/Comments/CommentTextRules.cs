using DM.Domain.Core.Content;
using DM.Domain.Core.Exceptions;
using FluentValidation;

namespace DM.Infrastructure.Persistence.Shared.Comments;

internal static class CommentTextRules
{
    /// <remarks>
    /// Text the renderer would refuse is refused here, where the author can still fix it
    /// (see IBbCodeNestingLimit). The Comment surface does not declare [private], so the tag
    /// would be published around the line it was meant to hide.
    /// </remarks>
    public static IRuleBuilderOptions<T, string> CommentText<T>(
        this IRuleBuilder<T, string> rule, IBbCodeNestingLimit nestingLimit, IHidingMarkupCheck hidingMarkup) =>
        rule
            .NotEmpty().WithMessage(ValidationError.Empty)
            .MaximumLength(BodyTextLimits.MaxLength).WithMessage(ValidationError.Long)
            .Must(nestingLimit.IsWithinLimit).WithMessage(ValidationError.Invalid)
            .Must(text => hidingMarkup.SurfaceRefusal(text) is null)
            .WithMessage((_, text) => hidingMarkup.SurfaceRefusal(text)!);
}
