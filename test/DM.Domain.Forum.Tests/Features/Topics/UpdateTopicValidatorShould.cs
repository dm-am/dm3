using System;
using DM.Domain.Core.Configuration;
using DM.Domain.Core.Exceptions;
using DM.Domain.Forum.Features.Topics;
using DM.Testing.Markup;
using FluentValidation.TestHelper;
using Xunit;

namespace DM.Domain.Forum.Tests.Features.Topics;

public class UpdateTopicValidatorShould
{
    private readonly UpdateTopicValidator validator = new(MarkupChecks.HidingMarkup);

    /// <summary>
    /// The validation of a change to an existing topic; a field left null is not changed.
    /// </summary>
    private TestValidationResult<UpdateTopic> Validate(string? title = null, string? text = null) =>
        validator.TestValidate(new UpdateTopic
        {
            TopicId = Guid.NewGuid(),
            Title = title,
            Text = text
        });

    /// <summary>
    /// The validation of a change to an existing topic; a field left null is not changed.
    /// </summary>
    private TestValidationResult<UpdateTopic> Validate(string? title = null, string? text = null) =>
        validator.TestValidate(new UpdateTopic
        {
            TopicId = Guid.NewGuid(),
            Title = title,
            Text = text
        });

    [Fact]
    public void PassForValidInput()
    {
        Validate(title: "Updated topic title").ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void FailWhenTopicIdIsEmpty()
    {
        var input = new UpdateTopic
        {
            TopicId = Guid.Empty,
            Title = "Valid title"
        };

        var result = validator.TestValidate(input);
        result.ShouldHaveValidationErrorFor(x => x.TopicId)
            .WithErrorMessage(ValidationError.Empty);
    }

    [Fact]
    public void PassWhenTitleIsNull()
    {
        Validate(title: null).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void FailWhenTitleIsEmpty()
    {
        Validate(title: "").ShouldHaveValidationErrorFor(x => x.Title)
            .WithErrorMessage(ValidationError.Empty);
    }

    [Fact]
    public void FailWhenTitleExceedsMaxLength()
    {
        Validate(title: new string('x', TopicPolicy.TitleMaxLength + 1))
            .ShouldHaveValidationErrorFor(x => x.Title)
            .WithErrorMessage(ValidationError.Long);
    }

    [Fact]
    public void PassWithMaximumValidLength()
    {
        Validate(title: new string('x', TopicPolicy.TitleMaxLength)).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void FailWhenTextIsBlank(string text)
    {
        Validate(text: text).ShouldHaveValidationErrorFor(x => x.Text)
            .WithErrorMessage(ValidationError.Empty);
    }

    [Fact]
    public void PassWhenTextIsNull()
    {
        Validate(text: null).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void RefuseHidingMarkupTheSurfaceDoesNotDeclare()
    {
        Validate(text: "до [private=\"Чак\"]СЕКРЕТ[/private] после").ShouldHaveValidationErrorFor(t => t.Text);
    }
}
