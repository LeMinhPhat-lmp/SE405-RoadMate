using FluentValidation;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Application.Chatbot.Validators;

public sealed class CreateChatbotSessionRequestValidator : AbstractValidator<CreateChatbotSessionRequest>
{
  public CreateChatbotSessionRequestValidator()
  {
    RuleFor(request => request.Title)
      .Must(title => title!.Trim().Length <= ChatbotSession.MaxTitleLength)
      .When(request => !string.IsNullOrWhiteSpace(request.Title))
      .WithError(ChatbotErrors.InvalidTitle);
  }
}

public sealed class SendChatbotMessageRequestValidator : AbstractValidator<SendChatbotMessageRequest>
{
  public SendChatbotMessageRequestValidator()
  {
    RuleFor(request => request.Content)
      .Must(content => !string.IsNullOrWhiteSpace(content))
      .WithError(ChatbotErrors.MessageRequired);

    RuleFor(request => request.Content)
      .Must(content => content.Trim().Length <= ChatbotMessage.MaxUserContentLength)
      .When(request => !string.IsNullOrWhiteSpace(request.Content))
      .WithError(ChatbotErrors.MessageTooLong);
  }
}

public sealed class AskChatbotRequestValidator : AbstractValidator<AskChatbotRequest>
{
  public AskChatbotRequestValidator()
  {
    RuleFor(request => request.Content)
      .Must(content => !string.IsNullOrWhiteSpace(content))
      .WithError(ChatbotErrors.MessageRequired);

    RuleFor(request => request.Content)
      .Must(content => content.Trim().Length <= ChatbotMessage.MaxUserContentLength)
      .When(request => !string.IsNullOrWhiteSpace(request.Content))
      .WithError(ChatbotErrors.MessageTooLong);
  }
}
