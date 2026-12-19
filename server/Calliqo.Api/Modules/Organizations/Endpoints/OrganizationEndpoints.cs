using System.Diagnostics;
using System.Text.Json;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Modules.Organizations.Application;
using Calliqo.Api.Modules.Organizations.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;

namespace Calliqo.Api.Modules.Organizations.Endpoints;

public static class OrganizationEndpoints
{
    public static RouteGroupBuilder MapOrganizationEndpoints(
        this RouteGroupBuilder api)
    {
        api.MapGet("/auth/csrf", (
            HttpContext context,
            IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            var tokens = antiforgery.GetAndStoreTokens(context);

            return Results.Ok(new
            {
                requestToken = tokens.RequestToken
            });
        })
        .RequireAuthorization()
        .WithName("GetCsrfTokenV1");

        api.MapPost("/organizations", CreateOrganizationAsync)
            .RequireAuthorization()
            .WithName("CreateOrganizationV1")
            .Accepts<CreateOrganizationRequest>("application/json")
            .Produces<OrganizationCreatedResponse>(
                StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        api.MapGet("/teams", async (
            HttpContext context,
            OrganizationOnboarding onboarding,
            CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            var teams = await onboarding.ListTeamsAsync(
                CurrentUserId(context),
                cancellationToken);

            return Results.Ok(teams);
        })
        .RequireAuthorization()
        .WithName("ListMyTeamsV1")
        .Produces<TeamSummary[]>();

        api.MapGet("/teams/{teamId:guid}", async (
            Guid teamId,
            HttpContext context,
            OrganizationOnboarding onboarding,
            CancellationToken cancellationToken) =>
        {
            context.Response.Headers.CacheControl = "no-store";

            var team = await onboarding.GetTeamAsync(
                CurrentUserId(context),
                teamId,
                cancellationToken);

            return team is null
                ? Results.NotFound()
                : Results.Ok(team);
        })
        .RequireAuthorization()
        .WithName("GetMyTeamV1")
        .Produces<TeamSummary>()
        .ProducesProblem(StatusCodes.Status404NotFound);

        api.MapPut("/teams/{teamId:guid}/name", RenameTeamAsync)
        .RequireAuthorization()
        .WithName("RenameTeamV1")
        .Accepts<RenameTeamRequest>("application/json")
        .Produces<TeamSummary>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        api.MapDelete("/teams/{teamId:guid}", DeleteTeamAsync)
        .RequireAuthorization()
        .WithName("DeleteTeamV1")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }

    private static async Task<IResult> CreateOrganizationAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        IValidator<CreateOrganizationRequest> validator,
        OrganizationOnboarding onboarding,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";

        var emailVerified = bool.TryParse(
            context.User.FindFirst("email_verified")?.Value,
            out var verified) && verified;

        if (!emailVerified)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Email verification required.",
                detail: "Verify your email before creating an organization.");
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid request.",
                detail: "Refresh the page and try again.");
        }

        if (!context.Request.HasJsonContentType())
        {
            return Results.Problem(
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                title: "JSON content is required.");
        }

        CreateOrganizationRequest? request;

        try
        {
            request = await context.Request
                .ReadFromJsonAsync<CreateOrganizationRequest>(
                    cancellationToken);
        }
        catch (JsonException exception)
        {
            var field = exception.Path switch
            {
                "$.organizationName" => "organizationName",
                "$.teamName" => "teamName",
                _ => "body"
            };

            return Invalid(context, new Dictionary<string, string[]>
            {
                [field] = ["Provide a valid JSON value."]
            });
        }

        if (request is null)
        {
            return Invalid(context, new Dictionary<string, string[]>
            {
                ["body"] = ["Provide an organization and team."]
            });
        }

        var validation = await validator.ValidateAsync(
            request,
            cancellationToken);

        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .Select(error => error.ErrorMessage)
                        .Distinct()
                        .ToArray());

            return Invalid(context, errors);
        }

        var created = await onboarding.CreateAsync(
            CurrentUserId(context),
            request.OrganizationName!,
            request.TeamName!,
            cancellationToken);

        return Results.Created(
            $"/api/v1/teams/{created.Team.Id:D}",
            created);
    }

    private static async Task<IResult> RenameTeamAsync(
    Guid teamId,
    HttpContext context,
    IAntiforgery antiforgery,
    IValidator<RenameTeamRequest> validator,
    TeamSettings settings,
    CancellationToken cancellationToken)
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
                title: "Invalid request.",
                detail: "Refresh the page and try again.");
        }

        if (!context.Request.HasJsonContentType())
        {
            return Results.Problem(
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                title: "JSON content is required.");
        }

        RenameTeamRequest? request;

        try
        {
            request = await context.Request
                .ReadFromJsonAsync<RenameTeamRequest>(
                    cancellationToken);
        }
        catch (JsonException exception)
        {
            var field = exception.Path == "$.name"
                ? "name"
                : "body";

            return Invalid(context, new Dictionary<string, string[]>
            {
                [field] = ["Provide a valid JSON value."]
            });
        }

        if (request is null)
        {
            return Invalid(context, new Dictionary<string, string[]>
            {
                ["body"] = ["Provide a team name."]
            });
        }

        var validation = await validator.ValidateAsync(
            request,
            cancellationToken);

        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .Select(error => error.ErrorMessage)
                        .Distinct()
                        .ToArray());

            return Invalid(context, errors);
        }

        var result = await settings.RenameAsync(
            CurrentUserId(context),
            teamId,
            request.Name!,
            cancellationToken);

        return result.Status switch
        {
            RenameTeamStatus.Renamed =>
                Results.Ok(result.Team!),

            RenameTeamStatus.Forbidden =>
                Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Team owner permission required."),

            RenameTeamStatus.NotFound =>
                Results.NotFound(),

            _ => throw new InvalidOperationException(
                "Unexpected team rename result.")
        };
    }

    private static async Task<IResult> DeleteTeamAsync(
        Guid teamId,
        HttpContext context,
        IAntiforgery antiforgery,
        TeamSettings settings,
        CancellationToken cancellationToken)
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
                title: "Invalid request.",
                detail: "Refresh the page and try again.");
        }

        var result = await settings.DeleteAsync(
            CurrentUserId(context),
            teamId,
            cancellationToken);

        return result switch
        {
            DeleteTeamStatus.Deleted =>
                Results.NoContent(),

            DeleteTeamStatus.NotFound =>
                Results.NotFound(),

            DeleteTeamStatus.Forbidden =>
                Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Team owner permission required."),

            DeleteTeamStatus.Conflict =>
                Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Team could not be deleted.",
                    detail:
                        "The team changed or still has related records. " +
                        "Refresh the page before trying again."),

            _ => throw new InvalidOperationException(
                "Unexpected team deletion result.")
        };
    }

    private static Guid CurrentUserId(HttpContext context) =>
        Guid.Parse(
            context.User.FindFirst(CalliqoClaimTypes.UserId)!.Value);

    private static IResult Invalid(
        HttpContext context,
        Dictionary<string, string[]> errors) =>
        Results.ValidationProblem(
            errors,
            extensions: new Dictionary<string, object?>
            {
                ["traceId"] = Activity.Current?.TraceId.ToString()
                    ?? context.TraceIdentifier
            });
}