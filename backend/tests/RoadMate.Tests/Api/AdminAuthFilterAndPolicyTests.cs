using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NSubstitute;
using RoadMate.Api.Auth;
using RoadMate.Api.Controllers.Admin;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Users;
using RoadMate.Infrastructure.Caching;

namespace RoadMate.Tests.Api;

public sealed class AdminAuthFilterAndPolicyTests
{
  [Fact]
  public void Every_admin_controller_requires_AdminOnly_policy()
  {
    var adminControllers = typeof(AdminControllerBase).Assembly.GetTypes()
      .Where(t => t.IsClass && !t.IsAbstract && t.Namespace == typeof(AdminControllerBase).Namespace && typeof(ControllerBase).IsAssignableFrom(t))
      .ToList();

    Assert.NotEmpty(adminControllers);
    foreach (var controller in adminControllers)
    {
      var authorizeAttrs = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
      Assert.Contains(authorizeAttrs, attr => attr.Policy == UserClaims.AdminPolicy);
    }
  }

  [Fact]
  public async Task SyncedUserFilter_blocks_banned_users_even_on_AllowUnsyncedUser_endpoints()
  {
    var filter = new SyncedUserFilter();
    var httpContext = new DefaultHttpContext
    {
      User = new ClaimsPrincipal(new ClaimsIdentity(
        [
          new Claim(UserClaims.FirebaseUid, "uid-banned"),
          new Claim(UserClaims.InternalId, Guid.NewGuid().ToString()),
          new Claim(UserClaims.IsBanned, "true")
        ],
        "TestAuth"))
    };

    var actionDescriptor = new ActionDescriptor
    {
      EndpointMetadata = [new AllowUnsyncedUserAttribute()]
    };
    var executingContext = new ActionExecutingContext(
      new ActionContext(httpContext, new RouteData(), actionDescriptor),
      [],
      new Dictionary<string, object?>(),
      controller: new object());

    var nextCalled = false;
    await filter.OnActionExecutionAsync(executingContext, () =>
    {
      nextCalled = true;
      return Task.FromResult(new ActionExecutedContext(executingContext, [], new object()));
    });

    Assert.False(nextCalled);
    var result = Assert.IsType<ObjectResult>(executingContext.Result);
    Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
    var problem = Assert.IsType<ProblemDetails>(result.Value);
    Assert.Equal("USER_BANNED", problem.Extensions["code"]);
  }

  [Fact]
  public async Task UserContextClaimsTransformation_reflects_updated_role_and_ban_after_cache_invalidation()
  {
    using var memoryCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 });
    var cache = new MemoryAppCache(memoryCache);
    var userId = Guid.NewGuid();
    var repo = Substitute.For<IUserRepository>();
    repo.GetAuthContextByFirebaseUidAsync("uid-1", Arg.Any<CancellationToken>())
      .Returns(
        new UserAuthContext(userId, UserRole.User, false, null),
        new UserAuthContext(userId, UserRole.Admin, true, "Suspended"));

    var transform = new UserContextClaimsTransformation(repo, cache, Options.Create(new CacheOptions { UserContextTtlMinutes = 10 }));

    static ClaimsPrincipal NewPrincipal() => new(new ClaimsIdentity([new Claim(UserClaims.FirebaseUid, "uid-1")], "TestAuth"));

    var p1 = await transform.TransformAsync(NewPrincipal());
    Assert.Equal("user", p1.FindFirstValue(UserClaims.Role));
    Assert.Equal("false", p1.FindFirstValue(UserClaims.IsBanned));

    // Invalidate cache as AdminUserService does
    await cache.RemoveAsync(UserContextCacheKeys.AuthContext("uid-1"));

    var p2 = await transform.TransformAsync(NewPrincipal());
    Assert.Equal("admin", p2.FindFirstValue(UserClaims.Role));
    Assert.True(p2.IsInRole("admin"));
    Assert.Equal("true", p2.FindFirstValue(UserClaims.IsBanned));
  }
}
