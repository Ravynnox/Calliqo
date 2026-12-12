using System.Globalization;
using System.Security.Claims;
using Calliqo.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Calliqo.Api.Infrastructure.Authentication;

public static class ApplicationSessionValidation
{
    public static async Task ValidateAsync(
        CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;

        var userIdClaim = UniqueClaim(
            principal,
            CalliqoClaimTypes.UserId);

        var versionClaim = UniqueClaim(
            principal,
            CalliqoClaimTypes.SessionVersion);

        var issuer = UniqueClaim(principal, "iss")?.Value;
        var subject = UniqueClaim(principal, "sub")?.Value;

        if (principal?.Identity?.IsAuthenticated == true
            && userIdClaim?.Issuer == "Calliqo"
            && Guid.TryParse(userIdClaim.Value, out var userId)
            && userId != Guid.Empty
            && versionClaim?.Issuer == "Calliqo"
            && long.TryParse(
                versionClaim.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var sessionVersion)
            && sessionVersion >= 0
            && issuer is not null
            && subject is not null)
        {
            var database = context.HttpContext.RequestServices
                .GetRequiredService<CalliqoDbContext>();

            var isAllowed = await database.Users.AnyAsync(
                user => user.Id == userId
                    && user.Issuer == issuer
                    && user.Subject == subject
                    && !user.IsDisabled
                    && user.SessionVersion == sessionVersion,
                context.HttpContext.RequestAborted);

            if (isAllowed)
            {
                return;
            }
        }

        context.RejectPrincipal();

        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }

    private static Claim? UniqueClaim(
        ClaimsPrincipal? principal,
        string claimType)
    {
        var claims = principal?
            .FindAll(claimType)
            .Take(2)
            .ToArray();

        return claims is { Length: 1 }
            && !string.IsNullOrWhiteSpace(claims[0].Value)
                ? claims[0]
                : null;
    }
}