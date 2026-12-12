using System.Globalization;
using System.Security.Claims;
using Calliqo.Api.Modules.Identity.Application;
using Microsoft.AspNetCore.Authentication;

namespace Calliqo.Api.Infrastructure.Authentication;

public static class ApplicationUserSignIn
{
    public static async Task HandleAsync(TicketReceivedContext context)
    {
        var principal = context.Principal
            ?? throw new InvalidOperationException(
                "Validated sign-in did not provide a principal.");

        var provisioner = context.HttpContext.RequestServices
            .GetRequiredService<ApplicationUserProvisioner>();

        var user = await provisioner.GetOrCreateAsync(
            principal,
            context.HttpContext.RequestAborted);

        if (user.IsDisabled)
        {
            context.HandleResponse();

            await Results.Problem(
                title: "Account unavailable.",
                statusCode: StatusCodes.Status403Forbidden)
                .ExecuteAsync(context.HttpContext);

            return;
        }

        foreach (var identity in principal.Identities)
        {
            var applicationClaims = identity.Claims
                .Where(claim =>
                    claim.Type == CalliqoClaimTypes.UserId
                    || claim.Type == CalliqoClaimTypes.SessionVersion)
                .ToArray();

            foreach (var claim in applicationClaims)
            {
                identity.RemoveClaim(claim);
            }
        }

        var authenticatedIdentity = principal.Identities
            .First(identity => identity.IsAuthenticated);

        authenticatedIdentity.AddClaims(
        [
            new Claim(
                CalliqoClaimTypes.UserId,
                user.Id.ToString("D"),
                ClaimValueTypes.String,
                "Calliqo"),

            new Claim(
                CalliqoClaimTypes.SessionVersion,
                user.SessionVersion.ToString(CultureInfo.InvariantCulture),
                ClaimValueTypes.String,
                "Calliqo")
        ]);
    }
}