using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

public interface IStudioScheduleService
{
    IReadOnlyList<Branch> GetBranches();
    IReadOnlyList<Room> GetRooms(string branchId);
    IReadOnlyList<Instructor> GetInstructors(string branchId);
    ServiceResult<string> SaveInstructor(SaveInstructorRequest request);
    ServiceResult<bool> DeleteInstructor(string instructorId);
    IReadOnlyList<Member> GetMembers(string branchId);
    IReadOnlyList<MemberPackage> GetMemberPackages(string memberId);
    IReadOnlyList<SessionLedgerEntry> GetMemberSessionLedger(string memberId);
    IReadOnlyList<AuditLogEntry> GetAuditLogs(int take = 50);
    PagedResult<AuditLogEntry> GetAuditLogsPaged(int page, int pageSize) => GetAuditLogs(1000).ToPaged(page, pageSize);
    string ExportAuditLogTxt();
    IReadOnlyList<DateOnly> GetHolidays();

    IReadOnlyList<SessionViewDto> GetSessions(
        string branchId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassType? classType = null,
        string? instructorId = null,
        string? roomId = null,
        ClassLevel? level = null,
        string? searchKeyword = null,
        ClassFormat? format = null);

    SessionViewDto? GetSessionDetail(string sessionId);
    IReadOnlyList<BookingDetailDto> GetSessionBookings(string sessionId);
    IReadOnlyList<WaitlistDetailDto> GetSessionWaitlist(string sessionId);
    IReadOnlyList<(Booking Booking, SessionViewDto Session)> GetBookingsForMember(string memberId);
    PagedResult<(Booking Booking, SessionViewDto Session)> GetTrainingHistoryPaged(
        string memberId,
        int page,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassFormat? formatFilter = null,
        BookingStatus? statusFilter = null);

    InstructorProfileDto? GetInstructorProfile(string instructorId);
    PagedResult<TeachingHistoryItemDto> GetTeachingHistoryPaged(
        string instructorId,
        int page,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassFormat? formatFilter = null);

    (List<ClassSession> GeneratedSessions, List<string> ValidationErrors, List<DateOnly> SkippedHolidays) PreviewClassCreation(CreateOrUpdateClassRequest request);

    ServiceResult<List<string>> CreateClasses(CreateOrUpdateClassRequest request);
    ServiceResult<string> UpdateClassSession(CreateOrUpdateClassRequest request);
    ServiceResult<bool> CancelClassSession(string sessionId, string reason);
    ServiceResult<bool> SubstituteInstructor(string sessionId, string newInstructorId, string reason);
    ServiceResult<bool> RespondToInstructorAssignment(string sessionId, bool accepted, string? reason);

    ServiceResult<string> BookOrJoinWaitlist(string sessionId, string memberId, string? idempotencyKey = null);
    ServiceResult<bool> CheckTimeAndInstructorConflict(string memberId, DateOnly date, TimeOnly startTime, int durationMinutes, string instructorId, string roomId);
    ServiceResult<string> BookFlexiblePackageSession(string memberId, string memberPackageId, DateOnly date, TimeOnly startTime, int durationMinutes, string instructorId, string roomId);
    ServiceResult<string> SimulateConcurrentBookingBurst(string sessionId, int concurrentCount = 9);
    ServiceResult<bool> CancelBooking(string bookingId, string reason, bool waiveLatePenaltyByManager = false);
    ServiceResult<bool> MarkAttendance(string bookingId, BookingStatus newStatus);
    ServiceResult<bool> PromoteNextFromWaitlist(string sessionId);
}

