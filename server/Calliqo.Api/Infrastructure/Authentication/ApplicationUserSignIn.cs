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
            foreach (var claim in identity
                .FindAll(CalliqoClaimTypes.UserId)
                .ToArray())
            {
                identity.RemoveClaim(claim);
            }
        }

        var authenticatedIdentity = principal.Identities
            .First(identity => identity.IsAuthenticated);

        authenticatedIdentity.AddClaim(new Claim(
            CalliqoClaimTypes.UserId,
            user.Id.ToString("D"),
            ClaimValueTypes.String,
            "Calliqo"));
    }
}