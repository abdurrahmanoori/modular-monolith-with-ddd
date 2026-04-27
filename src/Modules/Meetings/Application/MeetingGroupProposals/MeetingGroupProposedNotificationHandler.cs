// =============================================================================
// PHASE 6 — DOMAIN EVENT NOTIFICATION HANDLER (Application Layer)
// =============================================================================
// This handler is triggered by DomainEventsDispatcher when it publishes
// MeetingGroupProposedNotification via MediatR (inside UnitOfWork.CommitAsync).
//
// PURPOSE:
//   Translate the internal domain event into an IntegrationEvent and publish it
//   to the In-Memory Event Bus so OTHER modules can react to it.
//
// WHY an IntegrationEvent?
//   Domain events are internal to the Meetings module — other modules cannot
//   reference them directly (that would break module boundaries).
//   IntegrationEvents are the public contract between modules.
//
// WHAT HAPPENS NEXT:
//   The Administration module has a handler for MeetingGroupProposedIntegrationEvent.
//   When it receives this event, an admin can review and accept the proposal.
//   Once accepted, the Administration module publishes MeetingGroupProposalAcceptedIntegrationEvent
//   which comes back to the Meetings module and triggers the next phase.
//
// FLOW POSITION:
//   UnitOfWork.CommitAsync()
//     → DomainEventsDispatcher.DispatchEventsAsync()
//       → mediator.Publish(MeetingGroupProposedDomainEvent)
//         → HERE: publishes MeetingGroupProposedIntegrationEvent to Event Bus
//     → DbContext.SaveChangesAsync()
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Infrastructure.EventBus;
using CompanyName.MyMeetings.Modules.Meetings.IntegrationEvents;
using MediatR;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals
{
    public class MeetingGroupProposedNotificationHandler : INotificationHandler<MeetingGroupProposedNotification>
    {
        // The In-Memory Event Bus — publishes events to all subscribed modules in-process.
        private readonly IEventsBus _eventsBus;

        public MeetingGroupProposedNotificationHandler(IEventsBus eventsBus)
        {
            _eventsBus = eventsBus;
        }

        public async Task Handle(MeetingGroupProposedNotification notification, CancellationToken cancellationToken)
        {
            // Publish the IntegrationEvent to the Event Bus.
            // The Administration module is subscribed to MeetingGroupProposedIntegrationEvent
            // and will create a proposal record in its own database for admin review.
            await _eventsBus.Publish(new MeetingGroupProposedIntegrationEvent(
                notification.Id,
                notification.DomainEvent.OccurredOn,
                notification.DomainEvent.MeetingGroupProposalId.Value,
                notification.DomainEvent.Name,
                notification.DomainEvent.Description,
                notification.DomainEvent.LocationCity,
                notification.DomainEvent.LocationCountryCode,
                notification.DomainEvent.ProposalUserId.Value,
                notification.DomainEvent.ProposalDate));
        }
    }
}
