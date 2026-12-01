using DM.Domain.Core.Content;
using DM.Domain.Core.Exceptions;
using FluentValidation;

namespace DM.Domain.Moderation.Features.Tags;

internal class UpdateTagValidator : AbstractValidator<UpdateTag>
{
    public UpdateTagValidator(IHidingMarkupCheck hidingMarkup)
    {
        RuleFor(t => t.Id)
            .NotEmpty().WithMessage(ValidationError.Empty);

        Include(new CreateTagValidator(hidingMarkup));
    }
}
