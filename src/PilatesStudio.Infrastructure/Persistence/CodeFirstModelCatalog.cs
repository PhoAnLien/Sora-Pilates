using PilatesStudio.Domain.Entities;

namespace PilatesStudio.Infrastructure.Persistence;

public sealed record IndexSpec(string Name, string[] Columns, bool IsUnique = false, bool IsAppendOnly = false, string? FilterCondition = null);

public sealed record EntitySchemaSpec(
    Type EntityType,
    string TableOrCollectionName,
    bool IsAppendOnlyImmutable,
    IndexSpec[] Indexes);

/// <summary>
/// Danh mục cấu hình Code-First tập trung cho toàn bộ 25 thực thể của hệ thống (Spec v1.2 mục 5.2).
/// Khi gắn EF Core (`OnModelCreating`) hoặc MongoDB (`BsonClassMap` + `CreateManyAsync(CreateIndexModel)`),
/// chỉ cần duyệt `CodeFirstModelCatalog.AllSchemas` để tự động khởi tạo bảng/collection, khóa ngoại, unique index và cờ append-only.
/// </summary>
public static class CodeFirstModelCatalog
{
    public static IReadOnlyList<EntitySchemaSpec> AllSchemas { get; } = new[]
    {
        new EntitySchemaSpec(typeof(Branch), "branches", false, new[]
        {
            new IndexSpec("IX_branches_Name", new[] { nameof(Branch.Name) })
        }),
        new EntitySchemaSpec(typeof(Room), "rooms", false, new[]
        {
            new IndexSpec("IX_rooms_Branch_Name", new[] { nameof(Room.BranchId), nameof(Room.Name) }, IsUnique: true)
        }),
        new EntitySchemaSpec(typeof(UserAccount), "users", false, new[]
        {
            new IndexSpec("UX_users_LoginPhone", new[] { nameof(UserAccount.LoginPhone) }, IsUnique: true),
            new IndexSpec("IX_users_Branch_Role", new[] { nameof(UserAccount.BranchId), nameof(UserAccount.Role) })
        }),
        new EntitySchemaSpec(typeof(Member), "members", false, new[]
        {
            new IndexSpec("UX_members_Phone", new[] { nameof(Member.Phone) }, IsUnique: true),
            new IndexSpec("IX_members_Branch_Status", new[] { nameof(Member.BranchId), nameof(Member.Status) })
        }),
        new EntitySchemaSpec(typeof(MemberNoteItem), "memberNotes", false, new[]
        {
            new IndexSpec("IX_memberNotes_Member_Created", new[] { nameof(MemberNoteItem.MemberId), nameof(MemberNoteItem.CreatedAtUtc) })
        }),
        new EntitySchemaSpec(typeof(HealthProfile), "healthProfiles", false, new[]
        {
            new IndexSpec("UX_healthProfiles_MemberId", new[] { nameof(HealthProfile.MemberId) }, IsUnique: true)
        }),
        new EntitySchemaSpec(typeof(ElectronicWaiver), "waivers", true, new[]
        {
            new IndexSpec("IX_waivers_Member_SignedAt", new[] { nameof(ElectronicWaiver.MemberId), nameof(ElectronicWaiver.SignedAtUtc) }, IsAppendOnly: true)
        }),
        new EntitySchemaSpec(typeof(Lead), "leads", false, new[]
        {
            new IndexSpec("IX_leads_Branch_Stage", new[] { nameof(Lead.BranchId), nameof(Lead.Stage) }),
            new IndexSpec("IX_leads_Phone", new[] { nameof(Lead.Phone) })
        }),
        new EntitySchemaSpec(typeof(Instructor), "instructors", false, new[]
        {
            new IndexSpec("UX_instructors_Phone", new[] { nameof(Instructor.Phone) }, IsUnique: true),
            new IndexSpec("IX_instructors_Branch", new[] { nameof(Instructor.BranchId) })
        }),
        new EntitySchemaSpec(typeof(ClassSession), "classSessions", false, new[]
        {
            new IndexSpec("IX_classSessions_Branch_StartTime", new[] { nameof(ClassSession.BranchId), nameof(ClassSession.StartTime) }),
            new IndexSpec("IX_classSessions_Instructor_StartTime", new[] { nameof(ClassSession.InstructorId), nameof(ClassSession.StartTime) }),
            new IndexSpec("IX_classSessions_Room_StartTime", new[] { nameof(ClassSession.RoomId), nameof(ClassSession.StartTime) })
        }),
        new EntitySchemaSpec(typeof(Booking), "bookings", false, new[]
        {
            new IndexSpec(
                "UX_bookings_Active_Session_Member",
                new[] { nameof(Booking.SessionId), nameof(Booking.MemberId) },
                IsUnique: true,
                FilterCondition: "Status IN ('Confirmed', 'Attended')"),
            new IndexSpec("IX_bookings_Member_BookedAt", new[] { nameof(Booking.MemberId), nameof(Booking.BookedAtUtc) })
        }),
        new EntitySchemaSpec(typeof(WaitlistEntry), "waitlistEntries", false, new[]
        {
            new IndexSpec("IX_waitlist_Session_JoinedAt", new[] { nameof(WaitlistEntry.SessionId), nameof(WaitlistEntry.JoinedAtUtc) })
        }),
        new EntitySchemaSpec(typeof(PackageDefinition), "packageDefinitions", false, new[]
        {
            new IndexSpec("IX_packageDefinitions_Format_Active", new[] { nameof(PackageDefinition.Format), nameof(PackageDefinition.IsActive) })
        }),
        new EntitySchemaSpec(typeof(MemberPackage), "memberPackages", false, new[]
        {
            new IndexSpec("IX_memberPackages_Member_Format_Expiry", new[] { nameof(MemberPackage.MemberId), nameof(MemberPackage.Format), nameof(MemberPackage.ExpiryDate) })
        }),
        new EntitySchemaSpec(typeof(SessionLedgerEntry), "sessionLedger", true, new[]
        {
            new IndexSpec("IX_sessionLedger_Member_Created", new[] { nameof(SessionLedgerEntry.MemberId), nameof(SessionLedgerEntry.CreatedAtUtc) }, IsAppendOnly: true),
            new IndexSpec("IX_sessionLedger_Package", new[] { nameof(SessionLedgerEntry.MemberPackageId) }, IsAppendOnly: true)
        }),
        new EntitySchemaSpec(typeof(Voucher), "vouchers", false, new[]
        {
            new IndexSpec("UX_vouchers_Code", new[] { nameof(Voucher.Code) }, IsUnique: true),
            new IndexSpec("IX_vouchers_UsageType_ValidUntil", new[] { nameof(Voucher.UsageType), nameof(Voucher.ValidUntil) })
        }),
        new EntitySchemaSpec(typeof(VoucherRedemption), "voucherRedemptions", true, new[]
        {
            new IndexSpec("UX_voucherRedemptions_Voucher_Order", new[] { nameof(VoucherRedemption.VoucherId), nameof(VoucherRedemption.OrderId) }, IsUnique: true, IsAppendOnly: true),
            new IndexSpec("IX_voucherRedemptions_Voucher_Member", new[] { nameof(VoucherRedemption.VoucherId), nameof(VoucherRedemption.MemberId) })
        }),
        new EntitySchemaSpec(typeof(PackageRegistrationOrder), "registrationOrders", false, new[]
        {
            new IndexSpec("IX_registrationOrders_Branch_Created", new[] { nameof(PackageRegistrationOrder.BranchId), nameof(PackageRegistrationOrder.CreatedAtUtc) }),
            new IndexSpec("IX_registrationOrders_Member", new[] { nameof(PackageRegistrationOrder.MemberId) })
        }),
        new EntitySchemaSpec(typeof(PaymentTransaction), "payments", true, new[]
        {
            new IndexSpec("IX_payments_Order", new[] { nameof(PaymentTransaction.RegistrationOrderId) }, IsAppendOnly: true)
        }),
        new EntitySchemaSpec(typeof(RefundRequest), "refunds", false, new[]
        {
            new IndexSpec("IX_refunds_Branch_Status", new[] { nameof(RefundRequest.BranchId), nameof(RefundRequest.Status) })
        }),
        new EntitySchemaSpec(typeof(CashierShiftClose), "cashierShiftClosures", true, new[]
        {
            new IndexSpec("IX_shiftClosures_Branch_Date", new[] { nameof(CashierShiftClose.BranchId), nameof(CashierShiftClose.ShiftDate) }, IsAppendOnly: true)
        }),
        new EntitySchemaSpec(typeof(SubstituteTeachingRequest), "substituteRequests", false, new[]
        {
            new IndexSpec("IX_substituteRequests_Branch_Status", new[] { nameof(SubstituteTeachingRequest.BranchId), nameof(SubstituteTeachingRequest.Status) })
        }),
        new EntitySchemaSpec(typeof(TimesheetEntry), "timesheets", false, new[]
        {
            new IndexSpec("IX_timesheets_Instructor_WorkDate", new[] { nameof(TimesheetEntry.InstructorId), nameof(TimesheetEntry.WorkDate) })
        }),
        new EntitySchemaSpec(typeof(PayrollPeriod), "payrollPeriods", false, new[]
        {
            new IndexSpec("UX_payrollPeriods_Branch_Month", new[] { nameof(PayrollPeriod.BranchId), nameof(PayrollPeriod.PeriodMonth) }, IsUnique: true)
        }),
        new EntitySchemaSpec(typeof(PayrollAdjustmentLine), "payrollLines", true, new[]
        {
            new IndexSpec("IX_payrollLines_Month_Instructor", new[] { nameof(PayrollAdjustmentLine.PeriodMonth), nameof(PayrollAdjustmentLine.InstructorId) }, IsAppendOnly: true)
        }),
        new EntitySchemaSpec(typeof(NotificationTemplate), "notificationTemplates", false, new[]
        {
            new IndexSpec("IX_notificationTemplates_EventType", new[] { nameof(NotificationTemplate.EventType) })
        }),
        new EntitySchemaSpec(typeof(NotificationLog), "notificationLogs", true, new[]
        {
            new IndexSpec("IX_notificationLogs_Branch_SentAt", new[] { nameof(NotificationLog.BranchId), nameof(NotificationLog.SentAtUtc) }),
            new IndexSpec("TTL_notificationLogs_ExpireAt", new[] { nameof(NotificationLog.ExpireAtUtc) })
        }),
        new EntitySchemaSpec(typeof(ClassRating), "classRatings", false, new[]
        {
            new IndexSpec("UX_classRatings_BookingId", new[] { nameof(ClassRating.BookingId) }, IsUnique: true),
            new IndexSpec("IX_classRatings_Instructor_Submitted", new[] { nameof(ClassRating.InstructorId), nameof(ClassRating.SubmittedAtUtc) })
        }),
        new EntitySchemaSpec(typeof(RatingFollowUp), "ratingFollowUps", false, new[]
        {
            new IndexSpec("UX_ratingFollowUps_RatingId", new[] { nameof(RatingFollowUp.RatingId) }, IsUnique: true),
            new IndexSpec("IX_ratingFollowUps_Branch_Status", new[] { nameof(RatingFollowUp.BranchId), nameof(RatingFollowUp.Status) })
        }),
        new EntitySchemaSpec(typeof(ReportSnapshot), "reportSnapshots", false, new[]
        {
            new IndexSpec("UX_reportSnapshots_Branch_Period", new[] { nameof(ReportSnapshot.BranchId), nameof(ReportSnapshot.PeriodKey) }, IsUnique: true)
        }),
        new EntitySchemaSpec(typeof(NewsArticle), "newsArticles", false, new[]
        {
            new IndexSpec("UX_newsArticles_Slug", new[] { nameof(NewsArticle.Slug) }, IsUnique: true),
            new IndexSpec("IX_newsArticles_Branch_Published", new[] { nameof(NewsArticle.BranchId), nameof(NewsArticle.IsPublished), nameof(NewsArticle.IsPinned) })
        }),
        new EntitySchemaSpec(typeof(MonthlyCustomerCohort), "customerCohorts", false, new[]
        {
            new IndexSpec("UX_customerCohorts_Branch_Year_Month", new[] { nameof(MonthlyCustomerCohort.BranchId), nameof(MonthlyCustomerCohort.Year), nameof(MonthlyCustomerCohort.Month) }, IsUnique: true)
        }),
        new EntitySchemaSpec(typeof(AuditLogEntry), "auditLogs", true, new[]
        {
            new IndexSpec("IX_auditLogs_Branch_Timestamp", new[] { nameof(AuditLogEntry.BranchId), nameof(AuditLogEntry.TimestampUtc) }, IsAppendOnly: true)
        })
    };
}

