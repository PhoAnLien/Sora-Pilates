using System.Net;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Domain.Rules;
using PilatesStudio.Infrastructure.Persistence;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Kho dữ liệu In-Memory dùng chung (Singleton), có khóa đồng bộ (SyncLock) để đảm bảo
/// thao tác đặt chỗ nguyên tử (atomic), không overbooking và đồng bộ write-through xuống kho bền vững.
/// </summary>
public sealed class InMemoryStudioStore
{
    private IStudioPersistenceNotifier? _persistence;
    private bool _suppressPersistence;
    private readonly object _auditFileLock = new();

    public string AuditLogFilePath { get; } = Path.Combine(AppContext.BaseDirectory, "logs", "sora-audit-log.txt");

    public object SyncLock { get; } = new();
    public event Action? OnStoreChanged;

    public void NotifyStoreChanged()
    {
        try { OnStoreChanged?.Invoke(); } catch { }
    }

    public void AttachPersistence(IStudioPersistenceNotifier? persistence) => _persistence = persistence;
    public void SetPersistenceSuppressed(bool suppressed) => _suppressPersistence = suppressed;

    public void AppendAuditLog(AuditLogEntry entry)
    {
        AuditLogs.Add(entry);
        try
        {
            var dir = Path.GetDirectoryName(AuditLogFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var tsVn = entry.TimestampUtc.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd HH:mm:ss zzz");
            var line = $"[{tsVn}] [{entry.ActorRole}] {entry.ActorName} | {entry.Action} | {entry.EntityType}:{entry.EntityId} | Lý do: {entry.Reason} | Trước: {entry.BeforeValue} -> Sau: {entry.AfterValue}{Environment.NewLine}";
            lock (_auditFileLock)
            {
                File.AppendAllText(AuditLogFilePath, line, System.Text.Encoding.UTF8);
            }
        }
        catch
        {
            // Không làm gián đoạn nghiệp vụ nếu hệ thống tệp tạm thời chỉ đọc
        }
    }

    public string ExportAuditLogTxt()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("========================================================================");
        sb.AppendLine("          SORA PILATES & YOGA - NHẬT KÝ HỆ THỐNG (AUDIT LOG)            ");
        sb.AppendLine($"Xuất lúc: {DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy HH:mm:ss} (UTC+7)");
        sb.AppendLine("========================================================================");
        sb.AppendLine();

        List<AuditLogEntry> snapshot;
        lock (SyncLock)
        {
            snapshot = AuditLogs.OrderByDescending(a => a.TimestampUtc).ToList();
        }

        if (snapshot.Count == 0)
        {
            sb.AppendLine("(Chưa có bản ghi nhật ký nào)");
            return sb.ToString();
        }

        foreach (var entry in snapshot)
        {
            var tsVn = entry.TimestampUtc.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss");
            sb.AppendLine($"[{tsVn}] [{entry.ActorRole}] {entry.ActorName}");
            sb.AppendLine($"  Hành động : {entry.Action} ({entry.EntityType}: {entry.EntityId})");
            sb.AppendLine($"  Lý do     : {entry.Reason}");
            sb.AppendLine($"  Thay đổi  : {entry.BeforeValue}  -->  {entry.AfterValue}");
            sb.AppendLine("------------------------------------------------------------------------");
        }

        return sb.ToString();
    }

    public void MarkChanged(params string[] collections)
    {
        if (!_suppressPersistence && _persistence is not null && collections.Length > 0)
        {
            _persistence.EnqueueCollectionsSync(this, collections);
        }
        NotifyStoreChanged();
    }

    public void MarkDeleted(string collectionName, string documentId)
    {
        if (!_suppressPersistence && _persistence is not null && !string.IsNullOrWhiteSpace(documentId))
        {
            _persistence.EnqueueDocumentDelete(collectionName, documentId);
        }
        NotifyStoreChanged();
    }

    /// <summary>
    /// Kiểm tra và thu hồi toàn bộ số buổi còn dư của các gói đã hết hạn mà không được bảo lưu.
    /// </summary>
    public int ExpireOverduePackages(DateOnly today)
    {
        var expiredCount = 0;
        lock (SyncLock)
        {
            foreach (var pkg in MemberPackages)
            {
                if (!pkg.IsFrozen && pkg.RemainingSessions > 0 && today > pkg.ExpiryDate)
                {
                    var lostSessions = pkg.RemainingSessions;
                    pkg.RemainingSessions = 0;
                    SessionLedger.Add(new SessionLedgerEntry
                    {
                        MemberId = pkg.MemberId,
                        MemberPackageId = pkg.Id,
                        TransactionType = SessionTransactionType.Expire,
                        DeltaSessions = -lostSessions,
                        ReferenceId = pkg.Id,
                        Reason = $"Gói hết hạn ngày {pkg.ExpiryDate:dd/MM/yyyy} (không bảo lưu) – Hủy {lostSessions} buổi còn dư",
                        PerformedBy = "Hệ thống",
                        CreatedAtUtc = new DateTimeOffset(pkg.ExpiryDate.ToDateTime(new TimeOnly(23, 59)), TimeSpan.FromHours(7)).ToUniversalTime()
                    });
                    expiredCount++;
                }
            }
        }

        if (expiredCount > 0)
        {
            MarkChanged("memberPackages", "sessionLedger");
        }
        return expiredCount;
    }
    public List<Branch> Branches { get; } = new();
    public List<Room> Rooms { get; } = new();
    public List<Instructor> Instructors { get; } = new();
    public List<Member> Members { get; } = new();
    public List<UserAccount> UserAccounts { get; } = new();
    public List<Lead> Leads { get; } = new();
    public List<PackageDefinition> PackageDefinitions { get; } = new();
    public List<MemberPackage> MemberPackages { get; } = new();
    public List<SessionLedgerEntry> SessionLedger { get; } = new();
    public List<ClassSession> Sessions { get; } = new();
    public List<Booking> Bookings { get; } = new();
    public List<WaitlistEntry> Waitlist { get; } = new();
    public List<AuditLogEntry> AuditLogs { get; } = new();
    public List<Voucher> Vouchers { get; } = new();
    public List<StudioPromotion> StudioPromotions { get; } = new();
    public List<VoucherRedemption> VoucherRedemptions { get; } = new();
    public List<ClassRating> ClassRatings { get; } = new();
    public List<RatingFollowUp> RatingFollowUps { get; } = new();
    public List<NewsArticle> NewsArticles { get; } = new();
    public List<MonthlyCustomerCohort> CustomerCohorts { get; } = new();
    public List<PackageRegistrationOrder> RegistrationOrders { get; } = new();
    public List<PaymentTransaction> Payments { get; } = new();
    public List<BankTransactionRecord> BankTransactions { get; } = new();
    public List<RefundRequest> RefundRequests { get; } = new();

    public void RecalculateMemberDebt(string memberId)
    {
        if (string.IsNullOrWhiteSpace(memberId)) return;
        var member = Members.FirstOrDefault(m => m.Id == memberId);
        if (member is null) return;

        member.TotalDebtVnd = RegistrationOrders
            .Where(o => o.MemberId == memberId
                && o.Status is RegistrationPaymentStatus.PartiallyPaidDebt or RegistrationPaymentStatus.PaidFull
                && o.DebtAmountVnd > 0)
            .Sum(o => o.DebtAmountVnd);
    }

    /// <summary>
    /// Khởi tạo lịch sử lần thu (payments) 1 lần cho các phiếu cũ đã thanh toán trước khi tách sổ payments,
    /// đồng thời đồng bộ lại TotalDebtVnd cho toàn bộ học viên.
    /// </summary>
    public void EnsurePaymentLedgerBackfilled()
    {
        lock (SyncLock)
        {
            var existingOrderIds = new HashSet<string>(Payments.Select(p => p.RegistrationOrderId), StringComparer.OrdinalIgnoreCase);
            var addedAny = false;
            foreach (var order in RegistrationOrders)
            {
                if (order.PaidAmountVnd <= 0 || order.Status == RegistrationPaymentStatus.Voided) continue;
                if (existingOrderIds.Contains(order.Id)) continue;

                var memberName = Members.FirstOrDefault(m => m.Id == order.MemberId)?.FullName ?? order.MemberId;
                var vnTime = order.CreatedAtUtc.ToOffset(TimeSpan.FromHours(7));
                Payments.Add(new PaymentTransaction
                {
                    Id = $"PAY-HIST-{order.Id}",
                    RegistrationOrderId = order.Id,
                    BranchId = order.BranchId,
                    MemberId = order.MemberId,
                    MemberNameSnapshot = memberName,
                    PackageNameSnapshot = order.PackageName,
                    MonthKey = vnTime.ToString("yyyy-MM"),
                    AmountVnd = order.PaidAmountVnd,
                    Method = order.PrimaryMethod,
                    ReferenceCode = order.BankReferenceCode,
                    Note = "Chuyển đổi từ lịch sử phiếu thu cũ",
                    IsReconciled = order.IsReconciledWithBank,
                    CollectedBy = string.IsNullOrWhiteSpace(order.CreatedBy) ? "Hệ thống" : order.CreatedBy,
                    PaidAtUtc = order.CreatedAtUtc
                });
                addedAny = true;
            }

            foreach (var member in Members)
            {
                RecalculateMemberDebt(member.Id);
            }

            if (addedAny)
            {
                Payments.Sort((a, b) => b.PaidAtUtc.CompareTo(a.PaidAtUtc));
            }
        }
    }
    public List<CashierShiftClose> ShiftClosures { get; } = new();
    public List<TimesheetEntry> Timesheets { get; } = new();
    public List<SubstituteTeachingRequest> SubstituteRequests { get; } = new();
    public List<PayrollPeriod> PayrollPeriods { get; } = new();
    public List<PayrollAdjustmentLine> PayrollAdjustments { get; } = new();
    public List<NotificationTemplate> NotificationTemplates { get; } = new();
    public List<NotificationLog> NotificationLogs { get; } = new();
    public List<StaffAlertItem> StaffAlerts { get; } = new();
    public List<FaceIdDevice> FaceIdDevices { get; } = new();
    public List<MemberFaceProfile> MemberFaceProfiles { get; } = new();
    public List<FaceIdCheckInLog> FaceIdCheckInLogs { get; } = new();
    public HashSet<string> ProcessedIdempotencyKeys { get; } = new();
    public List<DateOnly> Holidays { get; } = new()
    {
        new DateOnly(2026, 12, 2),  // Ngày nghỉ lễ giả lập trong chuỗi 4 tuần để test nghiệm thu bỏ qua ngày lễ
        new DateOnly(2027, 1, 1)
    };

    public InMemoryStudioStore(bool seedSampleData = true)
    {
        if (seedSampleData)
        {
            SeedInitialData();
        }
        else
        {
            SeedMinimalStructure();
        }
    }

