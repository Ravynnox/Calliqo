using Calliqo.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.Extensions.Hosting;

namespace Calliqo.IntegrationTests;

public sealed class CalliqoApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth0:Domain"] = "identity.example.test",
                    ["Auth0:ClientId"] = "test-client",
                    ["Auth0:ClientSecret"] = "test-only-not-a-real-secret",
                    ["Observability:Enabled"] = "false",
                    ["ConnectionStrings:Calliqo"] =
                        "Host=127.0.0.1;Port=1;Database=calliqo_tests;" +
                        "Username=test;Password=test;Timeout=1"
                });
        });

        builder.ConfigureTestServices(services =>
        {
            var cleanupRegistration = services.SingleOrDefault(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType ==
                    typeof(AuthenticationSessionCleanupService));

            if (cleanupRegistration is not null)
            {
                services.Remove(cleanupRegistration);
            }

            services.PostConfigure<OpenIdConnectOptions>(
                AuthenticationExtensions.Auth0Scheme,
                options =>
                {
                    options.ConfigurationManager =
                        new StaticConfigurationManager<OpenIdConnectConfiguration>(
                            new OpenIdConnectConfiguration
                            {
                                Issuer = "https://identity.example.test/",
                                AuthorizationEndpoint =
                                    "https://identity.example.test/authorize",
                                EndSessionEndpoint =
                                    "https://identity.example.test/oidc/logout"
                            }
                        );
                });
        });
    }
}