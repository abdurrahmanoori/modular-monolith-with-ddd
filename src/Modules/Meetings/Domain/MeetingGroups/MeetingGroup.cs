// =============================================================================
// PHASE 10 — DOMAIN AGGREGATE ROOT: MEETING GROUP (Domain Layer)
// =============================================================================
// MeetingGroup is the central aggregate of the Meetings module.
// It represents a community group that organizes meetings.
//
// CREATION FLOW:
//   A MeetingGroup is NEVER created directly from the API.
//   It can only be created via CreateBasedOnProposal() — which is called by
//   MeetingGroupProposal.CreateMeetingGroup() — which is called by
//   CreateNewMeetingGroupCommandHandler — which runs after the proposal is accepted.
//
// KEY DESIGN DECISIONS:
//   - Constructor is private — enforces creation only through the factory method.
//   - All fields are private — the aggregate owns and protects its state.
//   - Business rules are enforced via CheckRule() before any state change.
//   - Domain events are raised to signal meaningful state changes.
//   - The aggregate has NO knowledge of EF Core, HTTP, or infrastructure.
//
// EF CORE MAPPING:
//   Private fields (_name, _description, etc.) are mapped directly to DB columns
//   in MeetingGroupsEntityTypeConfiguration using shadow properties.
//   EF Core uses the private parameterless constructor to reconstruct the entity.
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Domain;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups.Events;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups.Rules;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Meetings;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members;
using CompanyName.MyMeetings.Modules.Meetings.Domain.SharedKernel;

namespace CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups
{
    public class MeetingGroup : Entity, IAggregateRoot
    {
        // Typed Id — prevents accidentally passing a MeetingId or MemberId where a MeetingGroupId is expected.
        public MeetingGroupId Id { get; private set; }

        // All state is private — only this aggregate can modify it.
        private string _name;
        private string _description;
        private MeetingGroupLocation _location;
        private MemberId _creatorId;

        // The list of members who belong to this group.
        // Owned entity collection — mapped to meetings.MeetingGroupMembers table.
        private List<MeetingGroupMember> _members;

        private DateTime _createDate;

        // Set when the group's subscription payment is made.
        // Required before any meetings can be organized (enforced by MeetingCanBeOrganizedOnlyByPayedGroupRule).
        private DateTime? _paymentDateTo;

        // -------------------------------------------------------------------------
        // PHASE 10 — Called by MeetingGroupProposal.CreateMeetingGroup()
        // This is the ONLY public entry point to create a MeetingGroup.
        // It is internal — only code within the Domain assembly can call it.
        // The proposal "gives birth" to the group using its own stored data.
        // -------------------------------------------------------------------------
        internal static MeetingGroup CreateBasedOnProposal(
            MeetingGroupProposalId meetingGroupProposalId,
            string name,
            string description,
            MeetingGroupLocation location,
            MemberId creatorId)
        {
            return new MeetingGroup(meetingGroupProposalId, name, description, location, creatorId);
        }

        // Required by EF Core to reconstruct the entity from the database.
        // Never call this directly in application code.
        private MeetingGroup()
        {
            // Only for EF.
        }

        // -------------------------------------------------------------------------
        // Private constructor — the only way to create a valid MeetingGroup.
        // Sets all required fields, raises the creation domain event, and
        // automatically adds the creator as the first Organizer member.
        // -------------------------------------------------------------------------
        private MeetingGroup(MeetingGroupProposalId meetingGroupProposalId, string name, string description, MeetingGroupLocation location, MemberId creatorId)
        {
            // The MeetingGroup reuses the proposal's Guid as its own Id.
            // This creates a natural link between the proposal and the group.
            this.Id = new MeetingGroupId(meetingGroupProposalId.Value);
            this._name = name;
            this._description = description;
            this._creatorId = creatorId;
            this._location = location;
            this._createDate = SystemClock.Now;

            // Raise domain event to signal the group was created.
            // Handlers can react to this (e.g. send a welcome email).
            this.AddDomainEvent(new MeetingGroupCreatedDomainEvent(this.Id, creatorId));

            // The creator is automatically added as the first member with Organizer role.
            this._members = [MeetingGroupMember.CreateNew(this.Id, this._creatorId, MeetingGroupMemberRole.Organizer)];
        }

