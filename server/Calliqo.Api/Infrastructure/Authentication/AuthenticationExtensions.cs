using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Calliqo.Api.Modules.Identity.Application;

namespace Calliqo.Api.Infrastructure.Authentication;

public static class AuthenticationExtensions
{
    public const string Auth0Scheme = "Auth0";

    public static IServiceCollection AddCalliqoAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme =
                    CookieAuthenticationDefaults.AuthenticationScheme;

                options.DefaultChallengeScheme =
                    CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = "__Host-Calliqo.Session";
                options.Cookie.Path = "/";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;

                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = false;
                options.Events.OnValidatePrincipal =
                    ApplicationSessionValidation.ValidateAsync;

                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode =
                        StatusCodes.Status401Unauthorized;

                    return Task.CompletedTask;
                };

                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode =
                        StatusCodes.Status403Forbidden;

                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(Auth0Scheme, options =>
            {
                var domain = RequiredSetting(
                    configuration, "Auth0:Domain");

                options.Authority = $"https://{domain}/";
                options.ClientId = RequiredSetting(
                    configuration, "Auth0:ClientId");

                options.ClientSecret = RequiredSetting(
                    configuration, "Auth0:ClientSecret");

                options.SignInScheme =
                    CookieAuthenticationDefaults.AuthenticationScheme;

                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.RequireHttpsMetadata = true;

                options.CallbackPath = "/signin-oidc";
                options.SignedOutCallbackPath = "/signout-callback-oidc";

                options.SaveTokens = false;
                options.UseTokenLifetime = false;
                options.MapInboundClaims = false;
                options.ClaimActions.Remove("iss");

                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");

                options.TokenValidationParameters.NameClaimType = "name";
                options.Events.OnTicketReceived =
                    ApplicationUserSignIn.HandleAsync;
                options.Events.OnRedirectToIdentityProviderForSignOut = context =>
                {
                    context.ProtocolMessage.ClientId = context.Options.ClientId;

                    var sessionId = context.HttpContext.User.FindFirst("sid")?.Value;

                    if (!string.IsNullOrWhiteSpace(sessionId))
                    {
                        context.ProtocolMessage.SetParameter("logout_hint", sessionId);
                    }

                    return Task.CompletedTask;
                };
            });

        services.AddAuthorization();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "__Host-Calliqo.Antiforgery";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;

            options.FormFieldName = "__RequestVerificationToken";
            options.HeaderName = "X-CSRF-TOKEN";
        });

        services.AddSingleton<TimeProvider>(TimeProvider.System);

        services.AddSingleton<PostgresTicketStore>();

        services.AddSingleton<ITicketStore>(provider =>
            provider.GetRequiredService<PostgresTicketStore>());

        services.AddHostedService<AuthenticationSessionCleanupService>();

        services
            .AddOptions<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<ITicketStore>((options, store) =>
            {
                options.SessionStore = store;
            });
            
        services.AddScoped<ApplicationUserProvisioner>();
        services.AddScoped<UserSessionRevocation>();

        return services;
    }

    private static string RequiredSetting(
        IConfiguration configuration,
        string key)
    {
        var value = configuration[key];

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Required authentication setting '{key}' is missing.");
        }

        return value;
    }
}