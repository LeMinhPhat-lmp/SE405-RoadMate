#nullable enable
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Infrastructure.Storage;
using RoadMate.Tests.TestKit;
using StorageObject = Google.Apis.Storage.v1.Data.Object;

namespace RoadMate.Tests.Api;

[Collection("api"), Trait("Category", "Integration")]
public class AvatarUploadTests(ApiFixture fixture)
{
  // 512 x 512 monochrome PNG.
  private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAgAAAAIAAQAAAADcA+lXAAAANklEQVR4nO3BAQEAAACCIP+vbkhAAQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB8G4IAAAHSeInwAAAAAElFTkSuQmCC");

  private static GcsMediaStorage TestStorage(StorageClient bucket)
  {
    using var key = RSA.Create(2048);
    var credential = new ServiceAccountCredential(
      new ServiceAccountCredential.Initializer("test@example.test").FromPrivateKey(key.ExportPkcs8PrivateKeyPem()));
    return new GcsMediaStorage(credential, bucket, Options.Create(new StorageOptions { Bucket = "demo.test" }),
      TimeProvider.System, NullLogger<GcsMediaStorage>.Instance);
  }

  [Fact]
  public async Task Bucket_permission_denial_is_distinct_from_rider_authentication()
  {
    var bucket = Substitute.For<StorageClient>();
    using var storage = TestStorage(bucket);
    bucket.UploadObjectAsync(Arg.Any<StorageObject>(), Arg.Any<Stream>(), cancellationToken: Arg.Any<CancellationToken>())
      .Returns(Task.FromException<StorageObject>(new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden)));
    var result = await storage.UploadAvatarAsync(Guid.NewGuid(), Png, default);
    Assert.Equal("AVATAR_STORAGE_DENIED", result.Error.Code);
  }

  [Fact]
  public async Task Stored_photo_has_a_persistent_url_and_only_its_owner_can_remove_it()
  {
    var bucket = Substitute.For<StorageClient>();
    using var storage = TestStorage(bucket);
    var user = Guid.NewGuid();
    var result = await storage.UploadAvatarAsync(user, Png, default);
    var uri = new Uri(result.Value);
    var path = Uri.UnescapeDataString(uri.AbsolutePath.Split("/o/")[1]);
    Assert.StartsWith($"users/{user:N}/avatars/", path);
    await bucket.Received().UploadObjectAsync(Arg.Is<StorageObject>(o =>
      o.Bucket == "demo.test" && o.Name == path && o.ContentType == "image/png" &&
      uri.Query == "?alt=media&token=" + o.Metadata["firebaseStorageDownloadTokens"]),
      Arg.Any<Stream>(), cancellationToken: Arg.Any<CancellationToken>());
    await storage.DeleteAvatarAsync(Guid.NewGuid(), result.Value, default);
    await storage.DeleteAvatarAsync(user, result.Value.Replace("demo.test", "other.test"), default);
    await bucket.DidNotReceiveWithAnyArgs().DeleteObjectAsync("", "");
    await storage.DeleteAvatarAsync(user, result.Value, default);
    await bucket.Received(1).DeleteObjectAsync("demo.test", path);
  }

  [Fact]
  public async Task Upload_replace_failure_and_clear_keep_the_profile_and_storage_in_sync()
  {
    var storage = new FakeStorage();
    await using var app = fixture.Factory.WithWebHostBuilder(builder =>
      builder.ConfigureTestServices(services => services.AddSingleton<IMediaStorage>(storage)));
    using var owner = app.CreateClient();
    owner.DefaultRequestHeaders.Add("X-Dev-Uid", $"avatar-{Guid.NewGuid():N}");
    var sync = await owner.PostAsJsonAsync("/api/v1/auth/sync", new { name = "Mai" });
    var id = (await sync.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    using var viewer = fixture.ClientFor($"viewer-{Guid.NewGuid():N}");
    (await viewer.PostAsJsonAsync("/api/v1/auth/sync", new { name = "Minh" })).EnsureSuccessStatusCode();

    async Task<string?> PublicPhoto()
    {
      var profile = await viewer.GetFromJsonAsync<JsonElement>($"/api/v1/users/{id}");
      return profile.TryGetProperty("avatarUrl", out var url) ? url.GetString() : null;
    }

    const string endpoint = "/api/v1/me/avatar";
    var first = await owner.PutAsJsonAsync(endpoint, new { png = Png });
    first.EnsureSuccessStatusCode();
    var url = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("avatarUrl").GetString();
    Assert.Equal(url, await PublicPhoto());
    Assert.Equal(Png, storage.Avatars[url!]);

    storage.AvatarFailure = UnconfiguredMediaStorage.NotConfigured;
    Assert.Equal(HttpStatusCode.ServiceUnavailable, (await owner.PutAsJsonAsync(endpoint, new { png = Png })).StatusCode);
    Assert.Equal(url, await PublicPhoto());
    storage.AvatarFailure = null;
    (await owner.PutAsJsonAsync(endpoint, new { png = Png })).EnsureSuccessStatusCode();
    Assert.NotEqual(url, await PublicPhoto());
    Assert.Equal(await PublicPhoto(), Assert.Single(storage.Avatars).Key);
    (await owner.PutAsJsonAsync("/api/v1/me", new { avatarUrl = "" })).EnsureSuccessStatusCode();
    Assert.Null(await PublicPhoto());
    Assert.Empty(storage.Avatars);
  }

  [Fact]
  public async Task Invalid_or_truncated_photo_is_rejected_before_storage()
  {
    using var client = fixture.ClientFor($"invalid-{Guid.NewGuid():N}");
    (await client.PostAsJsonAsync("/api/v1/auth/sync", new { name = "Mai" })).EnsureSuccessStatusCode();
    var wrongSize = (byte[])Png.Clone();
    wrongSize[19] = 1;
    foreach (var png in new[] { "fake"u8.ToArray(), Png[..^1], wrongSize })
    {
      var response = await client.PutAsJsonAsync("/api/v1/me/avatar", new { png });
      Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
      Assert.Equal("INVALID_AVATAR", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
  }
}
