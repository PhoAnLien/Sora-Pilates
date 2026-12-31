using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Hợp đồng dịch vụ CRM (Quản lý khách hàng & Lead) và Membership & Package.
/// </summary>
public interface ICrmAndPackageService
{
    IReadOnlyList<MemberSummaryDto> GetMemberSummaries(
        string branchId,
        string? searchKeyword = null,
        MemberStatus? statusFilter = null,
        string? sourceFilter = null,
        string? tagFilter = null,
        string? segmentFilter = null);

    PagedResult<MemberSummaryDto> GetMemberSummariesPaged(
        string branchId,
        int page,
        int pageSize,
        string? searchKeyword = null,
        MemberStatus? statusFilter = null,
        string? sourceFilter = null,
        string? tagFilter = null,
        string? segmentFilter = null)
        => GetMemberSummaries(branchId, searchKeyword, statusFilter, sourceFilter, tagFilter, segmentFilter).ToPaged(page, pageSize);

    MemberSummaryDto? GetMemberSummary(string memberId);
    ServiceResult<string> CreateOrUpdateMember(CreateOrUpdateMemberRequest request);
    ServiceResult<bool> UpdateHealthAndWaiver(UpdateHealthAndWaiverRequest request);
    ServiceResult<bool> AddMemberNote(string memberId, string content, bool isForInstructor);
    ServiceResult<bool> MergeDuplicateMembers(string primaryMemberId, string duplicateMemberId, string reason);
    ServiceResult<bool> SoftDeleteMember(string memberId, string reason);
    IReadOnlyList<Member> GetPendingHardDeleteMembers();
    ServiceResult<bool> ApproveHardDeleteMember(string memberId, bool approveDelete);

    IReadOnlyList<Lead> GetLeads(string branchId, LeadStage? stageFilter = null, string? sourceFilter = null);
    ServiceResult<string> CreateLead(CreateLeadRequest request);
    ServiceResult<bool> MoveLeadStage(string leadId, LeadStage newStage, string? notes = null);
    ServiceResult<string> ConvertLeadToMember(string leadId, string? initialPackageDefId = null);

    IReadOnlyList<PackageDefinition> GetPackageCatalog();
    ServiceResult<string> SavePackageDefinition(PackageDefinition def, string reason);
    ServiceResult<bool> DeletePackageDefinition(string packageId, string reason);
    IReadOnlyList<(MemberPackage Package, Member Member)> GetAllMemberPackages(string branchId, string? filterState = null);

    ServiceResult<string> AssignPackageToMember(AssignPackageRequest request);
    ServiceResult<bool> FreezeMemberPackage(FreezePackageRequest request);
    ServiceResult<bool> UnfreezeMemberPackage(string memberPackageId, string reason);
    ServiceResult<bool> AdjustSessionsManually(ManualSessionAdjustRequest request);
    ServiceResult<bool> RefundOrRestoreMemberPackage(RefundPackageSessionsRequest request);
    ServiceResult<bool> TransferPackage(string memberPackageId, string targetMemberId, string reason);
    ServiceResult<string> SubmitConsultationRequest(string branchId, string packageName, string customerName, string contact);
    ServiceResult<bool> ResolveStaffAlert(string alertId, string newStatus);
}

