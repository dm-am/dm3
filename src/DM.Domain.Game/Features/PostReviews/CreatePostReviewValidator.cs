using DM.Domain.Core.Content;
using FluentValidation;

namespace DM.Domain.Game.Features.PostReviews;

internal class CreatePostReviewValidator : AbstractValidator<CreatePostReview>
{
    public CreatePostReviewValidator(IHidingMarkupCheck hidingMarkup)
    {
        RuleFor(r => r.PostId)
            .NotEmpty()
            .WithMessage("Укажите пост");

        RuleFor(r => r.Sign)
            .IsInEnum()
            .WithMessage("Оценка указана неверно");

        RuleFor(r => r.Text)
            .NotEmpty()
            .WithMessage("Введите текст оценки");

        // The Comment surface does not declare [private].
        RuleFor(r => r.Text)
            .Must(text => hidingMarkup.SurfaceRefusal(text) is null)
            .WithMessage(r => hidingMarkup.SurfaceRefusal(r.Text)!);
    }
}
