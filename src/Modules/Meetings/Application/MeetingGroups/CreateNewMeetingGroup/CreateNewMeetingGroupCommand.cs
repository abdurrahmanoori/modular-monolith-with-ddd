// =============================================================================
// PHASE 10 — INTERNAL COMMAND OBJECT (Application Layer)
// =============================================================================
// CreateNewMeetingGroupCommand is an InternalCommandBase — meaning it is
// NEVER sent directly from the API. It is always scheduled via CommandsScheduler
// and executed asynchronously by the Quartz background worker.
//
// It carries the MeetingGroupProposalId so the handler can load the accepted
// proposal and use its data to create the MeetingGroup.
//
// WHY InternalCommandBase instead of CommandBase?
//   InternalCommandBase signals to UnitOfWorkCommandHandlerDecorator that after
//   execution, it should stamp ProcessedDate on the InternalCommands DB row,
//   preventing the background worker from picking it up again.
//
// [JsonConstructor] is required because this command is deserialized from JSON
// by ProcessInternalCommandsCommandHandler when it reads from the DB.
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;
using Newtonsoft.Json;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroups.CreateNewMeetingGroup
{
    public class CreateNewMeetingGroupCommand : InternalCommandBase
    {
        // [JsonConstructor] tells Newtonsoft.Json to use this constructor
        // when deserializing the command from the InternalCommands.Data JSON column.
        [JsonConstructor]
        public CreateNewMeetingGroupCommand(Guid id, MeetingGroupProposalId meetingGroupProposalId)
            : base(id)
        {
            this.MeetingGroupProposalId = meetingGroupProposalId;
        }

        // The Id of the accepted proposal — used by the handler to load the proposal
        // and call CreateMeetingGroup() on it.
        internal MeetingGroupProposalId MeetingGroupProposalId { get; }
    }
}
