using DM.Domain.Core.Configuration;
using DM.Domain.Core.Content;
using DM.Domain.Core.Exceptions;
using FluentValidation;

namespace DM.Domain.Forum.Features.Topics;

/// <inheritdoc />
internal class UpdateTopicValidator : AbstractValidator<UpdateTopic>
{
    public UpdateTopicValidator(IHidingMarkupCheck hidingMarkup)
    {
        RuleFor(t => t.TopicId)
            .NotEmpty().WithMessage(ValidationError.Empty);

        When(t => t.Title != null, () =>
            RuleFor(t => t.Title)
                .NotEmpty().WithMessage(ValidationError.Empty)
                .MaximumLength(TopicPolicy.TitleMaxLength).WithMessage(ValidationError.Long));

        // The Comment surface does not declare [private], and an edit is the
        // other way the tag gets into a stored topic body.
        When(t => t.Text != null, () =>
            RuleFor(t => t.Text)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage(ValidationError.Empty)
                .Must(text => hidingMarkup.SurfaceRefusal(text) is null)
                .WithMessage(t => hidingMarkup.SurfaceRefusal(t.Text)!));
    }
}