    /// <summary>
    /// Chỉ khởi tạo khung cấu trúc cố định (1 chi nhánh + 4 phòng tập). Không nạp bất kỳ dữ liệu mẫu nào (user, học viên, HLV, gói tập, lịch lớp).
    /// </summary>
    private void SeedMinimalStructure()
    {
        Branches.Add(new Branch
        {
            Id = "br-hcm-01",
            Name = "SORA Pilates & Yoga",
            Address = "P20 Đường D4, Trấn Biên, Biên Hòa",
            Phone = "0925251779"
        });

        Rooms.AddRange(new[]
        {
            new Room { Id = "rm-01", BranchId = "br-hcm-01", Name = "Phòng 1", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-02", BranchId = "br-hcm-01", Name = "Phòng 2", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-03", BranchId = "br-hcm-01", Name = "Phòng 3", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-04", BranchId = "br-hcm-01", Name = "Phòng 4", ReformerCapacity = 6, HasMatArea = true }
        });
    }

    private void SeedInitialData()
    {
        var realNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        var baseNow = new DateTimeOffset(realNow.Year, realNow.Month, realNow.Day, 15, 0, 0, TimeSpan.FromHours(7));

        Branches.AddRange(new[]
        {
            new Branch { Id = "br-hcm-01", Name = "Sora Pilates – Thảo Điền (Q.2)", Address = "18 Xuân Thủy, Thảo Điền, TP. Thủ Đức", Phone = "028 3899 6868" }
        });

        Rooms.AddRange(new[]
        {
            new Room { Id = "rm-01", BranchId = "br-hcm-01", Name = "Phòng 1", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-02", BranchId = "br-hcm-01", Name = "Phòng 2", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-03", BranchId = "br-hcm-01", Name = "Phòng 3", ReformerCapacity = 6, HasMatArea = true },
            new Room { Id = "rm-04", BranchId = "br-hcm-01", Name = "Phòng 4", ReformerCapacity = 6, HasMatArea = true }
        });

        Instructors.AddRange(new[]
        {
            new Instructor
            {
                Id = "ins-01", BranchId = "br-hcm-01", FullName = "HLV Vũ Hoàng Yến", Phone = "0903 111 222", Email = "yen.vu@sorapilates.vn",
                Certifications = "BASI Comprehensive, Pre/Post-natal Pilates", Bio = "8 năm kinh nghiệm Reformer & phục hồi cột sống.",
                Specialties = new() { ClassType.ReformerGroup, ClassType.Private, ClassType.SemiPrivate, ClassType.Trial },
                BaseRatePerSessionVnd = 450_000, AssistantRateVnd = 200_000, PrivateCommissionPercent = 35
            },
            new Instructor
            {
                Id = "ins-02", BranchId = "br-hcm-01", FullName = "HLV Phạm Gia Hân", Phone = "0903 222 333", Email = "han.pham@sorapilates.vn",
                Certifications = "Polestar Pilates Studio & Mat", Bio = "Chuyên lớp Reformer Intermediate/Advanced & Mat Flow.",
                Specialties = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.Private, ClassType.SemiPrivate },
                BaseRatePerSessionVnd = 420_000, AssistantRateVnd = 180_000, PrivateCommissionPercent = 30
            },
            new Instructor
            {
                Id = "ins-03", BranchId = "br-hcm-01", FullName = "HLV Đỗ Minh Tuấn", Phone = "0903 333 444", Email = "tuan.do@sorapilates.vn",
                Certifications = "Balanced Body Reformer, Rehab Specialist", Bio = "Chuyên gia phục hồi chấn thương thể thao & core stability.",
                Specialties = new() { ClassType.ReformerGroup, ClassType.Private, ClassType.SemiPrivate, ClassType.Trial },
                BaseRatePerSessionVnd = 480_000, AssistantRateVnd = 200_000, PrivateCommissionPercent = 40,
                OffDays = new() { DayOfWeek.Sunday }
            },
            new Instructor
            {
                Id = "ins-04", BranchId = "br-hcm-01", FullName = "HLV Lê Phương Thảo", Phone = "0903 444 555", Email = "thao.le@sorapilates.vn",
                Certifications = "STOTT Pilates Reformer", Bio = "Năng lượng tích cực, phù hợp người mới bắt đầu (Beginner & Trial).",
                Specialties = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.Trial },
                BaseRatePerSessionVnd = 380_000, AssistantRateVnd = 180_000, PrivateCommissionPercent = 25
            }
        });

        PackageDefinitions.AddRange(new[]
        {
            new PackageDefinition { Id = "pkg-11-10", Name = "Gói 1-1 Private VIP (10 buổi)", Type = PackageType.PrivatePack, Format = ClassFormat.OneToOne, TotalSessions = 10, ValidityDays = 90, PriceVnd = 12_000_000, AllowedClassTypes = new() { ClassType.Private, ClassType.ReformerGroup } },
            new PackageDefinition { Id = "pkg-12-10", Name = "Gói 1-2 Duo (8 buổi / 1 tháng)", Type = PackageType.SessionPack, Format = ClassFormat.OneToTwo, TotalSessions = 8, ValidityDays = 30, PriceVnd = 6_400_000, AllowedClassTypes = new() { ClassType.SemiPrivate, ClassType.ReformerGroup } },
            new PackageDefinition { Id = "pkg-12-20", Name = "Gói 1-2 Duo (12 buổi / 1 tháng)", Type = PackageType.SessionPack, Format = ClassFormat.OneToTwo, TotalSessions = 12, ValidityDays = 30, PriceVnd = 9_000_000, AllowedClassTypes = new() { ClassType.SemiPrivate, ClassType.ReformerGroup } },
            new PackageDefinition { Id = "pkg-14-10", Name = "Gói 1-4 Nhóm nhỏ (8 buổi / 1 tháng)", Type = PackageType.SessionPack, Format = ClassFormat.OneToFour, TotalSessions = 8, ValidityDays = 30, PriceVnd = 3_600_000, AllowedClassTypes = new() { ClassType.ReformerGroup, ClassType.Mat } },
            new PackageDefinition { Id = "pkg-14-month", Name = "Gói 1-4 Nhóm nhỏ (12 buổi / 1 tháng)", Type = PackageType.Monthly, Format = ClassFormat.OneToFour, TotalSessions = 12, ValidityDays = 30, PriceVnd = 4_800_000, AllowedClassTypes = new() { ClassType.ReformerGroup, ClassType.Mat } },
            new PackageDefinition { Id = "pkg-14-20", Name = "Gói 1-4 Nhóm nhỏ (20 buổi / 1 tháng)", Type = PackageType.SessionPack, Format = ClassFormat.OneToFour, TotalSessions = 20, ValidityDays = 30, PriceVnd = 7_500_000, AllowedClassTypes = new() { ClassType.ReformerGroup, ClassType.Mat } },
            new PackageDefinition { Id = "pkg-trial", Name = "Buổi Tập Thử 1-4 (1 buổi)", Type = PackageType.Trial, Format = ClassFormat.OneToFour, TotalSessions = 1, ValidityDays = 14, PriceVnd = 250_000, AllowedClassTypes = new() { ClassType.Trial, ClassType.ReformerGroup } }
        });

        var sampleMembers = new (string Id, string Name, string Phone, List<string> Tags, bool HealthWarn, string HealthDetail, string InsNote, int Credits1, int DaysExp1, int Credits2, int TenureDaysSeed)[]
        {
            ("mem-01", "Nguyễn Lan Anh", "0912 345 678", new() { "VIP", "Bầu 5 tháng" }, true, "Thai kỳ tuần 20, tránh nằm ngửa lâu sau tuần 16, không gập bụng sâu.", "Hỗ trợ lò xo nhẹ, dùng wedge kê lưng.", 8, 22, 8, 210),
            ("mem-02", "Trần Bảo Ngọc", "0918 222 111", new() { "Chấn thương lưng" }, true, "Thoát vị đĩa đệm L4-L5 nhẹ (đã ổn định), bác sĩ cho phép tập Pilates phục hồi.", "Tránh flexion có tải nặng, ưu tiên neutral spine.", 8, 24, 0, 165),
            ("mem-03", "Lê Khánh Linh", "0909 888 777", new() { "Buổi sáng" }, false, "Sức khỏe bình thường, mục tiêu săn chắc cơ bụng và cải thiện tư thế.", "Học viên tập tốt, có thể nâng độ khó.", 12, 26, 8, 195),
            ("mem-04", "Phạm Minh Châu", "0938 777 666", new() { "VIP" }, false, "Không có bệnh nền.", "Thích tập máy góc gần gương.", 10, 65, 0, 245),
            ("mem-05", "Hoàng Thanh Trúc", "0977 555 444", new() { "Mới" }, false, "Đau mỏi cổ vai gáy do ngồi văn phòng.", "Cần hướng dẫn kỹ hơi thở xương sườn.", 8, 27, 0, 14),
            ("mem-06", "Võ Ngọc Đan", "0966 444 333", new() { "Cổ vai gáy" }, true, "Thoái hóa đốt sống cổ C5-C6 nhẹ.", "Không làm động tác rollover / shoulder stand.", 8, 20, 0, 118),
            ("mem-07", "Đặng Bảo Trâm", "0944 333 222", new() { "Sau sinh" }, true, "Sau sinh mổ 7 tháng, tách cơ bụng thẳng 2 ngón tay.", "Kiểm tra kích hoạt cơ ngang bụng (TVA) trước mỗi bài.", 8, 25, 0, 96),
            ("mem-08", "Bùi Thảo Tiên", "0922 111 000", new() { "VIP" }, false, "Sức khỏe tốt.", "Tập đều thứ 2-4-6.", 12, 23, 8, 180),
            ("mem-09", "Đinh Hà My", "0911 999 888", new() { "Buổi tối" }, false, "Sức khỏe tốt.", "Học viên chăm chỉ.", 8, 19, 0, 72),
            ("mem-10", "Ngô Phương Vy", "0988 123 456", new() { "Mới" }, false, "Huyết áp thấp nhẹ khi đổi tư thế đột ngột.", "Nhắc học viên ngồi dậy từ từ.", 3, -1, 0, 35),
            ("mem-11", "Lý Thanh Hà", "0971 234 567", new() { "Thường xuyên" }, false, "Sức khỏe tốt.", "", 10, 28, 0, 88),
            ("mem-12", "Trương Mỹ Duyên", "0932 345 678", new() { "Thường xuyên" }, false, "Sức khỏe tốt.", "", 8, 18, 0, 62)
        };

