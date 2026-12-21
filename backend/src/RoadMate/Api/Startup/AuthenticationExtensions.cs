using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Api.Auth;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Api.Startup;

public static class AuthenticationExtensions
{
  /// <summary>Firebase ID token (hoặc DevAuth khi phát triển) + ngữ cảnh người dùng hiện tại (Firebase UID -> Id nội bộ).</summary>
  public static IServiceCollection AddAppAuthentication(this IServiceCollection services, IConfiguration configuration, bool isDevAuthEnabled)
  {
    if (isDevAuthEnabled)
    {
      services.AddAuthentication(DevAuthHandler.Scheme)
        .AddScheme<AuthenticationSchemeOptions, DevAuthHandler>(DevAuthHandler.Scheme, _ => { });
    }
    else
    {
      var projectId = configuration["Firebase:ProjectId"]?.Trim();
      if (string.IsNullOrWhiteSpace(projectId))
      {
        throw new InvalidOperationException("Thiếu Firebase:ProjectId");
      }
      services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(jwtBearerOptions =>
      {
        jwtBearerOptions.Authority = $"https://securetoken.google.com/{projectId}";
        jwtBearerOptions.MapInboundClaims = false;
        jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
          ValidateIssuer = true,
          ValidIssuer = $"https://securetoken.google.com/{projectId}",
          ValidateAudience = true,
          ValidAudience = projectId,
          ValidateLifetime = true
        };
        jwtBearerOptions.Events = new JwtBearerEvents
        {
          OnMessageReceived = messageReceivedContext =>
          {
            var accessToken = messageReceivedContext.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(accessToken) && messageReceivedContext.HttpContext.Request.Path.StartsWithSegments("/hubs"))
            {
              messageReceivedContext.Token = accessToken;
            }
            return Task.CompletedTask;
          }
        };
      });
    }
    services.AddAuthorizationBuilder()
      .AddPolicy(UserClaims.AdminPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(EnumWire.ToWire(UserRole.Admin)));
    services.AddHttpContextAccessor();
    services.AddScoped<ICurrentUser, HttpCurrentUser>();
    services.AddScoped<IClaimsTransformation, UserContextClaimsTransformation>();
    return services;
  }
}
