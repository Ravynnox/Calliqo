using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Calliqo.Api.Infrastructure.Authentication;

public static class LogoutEndpoints
{
    public static WebApplication MapCalliqoLogout(this WebApplication app)
    {
        app.MapGet("/auth/logout", (
            HttpContext context,
            IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            var tokens = antiforgery.GetAndStoreTokens(context);
            var requestToken = WebUtility.HtmlEncode(tokens.RequestToken);

            var html = $"""
                <!DOCTYPE html>
                <html lang="en">
                <head>
                    <meta charset="utf-8" />
                    <meta name="viewport"
                          content="width=device-width, initial-scale=1" />
                    <title>Sign out | Calliqo</title>
                </head>
                <body>
                    <main>
                        <h1>Sign out of Calliqo?</h1>
                        <form method="post" action="/auth/logout">
                            <input type="hidden"
                                   name="__RequestVerificationToken"
                                   value="{requestToken}" />
                            <button type="submit">Sign out</button>
                        </form>
                    </main>
                </body>
                </html>
                """;

            return Results.Content(html, "text/html; charset=utf-8");
        })
        .RequireAuthorization()
        .ExcludeFromDescription();

        app.MapPost("/auth/logout", async (
            HttpContext context,
            IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Invalid sign-out request.",
                    detail: "Refresh the sign-out page and try again.");
            }

            return Results.SignOut(
                new AuthenticationProperties
                {
                    RedirectUri = "/auth/logged-out"
                },
                authenticationSchemes:
                [
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    AuthenticationExtensions.Auth0Scheme
                ]);
        })
        .RequireAuthorization()
        .ExcludeFromDescription();

        app.MapGet("/auth/logged-out", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Text("You are signed out.");
        })
        .AllowAnonymous()
        .ExcludeFromDescription();

        return app;
    }
}