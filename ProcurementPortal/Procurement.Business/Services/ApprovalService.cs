using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class ApprovalService : IApprovalService
{
    private const int CommentsMaxLength = 500;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<ApprovalService> _logger;

    public ApprovalService(IUnitOfWork uow, ILogger<ApprovalService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // ================================================================ Queries

    public async Task<List<PurchaseRequestDto.ListItem>> GetPendingRequestsForMyTeamAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var requests = await _uow.PurchaseRequests.GetPendingForManagerAsync(actorId);
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<PurchaseRequestDto.Details> GetRequestForApprovalAsync(int actorId, int requestId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var request = await GetTeamRequestAsync(actorId, requestId)
                      ?? throw new KeyNotFoundException($"Request {requestId} was not found.");
        return PurchaseRequestMapper.ToDetails(request);
    }

    public async Task<List<PurchaseRequestDto.ListItem>> GetMyDecisionsAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var requests = await _uow.PurchaseRequests.GetReviewedByApproverAsync(actorId);
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    // ================================================================ Decisions

    public Task<ServiceResult> ApproveAsync(int actorId, int requestId, ApprovalDto.Decision dto) =>
        DecideAsync(actorId, requestId, "Approved", dto.Comments, commentsRequired: false);

    public Task<ServiceResult> RejectAsync(int actorId, int requestId, ApprovalDto.Decision dto) =>
        DecideAsync(actorId, requestId, "Rejected", dto.Comments, commentsRequired: true);

    // newStatus is only ever "Approved" or "Rejected" (set by the two methods above).
    private async Task<ServiceResult> DecideAsync(int actorId, int requestId, string newStatus, string? rawComments, bool commentsRequired)
    {
        var manager = await RequireActorAsync(_uow, actorId, "Manager");

        var comments = CleanOptional(rawComments);
        if (commentsRequired && comments is null)
            return ServiceResult.Fail("Please give a reason for rejecting this request.");
        var commentsError = CheckOptional(comments, "Comments", CommentsMaxLength);
        if (commentsError is not null)
            return ServiceResult.Fail(commentsError);

        // Someone else's team's request is reported exactly like a missing one.
        var request = await GetTeamRequestAsync(actorId, requestId);
        if (request is null)
            return ServiceResult.NotFound($"Request {requestId} was not found.");

        if (request.Status != "Pending")
            return ServiceResult.Conflict($"Request {request.RequestNumber} is already {request.Status} and can't be {newStatus.ToLowerInvariant()}.");

        // Checked again in the database: the update only happens if the request is STILL Pending,
        // so a double click or a second manager can't decide it twice.
        bool decided;
        try
        {
            decided = await _uow.PurchaseRequests.TryDecideAsync(requestId, newStatus, manager.UserId, comments, DateTime.Now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Saving the decision on purchase request {RequestId} failed.", requestId);
            return ServiceResult.Conflict("The decision could not be saved because of a database error. Please try again.");
        }

        if (!decided)
            return ServiceResult.Conflict($"Request {request.RequestNumber} was already decided a moment ago. Please refresh the page.");

        _logger.LogInformation("Manager {ActorId} {Decision} purchase request {RequestId}.", actorId, newStatus.ToLowerInvariant(), requestId);
        return ServiceResult.Ok($"Request {request.RequestNumber} from {request.Employee.FullName} was {newStatus.ToLowerInvariant()}.");
    }

    // ================================================================ Helpers

    // The request (with Employee and items) only if its employee reports to the actor; otherwise null.
    private async Task<PurchaseRequest?> GetTeamRequestAsync(int actorId, int requestId)
    {
        var request = await _uow.PurchaseRequests.GetWithDetailsAsync(requestId);
        return request is not null && request.Employee.ManagerId == actorId ? request : null;
    }
}