        var sources = new[] { "Facebook", "Instagram", "TikTok", "Zalo", "Giới thiệu", "Website", "Vãng lai" };
        var idx = 0;
        foreach (var m in sampleMembers)
        {
            idx++;
            var memberStatus = m.Id switch
            {
                "mem-01" => MemberStatus.Expiring,
                "mem-05" => MemberStatus.Trial,
                "mem-11" => MemberStatus.Frozen,
                "mem-12" => MemberStatus.Inactive,
                _ => MemberStatus.Active
            };
            var lastAttended = m.Id == "mem-12"
                ? DateOnly.FromDateTime(baseNow.AddDays(-42).DateTime)
                : DateOnly.FromDateTime(baseNow.AddDays(-(idx % 6)).DateTime);

            var memberEntity = new Member
            {
                Id = m.Id,
                BranchId = "br-hcm-01",
                FullName = m.Name,
                Phone = m.Phone,
                Email = $"{m.Id}@gmail.com",
                BirthDate = new DateOnly(1990 + (idx % 10), (idx % 12) + 1, 15),
                EmergencyContact = $"Người thân {m.Name} (0908 000 11{idx % 9})",
                Status = memberStatus,
                Source = sources[idx % sources.Length],
                PreferredInstructorId = idx % 2 == 0 ? "ins-01" : "ins-02",
                LastAttendedDate = lastAttended,
                Tags = m.Tags,
                HasHealthWarning = m.HealthWarn,
                SensitiveHealthInfoEncrypted = m.HealthDetail,
                InstructorNotes = m.InsNote,
                InternalNotes = "Hội viên ưu tiên khung giờ chiều tối.",
                WaiverSigned = m.Id != "mem-05",
                WaiverSignedAt = m.Id != "mem-05" ? baseNow.AddDays(-m.TenureDaysSeed) : null,
                HadTrialSession = m.Id == "mem-05",
                CreatedAtUtc = baseNow.AddDays(-m.TenureDaysSeed).ToUniversalTime()
            };
            if (!string.IsNullOrWhiteSpace(m.InsNote))
            {
                memberEntity.NoteTimeline.Add(new MemberNoteItem
                {
                    Content = m.InsNote,
                    IsForInstructor = true,
                    CreatedBy = "HLV Vũ Hoàng Yến",
                    CreatedAtUtc = baseNow.AddDays(-10).ToUniversalTime()
                });
            }
            memberEntity.NoteTimeline.Add(new MemberNoteItem
            {
                Content = "Chăm sóc định kỳ: Học viên hài lòng với phòng tập và giáo án.",
                IsForInstructor = false,
                CreatedBy = "Trần Ngọc Ánh (Nhân viên)",
                CreatedAtUtc = baseNow.AddDays(-3).ToUniversalTime()
            });
            Members.Add(memberEntity);

            var pkg1Format = m.Id switch
            {
                "mem-04" => ClassFormat.OneToOne,
                "mem-02" or "mem-07" => ClassFormat.OneToTwo,
                _ => ClassFormat.OneToFour
            };
            var pkg1DefId = pkg1Format switch
            {
                ClassFormat.OneToOne => "pkg-11-10",
                ClassFormat.OneToTwo => "pkg-12-10",
                _ => "pkg-14-10"
            };
            var pkg1Name = pkg1Format switch
            {
                ClassFormat.OneToOne => "Gói 1-1 Private VIP (10 buổi)",
                ClassFormat.OneToTwo => "Gói 1-2 Duo (8 buổi / 1 tháng)",
                _ => m.Credits2 > 0 ? "Gói 1-4 Nhóm nhỏ (12 buổi / 1 tháng)" : "Gói 1-4 Nhóm nhỏ (8 buổi / 1 tháng)"
            };

            var pkg1Id = $"mp-{m.Id}-a";
            var pkgPurchased = DateOnly.FromDateTime(baseNow.AddDays(m.DaysExp1 - 30).DateTime);
            MemberPackages.Add(new MemberPackage
            {
                Id = pkg1Id,
                MemberId = m.Id,
                PackageDefinitionId = pkg1DefId,
                PackageName = pkg1Name,
                PackageType = pkg1Format == ClassFormat.OneToOne ? PackageType.PrivatePack : PackageType.SessionPack,
                Format = pkg1Format,
                TotalSessions = m.Credits1,
                RemainingSessions = m.Credits1,
                PurchasedDate = pkgPurchased,
                ActivatedDate = pkgPurchased,
                ExpiryDate = DateOnly.FromDateTime(baseNow.AddDays(m.DaysExp1).DateTime),
                AllowedClassTypes = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.SemiPrivate, ClassType.Private, ClassType.Trial }
            });
            SessionLedger.Add(new SessionLedgerEntry
            {
                MemberId = m.Id,
                MemberPackageId = pkg1Id,
                TransactionType = SessionTransactionType.Purchase,
                DeltaSessions = m.Credits1,
                ReferenceId = $"ORD-{m.Id.ToUpper()}",
                Reason = $"Đăng ký {pkg1Name}",
                PerformedBy = "Hệ thống",
                CreatedAtUtc = baseNow.AddDays(m.DaysExp1 - 30).ToUniversalTime()
            });

