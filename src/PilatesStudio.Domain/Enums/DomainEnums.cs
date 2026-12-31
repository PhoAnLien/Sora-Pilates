namespace PilatesStudio.Domain.Enums;

public enum UserRole
{
    Manager,
    Staff,
    Instructor,
    Member
}

public enum ClassFormat
{
    OneToOne,   // 1 HLV - 1 Học viên (Sức chứa = 1)
    OneToTwo,   // 1 HLV - 2 Học viên (Sức chứa = 2)
    OneToFour,  // 1 HLV - 4 Học viên (Sức chứa = 4)
    OneToSix,   // 1 HLV - 6 Học viên (Mở rộng 1-N, Sức chứa = 6)
    Yoga        // Lớp Yoga (tách biệt với Pilates, sĩ số linh hoạt tùy lúc mở lớp)
}

public enum ClassType
{
    ReformerGroup,
    Mat,
    Private,
    SemiPrivate,
    Trial,
    Yoga
}

public enum ClassLevel
{
    Beginner,
    Intermediate,
    Advanced,
    AllLevels
}

public enum RecurrencePattern
{
    Once,
    Weekly
}

public enum SessionStatus
{
    Draft,
    PublishedNotOpen,
    OpenForBooking,
    Full,
    BookingClosed,
    InProgress,
    Completed,
    Cancelled
}

public enum BookingStatus
{
    Confirmed,
    Attended,
    NoShow,
    LateCancelled,
    CancelledFree,
    CancelledByStudio
}

public enum WaitlistStatus
{
    Waiting,
    Offered,
    Claimed,
    Expired,
    Cancelled
}

public enum MemberStatus
{
    Lead,
    Trial,
    Active,
    Expiring,
    Expired,
    Frozen,
    Inactive
}

public enum LeadStage
{
    NewLead,
    TrialScheduled,
    TrialCompleted,
    ConvertedToMember,
    Lost
}

public enum PackageType
{
    SessionPack,
    Monthly,
    Unlimited,
    Trial,
    PrivatePack
}

public enum PackageActivationMode
{
    ImmediateOnPurchase,
    OnFirstBooking,
    OnSpecificDate
}

public enum SessionTransactionType
{
    Purchase,
    HoldForBooking,
    ConsumeOnAttend,
    RefundOnCancel,
    RefundOnClassCancelled,
    Expire,
    ManualAdjustment
}

public enum PaymentMethod
{
    VietQrTransfer,
    Cash,
    CardPos,
    MoMo,
    VNPay,
    ZaloPay
}

public enum RegistrationPaymentStatus
{
    PaidFull,
    PartiallyPaidDebt,
    Refunded,
    Voided,
    PendingTransfer
}

public enum RefundApprovalStatus
{
    PendingManagerApproval,
    ApprovedAndRefunded,
    Rejected
}

public enum BankTransactionMatchStatus
{
    AutoMatched,
    Unmatched,
    AmountMismatch,
    ExpiredSession,
    ManualMatched,
    Ignored
}

public enum SubstituteRequestStatus
{
    PendingPeerAccept,
    PendingManagerApproval,
    Approved,
    Rejected
}

public enum VoucherUsageType
{
    SingleUse, // Dùng 1 lần duy nhất trong toàn hệ thống (có thể tạo hàng loạt)
    MultiUse   // Dùng nhiều lần (bắt buộc có thời hạn từ ngày - đến ngày)
}

public enum VoucherDiscountType
{
    Percent,
    FixedAmountVnd
}

public enum VoucherStatus
{
    Active,
    Locked,
    UsedUp,
    Expired
}

public enum NotificationChannel
{
    InAppPush,
    Email
}

public enum NotificationEventType
{
    AccountCredentialsIssued,
    ClassReminder,
    BookingConfirmation,
    ClassCancelledOrChanged,
    WaitlistSlotOffered,
    PackageExpiringSoon,
    PaymentReceipt,
    BirthdayOrWinBack,
    InternalInstructorAlert,
    ClassRatingInvite,
    LowRatingAlert
}

public enum RatingFollowUpStatus
{
    New,        // Mới phát sinh (<= 2 sao)
    InProgress, // Đang liên hệ chăm sóc học viên
    Resolved    // Đã xử lý xong
}

public enum AppFeature
{
    ClassAndInstructorSchedule,
    BookingManagement,
    MemberAccountCreation,
    MemberProfile,
    HealthNotes,
    PackageConfiguration,
    SalesAndPayment,
    VoucherManagement,
    ClassRating,
    RefundAndSpecialDiscount,
    ManualSessionAdjustment,
    InstructorPayroll,
    RevenueReports,
    OperationalReports,
    NotificationsAndTemplates,
    UserAndSystemConfig,
    AuditLog,
    NewsManagement
}

[Flags]
public enum AccessRight
{
    None = 0,
    Read = 1,
    Write = 2,
    Approve = 4,
    OwnOnly = 8
}
