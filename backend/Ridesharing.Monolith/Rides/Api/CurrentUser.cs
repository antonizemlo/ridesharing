using System.Security.Claims;

namespace Ridesharing.Monolith.Rides.Api;

internal static class CurrentUser
{
    // The user id comes from the access token (sub -> NameIdentifier), never from the request.
    public static bool TryGetId(ClaimsPrincipal user, out Guid userId)
    {
        return Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
