using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Chatbot;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Chatbot;

public sealed class OpenAiCompatibleLlmClient(
  HttpClient httpClient,
  IOptions<LlmOptions> llmOptions,
  ILogger<OpenAiCompatibleLlmClient> logger) : ILlmClient
{
  public const string DefaultBaseUrl = "https://api.openai.com/v1";
  public const string DefaultModel = "gpt-4o-mini";
  private const int MaxAttempts = 2;
  private const int MaxResponseBytes = 1024 * 1024;

  public async Task<Result<LlmCompletionResponse>> CompleteAsync(
    LlmCompletionRequest request,
    CancellationToken cancellationToken = default)
  {
    var settings = llmOptions.Value;
    var apiKey = settings.ApiKey?.Trim();
    if (string.IsNullOrWhiteSpace(apiKey) && !settings.AllowEmptyApiKey)
      return LlmHttpErrors.NotConfigured;

    var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl) ? DefaultBaseUrl : settings.BaseUrl.Trim().TrimEnd('/');
    var model = FirstNonEmpty(request.Model, settings.Model, DefaultModel);
    var endpoint = $"{baseUrl}/chat/completions";

    var payload = BuildPayload(request, settings, model);

    for (var attempt = 1; ; attempt++)
    {
      try
      {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
          Content = JsonContent.Create(payload)
        };
        if (!string.IsNullOrWhiteSpace(apiKey))
          httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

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
        logger.LogWarning("OpenAI-compatible ({Model}): lỗi mạng ({Type}), thử lại.", model, exception.GetType().Name);
        await Task.Delay(300, cancellationToken);
      }
      catch (HttpRequestException exception)
      {
        logger.LogWarning("OpenAI-compatible ({Model}): không kết nối được ({Type}).", model, exception.GetType().Name);
        return LlmHttpErrors.Unreachable;
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
        logger.LogWarning("OpenAI-compatible ({Model}): timeout sau {Seconds}s.", model, settings.TimeoutSeconds);
        return LlmHttpErrors.Timeout;
      }
    }
  }

  private static object BuildPayload(LlmCompletionRequest request, LlmOptions settings, string model)
  {
    var messages = new List<object>(request.Messages.Count + 1);
    if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
      messages.Add(new { role = "system", content = request.SystemPrompt });

    foreach (var message in request.Messages)
    {
      messages.Add(new
      {
        role = message.Role == ChatbotMessageRole.Assistant ? "assistant" : "user",
        content = message.Content
      });
    }

    var temperature = request.Temperature ?? settings.Temperature;
    var maxTokens = Math.Clamp(request.MaxOutputTokens ?? settings.MaxOutputTokens, 64, 8192);

    return new
    {
      model,
      messages,
      temperature,
      max_tokens = maxTokens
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
      logger.LogWarning("OpenAI-compatible ({Model}): HTTP {Status}.", requestedModel, statusCode);
      return LlmHttpErrors.FromHttpStatus(statusCode, "OpenAI");
    }

    JsonElement root;
    try
    {
      var boundedJson = await ReadBoundedBytesAsync(httpResponse.Content, MaxResponseBytes, cancellationToken);
      if (boundedJson is null) return LlmHttpErrors.InvalidJson;
      using var document = JsonDocument.Parse(boundedJson);
      root = document.RootElement.Clone();
    }
    catch (JsonException)
    {
      return LlmHttpErrors.InvalidJson;
    }

    var replyText = ExtractReplyText(root);
    if (string.IsNullOrWhiteSpace(replyText))
      return ChatbotErrors.EmptyLlmResponse;

    var resolvedModel = root.TryGetProperty("model", out var modelElement) && modelElement.ValueKind == JsonValueKind.String
      ? modelElement.GetString() ?? requestedModel
      : requestedModel;

    int? promptTokens = null;
    int? completionTokens = null;
    if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
    {
      if (usage.TryGetProperty("prompt_tokens", out var promptEl) && promptEl.TryGetInt32(out var promptVal))
        promptTokens = promptVal;
      if (usage.TryGetProperty("completion_tokens", out var completionEl) && completionEl.TryGetInt32(out var completionVal))
        completionTokens = completionVal;
    }

    return new LlmCompletionResponse(replyText.Trim(), resolvedModel, promptTokens, completionTokens);
  }

  private static string ExtractReplyText(JsonElement root)
  {
    if (!root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array)
      return string.Empty;

    foreach (var choice in choices.EnumerateArray())
    {
      if (!choice.TryGetProperty("message", out var message) ||
          !message.TryGetProperty("content", out var content))
      {
        continue;
      }

      if (content.ValueKind == JsonValueKind.String)
      {
        var text = content.GetString();
        if (!string.IsNullOrWhiteSpace(text)) return text;
      }
      else if (content.ValueKind == JsonValueKind.Array)
      {
        var builder = new StringBuilder();
        foreach (var part in content.EnumerateArray())
        {
          if (part.TryGetProperty("text", out var textEl) && textEl.ValueKind == JsonValueKind.String)
            builder.Append(textEl.GetString());
        }
        if (builder.Length > 0) return builder.ToString();
      }
    }

    return string.Empty;
  }

  private static async Task<byte[]?> ReadBoundedBytesAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
  {
    if (content.Headers.ContentLength is { } contentLength && contentLength > maxBytes) return null;
    await using var sourceStream = await content.ReadAsStreamAsync(cancellationToken);
    using var buffer = new MemoryStream();
    var chunk = new byte[8192];
    int bytesRead;
    while ((bytesRead = await sourceStream.ReadAsync(chunk, cancellationToken)) > 0)
    {
      if (buffer.Length + bytesRead > maxBytes) return null;
      buffer.Write(chunk, 0, bytesRead);
    }
    return buffer.ToArray();
  }

  private static string FirstNonEmpty(params string?[] candidates) =>
    candidates.First(value => !string.IsNullOrWhiteSpace(value))!.Trim();
}
