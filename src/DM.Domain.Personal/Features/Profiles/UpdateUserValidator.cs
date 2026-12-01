using DM.Domain.Core.Content;
using DM.Domain.Core.Exceptions;
using DM.Domain.Core.Dto;
using FluentValidation;

namespace DM.Domain.Personal.Features.Profiles;

/// <inheritdoc />
internal class UpdateUserValidator : AbstractValidator<UpdateUser>
{
    public UpdateUserValidator(IHidingMarkupCheck hidingMarkup)
    {
        Unless(u => u.Status == null, () =>
            RuleFor(u => u.Status)
                .MaximumLength(200).WithMessage(ValidationError.Long));

        Unless(u => u.Name == null, () =>
            RuleFor(u => u.Name)
                .MaximumLength(100).WithMessage(ValidationError.Long));

        Unless(u => u.Location == null, () =>
            RuleFor(u => u.Location)
                .MaximumLength(100).WithMessage(ValidationError.Long));

        // The extended information renders on the Profile surface, which declares
        // neither [mod] nor [private], so there the tag would hide nothing.
        Unless(u => u.Info == null, () =>
            RuleFor(u => u.Info)
                .Must(info => hidingMarkup.SurfaceRefusal(info) is null)
                .WithMessage(u => hidingMarkup.SurfaceRefusal(u.Info)!));

        Unless(u => u.Contacts == null, () =>
        {
            RuleFor(u => u.Contacts!)
                .Must(c => c.Count <= 10).WithMessage(ValidationError.TooMany);
            RuleForEach(u => u.Contacts).ChildRules(contact =>
            {
                contact.RuleFor(c => c.ContactType)
                    .NotEmpty().WithMessage(ValidationError.Empty)
                    .MaximumLength(50).WithMessage(ValidationError.Long);
                contact.RuleFor(c => c.ContactValue)
                    .NotEmpty().WithMessage(ValidationError.Empty)
                    .MaximumLength(200).WithMessage(ValidationError.Long);
            });
        });

        Unless(u => u.Settings == null, () =>
            RuleFor(u => u.Settings!.PageSize)
                .Must(PagingPolicy.Allows).WithMessage(ValidationError.Invalid));
    }
}
