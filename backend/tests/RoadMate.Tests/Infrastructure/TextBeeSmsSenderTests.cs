#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RoadMate.Infrastructure;
using RoadMate.Infrastructure.Notifications;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Infrastructure;

public class TextBeeSmsSenderTests
{
  [Fact]
  public async Task SendAsync_validates_missing_api_key_device_placeholder_and_invalid_endpoint()
  {
    var neverCalledClient = new HttpClient(new StubHandler((_, _) => throw new Exception("HTTP request should not be sent")));

    var missingApiKey = new TextBeeSmsSender(
      neverCalledClient,
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    (await missingApiKey.SendAsync("+84912345678", "Test")).ShouldFailWith("SMS_NOT_CONFIGURED");

    var missingDeviceIdForPlaceholder = new TextBeeSmsSender(
      neverCalledClient,
      Options.Create(new SmsOptions
      {
        TextBee = new TextBeeOptions
        {
          ApiKey = "tb-key",
          DeviceId = "",
          Endpoint = "https://api.textbee.dev/api/v1/gateway/devices/{deviceId}/send-sms"
        }
      }),
      NullLogger<TextBeeSmsSender>.Instance);
    (await missingDeviceIdForPlaceholder.SendAsync("+84912345678", "Test")).ShouldFailWith("SMS_NOT_CONFIGURED");

    var invalidEndpoint = new TextBeeSmsSender(
      neverCalledClient,
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "tb-key", Endpoint = "not-a-valid-url" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    (await invalidEndpoint.SendAsync("+84912345678", "Test")).ShouldFailWith("SMS_NOT_CONFIGURED");
  }

  [Fact]
  public async Task SendAsync_posts_expected_header_and_json_body_and_returns_smsBatchId()
  {
    HttpRequestMessage? capturedRequest = null;
    string? capturedBody = null;
    var sender = new TextBeeSmsSender(
      new HttpClient(new StubHandler(async (req, ct) =>
      {
        capturedRequest = req;
        capturedBody = await req.Content!.ReadAsStringAsync(ct);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(
            """{"data":{"success":true,"message":"SMS added to queue for processing","smsBatchId":"batch-123","recipientCount":1}}""",
            Encoding.UTF8,
            "application/json")
        };
      })),
      Options.Create(new SmsOptions
      {
        TextBee = new TextBeeOptions
        {
          ApiKey = "tb-secret-key",
          Endpoint = "https://api.textbee.dev/api/v1/gateway/send-sms"
        }
      }),
      NullLogger<TextBeeSmsSender>.Instance);

    var smsBatchId = (await sender.SendAsync("+84912345678", "SOS RoadMate")).ThrowIfFailed().Value;

    Assert.Equal("batch-123", smsBatchId);
    Assert.NotNull(capturedRequest);
    Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
    Assert.Equal("https://api.textbee.dev/api/v1/gateway/send-sms", capturedRequest.RequestUri!.ToString());
    Assert.Equal("tb-secret-key", capturedRequest.Headers.GetValues("x-api-key").Single());

    using var doc = JsonDocument.Parse(capturedBody!);
    var root = doc.RootElement;
    Assert.Equal("+84912345678", root.GetProperty("recipients")[0].GetString());
    Assert.Equal("SOS RoadMate", root.GetProperty("message").GetString());
    Assert.False(root.TryGetProperty("deviceId", out _));
    Assert.False(root.TryGetProperty("simSlotIndex", out _));
  }

  [Fact]
  public async Task SendAsync_includes_optional_deviceId_and_simSlotIndex_on_global_endpoint()
  {
    string? capturedBody = null;
    var sender = new TextBeeSmsSender(
      new HttpClient(new StubHandler(async (req, ct) =>
      {
        capturedBody = await req.Content!.ReadAsStringAsync(ct);
        return new HttpResponseMessage(HttpStatusCode.Created)
        {
          Content = new StringContent("""{"success":true,"smsBatchId":"batch-999"}""", Encoding.UTF8, "application/json")
        };
      })),
      Options.Create(new SmsOptions
      {
        TextBee = new TextBeeOptions
        {
          ApiKey = "tb-key",
          DeviceId = "dev-01",
          SimSlotIndex = 1,
          Endpoint = "https://api.textbee.dev/api/v1/gateway/send-sms"
        }
      }),
      NullLogger<TextBeeSmsSender>.Instance);

    var smsBatchId = (await sender.SendAsync("+84912345678", "Hello")).ThrowIfFailed().Value;

    Assert.Equal("batch-999", smsBatchId);
    using var doc = JsonDocument.Parse(capturedBody!);
    Assert.Equal("dev-01", doc.RootElement.GetProperty("deviceId").GetString());
    Assert.Equal(1, doc.RootElement.GetProperty("simSlotIndex").GetInt32());
  }

  [Fact]
  public async Task SendAsync_substitutes_deviceId_placeholder_and_omits_body_deviceId()
  {
    Uri? capturedUri = null;
    string? capturedBody = null;
    var sender = new TextBeeSmsSender(
      new HttpClient(new StubHandler(async (req, ct) =>
      {
        capturedUri = req.RequestUri;
        capturedBody = await req.Content!.ReadAsStringAsync(ct);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent("""{"data":{"smsBatchId":"batch-dev-route"}}""", Encoding.UTF8, "application/json")
        };
      })),
      Options.Create(new SmsOptions
      {
        TextBee = new TextBeeOptions
        {
          ApiKey = "tb-key",
          DeviceId = "65f0000000000000000000aa",
          Endpoint = "https://api.textbee.dev/api/v1/gateway/devices/{deviceId}/send-sms"
        }
      }),
      NullLogger<TextBeeSmsSender>.Instance);

    var smsBatchId = (await sender.SendAsync("+84912345678", "Hello")).ThrowIfFailed().Value;

    Assert.Equal("batch-dev-route", smsBatchId);
    Assert.Equal("https://api.textbee.dev/api/v1/gateway/devices/65f0000000000000000000aa/send-sms", capturedUri!.ToString());
    using var doc = JsonDocument.Parse(capturedBody!);
    Assert.False(doc.RootElement.TryGetProperty("deviceId", out _));
  }

