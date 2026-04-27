// =============================================================================
// PHASE 3 — DECORATOR PIPELINE: STEP 1 — VALIDATION (Infrastructure Layer)
// =============================================================================
// This is the FIRST decorator that wraps every command handler in the pipeline.
// It runs BEFORE the command reaches the real handler.
//
// HOW IT WORKS:
//   Autofac registers this as a decorator around every ICommandHandler<T>.
//   When MediatR sends a command, it resolves this decorator first.
//
// WHAT IT DOES:
//   1. Collects all IValidator<T> instances registered for this command type
//      (e.g. ProposeMeetingGroupCommandValidator for ProposeMeetingGroupCommand)
//   2. Runs every validator against the command
//   3. If ANY validation rule fails → throws InvalidCommandException immediately
//      (the real handler is NEVER called)
//   4. If all rules pass → calls the next decorator in the chain
//
// For ProposeMeetingGroupCommand, the validator checks:
//   - Name is not empty
//   - LocationCity is not empty
//   - LocationCountryCode is not empty
//
// PIPELINE ORDER:
//   ValidationDecorator ← YOU ARE HERE
//     → LoggingDecorator
//       → UnitOfWorkDecorator
//         → ProposeMeetingGroupCommandHandler
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Application;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using FluentValidation;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing
{
    internal class ValidationCommandHandlerDecorator<T> : ICommandHandler<T>
        where T : ICommand
    {
        // All FluentValidation validators registered for command type T.
        // Injected by Autofac — there can be zero, one, or many validators per command.
        private readonly IList<IValidator<T>> _validators;

        // The next handler in the decorator chain (could be LoggingDecorator or the real handler).
        private readonly ICommandHandler<T> _decorated;

        public ValidationCommandHandlerDecorator(
            IList<IValidator<T>> validators,
            ICommandHandler<T> decorated)
        {
            this._validators = validators;
            _decorated = decorated;
        }

        public async Task Handle(T command, CancellationToken cancellationToken)
        {
            // Run all validators and collect every error from every validator.
            var errors = _validators
                .Select(v => v.Validate(command))
                .SelectMany(result => result.Errors)
                .Where(error => error != null)
                .ToList();

            // If there are any validation errors, throw immediately.
            // The real handler and all subsequent decorators are NOT called.
            // The exception bubbles up to the controller which returns a 400 Bad Request.
            if (errors.Any())
            {
                throw new InvalidCommandException(errors.Select(x => x.ErrorMessage).ToList());
            }

            // All validations passed — pass the command to the next decorator.
            await _decorated.Handle(command, cancellationToken);
        }
    }
}
