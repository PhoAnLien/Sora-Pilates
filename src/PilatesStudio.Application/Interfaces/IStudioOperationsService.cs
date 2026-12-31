using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Hợp đồng dịch vụ Vận hành: Thanh toán, Voucher, Lương HLV, Thông báo và Báo cáo.
/// </summary>
public interface IStudioOperationsService
{
    IReadOnlyList<Voucher> GetVouchers(VoucherUsageType? usageType = null, string? statusFilter = null, string? searchKeyword = null);
    IReadOnlyList<VoucherGroupSummaryDto> GetVoucherGroups(VoucherUsageType? usageType = null, string? statusFilter = null, string? searchKeyword = null);
    IReadOnlyList<Voucher> GetAvailableVouchersForRegistration();
    IReadOnlyList<VoucherRedemption> GetVoucherRedemptions(string? voucherId = null, string? campaignKey = null);
    VoucherValidationResultDto ValidateVoucher(string? voucherCode, string packageDefinitionId, string? memberId = null);
    string GenerateUniqueVoucherCode(string? prefix = null);
    ServiceResult<string> CreateOrUpdateVoucher(CreateOrUpdateVoucherRequest request);
    ServiceResult<List<string>> GenerateSingleUseVoucherBatch(BatchCreateVoucherRequest request);
    ServiceResult<DispenseVoucherResultDto> DispenseVoucherCodes(string campaignKey, int count);
    IReadOnlyList<VoucherDispenseSessionDto> GetVoucherDispenseSessions();
    ServiceResult<bool> ToggleVoucherLock(string voucherId, bool lockVoucher, string reason);
    ServiceResult<bool> ToggleVoucherGroupLock(string campaignKey, bool lockVoucher, string reason);
    byte[] ExportVouchersExcel(string? campaignKey = null, IReadOnlyList<string>? onlyCodes = null);

    IReadOnlyList<StudioPromotion> GetStudioPromotions(bool onlyActive = false);
    StudioPromotion? GetBestActivePromotionForPackage(string packageDefinitionId);
    ServiceResult<string> SaveStudioPromotion(SaveStudioPromotionRequest request);
    ServiceResult<bool> ToggleStudioPromotion(string promotionId, bool isActive);
    ServiceResult<bool> DeleteStudioPromotion(string promotionId);

    (long TuitionVnd, long DiscountVnd, long VatVnd, long FinalVnd, string PromoNote) CalculateRegistrationPrice(string packageDefinitionId, string? voucherCode, bool includeVat, string? memberId = null);
    ServiceResult<string> RegisterPackageAndPay(DirectPackageRegistrationRequest request);
    ServiceResult<string> CreatePendingBankTransferOrder(DirectPackageRegistrationRequest request, string transferSessionCode);
    ServiceResult<string> ConfirmPendingBankTransferManually(string transferSessionCode, long? actualAmountVnd = null, string? note = null);
    ServiceResult<bool> CancelPendingBankTransferOrder(string transferSessionCode, string reason);
    ServiceResult<string> ConfirmBankTransferByWebhook(string transferContent, long amountVnd, string? externalTransactionId = null);
    bool IsBankTransferOrderPaid(string transferSessionCode);
    IReadOnlyList<(PackageRegistrationOrder Order, Member Member)> GetRegistrationOrders(string branchId, bool onlyDebt = false);
    IReadOnlyList<PaymentTransaction> GetPaymentTransactions(string branchId, string? monthKey = null, PaymentMethod? methodFilter = null, string? memberId = null);
    IReadOnlyList<BankTransactionRecord> GetBankTransactions(string? monthKey = null, BankTransactionMatchStatus? statusFilter = null);
    ServiceResult<bool> MatchBankTransactionManually(string bankTxId, string orderId, string note);
    ServiceResult<bool> CollectDebtPayment(string orderId, long amountVnd, PaymentMethod method, string? note = null, string? referenceCode = null);
    IReadOnlyList<(RefundRequest Refund, Member Member, PackageRegistrationOrder Order)> GetRefundRequests(string branchId);
    ServiceResult<string> ProposeRefund(CreateRefundRequestDto request);
    ServiceResult<bool> ReviewRefund(string refundId, bool approve, string managerNote);
    ServiceResult<bool> ReconcileOrderWithBank(string orderId);
    IReadOnlyList<CashierShiftClose> GetShiftClosures(string branchId);
    ServiceResult<string> CloseCashierShift(string branchId, string note);

    IReadOnlyList<TimesheetEntry> GetTimesheets(string branchId, string? instructorId = null);
    ServiceResult<string> AddManualTimesheet(string instructorId, DateOnly workDate, string title, long payVnd);
    IReadOnlyList<(SubstituteTeachingRequest Request, ClassSession Session, Instructor FromIns, Instructor ToIns)> GetSubstituteRequests(string branchId);
    ServiceResult<string> CreateSubstituteRequest(string sessionId, string fromInstructorId, string toInstructorId, string reason);
    ServiceResult<bool> PeerAcceptSubstituteRequest(string requestId);
    ServiceResult<bool> ManagerApproveSubstituteRequest(string requestId, bool approve);
    IReadOnlyList<InstructorPayrollSummaryDto> GetPayrollSummaries(string branchId, string periodMonth = "11/2026");
    IReadOnlyList<PayrollAdjustmentLine> GetPayrollAdjustments(string periodMonth = "11/2026", string? instructorId = null);
    ServiceResult<bool> AddPayrollAdjustment(string instructorId, long deltaVnd, string reason, string periodMonth = "11/2026");
    ServiceResult<bool> LockPayrollPeriod(string branchId, string periodMonth = "11/2026");

    IReadOnlyList<NotificationTemplate> GetNotificationTemplates();
    ServiceResult<bool> UpdateNotificationTemplate(NotificationTemplate updated);
    IReadOnlyList<NotificationLog> GetNotificationLogs(string branchId);
    ServiceResult<string> SendManualOrCampaignNotification(NotificationEventType eventType, NotificationChannel channel, string recipientName, string contact, string message, bool isUrgentBypassQuietHours = false);
    ServiceResult<bool> DeleteNotificationLog(string notificationId);
    ServiceResult<int> DeletePastNotificationLogs(string branchId);

    StudioDashboardMetricsDto GetDashboardMetrics(string branchId);
    IReadOnlyList<PeriodCustomerComparisonDto> GetCustomerPeriodComparisons(string branchId, bool byQuarter = false);
    string ExportReportCsv(string branchId, string reportType);
}

