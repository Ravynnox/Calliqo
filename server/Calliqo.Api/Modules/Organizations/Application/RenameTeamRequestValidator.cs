using Calliqo.Api.Modules.Organizations.Contracts;
using FluentValidation;

namespace Calliqo.Api.Modules.Organizations.Application;

public sealed class RenameTeamRequestValidator
    : AbstractValidator<RenameTeamRequest>
{
    public RenameTeamRequestValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Enter a team name.")
            .MaximumLength(120)
            .OverridePropertyName("name");
    }
}