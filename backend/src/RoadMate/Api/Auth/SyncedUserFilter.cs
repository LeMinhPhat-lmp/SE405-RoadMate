using Microsoft.AspNetCore.Mvc.Filters;
using RoadMate.Domain.Common;
using RoadMate.Api.Http;
using Microsoft.AspNetCore.Authorization;

namespace RoadMate.Api.Auth;

public class SyncedUserFilter : IAsyncActionFilter
{
  public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
  {
    var userPrincipal = context.HttpContext.User;
    var shouldSkipSyncCheck = context.ActionDescriptor.EndpointMetadata.Any(metadata => metadata is AllowUnsyncedUserAttribute or IAllowAnonymous);
    if (shouldSkipSyncCheck || userPrincipal.Identity?.IsAuthenticated != true || userPrincipal.HasClaim(claim => claim.Type == UserClaims.InternalId)) return next();
    context.Result = Errors.UserNotSynced.ToProblem(context.HttpContext);
    return Task.CompletedTask;
  }
}
