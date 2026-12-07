namespace RoadMate.Application.Chatbot;

public sealed class LlmOptions
{
  /// <summary>gemini | openai | mock</summary>
  public string Provider { get; set; } = "gemini";
  public string ApiKey { get; set; } = string.Empty;
  public string BaseUrl { get; set; } = string.Empty;
  public string Model { get; set; } = string.Empty;
  public double Temperature { get; set; } = 0.7;
  public int MaxOutputTokens { get; set; } = 1024;
  public int MaxHistoryMessages { get; set; } = 20;
  public int TimeoutSeconds { get; set; } = 30;
  public bool AllowEmptyApiKey { get; set; }
  public string SystemPrompt { get; set; } = string.Empty;
}
