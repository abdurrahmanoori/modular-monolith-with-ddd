// =============================================================================
// PHASE 3 — VALIDATION RULES for ProposeMeetingGroupCommand (Application Layer)
// =============================================================================
// This validator is automatically discovered and injected by Autofac into
// ValidationCommandHandlerDecorator<ProposeMeetingGroupCommand>.
//
// It runs BEFORE the command handler is called.
// If any rule fails, an InvalidCommandException is thrown and the handler
// is never reached — protecting the domain from invalid input.
//
// These are INPUT validation rules (not domain/business rules).
// Domain rules (e.g. "a proposal cannot be accepted twice") live in the domain
// entity itself via CheckRule() — not here.
// =============================================================================

using FluentValidation;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.ProposeMeetingGroup
{
    internal class ProposeMeetingGroupCommandValidator : AbstractValidator<ProposeMeetingGroupCommand>
    {
        public ProposeMeetingGroupCommandValidator()
        {
            // A meeting group must have a name — without it the group is meaningless.
            this.RuleFor(x => x.Name).NotEmpty().WithMessage("Meeting group name cannot be empty");

            // A city is required so members know where the group is based.
            this.RuleFor(x => x.LocationCity).NotEmpty().WithMessage("Meeting group city cannot be empty");

            // A country code is required for location completeness (e.g. "PL", "US").
            this.RuleFor(x => x.LocationCountryCode).NotEmpty().WithMessage("Meeting country code cannot be empty");
        }
    }
}
