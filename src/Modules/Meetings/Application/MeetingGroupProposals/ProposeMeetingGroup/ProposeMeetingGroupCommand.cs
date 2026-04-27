// =============================================================================
// PHASE 4 — COMMAND OBJECT (Application Layer)
// =============================================================================
// ProposeMeetingGroupCommand is a plain data carrier — an immutable object
// that represents the INTENT to propose a new meeting group.
//
// It is created by the controller from the HTTP request body and travels
// through the entire decorator pipeline until it reaches the handler.
//
// WHY a Command and not just passing the request directly?
//   - The Command decouples the API layer from the Application layer.
//   - The API can change its request shape without affecting the handler.
//   - Commands can also be created internally (e.g. from background jobs)
//     without going through the API at all.
//
// This command returns a Guid (the new proposal's Id) — hence CommandBase<Guid>.
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;

namespace CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.ProposeMeetingGroup
{
    public class ProposeMeetingGroupCommand : CommandBase<Guid>
    {
        public ProposeMeetingGroupCommand(string name, string description, string locationCity, string locationCountryCode)
        {
            Name = name;
            Description = description;
            LocationCity = locationCity;
            LocationCountryCode = locationCountryCode;
        }

        // The desired name for the meeting group (e.g. "Warsaw .NET Developers")
        public string Name { get; }

        // A short description of the group's purpose
        public string Description { get; }

        // The city where the group will primarily meet
        public string LocationCity { get; }

        // ISO country code (e.g. "PL", "US")
        public string LocationCountryCode { get; }
    }
}
