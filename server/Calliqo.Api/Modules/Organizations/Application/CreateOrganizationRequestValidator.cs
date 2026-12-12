using Calliqo.Api.Modules.Organizations.Contracts;
using FluentValidation;

namespace Calliqo.Api.Modules.Organizations.Application;

public sealed class CreateOrganizationRequestValidator
    : AbstractValidator<CreateOrganizationRequest>
{
    public CreateOrganizationRequestValidator()
    {
        RuleFor(request => request.OrganizationName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Enter an organization name.")
            .MaximumLength(120)
            .OverridePropertyName("organizationName");

        RuleFor(request => request.TeamName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Enter a team name.")
            .MaximumLength(120)
            .OverridePropertyName("teamName");
    }
}