            // Nếu học viên có gói thứ 2 (gói 1-2 thời hạn 1 tháng)
            if (m.Credits2 > 0)
            {
                var pkg2Id = $"mp-{m.Id}-b";
                MemberPackages.Add(new MemberPackage
                {
                    Id = pkg2Id,
                    MemberId = m.Id,
                    PackageDefinitionId = "pkg-12-10",
                    PackageName = "Gói 1-2 Duo (8 buổi / 1 tháng)",
                    PackageType = PackageType.SessionPack,
                    Format = ClassFormat.OneToTwo,
                    TotalSessions = m.Credits2,
                    RemainingSessions = m.Credits2,
                    PurchasedDate = DateOnly.FromDateTime(baseNow.AddDays(-5).DateTime),
                    ActivatedDate = DateOnly.FromDateTime(baseNow.AddDays(-5).DateTime),
                    ExpiryDate = DateOnly.FromDateTime(baseNow.AddDays(25).DateTime),
                    AllowedClassTypes = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.SemiPrivate, ClassType.Private }
                });
                SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = m.Id,
                    MemberPackageId = pkg2Id,
                    TransactionType = SessionTransactionType.Purchase,
                    DeltaSessions = m.Credits2,
                    ReferenceId = $"ORD-{m.Id.ToUpper()}-2",
                    Reason = "Đăng ký Gói 1-2 Duo (8 buổi / 1 tháng)",
                    PerformedBy = "Trần Ngọc Ánh (Nhân viên)",
                    CreatedAtUtc = baseNow.AddDays(-5).ToUniversalTime()
                });
            }
        }

        var today = DateOnly.FromDateTime(realNow.DateTime);

        // Thu hồi tự động ngay các gói hết hạn từ hôm qua (ví dụ mem-10 hết tháng không bảo lưu)
        ExpireOverduePackages(today);

        // Seed lịch lớp sẵn trong 30 ngày cho cả 1-4 và 1-2 (để học viên chọn lớp trực tiếp theo số buổi)
        var sCompleted = CreateSeedSession("ses-01", "br-hcm-01", "rm-01", "Reformer 1-4 Sáng Sớm", "Reformer Morning Flow",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.AllLevels, today.AddDays(-1), new TimeOnly(8, 0), 55, "ins-01", 4, 2);
        Sessions.Add(sCompleted);

        var sInProgress = CreateSeedSession("ses-02", "br-hcm-01", "rm-02", "Mat & Core 1-4 Căn bản", "Mat & Core Alignment",
            ClassType.Mat, ClassFormat.OneToFour, ClassLevel.Beginner, today, new TimeOnly(14, 30), 55, "ins-02", 4, 2);
        Sessions.Add(sInProgress);

        var sTonightBooked = CreateSeedSession("ses-03", "br-hcm-01", "rm-01", "Reformer 1-4 Săn chắc", "Reformer Sculpt & Tone",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.Intermediate, today, new TimeOnly(18, 0), 55, "ins-01", 4, 2);
        Sessions.Add(sTonightBooked);

        var sLowAttendance = CreateSeedSession("ses-04", "br-hcm-01", "rm-03", "Reformer 1-2 Mẹ bầu & Nhẹ nhàng", "Pre-natal Duo 1-2",
            ClassType.SemiPrivate, ClassFormat.OneToTwo, ClassLevel.Beginner, today, new TimeOnly(19, 15), 55, "ins-04", 2, 1, tags: new() { "Bà bầu", "1-2 Duo" });
        Sessions.Add(sLowAttendance);

        var sTomorrowBurst = CreateSeedSession("ses-05", "br-hcm-01", "rm-01", "Reformer 1-4 Cơ bản", "Reformer 1-4 Beginner",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.Beginner, today.AddDays(1), new TimeOnly(9, 0), 55, "ins-01", 4, 2);
        Sessions.Add(sTomorrowBurst);

        var sTomorrowFull = CreateSeedSession("ses-06", "br-hcm-01", "rm-02", "Reformer 1-4 Đốt mỡ Core", "Reformer Core Burn",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.Intermediate, today.AddDays(1), new TimeOnly(17, 30), 55, "ins-02", 4, 2);
        Sessions.Add(sTomorrowFull);

        var sFridayPrivate = CreateSeedSession("ses-07", "br-hcm-01", "rm-03", "Private 1-1 Phục hồi cột sống", "Private Rehab 1-1",
            ClassType.Private, ClassFormat.OneToOne, ClassLevel.AllLevels, today.AddDays(2), new TimeOnly(10, 0), 55, "ins-03", 1, 1, freeCancelHours: 12);
        Sessions.Add(sFridayPrivate);

        var sSatDuoOpen = CreateSeedSession("ses-08", "br-hcm-01", "rm-03", "Reformer 1-2 Chỉnh tư thế & Core", "Reformer Duo 1-2",
            ClassType.SemiPrivate, ClassFormat.OneToTwo, ClassLevel.Intermediate, today.AddDays(3), new TimeOnly(18, 0), 55, "ins-01", 2, 1, freeCancelHours: 12);
        Sessions.Add(sSatDuoOpen);

        var sSun14Open = CreateSeedSession("ses-09", "br-hcm-01", "rm-01", "Reformer 1-4 Thư giãn Cuối tuần", "Sunday Reformer 1-4",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.AllLevels, today.AddDays(4), new TimeOnly(9, 0), 55, "ins-02", 4, 2);
        Sessions.Add(sSun14Open);

        var sSun11Open = CreateSeedSession("ses-10", "br-hcm-01", "rm-03", "Private 1-1 Trị liệu chuyên sâu", "Private 1-1 Spine Care",
            ClassType.Private, ClassFormat.OneToOne, ClassLevel.AllLevels, today.AddDays(4), new TimeOnly(15, 0), 55, "ins-03", 1, 1, freeCancelHours: 12);
        Sessions.Add(sSun11Open);

        var sMon14Open = CreateSeedSession("ses-12", "br-hcm-01", "rm-02", "Reformer 1-4 Cân bằng & Dẻo dai", "Reformer 1-4 Sculpt",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.Intermediate, today.AddDays(5), new TimeOnly(18, 0), 55, "ins-01", 4, 2);
        Sessions.Add(sMon14Open);

        var sTue12Open = CreateSeedSession("ses-13", "br-hcm-01", "rm-01", "Reformer 1-2 Giãn cơ buổi tối", "Reformer 1-2 Duo",
            ClassType.SemiPrivate, ClassFormat.OneToTwo, ClassLevel.Beginner, today.AddDays(6), new TimeOnly(19, 0), 55, "ins-04", 2, 1);
        Sessions.Add(sTue12Open);

        var sDraft = CreateSeedSession("ses-11", "br-hcm-01", "rm-01", "Workshop 1-4: Hơi thở & Sàn chậu", "Pelvic Floor Workshop",
            ClassType.Mat, ClassFormat.OneToFour, ClassLevel.AllLevels, today.AddDays(5), new TimeOnly(10, 0), 60, "ins-04", 4, 2);
        sDraft.IsDraft = true;
        Sessions.Add(sDraft);

        // Mở lịch cố định lớp 1-4 và lớp 1-2 xuyên suốt 1 tháng (30 ngày) để học viên chọn lớp trực tiếp theo số buổi
        var fixedSeq = 14;
        for (var offset = 1; offset <= 30; offset++)
        {
            var d = today.AddDays(offset);
            var dow = d.DayOfWeek;
            if (dow is DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday)
            {
                var slotStart = new DateTimeOffset(d.ToDateTime(new TimeOnly(18, 0)), TimeSpan.FromHours(7));
                var occupied = Sessions.Any(s => !s.IsCancelled && (s.RoomId == "rm-01" || s.InstructorId == "ins-01")
                    && slotStart < s.EndTime.AddMinutes(10) && slotStart.AddMinutes(55) > s.StartTime.AddMinutes(-10));
                if (!occupied)
                {
                    Sessions.Add(CreateSeedSession($"ses-{fixedSeq++:D2}", "br-hcm-01", "rm-01",
                        "Reformer 1-4 Buổi tối (18:00)", "Fixed Reformer 1-4 Evening",
                        ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.AllLevels,
                        d, new TimeOnly(18, 0), 55, "ins-01", 4, 2));
                }

                // Lớp 1-2 vào T2-T4-T6 lúc 17:15 tại VIP Suite
                var slotDuoStart = new DateTimeOffset(d.ToDateTime(new TimeOnly(17, 15)), TimeSpan.FromHours(7));
                var occupiedDuo = Sessions.Any(s => !s.IsCancelled && (s.RoomId == "rm-03" || s.InstructorId == "ins-04")
                    && slotDuoStart < s.EndTime.AddMinutes(10) && slotDuoStart.AddMinutes(55) > s.StartTime.AddMinutes(-10));
                if (!occupiedDuo)
                {
                    Sessions.Add(CreateSeedSession($"ses-{fixedSeq++:D2}", "br-hcm-01", "rm-03",
                        "Reformer 1-2 Duo Chiều (17:15)", "Duo Reformer 1-2 Afternoon",
                        ClassType.SemiPrivate, ClassFormat.OneToTwo, ClassLevel.AllLevels,
                        d, new TimeOnly(17, 15), 55, "ins-04", 2, 1));
                }
            }
            if (dow is DayOfWeek.Tuesday or DayOfWeek.Thursday or DayOfWeek.Saturday)
            {
                var slotStart = new DateTimeOffset(d.ToDateTime(new TimeOnly(9, 0)), TimeSpan.FromHours(7));
                var occupied = Sessions.Any(s => !s.IsCancelled && (s.RoomId == "rm-02" || s.InstructorId == "ins-02")
                    && slotStart < s.EndTime.AddMinutes(10) && slotStart.AddMinutes(55) > s.StartTime.AddMinutes(-10));
                if (!occupied)
                {
                    Sessions.Add(CreateSeedSession($"ses-{fixedSeq++:D2}", "br-hcm-01", "rm-02",
                        "Reformer 1-4 Buổi sáng (09:00)", "Fixed Reformer 1-4 Morning",
                        ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.Beginner,
                        d, new TimeOnly(9, 0), 55, "ins-02", 4, 2));
                }

                // Lớp 1-2 vào T3-T5-T7 lúc 19:00 tại VIP Suite
                var slotDuoEve = new DateTimeOffset(d.ToDateTime(new TimeOnly(19, 0)), TimeSpan.FromHours(7));
                var occupiedDuoEve = Sessions.Any(s => !s.IsCancelled && (s.RoomId == "rm-03" || s.InstructorId == "ins-04")
                    && slotDuoEve < s.EndTime.AddMinutes(10) && slotDuoEve.AddMinutes(55) > s.StartTime.AddMinutes(-10));
                if (!occupiedDuoEve)
                {
                    Sessions.Add(CreateSeedSession($"ses-{fixedSeq++:D2}", "br-hcm-01", "rm-03",
                        "Reformer 1-2 Duo Tối (19:00)", "Duo Reformer 1-2 Evening",
                        ClassType.SemiPrivate, ClassFormat.OneToTwo, ClassLevel.Intermediate,
                        d, new TimeOnly(19, 0), 55, "ins-04", 2, 1));
                }
            }
            if (dow == DayOfWeek.Sunday)
            {
                var slotStart = new DateTimeOffset(d.ToDateTime(new TimeOnly(9, 0)), TimeSpan.FromHours(7));
                var occupied = Sessions.Any(s => !s.IsCancelled && (s.RoomId == "rm-01" || s.InstructorId == "ins-02")
                    && slotStart < s.EndTime.AddMinutes(10) && slotStart.AddMinutes(55) > s.StartTime.AddMinutes(-10));
                if (!occupied)
                {
                    Sessions.Add(CreateSeedSession($"ses-{fixedSeq++:D2}", "br-hcm-01", "rm-01",
                        "Reformer 1-4 Chủ Nhật (09:00)", "Fixed Reformer 1-4 Sunday",
                        ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.AllLevels,
                        d, new TimeOnly(9, 0), 55, "ins-02", 4, 2));
                }
            }
        }

        // Bổ sung một số buổi đã hoàn thành trong 2 tháng qua để tính thâm niên & số buổi đã tập thực tế cho màn Học viên gắn bó lâu dài
        var historySeeds = new (string MemberId, int Count, ClassFormat Format)[]
        {
            ("mem-01", 16, ClassFormat.OneToFour),
            ("mem-02", 11, ClassFormat.OneToTwo),
            ("mem-03", 14, ClassFormat.OneToFour),
            ("mem-04", 22, ClassFormat.OneToOne),
            ("mem-06", 9, ClassFormat.OneToFour),
            ("mem-07", 7, ClassFormat.OneToTwo),
            ("mem-08", 13, ClassFormat.OneToFour),
            ("mem-09", 6, ClassFormat.OneToFour)
        };
        foreach (var hs in historySeeds)
        {
            for (var hi = 1; hi <= hs.Count; hi++)
            {
                var pastDate = today.AddDays(-2 - hi * 3);
                var pastSessionId = $"ses-hist-{hs.Format}-{pastDate:yyyyMMdd}";
                var pastSes = Sessions.FirstOrDefault(s => s.Id == pastSessionId);
                if (pastSes is null)
                {
                    pastSes = CreateSeedSession(pastSessionId, "br-hcm-01", hs.Format == ClassFormat.OneToFour ? "rm-01" : "rm-03",
                        $"Buổi tập {ClassScheduleRules.FormatShort(hs.Format)} lịch sử", "History Session",
                        hs.Format == ClassFormat.OneToFour ? ClassType.ReformerGroup : ClassType.SemiPrivate,
                        hs.Format, ClassLevel.AllLevels, pastDate, new TimeOnly(10, 0), 55, "ins-01",
                        ClassScheduleRules.GetFormatCapacity(hs.Format), 1);
                    Sessions.Add(pastSes);
                }
                Bookings.Add(new Booking
                {
                    Id = $"bk-hist-{hs.MemberId}-{hi}",
                    SessionId = pastSes.Id,
                    MemberId = hs.MemberId,
                    MemberPackageId = $"mp-{hs.MemberId}-a",
                    SessionsHeld = 1,
                    Status = BookingStatus.Attended,
                    BookedByRole = "Member",
                    BookedByUser = hs.MemberId,
                    CheckedInAtUtc = pastSes.StartTime.ToUniversalTime()
                });
            }
        }

        // Seed Bookings cho ses-03 tối nay (3/4 học viên có gói 1-4)
        foreach (var memId in new[] { "mem-01", "mem-03", "mem-06" })
        {
            SeedBookingInternal(sTonightBooked, memId, BookingStatus.Confirmed);
        }

        // Seed Bookings cho ses-01 (đã hoàn thành sáng nay 25/11: mem-01 & mem-03 Có mặt, mem-05 No-show, mem-04 & mem-08 Có mặt)
        SeedBookingInternal(sCompleted, "mem-01", BookingStatus.Attended);
        SeedBookingInternal(sCompleted, "mem-03", BookingStatus.Attended);
        SeedBookingInternal(sCompleted, "mem-05", BookingStatus.NoShow);
        SeedBookingInternal(sCompleted, "mem-08", BookingStatus.Attended);

        // Seed thêm 1 buổi đã hoàn thành hôm qua 24/11 để mem-01 có thêm lớp đã đánh giá (test sửa trong 24h) và HLV ins-01 có đủ >= 3 đánh giá (RT-04)
        var sYesterdayCompleted = CreateSeedSession("ses-00", "br-hcm-01", "rm-01", "Reformer 1-4 Core & Spine (Hôm qua)", "Reformer Core & Spine",
            ClassType.ReformerGroup, ClassFormat.OneToFour, ClassLevel.AllLevels, today.AddDays(-1), new TimeOnly(18, 0), 55, "ins-01", 4, 2);
        Sessions.Insert(0, sYesterdayCompleted);
        SeedBookingInternal(sYesterdayCompleted, "mem-01", BookingStatus.Attended);
        SeedBookingInternal(sYesterdayCompleted, "mem-03", BookingStatus.Attended);
        SeedBookingInternal(sYesterdayCompleted, "mem-06", BookingStatus.Attended);
        SeedBookingInternal(sYesterdayCompleted, "mem-09", BookingStatus.Attended);

        // Seed Bookings cho ses-04 tối nay (lớp 1-2 Duo: mem-01 dùng gói 1-2 Duo)
        SeedBookingInternal(sLowAttendance, "mem-01", BookingStatus.Confirmed);

        // Seed Bookings cho ses-06 ngày mai (lớp 1-4 đầy 4/4)
        foreach (var memId in new[] { "mem-03", "mem-06", "mem-08", "mem-09" })
        {
            SeedBookingInternal(sTomorrowFull, memId, BookingStatus.Confirmed);
        }
        // Seed thêm 1 lịch đã đặt trước 3 ngày cho mem-01 vào Chủ Nhật 29/11 tại Studio A để hiển thị trên bảng lịch sắp tới
        SeedBookingInternal(sSun14Open, "mem-01", BookingStatus.Confirmed);

        AuditLogs.Add(new AuditLogEntry
        {
            TimestampUtc = baseNow.AddHours(-4).ToUniversalTime(),
            BranchId = "br-hcm-01",
            ActorName = "Nguyễn Minh Quân (Quản lý vận hành)",
            ActorRole = UserRole.Manager,
            Action = "SEED_SCHEDULE",
            EntityType = "ClassSession",
            EntityId = "ses-03",
            Reason = "Khởi tạo lịch lớp mẫu tuần 23/11 – 29/11/2026",
            BeforeValue = "Trống",
            AfterValue = "11 buổi học mẫu đủ trạng thái"
        });

        // Seed Pipeline Lead (CR-03: Lead -> Hẹn tập thử -> Đã tập thử -> Mua gói -> Mất)
        Leads.AddRange(new[]
        {
            new Lead
            {
                Id = "lead-01", BranchId = "br-hcm-01", FullName = "Trịnh Tuyết Mai", Phone = "0905 678 111", Email = "mai.trinh@gmail.com",
                Source = "Facebook", UtmCampaign = "fb_reformer_posture_nov", Stage = LeadStage.NewLead,
                GoalOrInterest = "Đau lưng văn phòng, muốn tư vấn gói 10 buổi", Notes = "Khách nhắn qua Fanpage lúc 11:30"
            },
            new Lead
            {
                Id = "lead-02", BranchId = "br-hcm-01", FullName = "Lương Nhật Hạ", Phone = "0905 678 222", Email = "ha.luong@gmail.com",
                Source = "Instagram", UtmCampaign = "ig_reels_pilates", Stage = LeadStage.NewLead,
                GoalOrInterest = "Hỏi lịch lớp buổi trưa 12:00", Notes = "Cần gọi lại sau 17h"
            },
            new Lead
            {
                Id = "lead-03", BranchId = "br-hcm-01", FullName = "Đoàn Minh Khuê", Phone = "0905 678 333", Email = "khue.doan@gmail.com",
                Source = "TikTok", UtmCampaign = "tiktok_trial_250k", Stage = LeadStage.TrialScheduled,
                GoalOrInterest = "Tập thử Reformer cơ bản", TrialScheduledDate = today.AddDays(1), Notes = "Đã xác nhận lịch tập thử 09:00 ngày mai"
            },
            new Lead
            {
                Id = "lead-04", BranchId = "br-hcm-01", FullName = "Phan Bảo Hân", Phone = "0905 678 444", Email = "han.phan@gmail.com",
                Source = "Giới thiệu", UtmCampaign = "ref_mem_01", Stage = LeadStage.TrialCompleted,
                GoalOrInterest = "Phục hồi sau sinh (bạn chị Lan Anh giới thiệu)", TrialScheduledDate = today.AddDays(-1),
                Notes = "HLV Hoàng Yến đánh giá tập rất hợp, đang cân nhắc Gói 20 buổi"
            },
            new Lead
            {
                Id = "lead-05", BranchId = "br-hcm-01", FullName = "Vũ Quỳnh Hương", Phone = "0905 678 555", Email = "huong.vu@gmail.com",
                Source = "Zalo", UtmCampaign = "zalo_oa_promo", Stage = LeadStage.ConvertedToMember,
                GoalOrInterest = "Đã đăng ký Gói 10 Buổi Reformer", ConvertedMemberId = "mem-10", Notes = "Chuyển đổi thành công trong 3 ngày"
            },
            new Lead
            {
                Id = "lead-06", BranchId = "br-hcm-01", FullName = "Hồ Gia Linh", Phone = "0905 678 666", Email = "linh.ho@gmail.com",
                Source = "Website", UtmCampaign = "google_search_pilates_q2", Stage = LeadStage.Lost,
                GoalOrInterest = "Muốn khung giờ 21:00 tối", Notes = "Chưa phù hợp khung giờ lớp hiện tại"
            }
        });

        // Seed Module 4: Quản lý Voucher (PS-09..PS-14) - 2 loại: 1 mã dùng 1 lần (SingleUse) & 1 mã dùng nhiều lần có thời hạn (MultiUse)
        Vouchers.AddRange(new[]
        {
            new Voucher
            {
                Id = "vch-01", Code = "WELCOME10", Name = "Ưu đãi 10% học viên mới (Tối đa 500k)",
                CampaignKey = "camp-welcome10", CampaignName = "Ưu đãi 10% học viên mới (Tối đa 500k)",
                UsageType = VoucherUsageType.MultiUse, DiscountType = VoucherDiscountType.Percent,
                DiscountValue = 10, MaxDiscountVnd = 500_000, MinTuitionVnd = 2_000_000,
                ValidFrom = today.AddDays(-20), ValidUntil = today.AddDays(60),
                MaxTotalUses = 100, MaxUsesPerMember = 1, UsedCount = 1,
                OnlyForNewMembers = false, CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            },
            new Voucher
            {
                Id = "vch-02", Code = "RENEW15", Name = "Gia hạn gói tập giảm 15% (Tối đa 1.000.000đ)",
                CampaignKey = "camp-renew15", CampaignName = "Gia hạn gói tập giảm 15% (Tối đa 1.000.000đ)",
                UsageType = VoucherUsageType.MultiUse, DiscountType = VoucherDiscountType.Percent,
                DiscountValue = 15, MaxDiscountVnd = 1_000_000, MinTuitionVnd = 4_000_000,
                ValidFrom = today.AddDays(-20), ValidUntil = today.AddDays(45),
                MaxTotalUses = 50, MaxUsesPerMember = 2, UsedCount = 1,
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            },
            new Voucher
            {
                Id = "vch-03", Code = "DUO800K", Name = "Ưu đãi gói 1-2 Duo giảm 800.000đ",
                CampaignKey = "camp-duo800k", CampaignName = "Ưu đãi gói 1-2 Duo giảm 800.000đ",
                UsageType = VoucherUsageType.MultiUse, DiscountType = VoucherDiscountType.FixedAmountVnd,
                DiscountValue = 800_000, MaxDiscountVnd = 800_000, MinTuitionVnd = 7_000_000,
                ValidFrom = today.AddDays(-10), ValidUntil = today.AddDays(45),
                MaxTotalUses = 30, MaxUsesPerMember = 1, UsedCount = 0,
                ApplicableFormat = ClassFormat.OneToTwo,
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            },
            new Voucher
            {
                Id = "vch-04", Code = "SORA1LAN-01", Name = "Voucher VIP 1 lần giảm 500.000đ",
                CampaignKey = "camp-vip-500k", CampaignName = "Voucher VIP 1 lần giảm 500.000đ",
                UsageType = VoucherUsageType.SingleUse, DiscountType = VoucherDiscountType.FixedAmountVnd,
                DiscountValue = 500_000, MaxDiscountVnd = 500_000, MinTuitionVnd = 2_000_000,
                ValidFrom = today.AddDays(-20), ValidUntil = today.AddDays(60),
                MaxTotalUses = 1, MaxUsesPerMember = 1, UsedCount = 0,
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            },
            new Voucher
            {
                Id = "vch-05", Code = "SORA1LAN-02", Name = "Voucher VIP 1 lần giảm 500.000đ",
                CampaignKey = "camp-vip-500k", CampaignName = "Voucher VIP 1 lần giảm 500.000đ",
                UsageType = VoucherUsageType.SingleUse, DiscountType = VoucherDiscountType.FixedAmountVnd,
                DiscountValue = 500_000, MaxDiscountVnd = 500_000, MinTuitionVnd = 2_000_000,
                ValidFrom = today.AddDays(-20), ValidUntil = today.AddDays(60),
                MaxTotalUses = 1, MaxUsesPerMember = 1, UsedCount = 1,
                IsDispensed = true, DispensedAtUtc = baseNow.AddDays(-3).ToUniversalTime(), DispensedBy = "Nguyễn Minh Quân (Quản lý)",
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            },
            new Voucher
            {
                Id = "vch-06", Code = "AUTUMN20", Name = "Ưu đãi mùa thu 20% (Đã hết hạn)",
                CampaignKey = "camp-autumn20", CampaignName = "Ưu đãi mùa thu 20%",
                UsageType = VoucherUsageType.MultiUse, DiscountType = VoucherDiscountType.Percent,
                DiscountValue = 20, MaxDiscountVnd = 800_000, MinTuitionVnd = 3_000_000,
                ValidFrom = today.AddDays(-60), ValidUntil = today.AddDays(-10),
                MaxTotalUses = 50, MaxUsesPerMember = 1, UsedCount = 12,
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            }
        });

        for (var k = 3; k <= 10; k++)
        {
            Vouchers.Add(new Voucher
            {
                Id = $"vch-04-{k:D2}",
                Code = $"SORA1LAN-{k:D2}",
                Name = "Voucher VIP 1 lần giảm 500.000đ",
                CampaignKey = "camp-vip-500k",
                CampaignName = "Voucher VIP 1 lần giảm 500.000đ",
                UsageType = VoucherUsageType.SingleUse,
                DiscountType = VoucherDiscountType.FixedAmountVnd,
                DiscountValue = 500_000,
                MaxDiscountVnd = 500_000,
                MinTuitionVnd = 2_000_000,
                ValidFrom = today.AddDays(-20),
                ValidUntil = today.AddDays(60),
                MaxTotalUses = 1,
                MaxUsesPerMember = 1,
                UsedCount = 0,
                CreatedBy = "Nguyễn Minh Quân (Quản lý)"
            });
        }

        VoucherRedemptions.AddRange(new[]
        {
            new VoucherRedemption
            {
                Id = "vrd-01", VoucherId = "vch-02", VoucherCode = "RENEW15",
                MemberId = "mem-01", MemberName = "Nguyễn Lan Anh",
                OrderId = "REG-2026-001", DiscountAmountVnd = 1_000_000,
                RedeemedAtUtc = baseNow.AddDays(-5).ToUniversalTime()
            },
            new VoucherRedemption
            {
                Id = "vrd-02", VoucherId = "vch-05", VoucherCode = "SORA1LAN-02",
                MemberId = "mem-04", MemberName = "Phạm Minh Châu",
                OrderId = "REG-2026-003", DiscountAmountVnd = 500_000,
                RedeemedAtUtc = baseNow.AddDays(-2).ToUniversalTime()
            }
        });

        RegistrationOrders.AddRange(new[]
        {
            new PackageRegistrationOrder
            {
                Id = "REG-2026-001", BranchId = "br-hcm-01", MemberId = "mem-01", PackageDefinitionId = "pkg-12-10",
                PackageName = "Gói 1-2 Duo (10 buổi)", Format = ClassFormat.OneToTwo, CreatedMemberPackageId = "mp-mem-01-b", SessionsGranted = 10,
                TuitionAmountVnd = 7_500_000, VoucherCode = "RENEW15", DiscountAmountVnd = 1_000_000, VatAmountVnd = 0,
                PaidAmountVnd = 6_500_000, PrimaryMethod = PaymentMethod.VietQrTransfer, Status = RegistrationPaymentStatus.PaidFull,
                BankReferenceCode = "VCB-QR-998123", IsReconciledWithBank = true, RequestElectronicInvoice = true,
                TaxBuyerInfo = "Công ty TNHH Đầu tư Lan Anh - MST: 0312345678", CreatedBy = "Trần Ngọc Ánh (Nhân viên)",
                CreatedAtUtc = baseNow.AddDays(-5).ToUniversalTime()
            },
            new PackageRegistrationOrder
            {
                Id = "REG-2026-002", BranchId = "br-hcm-01", MemberId = "mem-02", PackageDefinitionId = "pkg-12-10",
                PackageName = "Gói 1-2 Duo (10 buổi)", Format = ClassFormat.OneToTwo, CreatedMemberPackageId = "mp-mem-02-a", SessionsGranted = 10,
                TuitionAmountVnd = 7_500_000, DiscountAmountVnd = 0, VatAmountVnd = 0,
                PaidAmountVnd = 4_500_000, DebtDueDate = today.AddDays(5), PrimaryMethod = PaymentMethod.VietQrTransfer,
                Status = RegistrationPaymentStatus.PartiallyPaidDebt, // Còn nợ 3.000.000đ (PS-03)
                BankReferenceCode = "TCB-QR-774110", IsReconciledWithBank = true, CreatedBy = "Trần Ngọc Ánh (Nhân viên)",
                CreatedAtUtc = baseNow.AddDays(-10).ToUniversalTime()
            },
            new PackageRegistrationOrder
            {
                Id = "REG-2026-003", BranchId = "br-hcm-01", MemberId = "mem-04", PackageDefinitionId = "pkg-11-10",
                PackageName = "Gói 1-1 Private VIP (10 buổi)", Format = ClassFormat.OneToOne, CreatedMemberPackageId = "mp-mem-04-a", SessionsGranted = 10,
                TuitionAmountVnd = 12_000_000, VoucherCode = "SORA1LAN-02", DiscountAmountVnd = 500_000, VatAmountVnd = 0,
                PaidAmountVnd = 11_500_000, PrimaryMethod = PaymentMethod.CardPos, Status = RegistrationPaymentStatus.PaidFull,
                BankReferenceCode = "POS-918273", IsReconciledWithBank = false, // Chưa đối soát ngân hàng (PS-07)
                CreatedBy = "Nguyễn Minh Quân (Quản lý)", CreatedAtUtc = baseNow.AddDays(-2).ToUniversalTime()
            },
            new PackageRegistrationOrder
            {
                Id = "REG-2026-004", BranchId = "br-hcm-01", MemberId = "mem-08", PackageDefinitionId = "pkg-14-10",
                PackageName = "Gói 1-4 Nhóm nhỏ (10 buổi)", Format = ClassFormat.OneToFour, CreatedMemberPackageId = "mp-mem-08-a", SessionsGranted = 10,
                TuitionAmountVnd = 4_500_000, DiscountAmountVnd = 0, VatAmountVnd = 0,
                PaidAmountVnd = 2_500_000, DebtDueDate = today.AddDays(3), PrimaryMethod = PaymentMethod.Cash,
                Status = RegistrationPaymentStatus.PartiallyPaidDebt, // Còn nợ 2.000.000đ
                BankReferenceCode = "CASH-008", IsReconciledWithBank = true, CreatedBy = "Trần Ngọc Ánh (Nhân viên)",
                CreatedAtUtc = baseNow.AddDays(-1).ToUniversalTime()
            }
        });

        RefundRequests.Add(new RefundRequest
        {
            Id = "RFD-01", BranchId = "br-hcm-01", RegistrationOrderId = "REG-2026-003", MemberId = "mem-04",
            MemberPackageId = "mp-mem-04-a", RefundAmountVnd = 2_700_000, SessionsToRevoke = 2,
            Reason = "Học viên chuyển công tác dài hạn ra Hà Nội, đề xuất hoàn 2 buổi tập còn lại.",
            Status = RefundApprovalStatus.PendingManagerApproval,
            RequestedBy = "Trần Ngọc Ánh (Nhân viên)", RequestedAtUtc = baseNow.AddHours(-5).ToUniversalTime()
        });

        ShiftClosures.Add(new CashierShiftClose
        {
            Id = "SHF-20261124", BranchId = "br-hcm-01", ShiftDate = today.AddDays(-1),
            TotalCashVnd = 2_500_000, TotalVietQrVnd = 12_200_000, TotalCardAndWalletVnd = 13_500_000,
            TotalRefundVnd = 0, TotalTransactions = 4, DiscrepancyCount = 1,
            Note = "Ca chiều tối 24/11: 1 giao dịch POS đang chờ sao kê ngân hàng T+1.",
            ClosedBy = "Trần Ngọc Ánh (Lễ tân)"
        });

        // Seed Module 5: Chấm công HLV, Yêu cầu dạy thay 2 bước (IM-04) & Kỳ lương (IM-06)
        Timesheets.AddRange(new[]
        {
            new TimesheetEntry
            {
                Id = "ts-01", BranchId = "br-hcm-01", InstructorId = "ins-01", SessionId = "ses-01",
                WorkDate = today, Title = "Reformer Morning Flow (08:00–08:55)", ClassType = ClassType.ReformerGroup,
                StudentCount = 7, BasePayVnd = 450_000, StudentTierBonusVnd = 100_000, ManagerVerified = true
            },
            new TimesheetEntry
            {
                Id = "ts-02", BranchId = "br-hcm-01", InstructorId = "ins-01", SessionId = null,
                WorkDate = today.AddDays(-2), Title = "Đào tạo chuẩn hóa giáo án Pre-natal Quý 4", ClassType = null,
                StudentCount = 0, BasePayVnd = 300_000, StudentTierBonusVnd = 0, ManagerVerified = true
            },
            new TimesheetEntry
            {
                Id = "ts-03", BranchId = "br-hcm-01", InstructorId = "ins-02", SessionId = "ses-02",
                WorkDate = today, Title = "Mat & Core Alignment (14:30–15:25)", ClassType = ClassType.Mat,
                StudentCount = 6, BasePayVnd = 420_000, StudentTierBonusVnd = 80_000, ManagerVerified = true
            },
            new TimesheetEntry
            {
                Id = "ts-04", BranchId = "br-hcm-01", InstructorId = "ins-03", SessionId = "ses-07",
                WorkDate = today.AddDays(-1), Title = "Private 1:1 Phục hồi cột sống", ClassType = ClassType.Private,
                StudentCount = 1, BasePayVnd = 480_000, StudentTierBonusVnd = 220_000, ManagerVerified = true
            }
        });

        SubstituteRequests.Add(new SubstituteTeachingRequest
        {
            Id = "sub-01", BranchId = "br-hcm-01", SessionId = "ses-04", FromInstructorId = "ins-04", ToInstructorId = "ins-01",
            Reason = "HLV Phương Thảo xin đổi ca tối 19:15 nhờ HLV Hoàng Yến (chuyên Pre-natal) đứng lớp giúp.",
            Status = SubstituteRequestStatus.PendingManagerApproval
        });

        PayrollPeriods.Add(new PayrollPeriod
        {
            Id = "pay-2026-11", BranchId = "br-hcm-01", PeriodMonth = "11/2026", IsLocked = false
        });

        PayrollAdjustments.Add(new PayrollAdjustmentLine
        {
            PeriodMonth = "11/2026", InstructorId = "ins-01", DeltaAmountVnd = 500_000,
            Reason = "Thưởng HLV có tỷ lệ học viên gia hạn gói cao nhất tháng", CreatedBy = "Lê Thanh Thảo (Chủ Studio)"
        });

        // Mẫu thông báo gửi khách hàng (ngôn ngữ tự nhiên, không chứa ký hiệu lập trình)
        NotificationTemplates.AddRange(new[]
        {
            new NotificationTemplate
            {
                Id = "nt-01", EventType = NotificationEventType.ClassReminder, Name = "Nhắc lịch trước buổi tập",
                DefaultChannel = NotificationChannel.InAppPush, TimingRule = "Gửi trước giờ học 24 giờ và 2 giờ",
                TemplateVi = "Chào chị Lan Anh, nhắc chị lịch tập lớp Reformer Sculpt lúc 18:00 tại phòng Studio A cùng HLV Hoàng Yến nhé.",
                TemplateEn = "Friendly reminder for your Reformer Sculpt session at 18:00 in Studio A.",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-02", EventType = NotificationEventType.ClassCancelledOrChanged, Name = "Thông báo hủy hoặc đổi lịch lớp",
                DefaultChannel = NotificationChannel.InAppPush, TimingRule = "Gửi ngay lập tức khi có thay đổi lịch",
                TemplateVi = "Lớp Reformer 18:00 của bạn có thay đổi lịch học. Sora Pilates đã tự động hoàn lại 1 buổi tập vào gói tập của bạn.",
                TemplateEn = "Your upcoming session has been updated and 1 session has been refunded to your package.",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-03", EventType = NotificationEventType.PackageExpiringSoon, Name = "Nhắc gói tập sắp hết hạn hoặc hết buổi",
                DefaultChannel = NotificationChannel.Email, TimingRule = "Khi còn từ 2 buổi trở xuống hoặc sắp đến ngày hết hạn",
                TemplateVi = "Chào bạn, gói tập của bạn chỉ còn 2 buổi tập trước khi hết hạn. Hãy gia hạn sớm để không gián đoạn lịch tập nhé!",
                TemplateEn = "Your Pilates package has 2 sessions left. Renew early to enjoy member privileges!",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-04", EventType = NotificationEventType.BirthdayOrWinBack, Name = "Chăm sóc sinh nhật & Mời học viên quay lại",
                DefaultChannel = NotificationChannel.Email, TimingRule = "Gửi lúc 08:30 sáng (ngoài giờ nghỉ ngơi 22:00–05:00)",
                TemplateVi = "Sora Pilates nhớ bạn rồi! Đã hơn 3 tuần bạn chưa quay lại phòng tập, hãy đặt một buổi nhẹ nhàng tuần này nhé.",
                TemplateEn = "We miss you at Sora Pilates! Reserve a gentle session this week.",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-05", EventType = NotificationEventType.AccountCredentialsIssued, Name = "Thông báo kích hoạt tài khoản học viên",
                DefaultChannel = NotificationChannel.Email, TimingRule = "Gửi ngay khi nhân viên tạo tài khoản cho khách",
                TemplateVi = "Chào mừng bạn đến với Sora Pilates & Yoga! Tài khoản của bạn đã sẵn sàng, vui lòng đăng nhập và đổi mật khẩu ở lần đầu tiên.",
                TemplateEn = "Welcome to Sora Pilates & Yoga! Your account is active. Please change your password on first login.",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-06", EventType = NotificationEventType.ClassRatingInvite, Name = "Mời đánh giá lớp sau khi hoàn thành buổi tập",
                DefaultChannel = NotificationChannel.InAppPush, TimingRule = "Gửi ngay sau khi điểm danh hoàn thành buổi tập",
                TemplateVi = "Cảm ơn bạn đã tham gia buổi tập hôm nay! Hãy dành vài giây chia sẻ cảm nhận để Sora phục vụ bạn tốt hơn nhé.",
                TemplateEn = "Thank you for joining today's session! Share a quick rating to help us serve you better.",
                CostPerMessageVnd = 0
            },
            new NotificationTemplate
            {
                Id = "nt-07", EventType = NotificationEventType.LowRatingAlert, Name = "Nhắc chăm sóc học viên có góp ý chưa hài lòng",
                DefaultChannel = NotificationChannel.InAppPush, TimingRule = "Thông báo ngay cho Quản lý và Lễ tân CSKH",
                TemplateVi = "Có một buổi tập vừa nhận góp ý chưa hài lòng từ học viên. Đội ngũ CSKH vui lòng liên hệ hỏi thăm và hỗ trợ kịp thời.",
                TemplateEn = "A recent class received low feedback. Please reach out to care for our guest.",
                CostPerMessageVnd = 0
            }
        });

        // Seed Module 8 (Mục 3.8): Đánh giá lớp học mẫu (RT-01..RT-07)
        // Lưu ý: Để bk-ses-01-mem-01 (buổi sáng hôm nay của Nguyễn Lan Anh) ở trạng thái CHỜ ĐÁNH GIÁ để Học viên bấm đánh giá ngay trên Dashboard!
        ClassRatings.AddRange(new[]
        {
            new ClassRating
            {
                Id = "rt-01", BranchId = "br-hcm-01", BookingId = "bk-ses-00-mem-01", SessionId = "ses-00",
                MemberId = "mem-01", InstructorId = "ins-01", Format = ClassFormat.OneToFour,
                ClassStars = 5, InstructorStars = 5,
                Tags = new() { "Hướng dẫn dễ hiểu", "Chỉnh tư thế kỹ", "Phòng tập sạch & thơm" },
                Comment = "HLV Hoàng Yến chỉnh form lưng và hơi thở rất kỹ, tập xong đỡ hẳn mỏi lưng bầu!",
                IsAnonymousToInstructor = true,
                SubmittedAtUtc = baseNow.AddHours(-18).ToUniversalTime() // Còn trong cửa sổ 24h để sửa (RT-02)
            },
            new ClassRating
            {
                Id = "rt-02", BranchId = "br-hcm-01", BookingId = "bk-ses-00-mem-03", SessionId = "ses-00",
                MemberId = "mem-03", InstructorId = "ins-01", Format = ClassFormat.OneToFour,
                ClassStars = 5, InstructorStars = 5,
                Tags = new() { "Đúng trình độ", "Máy Reformer êm", "Năng lượng tích cực" },
                Comment = "Lớp 1-4 chỉ 4 người nên HLV theo sát từng máy Reformer, rất hài lòng.",
                IsAnonymousToInstructor = false,
                SubmittedAtUtc = baseNow.AddHours(-20).ToUniversalTime()
            },
            new ClassRating
            {
                Id = "rt-03", BranchId = "br-hcm-01", BookingId = "bk-ses-01-mem-03", SessionId = "ses-01",
                MemberId = "mem-03", InstructorId = "ins-01", Format = ClassFormat.OneToFour,
                ClassStars = 5, InstructorStars = 4,
                Tags = new() { "Hướng dẫn dễ hiểu", "Phòng tập sạch & thơm" },
                Comment = "Buổi sáng tập rất sảng khoái, phòng Studio A thoáng mát.",
                IsAnonymousToInstructor = true,
                SubmittedAtUtc = baseNow.AddHours(-4).ToUniversalTime()
            },
            new ClassRating
            {
                Id = "rt-04", BranchId = "br-hcm-01", BookingId = "bk-ses-00-mem-06", SessionId = "ses-00",
                MemberId = "mem-06", InstructorId = "ins-01", Format = ClassFormat.OneToFour,
                ClassStars = 2, InstructorStars = 3,
                Tags = new() { "Phòng hơi lạnh", "Bài tập hơi nặng" },
                Comment = "Điều hòa khu vực máy số 4 hơi lạnh chiếu thẳng vào cổ vai gáy, mong studio chỉnh lại nhiệt độ giúp mình.",
                IsAnonymousToInstructor = true,
                SubmittedAtUtc = baseNow.AddHours(-16).ToUniversalTime()
            }
        });

        RatingFollowUps.Add(new RatingFollowUp
        {
            Id = "rfu-01", RatingId = "rt-04", BranchId = "br-hcm-01",
            Status = RatingFollowUpStatus.New,
            Note = "Cảnh báo tự động (≤ 2 sao): Cần gọi điện chăm sóc học viên Võ Ngọc Đan và kiểm tra điều hòa Studio A.",
            UpdatedAtUtc = baseNow.AddHours(-16).ToUniversalTime()
        });

        // Seed Tin tức Studio (Bước 12.4 - NW-01..NW-04)
        NewsArticles.AddRange(new[]
        {
            new NewsArticle
            {
                Id = "news-01", BranchId = "br-hcm-01",
                Title = "Thông báo Lịch nghỉ lễ & Mở lịch đặt lớp tháng 12/2026 tại Sora Pilates",
                Slug = "lich-nghi-le-va-mo-lich-thang-12-2026",
                Category = "Thông báo Studio", CoverBadgeText = "THÔNG BÁO QUAN TRỌNG",
                Summary = "Quý học viên lưu ý đặt lịch trước tối thiểu 3 ngày để giữ máy Reformer ở khung giờ vàng tối và cuối tuần.",
                Content = "Sora Pilates & Yoga trân trọng thông báo lịch tập tháng 12/2026 đã được mở sẵn trên hệ thống. Học viên vui lòng đặt chỗ trước tối thiểu 3 ngày (72 giờ) theo đúng hình thức gói đang sở hữu (1-1, 1-2 hoặc 1-4). Vào ngày tập, hệ thống sẽ gửi thông báo nhắc giờ và Phòng tập cụ thể ngay trên Trang chủ.",
                AuthorName = "Nguyễn Minh Quân (Quản lý)", AuthorRole = UserRole.Manager,
                IsPublished = true, IsPinned = true, ViewCount = 148,
                PublishedAtUtc = baseNow.AddDays(-2).ToUniversalTime()
            },
            new NewsArticle
            {
                Id = "news-02", BranchId = "br-hcm-01",
                Title = "5 lợi ích vàng của Pilates Reformer 1-2 đối với dân văn phòng đau mỏi cổ vai gáy",
                Slug = "5-loi-ich-pilates-reformer-1-2-cho-dan-van-phong",
                Category = "Kiến thức Pilates", CoverBadgeText = "KIẾN THỨC TẬP LUYỆN",
                Summary = "Loại lớp 1-2 Duo giúp HLV chỉnh từng nhịp thở và căn chỉnh đốt sống cổ – thắt lưng chính xác hơn.",
                Content = "Ngồi máy tính 8 tiếng mỗi ngày khiến cơ ngực co rút và cơ lưng trên yếu đi. Với lớp Reformer 1-2 (1 HLV kèm 2 học viên), giảng viên có thể theo sát biên độ chuyển động của lò xo, giúp giải phóng áp lực đốt sống cổ C5-C6 và thắt lưng L4-L5 một cách an toàn.",
                AuthorName = "Trần Ngọc Ánh (Nhân viên)", AuthorRole = UserRole.Staff,
                IsPublished = true, IsPinned = false, ViewCount = 96,
                PublishedAtUtc = baseNow.AddDays(-4).ToUniversalTime()
            },
            new NewsArticle
            {
                Id = "news-03", BranchId = "br-hcm-01",
                Title = "Workshop Cuối tuần: Hít thở cơ hoành & Phục hồi sàn chậu sau sinh cùng HLV Hoàng Yến",
                Slug = "workshop-hit-tho-co-hoanh-va-san-chau",
                Category = "Ưu đãi & Sự kiện", CoverBadgeText = "SỰ KIỆN THÁNG 11",
                Summary = "Buổi chia sẻ chuyên sâu dành riêng cho học viên nữ và các mẹ sau sinh tại Studio A – Thảo Điền.",
                Content = "Workshop diễn ra vào sáng Chủ Nhật tuần tới với sự hướng dẫn của HLV Vũ Hoàng Yến (chứng chỉ BASI Comprehensive & Pre/Post-natal). Học viên tham dự được kiểm tra kích hoạt cơ ngang bụng (TVA) và tặng voucher giảm giá khi gia hạn gói 1-2 hoặc 1-4.",
                AuthorName = "Nguyễn Minh Quân (Quản lý)", AuthorRole = UserRole.Manager,
                IsPublished = true, IsPinned = false, ViewCount = 74,
                PublishedAtUtc = baseNow.AddDays(-6).ToUniversalTime()
            },
            new NewsArticle
            {
                Id = "news-04", BranchId = "br-hcm-01",
                Title = "Hướng dẫn chuẩn bị trước buổi tập đầu tiên tại Sora Pilates & Yoga",
                Slug = "huong-dan-chuan-bi-buoi-tap-dau-tien",
                Category = "Câu chuyện Học viên", CoverBadgeText = "DÀNH CHO NGƯỜI MỚI",
                Summary = "Mang tất chống trượt, đến trước 10 phút và cập nhật lưu ý sức khỏe để HLV thiết kế bài tập phù hợp nhất.",
                Content = "Để buổi tập đạt hiệu quả cao nhất, học viên mới vui lòng đến studio trước giờ học 10 phút để làm quen máy Reformer và ký cam kết sức khỏe điện tử. Mọi ghi chú về chấn thương hoặc thai kỳ đều được bảo mật và chỉ hiển thị cho HLV trực tiếp đứng lớp.",
                AuthorName = "Trần Ngọc Ánh (Nhân viên)", AuthorRole = UserRole.Staff,
                IsPublished = true, IsPinned = false, ViewCount = 112,
                PublishedAtUtc = baseNow.AddDays(-9).ToUniversalTime()
            }
        });

        // Seed Số liệu Khách hàng theo Tháng 01..11/2026 để so sánh MoM & QoQ (Bước 12.7)
        var cohortSeed = new (int Month, int Leads, int NewMem, int Active, int TrialConv, int Retention, int Churn)[]
        {
            (1,  48, 14,  82, 42, 68, 12),
            (2,  42, 12,  86, 40, 66, 13),
            (3,  58, 19,  95, 48, 71, 11),
            (4,  62, 21, 104, 50, 72, 10),
            (5,  70, 24, 115, 53, 74, 9),
            (6,  75, 26, 126, 55, 75, 9),
            (7,  82, 28, 134, 58, 76, 8),
            (8,  88, 31, 145, 60, 77, 8),
            (9,  94, 34, 156, 62, 78, 7),
            (10, 102, 37, 168, 65, 80, 7),
            (11, 115, 42, 184, 68, 82, 6)
        };
        foreach (var c in cohortSeed)
        {
            CustomerCohorts.Add(new MonthlyCustomerCohort
            {
                Id = $"coh-2026-{c.Month:D2}",
                BranchId = "br-hcm-01",
                Year = 2026,
                Month = c.Month,
                PeriodLabel = $"T{c.Month:D2}/2026",
                NewLeadsCount = c.Leads,
                NewMembersCount = c.NewMem,
                ActiveMembersCount = c.Active,
                TrialConversionPercent = c.TrialConv,
                RetentionRatePercent = c.Retention,
                DormantOrChurnPercent = c.Churn
            });
        }

        NotificationLogs.AddRange(new[]
        {
            new NotificationLog
            {
                BranchId = "br-hcm-01", EventType = NotificationEventType.ClassReminder, Channel = NotificationChannel.InAppPush,
                RecipientName = "Nguyễn Lan Anh", RecipientContact = "Ứng dụng Sora",
                Content = "Chào Nguyễn Lan Anh, hôm nay bạn có lịch tập lớp Reformer 1-4 Sculpt & Tone lúc 18:00 tại phòng Studio A – Reformer cùng HLV Vũ Hoàng Yến.",
                DeliveryStatus = "Delivered", CostVnd = 0, SentAtUtc = baseNow.AddHours(-1).ToUniversalTime()
            },
            new NotificationLog
            {
                BranchId = "br-hcm-01", EventType = NotificationEventType.ClassReminder, Channel = NotificationChannel.InAppPush,
                RecipientName = "Nguyễn Lan Anh", RecipientContact = "Ứng dụng Sora",
                Content = "Chào Nguyễn Lan Anh, hôm nay bạn có lịch tập lớp Reformer 1-2 Duo Pre-natal lúc 19:15 tại phòng VIP Private Suite cùng HLV Lê Phương Thảo.",
                DeliveryStatus = "Delivered", CostVnd = 0, SentAtUtc = baseNow.AddHours(-1).ToUniversalTime()
            },
            new NotificationLog
            {
                BranchId = "br-hcm-01", EventType = NotificationEventType.PackageExpiringSoon, Channel = NotificationChannel.Email,
                RecipientName = "Nguyễn Lan Anh", RecipientContact = "lananh.nguyen@gmail.com",
                Content = "Chào Nguyễn Lan Anh, Gói 1-4 Nhóm nhỏ (10 buổi) của bạn sắp hết buổi. Hãy gia hạn sớm để nhận ưu đãi 15% dành cho hội viên thân thiết nhé!",
                DeliveryStatus = "Delivered", CostVnd = 0, SentAtUtc = baseNow.AddHours(-6).ToUniversalTime()
            },
            new NotificationLog
            {
                BranchId = "br-hcm-01", EventType = NotificationEventType.BirthdayOrWinBack, Channel = NotificationChannel.InAppPush,
                RecipientName = "Trương Mỹ Duyên", RecipientContact = "Ứng dụng Sora",
                Content = "Sora Pilates nhớ bạn, Trương Mỹ Duyên ơi! Đã hơn 30 ngày bạn chưa quay lại lớp, hãy chọn một buổi tập phù hợp tuần này nhé.",
                DeliveryStatus = "Delivered", CostVnd = 0, SentAtUtc = baseNow.AddDays(-1).ToUniversalTime()
            }
        });

        // Seed Tài khoản đăng nhập mẫu: 1 Quản lý (admin), 2 Nhân viên (Sora1, Sora2), 3 Khách hàng mẫu
        UserAccounts.AddRange(new[]
        {
            new UserAccount
            {
                Id = "acc-mgr-01", BranchId = "br-hcm-01", LoginPhone = "admin", FullName = "Nguyễn Minh Quân (Quản lý)",
                Email = "admin@sorapilates.vn", Role = UserRole.Manager,
                PasswordHash = AccountService.HashPassword("Admin@123"), MustChangePasswordOnFirstLogin = false,
                CreatedBy = "Hệ thống"
            },
            new UserAccount
            {
                Id = "acc-stf-01", BranchId = "br-hcm-01", LoginPhone = "Sora1", FullName = "Trần Ngọc Ánh (Nhân viên 1)",
                Email = "sora1@sorapilates.vn", Role = UserRole.Staff,
                PasswordHash = AccountService.HashPassword("Sora@123"), MustChangePasswordOnFirstLogin = false,
                CreatedBy = "admin"
            },
            new UserAccount
            {
                Id = "acc-stf-02", BranchId = "br-hcm-01", LoginPhone = "Sora2", FullName = "Lê Thảo Vy (Nhân viên 2)",
                Email = "sora2@sorapilates.vn", Role = UserRole.Staff,
                PasswordHash = AccountService.HashPassword("Sora@123"), MustChangePasswordOnFirstLogin = false,
                CreatedBy = "admin"
            }
        });

        var sampleMemberPasswords = new[] { "LanAnh@123", "NgocTran@123", "LinhLe@123" };
        var memberPwdIdx = 0;
        foreach (var mem in Members.Take(3))
        {
            var pwd = sampleMemberPasswords[memberPwdIdx++];
            UserAccounts.Add(new UserAccount
            {
                Id = $"acc-{mem.Id}", BranchId = mem.BranchId, LoginPhone = mem.Phone, FullName = mem.FullName,
                Email = mem.Email, Role = UserRole.Member, LinkedMemberId = mem.Id,
                PasswordHash = AccountService.HashPassword(pwd),
                MustChangePasswordOnFirstLogin = false,
                CreatedBy = "Sora1"
            });
        }

        FaceIdDevices.Add(new FaceIdDevice
        {
            Id = "dev-sora-01",
            BranchId = "br-hcm-01",
            DeviceName = "Máy chấm công Face ID Cổng Studio",
            VendorType = "ZKTeco BioTime / ADMS",
            DeviceCode = "DEV-SORA-01",
            ConnectionMode = "PullAndPush",
            ApiKey = "sora_face_" + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            LocationNote = "Quầy lễ tân chính – P20 Đường D4, Biên Hòa",
            MinConfidencePercent = 80.0,
            CooldownMinutes = 15,
            IsActive = true,
            CreatedAtUtc = baseNow.ToUniversalTime()
        });
    }

    private static ClassSession CreateSeedSession(
        string id, string branchId, string roomId, string titleVi, string titleEn,
        ClassType type, ClassFormat format, ClassLevel level, DateOnly date, TimeOnly time, int duration,
        string instructorId, int maxCap, int minCap,
        int freeCancelHours = 6, List<string>? tags = null)
    {
        var start = new DateTimeOffset(date.ToDateTime(time), TimeSpan.FromHours(7));
        return new ClassSession
        {
            Id = id,
            BranchId = branchId,
            RoomId = roomId,
            TitleVi = titleVi,
            TitleEn = titleEn,
            ClassType = type,
            Format = format,
            Level = level,
            Tags = tags ?? new() { "Reformer", $"Lớp {ClassScheduleRules.FormatShort(format)}" },
            StartTime = start,
            DurationMinutes = duration,
            InstructorId = instructorId,
            MaxCapacity = maxCap,
            MinCapacity = minCap,
            OpenBookingAt = format is ClassFormat.OneToFour or ClassFormat.OneToTwo ? start.AddDays(-30) : start.AddDays(-14),
            CloseBookingAt = start.AddHours(-ClassScheduleRules.GetRequiredAdvanceHours(format)),
            FreeCancelHoursBefore = freeCancelHours
        };
    }

    private void SeedBookingInternal(ClassSession session, string memberId, BookingStatus status)
    {
        var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var pkg = MemberPackages
            .Where(p => p.MemberId == memberId && !p.IsFrozen && p.ExpiryDate >= sessionDate && p.Format == session.Format && p.RemainingSessions >= 1)
            .OrderBy(p => p.ExpiryDate)
            .FirstOrDefault()
            ?? MemberPackages
                .Where(p => p.MemberId == memberId && !p.IsFrozen && p.ExpiryDate >= sessionDate && p.RemainingSessions >= 1)
                .OrderBy(p => p.ExpiryDate)
                .FirstOrDefault();
        if (pkg is null) return;

        pkg.RemainingSessions -= 1;
        var bookingId = $"bk-{session.Id}-{memberId}";
        SessionLedger.Add(new SessionLedgerEntry
        {
            MemberId = memberId,
            MemberPackageId = pkg.Id,
            TransactionType = status == BookingStatus.Attended ? SessionTransactionType.ConsumeOnAttend : SessionTransactionType.HoldForBooking,
            DeltaSessions = -1,
            ReferenceId = bookingId,
            Reason = $"Đặt chỗ lớp '{session.TitleVi}' ({session.StartTime:dd/MM HH:mm})",
            PerformedBy = "Seed Data"
        });

        Bookings.Add(new Booking
        {
            Id = bookingId,
            SessionId = session.Id,
            MemberId = memberId,
            MemberPackageId = pkg.Id,
            SessionsHeld = 1,
            Status = status,
            BookedByRole = "Member",
            BookedByUser = memberId,
            CheckedInAtUtc = status == BookingStatus.Attended ? session.StartTime.ToUniversalTime() : null
        });
    }
}

public sealed class StaffAlertItem
{
    public string Id { get; set; } = $"alt-{Guid.NewGuid().ToString("N")[..6]}";
    public string Type { get; set; } = "Consult"; // Consult | Purchase
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Status { get; set; } = "Pending"; // Pending | Consulted | NoAnswer | Acknowledged
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

