using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class ChatbotController(
  IChatbotSessionService chatbotSessionService,
  IChatbotService chatbotService) : ApiControllerBase
{
  [HttpPost("chatbot/sessions")]
  public async Task<IActionResult> CreateSession(
    [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateChatbotSessionRequest? request,
    CancellationToken cancellationToken) =>
    HandleCreated(await chatbotSessionService.CreateSessionAsync(UserId, request, cancellationToken));

  [HttpGet("chatbot/sessions")]
  public async Task<IActionResult> ListSessions(
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await chatbotSessionService.ListSessionsAsync(UserId, cursor, limit, cancellationToken));

  [HttpGet("chatbot/sessions/{id:guid}")]
  public async Task<IActionResult> GetSession(
    [FromRoute(Name = "id")] Guid sessionId,
    CancellationToken cancellationToken) =>
    Handle(await chatbotSessionService.GetSessionAsync(UserId, sessionId, cancellationToken));

  [HttpDelete("chatbot/sessions/{id:guid}")]
  public async Task<IActionResult> DeleteSession(
    [FromRoute(Name = "id")] Guid sessionId,
    CancellationToken cancellationToken) =>
    Handle(await chatbotSessionService.DeleteSessionAsync(UserId, sessionId, cancellationToken));

  [HttpGet("chatbot/sessions/{id:guid}/messages")]
  public async Task<IActionResult> ListMessages(
    [FromRoute(Name = "id")] Guid sessionId,
    [FromQuery] string? cursor,
    [FromQuery] int? limit,
    CancellationToken cancellationToken) =>
    Handle(await chatbotSessionService.ListMessagesAsync(UserId, sessionId, cursor, limit, cancellationToken));

  [HttpPost("chatbot/sessions/{id:guid}/messages")]
  [EnableRateLimiting("chatbot")]
  public async Task<IActionResult> SendMessage(
    [FromRoute(Name = "id")] Guid sessionId,
    SendChatbotMessageRequest request,
    CancellationToken cancellationToken) =>
    Handle(await chatbotService.SendMessageAsync(UserId, sessionId, request, cancellationToken));

  [HttpPost("chatbot/ask")]
  [EnableRateLimiting("chatbot")]
  public async Task<IActionResult> Ask(
    AskChatbotRequest request,
    CancellationToken cancellationToken) =>
    Handle(await chatbotService.AskAsync(UserId, request, cancellationToken));
}
