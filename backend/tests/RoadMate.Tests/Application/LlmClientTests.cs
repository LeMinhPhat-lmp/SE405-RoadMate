using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Chatbot;
using RoadMate.Domain.Chatbot;
using RoadMate.Infrastructure.Chatbot;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public sealed class LlmClientTests
{
  private sealed class StubHttpHandler(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> handler) : HttpMessageHandler
  {
    private int _calls;
    public int Calls => _calls;
    public List<HttpRequestMessage> Requests { get; } = [];
    public List<string> RequestBodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      var attempt = Interlocked.Increment(ref _calls);
      Requests.Add(request);
      RequestBodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
      return await handler(request, attempt);
    }
  }

  private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
    new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

  [Fact]
  public async Task GeminiLlmClient_requires_api_key_sends_header_and_parses_response()
  {
    var sampleRequest = new LlmCompletionRequest(
      "You are RoadMate AI.",
      [
        new LlmChatMessage(ChatbotMessageRole.User, "Chào bạn"),
        new LlmChatMessage(ChatbotMessageRole.Assistant, "Xin chào!"),
        new LlmChatMessage(ChatbotMessageRole.User, "Gợi ý đồ đi phượt?")
      ]);

    // Missing API key -> LLM_NOT_CONFIGURED
    var unconfiguredHandler = new StubHttpHandler((_, _) => throw new InvalidOperationException("Should not call HTTP"));
    var unconfiguredClient = new GeminiLlmClient(
      new HttpClient(unconfiguredHandler),
      Options.Create(new LlmOptions { Provider = "gemini", ApiKey = "" }),
      NullLogger<GeminiLlmClient>.Instance);
    (await unconfiguredClient.CompleteAsync(sampleRequest)).ShouldFailWith("LLM_NOT_CONFIGURED");
    Assert.Equal(0, unconfiguredHandler.Calls);

    // Happy path with retry on 503 then 200
    var handler = new StubHttpHandler((_, attempt) =>
    {
      if (attempt == 1) return Task.FromResult(JsonResponse(HttpStatusCode.ServiceUnavailable, "{}"));
      return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
        {
          "modelVersion": "gemini-2.5-flash",
          "candidates": [{ "content": { "parts": [{ "text": "Mang áo mưa, " }, { "text": "bộ vá xe." }] } }],
          "usageMetadata": { "promptTokenCount": 50, "candidatesTokenCount": 20 }
        }
        """));
    });

    var client = new GeminiLlmClient(
      new HttpClient(handler),
      Options.Create(new LlmOptions { Provider = "gemini", ApiKey = "secret-gemini-key", Model = "gemini-2.5-flash" }),
      NullLogger<GeminiLlmClient>.Instance);

    var result = (await client.CompleteAsync(sampleRequest)).ThrowIfFailed().Value;
    Assert.Equal(2, handler.Calls);
    Assert.Equal("Mang áo mưa, bộ vá xe.", result.Content);
    Assert.Equal("gemini-2.5-flash", result.Model);
    Assert.Equal(50, result.PromptTokens);
    Assert.Equal(20, result.CompletionTokens);

    // Key is sent via header, NOT in URL query string
    var sentReq = handler.Requests[0];
    Assert.DoesNotContain("secret-gemini-key", sentReq.RequestUri!.ToString());
    Assert.True(sentReq.Headers.TryGetValues("x-goog-api-key", out var headerValues));
    Assert.Contains("secret-gemini-key", headerValues);

    // Assistant role mapped to "model"
    using var sentJson = JsonDocument.Parse(handler.RequestBodies[0]);
    Assert.Equal("model", sentJson.RootElement.GetProperty("contents")[1].GetProperty("role").GetString());
  }

  [Fact]
  public async Task GeminiLlmClient_maps_provider_error_statuses()
  {
    var req = new LlmCompletionRequest("sys", [new LlmChatMessage(ChatbotMessageRole.User, "hi")]);
    var opts = Options.Create(new LlmOptions { Provider = "gemini", ApiKey = "k" });

    var authErr = new GeminiLlmClient(
      new HttpClient(new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized, "{}")))),
      opts, NullLogger<GeminiLlmClient>.Instance);
    (await authErr.CompleteAsync(req)).ShouldFailWith("LLM_KEY_REJECTED");

    var quotaErr = new GeminiLlmClient(
      new HttpClient(new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.TooManyRequests, "{}")))),
      opts, NullLogger<GeminiLlmClient>.Instance);
    (await quotaErr.CompleteAsync(req)).ShouldFailWith("LLM_QUOTA_EXCEEDED");

    var emptyErr = new GeminiLlmClient(
      new HttpClient(new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"candidates":[]}""")))),
      opts, NullLogger<GeminiLlmClient>.Instance);
    (await emptyErr.CompleteAsync(req)).ShouldFailWith("LLM_EMPTY_RESPONSE");
  }

  [Fact]
  public async Task OpenAiCompatibleLlmClient_sends_bearer_token_supports_keyless_local_and_parses_response()
  {
    var sampleRequest = new LlmCompletionRequest(
      "System prompt",
      [
        new LlmChatMessage(ChatbotMessageRole.User, "Hello"),
        new LlmChatMessage(ChatbotMessageRole.Assistant, "Hi!"),
        new LlmChatMessage(ChatbotMessageRole.User, "Route tips?")
      ]);

    // Missing key without AllowEmptyApiKey -> LLM_NOT_CONFIGURED
    var unconfigured = new OpenAiCompatibleLlmClient(
      new HttpClient(new StubHttpHandler((_, _) => throw new InvalidOperationException())),
      Options.Create(new LlmOptions { Provider = "openai", ApiKey = "", AllowEmptyApiKey = false }),
      NullLogger<OpenAiCompatibleLlmClient>.Instance);
    (await unconfigured.CompleteAsync(sampleRequest)).ShouldFailWith("LLM_NOT_CONFIGURED");

    // Happy path with API key
    var handler = new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, """
      {
        "model": "gpt-4o-mini",
        "choices": [{ "message": { "role": "assistant", "content": "Kiểm tra phanh trước khi đổ đèo." } }],
        "usage": { "prompt_tokens": 80, "completion_tokens": 15 }
      }
      """)));

    var client = new OpenAiCompatibleLlmClient(
      new HttpClient(handler),
      Options.Create(new LlmOptions { Provider = "openai", ApiKey = "sk-test", BaseUrl = "https://api.openai.com/v1" }),
      NullLogger<OpenAiCompatibleLlmClient>.Instance);

    var result = (await client.CompleteAsync(sampleRequest)).ThrowIfFailed().Value;
    Assert.Equal("Kiểm tra phanh trước khi đổ đèo.", result.Content);
    Assert.Equal("gpt-4o-mini", result.Model);
    Assert.Equal(80, result.PromptTokens);
    Assert.Equal(15, result.CompletionTokens);
    Assert.Equal("Bearer", handler.Requests[0].Headers.Authorization?.Scheme);
    Assert.Equal("sk-test", handler.Requests[0].Headers.Authorization?.Parameter);

    // Keyless local Ollama mode (AllowEmptyApiKey = true)
    var localHandler = new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, """
      { "model": "llama3", "choices": [{ "message": { "content": "OK" } }] }
      """)));
    var localClient = new OpenAiCompatibleLlmClient(
      new HttpClient(localHandler),
      Options.Create(new LlmOptions { Provider = "openai", BaseUrl = "http://localhost:11434/v1", Model = "llama3", AllowEmptyApiKey = true }),
      NullLogger<OpenAiCompatibleLlmClient>.Instance);

    var localResult = (await localClient.CompleteAsync(sampleRequest)).ThrowIfFailed().Value;
    Assert.Equal("OK", localResult.Content);
    Assert.Null(localHandler.Requests[0].Headers.Authorization);
  }

  [Fact]
  public async Task MockLlmClient_returns_deterministic_reply()
  {
    var mock = new MockLlmClient(NullLogger<MockLlmClient>.Instance);
    var res = (await mock.CompleteAsync(new LlmCompletionRequest("sys", [new LlmChatMessage(ChatbotMessageRole.User, "Đi Đà Lạt")])))
      .ThrowIfFailed().Value;
    Assert.Contains("Đi Đà Lạt", res.Content);
    Assert.Equal(MockLlmClient.ModelName, res.Model);
  }
}
