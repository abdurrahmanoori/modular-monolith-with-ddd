// =============================================================================
// PHASE 5 — DOMAIN AGGREGATE ROOT (Domain Layer)
// =============================================================================
// MeetingGroupProposal is a DDD Aggregate Root.
// It represents the business concept of "a member requesting to create a group".
//
// KEY DESIGN DECISIONS:
//   - All fields are private — the domain protects its own state.
//   - The constructor is private — you MUST use the ProposeNew() factory method.
//     This ensures the aggregate is always created in a valid state.
//   - Business rules are enforced inside the aggregate via CheckRule().
//   - Domain events are raised inside the aggregate to signal what happened.
//     These events are collected and dispatched AFTER the transaction commits.
//
// LIFECYCLE:
//   1. ProposeNew()  → status = InVerification, raises MeetingGroupProposedDomainEvent
//   2. Accept()      → status = Accepted, raises MeetingGroupProposalAcceptedDomainEvent
//   3. CreateMeetingGroup() → delegates to MeetingGroup.CreateBasedOnProposal()
//
// The domain has NO knowledge of EF Core, HTTP, or any infrastructure.
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Domain;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals.Events;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals.Rules;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members;
using CompanyName.MyMeetings.Modules.Meetings.Domain.SharedKernel;

namespace CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals
{
    public class MeetingGroupProposal : Entity, IAggregateRoot
    {
        // The unique identity of this proposal.
        // Typed Id (MeetingGroupProposalId) prevents mixing up Guids from different aggregates.
        public MeetingGroupProposalId Id { get; private set; }

        // All state is private — only the aggregate itself can change it.
        private string _name;
        private string _description;
        private MeetingGroupLocation _location;
        private DateTime _proposalDate;
        private MemberId _proposalUserId;

        // Tracks the lifecycle: InVerification → Accepted.
        // Used by business rules to prevent double-acceptance.
        private MeetingGroupProposalStatus _status;

        // -------------------------------------------------------------------------
        // PHASE 10 — Called by CreateNewMeetingGroupCommandHandler
        // Once the proposal is accepted, this method creates the actual MeetingGroup.
        // It delegates to MeetingGroup's internal factory — the proposal "gives birth"
        // to the group using its own stored data.
        // -------------------------------------------------------------------------
        public MeetingGroup CreateMeetingGroup()
        {
            return MeetingGroup.CreateBasedOnProposal(this.Id, _name, _description, _location, _proposalUserId);
        }

        // Required by EF Core to reconstruct the entity from the database.
        // Never call this directly in application code.
        private MeetingGroupProposal()
        {
            // Only for EF.
        }

        // -------------------------------------------------------------------------
        // Private constructor — enforces that ProposeNew() is the only way to create
        // a valid proposal. This guarantees all required fields are always set and
        // the domain event is always raised on creation.
        // -------------------------------------------------------------------------
        private MeetingGroupProposal(
            string name,
            string description,
            MeetingGroupLocation location,
            MemberId proposalUserId)
        {
            Id = new MeetingGroupProposalId(Guid.NewGuid());
            _name = name;
            _description = description;
            _location = location;
            _proposalUserId = proposalUserId;
            _proposalDate = SystemClock.Now;

            // New proposals start in InVerification — an admin must accept them.
            _status = MeetingGroupProposalStatus.InVerification;

            // Raise a domain event to signal that a proposal was submitted.
            // This event will be picked up by MeetingGroupProposedNotificationHandler
            // which publishes it as an IntegrationEvent to the Event Bus so the
            // Administration module can see it and act on it.
            this.AddDomainEvent(new MeetingGroupProposedDomainEvent(
                this.Id, _name, _description, proposalUserId,
                _proposalDate, _location.City, _location.CountryCode));
        }

        // -------------------------------------------------------------------------
        // PHASE 5 — Public factory method called by ProposeMeetingGroupCommandHandler.
        // This is the ONLY valid way to create a MeetingGroupProposal.
        // -------------------------------------------------------------------------
        public static MeetingGroupProposal ProposeNew(
            string name,
            string description,
            MeetingGroupLocation location,
            MemberId proposalMemberId)
        {
            return new MeetingGroupProposal(name, description, location, proposalMemberId);
        }

        // -------------------------------------------------------------------------
        // PHASE 9 — Called by AcceptMeetingGroupProposalCommandHandler.
        // An administrator accepts the proposal, changing its status to Accepted
        // and raising MeetingGroupProposalAcceptedDomainEvent.
        //
        // That domain event triggers MeetingGroupProposalAcceptedNotificationHandler
        // which schedules CreateNewMeetingGroupCommand — the final step that
        // actually creates the MeetingGroup entity.
        // -------------------------------------------------------------------------
        public void Accept()
        {
            // Business rule: a proposal cannot be accepted more than once.
            // If _status is already Accepted, CheckRule throws BusinessRuleValidationException.
            this.CheckRule(new MeetingGroupProposalCannotBeAcceptedMoreThanOnceRule(_status));

            _status = MeetingGroupProposalStatus.Accepted;

            // Raise the domain event — this is what triggers the chain that
            // eventually creates the MeetingGroup.
            this.AddDomainEvent(new MeetingGroupProposalAcceptedDomainEvent(this.Id));
        }
    }
}
