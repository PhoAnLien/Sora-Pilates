using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("vouchers")]
public class Voucher : AuditableEntity
{
    /// <summary>
    /// Mã voucher duy nhất (Unique Index: Code, viết hoa, 4-20 ký tự).
    /// </summary>
    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    public VoucherUsageType UsageType { get; set; } = VoucherUsageType.SingleUse;

    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.Percent;

    public long DiscountValue { get; set; }

    public long MaxDiscountVnd { get; set; }

    public long MinTuitionVnd { get; set; }

    public DateOnly ValidFrom { get; set; } = new(2026, 11, 1);

    public DateOnly ValidUntil { get; set; } = new(2026, 12, 31);

    public int MaxTotalUses { get; set; } = 1;

    public int MaxUsesPerMember { get; set; } = 1;

    public int UsedCount { get; set; }

    [NotMapped]
    public int RemainingUses => Math.Max(0, MaxTotalUses - UsedCount);

    public ClassFormat? ApplicableFormat { get; set; }

    public bool OnlyForNewMembers { get; set; }

    public bool IsLocked { get; set; }

    [MaxLength(250)]
    public string? LockReason { get; set; }

    [MaxLength(500)]
    public string InternalNote { get; set; } = "";

    [MaxLength(80)]
    public string CampaignKey { get; set; } = "";

    [MaxLength(150)]
    public string CampaignName { get; set; } = "";

    public bool IsDispensed { get; set; }

    public DateTimeOffset? DispensedAtUtc { get; set; }

    [MaxLength(100)]
    public string? DispensedBy { get; set; }

    [MaxLength(40)]
    public string? DispenseBatchId { get; set; }

    public ICollection<VoucherRedemption> Redemptions { get; set; } = new List<VoucherRedemption>();

    public VoucherStatus ComputeStatus(DateOnly today)
    {
        if (IsLocked) return VoucherStatus.Locked;
        if ((UsageType == VoucherUsageType.SingleUse && UsedCount >= 1) || UsedCount >= MaxTotalUses)
            return VoucherStatus.UsedUp;
        if (today > ValidUntil) return VoucherStatus.Expired;
        return VoucherStatus.Active;
    }
}

/// <summary>
/// Chương trình ưu đãi tự động do Studio thiết lập cho từng gói cụ thể hoặc toàn bộ gói tập.
/// Tự hiển thị thông báo và tự động trừ giá khi khách hàng tự mua hoặc nhân viên đăng ký hộ tại quầy.
/// </summary>
[Table("studioPromotions")]
public class StudioPromotion : AuditableEntity
{
    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(400)]
    public string AnnouncementText { get; set; } = "";

    public bool ApplyToAllPackages { get; set; } = true;

    [MaxLength(40)]
    public string? TargetPackageDefinitionId { get; set; }

    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.Percent;

    public long DiscountValue { get; set; } = 10;

    public long MaxDiscountVnd { get; set; } = 500_000;

    public DateOnly ValidFrom { get; set; } = new(2026, 1, 1);

    public DateOnly ValidUntil { get; set; } = new(2026, 12, 31);

    public bool IsActive { get; set; } = true;

    public bool AllowStackWithVoucher { get; set; } = true;

    public bool IsEffectiveOn(DateOnly today)
        => IsActive && !IsDeleted && today >= ValidFrom && today <= ValidUntil;

    public long CalculateDiscount(long tuitionVnd)
    {
        if (tuitionVnd <= 0 || DiscountValue <= 0) return 0;
        if (DiscountType == VoucherDiscountType.Percent)
        {
            var pct = Math.Clamp(DiscountValue, 0, 100);
            var raw = tuitionVnd * pct / 100;
            return MaxDiscountVnd > 0 ? Math.Min(raw, MaxDiscountVnd) : raw;
        }
        return Math.Min(tuitionVnd, DiscountValue);
    }
}

[Table("voucherRedemptions")]
public class VoucherRedemption : BaseEntity
{
    [Required, MaxLength(40)]
    public string VoucherId { get; set; } = "";

    [Required, MaxLength(30)]
    public string VoucherCode { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [MaxLength(100)]
    public string MemberName { get; set; } = "";

    /// <summary>
    /// Ràng buộc duy nhất `(VoucherId, OrderId)` chống áp trùng 1 mã trên cùng phiếu.
    /// </summary>
    [Required, MaxLength(40)]
    public string OrderId { get; set; } = "";

    public long DiscountAmountVnd { get; set; }

    public DateTimeOffset RedeemedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(VoucherId))]
    public Voucher? Voucher { get; set; }

    [ForeignKey(nameof(OrderId))]
    public PackageRegistrationOrder? Order { get; set; }
}

