using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadMate.Api.Auth;

namespace RoadMate.Api.Controllers.Admin;

[Authorize(Policy = UserClaims.AdminPolicy)]
[Route("api/v1/admin")]
public abstract class AdminControllerBase : ApiControllerBase;
