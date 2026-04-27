// =============================================================================
// PHASE 1 — API CONTROLLER (API Layer)
// =============================================================================
// This is the entry point for all HTTP requests related to MeetingGroupProposals.
// Route: /api/meetings/meetinggroupproposals
//
// IMPORTANT — This controller has ZERO business logic.
// Its only responsibilities are:
//   1. Enforce authentication/authorization via [HasPermission]
//   2. Deserialize the HTTP request body into a Command or Query object
//   3. Hand the Command/Query off to the Meetings module via IMeetingsModule
//   4. Return the HTTP response
//
// The controller never touches the domain directly. It only knows about
// IMeetingsModule — the single public interface of the entire Meetings module.
// This enforces the modular boundary: the API cannot bypass the module.
// =============================================================================

using CompanyName.MyMeetings.API.Configuration.Authorization;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.GetAllMeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.GetMeetingGroupProposal;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.GetMemberMeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Application.MeetingGroupProposals.ProposeMeetingGroup;
using Microsoft.AspNetCore.Mvc;

namespace CompanyName.MyMeetings.API.Modules.Meetings.MeetingGroupProposals
{
    [Route("api/meetings/[controller]")]
    [ApiController]
    public class MeetingGroupProposalsController : ControllerBase
    {
        // IMeetingsModule is the ONLY door into the Meetings module.
        // The controller has no direct access to handlers, repositories, or domain objects.
        private readonly IMeetingsModule _meetingsModule;

        public MeetingGroupProposalsController(IMeetingsModule meetingsModule)
        {
            _meetingsModule = meetingsModule;
        }

        // ---------------------------------------------------------------------
        // GET /api/meetings/meetinggroupproposals
        // Returns all proposals submitted by the currently authenticated member.
        // Uses a Query (read-only path — no decorators, no UnitOfWork).
        // ---------------------------------------------------------------------
        [HttpGet("")]
        [HasPermission(MeetingsPermissions.GetMeetingGroupProposals)]
        [ProducesResponseType(typeof(List<MeetingGroupProposalDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMemberMeetingGroupProposals()
        {
            var meetingGroupProposals = await _meetingsModule.ExecuteQueryAsync(
                new GetMemberMeetingGroupProposalsQuery());

            return Ok(meetingGroupProposals);
        }

        // ---------------------------------------------------------------------
        // GET /api/meetings/meetinggroupproposals/all
        // Returns all proposals in the system (admin view), with optional paging.
        // ---------------------------------------------------------------------
        [HttpGet("all")]
        [HasPermission(MeetingsPermissions.GetMeetingGroupProposals)]
        [ProducesResponseType(typeof(List<MeetingGroupProposalDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAllMeetingGroupProposals(int? page, int? perPage)
        {
            var meetingGroupProposals = await _meetingsModule.ExecuteQueryAsync(
                new GetAllMeetingGroupProposalsQuery(page, perPage));

            return Ok(meetingGroupProposals);
        }

        // ---------------------------------------------------------------------
        // POST /api/meetings/meetinggroupproposals
        //
        // FLOW STEP 1 — This is where the MeetingGroup journey begins.
        //
        // The controller:
        //   1. Checks [HasPermission] — user must have ProposeMeetingGroup permission
        //   2. Maps ProposeMeetingGroupRequest → ProposeMeetingGroupCommand
        //   3. Calls _meetingsModule.ExecuteCommandAsync(command)
        //      → This triggers the full decorator pipeline:
        //        ValidationDecorator → LoggingDecorator → UnitOfWorkDecorator → Handler
        //
        // A MeetingGroup cannot be created directly — it must go through a
        // proposal + admin approval process first. This endpoint starts that process.
        // ---------------------------------------------------------------------
        [HttpPost("")]
        [HasPermission(MeetingsPermissions.ProposeMeetingGroup)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ProposeMeetingGroup(ProposeMeetingGroupRequest request)
        {
            // Map the raw HTTP request into a strongly-typed Command object.
            // The Command is what travels through the application layer pipeline.
            await _meetingsModule.ExecuteCommandAsync(
                new ProposeMeetingGroupCommand(
                    request.Name,
                    request.Description,
                    request.LocationCity,
                    request.LocationCountryCode));

            return Ok();
        }
    }
}