[Table("registrationOrders")]
public class PackageRegistrationOrder : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string PackageDefinitionId { get; set; } = "";

    [Required, MaxLength(140)]
    public string PackageName { get; set; } = "";

    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;

    [MaxLength(40)]
    public string? CreatedMemberPackageId { get; set; }

    public int SessionsGranted { get; set; }

    public long TuitionAmountVnd { get; set; }

    [MaxLength(30)]
    public string? VoucherCode { get; set; }

    public long DiscountAmountVnd { get; set; }

    public long VatAmountVnd { get; set; }

    [NotMapped]
    public long FinalAmountVnd => Math.Max(0, TuitionAmountVnd - DiscountAmountVnd + VatAmountVnd);

    public long PaidAmountVnd { get; set; }

    [NotMapped]
    public long DebtAmountVnd => Math.Max(0, FinalAmountVnd - PaidAmountVnd);

    public DateOnly? DebtDueDate { get; set; }

    public PaymentMethod PrimaryMethod { get; set; } = PaymentMethod.VietQrTransfer;

    public RegistrationPaymentStatus Status { get; set; } = RegistrationPaymentStatus.PaidFull;

    [MaxLength(80)]
    public string BankReferenceCode { get; set; } = "";

    public bool IsReconciledWithBank { get; set; } = true;

    public bool RequestElectronicInvoice { get; set; }

    [MaxLength(300)]
    public string? TaxBuyerInfo { get; set; }

    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }

    public ICollection<PaymentTransaction> Payments { get; set; } = new List<PaymentTransaction>();
}

/// <summary>
/// Giao dịch thu tiền chi tiết cho từng đợt thanh toán / thu công nợ (`payments` - Spec 5.2).
/// </summary>
[Table("payments")]
public class PaymentTransaction : BaseEntity
{
    [Required, MaxLength(40)]
    public string RegistrationOrderId { get; set; } = "";

    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [MaxLength(120)]
    public string MemberNameSnapshot { get; set; } = "";

    [MaxLength(140)]
    public string PackageNameSnapshot { get; set; } = "";

    [MaxLength(10)]
    public string MonthKey { get; set; } = "";

    public long AmountVnd { get; set; }

    public PaymentMethod Method { get; set; } = PaymentMethod.VietQrTransfer;

    [MaxLength(80)]
    public string ReferenceCode { get; set; } = "";

    [MaxLength(80)]
    public string? WebhookIdempotencyKey { get; set; }

    [MaxLength(80)]
    public string? BankTransactionId { get; set; }

    [MaxLength(300)]
    public string Note { get; set; } = "";

    public bool IsReconciled { get; set; } = true;

    [MaxLength(100)]
    public string CollectedBy { get; set; } = "";

    public DateTimeOffset PaidAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(RegistrationOrderId))]
    public PackageRegistrationOrder? RegistrationOrder { get; set; }
}

/// <summary>
/// Nhật ký biến động số dư ngân hàng từ Webhook (bất biến, chống trùng và không mất vết giao dịch lệch).
/// </summary>
[Table("bankTransactions")]
public class BankTransactionRecord : BaseEntity
{
    [MaxLength(80)]
    public string ExternalTransactionId { get; set; } = "";

    [MaxLength(10)]
    public string MonthKey { get; set; } = "";

    public long AmountVnd { get; set; }

    [MaxLength(500)]
    public string Content { get; set; } = "";

    public BankTransactionMatchStatus MatchStatus { get; set; } = BankTransactionMatchStatus.Unmatched;

    [MaxLength(40)]
    public string? MatchedOrderId { get; set; }

    [MaxLength(40)]
    public string? MatchedPaymentTransactionId { get; set; }

    [MaxLength(100)]
    public string? ResolvedBy { get; set; }

    [MaxLength(400)]
    public string? ResolvedNote { get; set; }

    public DateTimeOffset ReceivedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

[Table("refunds")]
public class RefundRequest : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string RegistrationOrderId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberPackageId { get; set; } = "";

    public long RefundAmountVnd { get; set; }

    public int SessionsToRevoke { get; set; }

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";

    public RefundApprovalStatus Status { get; set; } = RefundApprovalStatus.PendingManagerApproval;

    [MaxLength(100)]
    public string RequestedBy { get; set; } = "";

    [MaxLength(100)]
    public string? ApprovedBy { get; set; }

    public DateTimeOffset RequestedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAtUtc { get; set; }

    [ForeignKey(nameof(RegistrationOrderId))]
    public PackageRegistrationOrder? RegistrationOrder { get; set; }
}

[Table("cashierShiftClosures")]
public class CashierShiftClose : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    public DateOnly ShiftDate { get; set; }

    public long TotalCashVnd { get; set; }

    public long TotalVietQrVnd { get; set; }

    public long TotalCardAndWalletVnd { get; set; }

    public long TotalRefundVnd { get; set; }

    public int TotalTransactions { get; set; }

    public int DiscrepancyCount { get; set; }

    [MaxLength(500)]
    public string Note { get; set; } = "";

    [MaxLength(100)]
    public string ClosedBy { get; set; } = "";

    public DateTimeOffset ClosedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

