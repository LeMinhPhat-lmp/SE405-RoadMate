using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Chatbot;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Chatbot;

public sealed class GeminiLlmClient(
  HttpClient httpClient,
  IOptions<LlmOptions> llmOptions,
  ILogger<GeminiLlmClient> logger) : ILlmClient
{
  public const string DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta";
  public const string DefaultModel = "gemini-2.5-flash";
  private const int MaxAttempts = 2;

  public async Task<Result<LlmCompletionResponse>> CompleteAsync(
    LlmCompletionRequest request,
    CancellationToken cancellationToken = default)
  {
    var settings = llmOptions.Value;
    var apiKey = settings.ApiKey?.Trim();
    if (string.IsNullOrWhiteSpace(apiKey))
      return LlmHttpErrors.NotConfigured;

    var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl) ? DefaultBaseUrl : settings.BaseUrl.Trim().TrimEnd('/');
    var model = FirstNonEmpty(request.Model, settings.Model, DefaultModel);
    var endpoint = $"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent";

    var payload = BuildPayload(request, settings);

    for (var attempt = 1; ; attempt++)
    {
      try
      {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
          Content = JsonContent.Create(payload)
        };
        httpRequest.Headers.Add("x-goog-api-key", apiKey);

        using var httpResponse = await httpClient.SendAsync(httpRequest, cancellationToken);
        if ((int)httpResponse.StatusCode >= 500 && attempt < MaxAttempts)
        {
          await Task.Delay(300, cancellationToken);
          continue;
        }

        return await ParseResponseAsync(httpResponse, model, cancellationToken);
      }
      catch (HttpRequestException exception) when (attempt < MaxAttempts)
      {
        logger.LogWarning("Gemini ({Model}): lỗi mạng ({Type}), thử lại.", model, exception.GetType().Name);
        await Task.Delay(300, cancellationToken);
      }
      catch (HttpRequestException exception)
      {
        logger.LogWarning("Gemini ({Model}): không kết nối được ({Type}).", model, exception.GetType().Name);
        return LlmHttpErrors.Unreachable;
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
        logger.LogWarning("Gemini ({Model}): timeout sau {Seconds}s.", model, settings.TimeoutSeconds);
        return LlmHttpErrors.Timeout;
      }
    }
  }

  private static object BuildPayload(LlmCompletionRequest request, LlmOptions settings)
  {
    var contents = request.Messages.Select(message => new
    {
      role = message.Role == ChatbotMessageRole.Assistant ? "model" : "user",
      parts = new[] { new { text = message.Content } }
    }).ToList();

    var temperature = request.Temperature ?? settings.Temperature;
    var maxOutputTokens = Math.Clamp(request.MaxOutputTokens ?? settings.MaxOutputTokens, 64, 8192);

    return new
    {
      systemInstruction = string.IsNullOrWhiteSpace(request.SystemPrompt)
        ? null
        : new { parts = new[] { new { text = request.SystemPrompt } } },
      contents,
      generationConfig = new
      {
        temperature,
        maxOutputTokens
      }
    };
  }

  private async Task<Result<LlmCompletionResponse>> ParseResponseAsync(
    HttpResponseMessage httpResponse,
    string requestedModel,
    CancellationToken cancellationToken)
  {
    if (!httpResponse.IsSuccessStatusCode)
    {
      var statusCode = (int)httpResponse.StatusCode;
      logger.LogWarning("Gemini ({Model}): HTTP {Status}.", requestedModel, statusCode);
      return LlmHttpErrors.FromHttpStatus(statusCode, "Gemini");
    }

    JsonElement root;
    try
    {
      await using var stream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken);
      using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
      root = document.RootElement.Clone();
    }
    catch (JsonException)
    {
      return LlmHttpErrors.InvalidJson;
    }

    var replyText = ExtractReplyText(root);
    if (string.IsNullOrWhiteSpace(replyText))
      return ChatbotErrors.EmptyLlmResponse;

    var resolvedModel = root.TryGetProperty("modelVersion", out var modelElement) && modelElement.ValueKind == JsonValueKind.String
      ? modelElement.GetString() ?? requestedModel
      : requestedModel;

    int? promptTokens = null;
    int? completionTokens = null;
    if (root.TryGetProperty("usageMetadata", out var usage) && usage.ValueKind == JsonValueKind.Object)
    {
      if (usage.TryGetProperty("promptTokenCount", out var promptEl) && promptEl.TryGetInt32(out var promptVal))
        promptTokens = promptVal;
      if (usage.TryGetProperty("candidatesTokenCount", out var completionEl) && completionEl.TryGetInt32(out var completionVal))
        completionTokens = completionVal;
    }

    return new LlmCompletionResponse(replyText.Trim(), resolvedModel, promptTokens, completionTokens);
  }

  private static string ExtractReplyText(JsonElement root)
  {
    if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
      return string.Empty;

    foreach (var candidate in candidates.EnumerateArray())
    {
      if (!candidate.TryGetProperty("content", out var content) ||
          !content.TryGetProperty("parts", out var parts) ||
          parts.ValueKind != JsonValueKind.Array)
      {
        continue;
      }

      var builder = new StringBuilder();
      foreach (var part in parts.EnumerateArray())
      {
        if (part.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
        {
          var text = textElement.GetString();
          if (!string.IsNullOrEmpty(text)) builder.Append(text);
        }
      }

      if (builder.Length > 0) return builder.ToString();
    }

    return string.Empty;
  }

  private static string FirstNonEmpty(params string?[] candidates) =>
    candidates.First(value => !string.IsNullOrWhiteSpace(value))!.Trim();
}