  [Fact]
  public async Task SendAsync_handles_http_errors_validation_arrays_html_502_and_explicit_failure()
  {
    var unauthorized = new TextBeeSmsSender(
      new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
      {
        Content = new StringContent("""{"statusCode":401,"message":"Invalid API key"}""", Encoding.UTF8, "application/json")
      }))),
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "bad-key" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    var unauthorizedResult = await unauthorized.SendAsync("+84912345678", "Test");
    unauthorizedResult.ShouldFailWith("SMS_FAILED");
    Assert.Contains("Invalid API key", unauthorizedResult.Error!.Message);

    var validationArray = new TextBeeSmsSender(
      new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
      {
        Content = new StringContent("""{"statusCode":400,"message":["recipients must be an array","message should not be empty"]}""", Encoding.UTF8, "application/json")
      }))),
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "tb-key" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    var validationResult = await validationArray.SendAsync("+84912345678", "Test");
    validationResult.ShouldFailWith("SMS_FAILED");
    Assert.Contains("recipients must be an array", validationResult.Error!.Message);

    var html502 = new TextBeeSmsSender(
      new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
      {
        Content = new StringContent("<html><body>502 Bad Gateway</body></html>", Encoding.UTF8, "text/html")
      }))),
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "tb-key" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    (await html502.SendAsync("+84912345678", "Test")).ShouldFailWith("SMS_FAILED");

    var explicitFailure = new TextBeeSmsSender(
      new HttpClient(new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent("""{"success":false,"error":"No enabled device found"}""", Encoding.UTF8, "application/json")
      }))),
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "tb-key" } }),
      NullLogger<TextBeeSmsSender>.Instance);
    var failureResult = await explicitFailure.SendAsync("+84912345678", "Test");
    failureResult.ShouldFailWith("SMS_FAILED");
    Assert.Contains("No enabled device found", failureResult.Error!.Message);
  }

  [Fact]
  public async Task SendAsync_returns_SMS_TIMEOUT_when_provider_times_out()
  {
    var slowSender = new TextBeeSmsSender(
      new HttpClient(new StubHandler(async (_, ct) =>
      {
        await Task.Delay(TimeSpan.FromSeconds(5), ct);
        return new HttpResponseMessage(HttpStatusCode.OK);
      })),
      Options.Create(new SmsOptions { TextBee = new TextBeeOptions { ApiKey = "tb-key", TimeoutSeconds = 1 } }),
      NullLogger<TextBeeSmsSender>.Instance);

    (await slowSender.SendAsync("+84912345678", "Test")).ShouldFailWith("SMS_TIMEOUT");
  }

  [Fact]
  public void AddInfrastructure_registers_TextBeeSmsSender_and_enforces_production_credentials()
  {
    var devConfig = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["ConnectionStrings:Default"] = "Host=localhost;Database=roadmate;Username=roadmate;Password=roadmate",
        ["Sms:Provider"] = "textbee",
        ["Sms:TextBee:ApiKey"] = "tb-dev-key"
      })
      .Build();

    var devServices = new ServiceCollection();
    devServices.AddLogging();
    devServices.Configure<SmsOptions>(devConfig.GetSection("Sms"));
    devServices.AddInfrastructure(devConfig, new FakeHostEnvironment(Environments.Development));
    using var provider = devServices.BuildServiceProvider();
    Assert.IsType<TextBeeSmsSender>(provider.GetRequiredService<ISmsProvider>());

    var prodMissingKeyConfig = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["ConnectionStrings:Default"] = "Host=localhost;Database=roadmate;Username=roadmate;Password=roadmate",
        ["Sms:Provider"] = "textbee"
      })
      .Build();
    var prodServices = new ServiceCollection();
    Assert.Throws<InvalidOperationException>(() =>
      prodServices.AddInfrastructure(prodMissingKeyConfig, new FakeHostEnvironment(Environments.Production)));

    var prodMissingDeviceConfig = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["ConnectionStrings:Default"] = "Host=localhost;Database=roadmate;Username=roadmate;Password=roadmate",
        ["Sms:Provider"] = "textbee",
        ["Sms:TextBee:ApiKey"] = "tb-prod-key",
        ["Sms:TextBee:Endpoint"] = "https://api.textbee.dev/api/v1/gateway/devices/{deviceId}/send-sms"
      })
      .Build();
    var prodDeviceServices = new ServiceCollection();
    Assert.Throws<InvalidOperationException>(() =>
      prodDeviceServices.AddInfrastructure(prodMissingDeviceConfig, new FakeHostEnvironment(Environments.Production)));
  }

  private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      handler(request, cancellationToken);
  }

  private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
  {
    public string EnvironmentName { get; set; } = environmentName;
    public string ApplicationName { get; set; } = "RoadMate.Tests";
    public string ContentRootPath { get; set; } = ".";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
  }
}
