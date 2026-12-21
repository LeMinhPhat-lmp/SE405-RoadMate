using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Common;
using RoadMate.Api.Http;
using Microsoft.AspNetCore.Authorization;

namespace RoadMate.Api.Auth;

public class SyncedUserFilter : IAsyncActionFilter, IOrderedFilter
{
  /// <summary>Run before ModelStateInvalidFilter (-2000) so unsynced/banned users receive the auth error first.</summary>
  public int Order => -3000;

  public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
  {
    var userPrincipal = context.HttpContext.User;
    var isAnonymous = context.ActionDescriptor.EndpointMetadata.Any(metadata => metadata is IAllowAnonymous);
    if (isAnonymous || userPrincipal.Identity?.IsAuthenticated != true) return next();

    if (string.Equals(userPrincipal.FindFirstValue(UserClaims.IsBanned), "true", StringComparison.OrdinalIgnoreCase))
    {
      context.Result = AdminErrors.UserBanned.ToProblem(context.HttpContext);
      return Task.CompletedTask;
    }

    var shouldSkipSyncCheck = context.ActionDescriptor.EndpointMetadata.Any(metadata => metadata is AllowUnsyncedUserAttribute);
    if (shouldSkipSyncCheck || userPrincipal.HasClaim(claim => claim.Type == UserClaims.InternalId)) return next();
    context.Result = Errors.UserNotSynced.ToProblem(context.HttpContext);
    return Task.CompletedTask;
  }
}
