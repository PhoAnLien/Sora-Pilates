// Đã tách toàn bộ thực thể chuẩn Code-First sang các file chuyên biệt theo từng phân hệ trong thư mục Entities/:
// 1. BaseEntities.cs                       (BaseEntity, AuditableEntity, EncryptedPiiFieldAttribute, DomainException)
// 2. StudioAndAuthEntities.cs              (Branch, Room, UserAccount, AuditLogEntry)
// 3. CrmEntities.cs                        (Member, MemberNoteItem, HealthProfile, ElectronicWaiver, Lead)
// 4. PackageEntities.cs                    (PackageDefinition, MemberPackage, SessionLedgerEntry)
// 5. BookingEntities.cs                    (ClassSession, Booking, WaitlistEntry)
// 6. PaymentAndVoucherEntities.cs          (Voucher, VoucherRedemption, PackageRegistrationOrder, PaymentTransaction, RefundRequest, CashierShiftClose)
// 7. InstructorAndPayrollEntities.cs       (Instructor, SubstituteTeachingRequest, TimesheetEntry, PayrollPeriod, PayrollAdjustmentLine)
// 8. NotificationRatingAndReportEntities.cs(NotificationTemplate, NotificationLog, ClassRating, RatingFollowUp, ReportSnapshot)
namespace PilatesStudio.Domain.Entities;