        // -------------------------------------------------------------------------
        // Allows editing the group's name, description, and location.
        // Raises a domain event so other parts of the system can react (e.g. update search index).
        // -------------------------------------------------------------------------
        public void EditGeneralAttributes(string name, string description, MeetingGroupLocation location)
        {
            this._name = name;
            this._description = description;
            this._location = location;

            this.AddDomainEvent(new MeetingGroupGeneralAttributesEditedDomainEvent(this._name, this._description, this._location));
        }

        // -------------------------------------------------------------------------
        // Adds a new member to the group.
        // Business rule: the same member cannot join twice (checked via CheckRule).
        // -------------------------------------------------------------------------
        public void JoinToGroupMember(MemberId memberId)
        {
            this.CheckRule(new MeetingGroupMemberCannotBeAddedTwiceRule(_members, memberId));

            this._members.Add(MeetingGroupMember.CreateNew(this.Id, memberId, MeetingGroupMemberRole.Member));
        }

        // -------------------------------------------------------------------------
        // Removes a member from the group by marking them as inactive.
        // Business rule: only actual (active) members can leave.
        // -------------------------------------------------------------------------
        public void LeaveGroup(MemberId memberId)
        {
            this.CheckRule(new NotActualGroupMemberCannotLeaveGroupRule(_members, memberId));

            var member = this._members.Single(x => x.IsMember(memberId));

            member.Leave();
        }

        // -------------------------------------------------------------------------
        // Sets the payment expiration date for the group's subscription.
        // Without a valid payment date, no meetings can be organized.
        // Called by SetMeetingGroupExpirationDateCommandHandler after payment is confirmed.
        // -------------------------------------------------------------------------
        public void SetExpirationDate(DateTime dateTo)
        {
            _paymentDateTo = dateTo;

            this.AddDomainEvent(new MeetingGroupPaymentInfoUpdatedDomainEvent(this.Id, _paymentDateTo.Value));
        }

        // -------------------------------------------------------------------------
        // Creates a new Meeting within this group.
        // Two business rules are enforced:
        //   1. The group must have a valid payment (MeetingCanBeOrganizedOnlyByPayedGroupRule)
        //   2. All specified hosts must be members of this group (MeetingHostMustBeAMeetingGroupMemberRule)
        // -------------------------------------------------------------------------
        public Meeting CreateMeeting(
            string title,
            MeetingTerm term,
            string description,
            MeetingLocation location,
            int? attendeesLimit,
            int guestsLimit,
            Term rsvpTerm,
            MoneyValue eventFee,
            List<MemberId> hostsMembersIds,
            MemberId creatorId)
        {
            this.CheckRule(new MeetingCanBeOrganizedOnlyByPayedGroupRule(_paymentDateTo));

            this.CheckRule(new MeetingHostMustBeAMeetingGroupMemberRule(creatorId, hostsMembersIds, _members));

            return Meeting.CreateNew(
                this.Id,
                title,
                term,
                description,
                location,
                MeetingLimits.Create(attendeesLimit, guestsLimit),
                rsvpTerm,
                eventFee,
                hostsMembersIds,
                creatorId);
        }

        // Used by Meeting domain logic to verify attendee membership before adding them.
        internal bool IsMemberOfGroup(MemberId attendeeId)
        {
            return _members.Any(x => x.IsMember(attendeeId));
        }

        // Used by Meeting domain logic to verify organizer permissions.
        internal bool IsOrganizer(MemberId memberId)
        {
            return _members.Any(x => x.IsOrganizer(memberId));
        }
    }
}
