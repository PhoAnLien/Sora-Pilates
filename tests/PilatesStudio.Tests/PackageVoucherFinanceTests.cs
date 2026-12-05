using System.IO.Compression;
using System.Text;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Infrastructure.Persistence;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Tests;

public class PackageVoucherFinanceTests
{
    private sealed class RecordingPersistenceNotifier : IStudioPersistenceNotifier
    {
        public List<string> SyncedCollections { get; } = new();
        public List<(string Collection, string DocumentId)> DeletedDocuments { get; } = new();

        public void EnqueueCollectionsSync(InMemoryStudioStore store, IEnumerable<string> collectionNames)
        {
            SyncedCollections.AddRange(collectionNames);
        }

        public void EnqueueDocumentDelete(string collectionName, string documentId)
        {
            DeletedDocuments.Add((collectionName, documentId));
        }
    }

    private static DateTimeOffset FixedTodayUtc7() =>
        new(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year,
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Month,
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Day,
            10, 0, 0, TimeSpan.FromHours(7));

    [Fact]
    public void SingleUseVoucher_CanOnlyBeRedeemedOnce_AndLockedVoucherRejected()
    {
        var now = FixedTodayUtc7();
        var today = DateOnly.FromDateTime(now.DateTime);
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var batch = harness.OperationsService.GenerateSingleUseVoucherBatch(new BatchCreateVoucherRequest
        {
            Prefix = "TEST1L",
            Count = 1,
            Name = "Voucher 1 lần Test",
            DiscountType = VoucherDiscountType.FixedAmountVnd,
            DiscountValue = 200_000,
            MaxDiscountVnd = 200_000,
            MinTuitionVnd = 0,
            ValidFrom = today.AddDays(-1),
            ValidUntil = today.AddDays(10),
            Reason = "Unit test single use voucher"
        });
        Assert.True(batch.Success);
        var code = batch.Data![0];

        var pkg14 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour);
        var m1 = harness.Store.Members[0];
        var m2 = harness.Store.Members[1];

        // First redemption succeeds
        var reg1 = harness.OperationsService.RegisterPackageAndPay(new DirectPackageRegistrationRequest
        {
            BranchId = "br-hcm-01",
            MemberId = m1.Id,
            PackageDefinitionId = pkg14.Id,
            VoucherCode = code,
            PaidNowVnd = Math.Max(0, pkg14.PriceVnd - 200_000),
            PaymentMethod = PaymentMethod.VietQrTransfer
        });
        Assert.True(reg1.Success);

        // Second redemption of same single-use code is rejected
        var val2 = harness.OperationsService.ValidateVoucher(code, pkg14.Id, m2.Id);
        Assert.False(val2.IsValid);

        // Create multi-use voucher, then lock it -> validation must fail
        var multi = harness.OperationsService.CreateOrUpdateVoucher(new CreateOrUpdateVoucherRequest
        {
            Code = "LOCKTEST10",
            Name = "Voucher khóa",
            UsageType = VoucherUsageType.MultiUse,
            DiscountType = VoucherDiscountType.Percent,
            DiscountValue = 10,
            MaxDiscountVnd = 500_000,
            ValidFrom = today.AddDays(-1),
            ValidUntil = today.AddDays(10),
            MaxTotalUses = 10,
            MaxUsesPerMember = 1,
            Reason = "Test lock"
        });
        Assert.True(multi.Success);
        Assert.True(harness.OperationsService.ToggleVoucherLock(multi.Data!, true, "Ngừng ưu đãi khẩn").Success);
        Assert.False(harness.OperationsService.ValidateVoucher("LOCKTEST10", pkg14.Id, m2.Id).IsValid);
    }

    [Fact]
    public void DebtPayment_AndTwoStepRefund_UpdateOrderStatusAndRevokeLedgerSessions()
    {
        var now = FixedTodayUtc7();
        var today = DateOnly.FromDateTime(now.DateTime);
        var harness = new TestStudioHarness(now);

        harness.LoginAsStaff();
        var memberCreate = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Học viên Tài Chính",
            Phone = "0944555666",
            Email = "finance@test.vn",
            Status = MemberStatus.Active
        });
        Assert.True(memberCreate.Success);
        var memberId = memberCreate.Data!;

        var pkgDef = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour && d.PriceVnd >= 2_000_000);

        // Paying under 50% minimum fails
        var underHalf = harness.OperationsService.RegisterPackageAndPay(new DirectPackageRegistrationRequest
        {
            BranchId = "br-hcm-01",
            MemberId = memberId,
            PackageDefinitionId = pkgDef.Id,
            PaidNowVnd = Math.Max(0, (pkgDef.PriceVnd / 2) - 100_000),
            DebtDueDate = today.AddDays(7),
            PaymentMethod = PaymentMethod.Cash
        });
        Assert.False(underHalf.Success);

        // Paying >= 50% (partial payment with debt) succeeds
        var partialPay = (pkgDef.PriceVnd / 2) + 100_000;
        var reg = harness.OperationsService.RegisterPackageAndPay(new DirectPackageRegistrationRequest
        {
            BranchId = "br-hcm-01",
            MemberId = memberId,
            PackageDefinitionId = pkgDef.Id,
            PaidNowVnd = partialPay,
            DebtDueDate = today.AddDays(7),
            PaymentMethod = PaymentMethod.Cash
        });
        Assert.True(reg.Success);
        var order = harness.Store.RegistrationOrders.First(o => o.Id == reg.Data);
        Assert.Equal(RegistrationPaymentStatus.PartiallyPaidDebt, order.Status);
        var debt = order.DebtAmountVnd;
        Assert.True(debt > 0);

        // Settle remaining debt
        var collect = harness.OperationsService.CollectDebtPayment(order.Id, debt, PaymentMethod.VietQrTransfer);
        Assert.True(collect.Success);
        Assert.Equal(0, order.DebtAmountVnd);
        Assert.Equal(RegistrationPaymentStatus.PaidFull, order.Status);

        // Staff proposes refund
        var pkg = harness.Store.MemberPackages.First(p => p.Id == order.CreatedMemberPackageId);
        var remainingBeforeRefund = pkg.RemainingSessions;
        var propose = harness.OperationsService.ProposeRefund(new CreateRefundRequestDto
        {
            RegistrationOrderId = order.Id,
            RefundAmountVnd = partialPay,
            SessionsToRevoke = 2,
            Reason = "Chấn thương nghỉ tập"
        });
        Assert.True(propose.Success);

        // Manager approves refund -> sessions revoked in ledger & order refunded
        harness.LoginAsManager();
        var approve = harness.OperationsService.ReviewRefund(propose.Data!, true, "Xác nhận chứng từ y tế");
        Assert.True(approve.Success);
        Assert.Equal(RegistrationPaymentStatus.Refunded, order.Status);
        Assert.Equal(remainingBeforeRefund - 2, pkg.RemainingSessions);
    }

    [Fact]
    public void FlexibleOneToOnePackage_BlocksBusyInstructor_AndSucceedsWhenFree()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var rooms = harness.Store.Rooms.Where(r => r.BranchId == "br-hcm-01").ToList();
        var ins = harness.Store.Instructors.First(i => i.BranchId == "br-hcm-01");
        var futureDate = DateOnly.FromDateTime(now.AddDays(11).DateTime);

        var memId = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Học viên Private 1-1",
            Phone = "0955666777",
            Email = "vip11@test.vn",
            Status = MemberStatus.Active
        }).Data!;
        var pkg11 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToOne);
        var mpId = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = memId,
            PackageDefinitionId = pkg11.Id,
            Reason = "Gán gói 1-1"
        }).Data!;

        var secondRoomId = rooms.Count > 1 ? rooms[1].Id : rooms[0].Id;

        var openHours = Enumerable.Range(8, 12)
            .Select(h => new TimeOnly(h, 0))
            .Where(t => harness.ScheduleService.CheckTimeAndInstructorConflict(memId, futureDate, t, 55, ins.Id, rooms[0].Id).Success
                     && harness.ScheduleService.CheckTimeAndInstructorConflict(memId, futureDate, t, 55, ins.Id, secondRoomId).Success)
            .ToList();
        Assert.True(openHours.Count >= 2);
        var busyHour = openHours[0];
        var freeHour = openHours.First(h => Math.Abs((h - busyHour).TotalMinutes) >= 120);

        // Create an existing 1-4 session at busyHour with ins in rooms[0]
        var existingRes = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = rooms[0].Id,
            InstructorId = ins.Id,
            TitleVi = "Lớp bận HLV",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = busyHour,
            DurationMinutes = 55,
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1
        });
        Assert.True(existingRes.Success);

        // Busy slot at busyHour + 15m -> fails due to instructor conflict even in another room
        var busyAttempt = harness.ScheduleService.BookFlexiblePackageSession(
            memId, mpId, futureDate, busyHour.AddMinutes(15), 55, ins.Id, secondRoomId);
        Assert.False(busyAttempt.Success);

        // Guaranteed free slot -> succeeds
        var freeAttempt = harness.ScheduleService.BookFlexiblePackageSession(
            memId, mpId, futureDate, freeHour, 55, ins.Id, secondRoomId);
        Assert.True(freeAttempt.Success);
    }

    [Fact]
    public void WriteThroughPersistenceNotifier_ReceivesDirtyAndDeleteEvents_AndHonorsSuppression()
    {
        var harness = new TestStudioHarness();
        var spy = new RecordingPersistenceNotifier();
        harness.Store.AttachPersistence(spy);
        harness.LoginAsManager();

        // Suppressed during hydration -> zero emissions
        harness.Store.SetPersistenceSuppressed(true);
        harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Seed Hydration Test",
            Phone = "0966777888",
            Email = "hydrate@test.vn"
        });
        Assert.Empty(spy.SyncedCollections);
        harness.Store.SetPersistenceSuppressed(false);

        // Normal mutation -> notifies collections
        var created = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Write Through Live Test",
            Phone = "0977888999",
            Email = "writethrough@test.vn"
        });
        Assert.True(created.Success);
        Assert.Contains("members", spy.SyncedCollections);
        Assert.Contains("auditLogs", spy.SyncedCollections);

        // Soft delete -> Hard delete -> notifies document deletion
        var softDel = harness.CrmService.SoftDeleteMember(created.Data!, "Test Xóa");
        Assert.True(softDel.Success);
        var hardDel = harness.CrmService.ApproveHardDeleteMember(created.Data!, true);
        Assert.True(hardDel.Success);
        Assert.Contains(("members", created.Data!), spy.DeletedDocuments);
    }

    [Fact]
    public void OneTwoAndOneFourPackages_Have30DayValidity_AndExpireUnusedSessionsUnlessFrozen()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var defs12 = harness.Store.PackageDefinitions.Where(d => d.Format == ClassFormat.OneToTwo && d.Type != PackageType.Trial).ToList();
        var defs14 = harness.Store.PackageDefinitions.Where(d => d.Format == ClassFormat.OneToFour && d.Type != PackageType.Trial).ToList();
        Assert.NotEmpty(defs12);
        Assert.NotEmpty(defs14);
        Assert.All(defs12.Concat(defs14), d => Assert.Equal(30, d.ValidityDays));

        var mUnfrozen = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Hết hạn không bảo lưu",
            Phone = "0912000111",
            Email = "expire1@test.vn"
        }).Data!;
        var mFrozen = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Bảo lưu giữ buổi",
            Phone = "0912000222",
            Email = "freeze2@test.vn"
        }).Data!;

        var mpUnfrozenId = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = mUnfrozen,
            PackageDefinitionId = defs12[0].Id,
            Reason = "Gói 1-2 thử hết hạn"
        }).Data!;
        var mpFrozenId = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = mFrozen,
            PackageDefinitionId = defs14[0].Id,
            Reason = "Gói 1-4 bảo lưu"
        }).Data!;

        var freezeRes = harness.CrmService.FreezeMemberPackage(new FreezePackageRequest
        {
            MemberPackageId = mpFrozenId,
            FreezeDays = 10,
            Reason = "Đi công tác 10 ngày"
        });
        Assert.True(freezeRes.Success);

        // Advance time 32 days past initial 30-day expiry
        harness.UserContext.SetSimulatedNow(now.AddDays(32));

        var unfrozenAfter = harness.ScheduleService.GetMemberPackages(mUnfrozen).First(p => p.Id == mpUnfrozenId);
        var frozenAfter = harness.ScheduleService.GetMemberPackages(mFrozen).First(p => p.Id == mpFrozenId);

        Assert.Equal(0, unfrozenAfter.RemainingSessions);
        Assert.Contains(harness.Store.SessionLedger,
            l => l.MemberPackageId == mpUnfrozenId && l.TransactionType == SessionTransactionType.Expire && l.DeltaSessions < 0);
        Assert.True(frozenAfter.RemainingSessions > 0);
    }

    [Fact]
    public void LongTermMemberSummaries_ReportTenureAndAttendedSessions()
    {
        var harness = new TestStudioHarness(FixedTodayUtc7());
        harness.LoginAsManager();

        var longTerm = harness.CrmService.GetMemberSummaries("br-hcm-01", segmentFilter: "LongTerm");
        Assert.NotEmpty(longTerm);
        Assert.All(longTerm, s =>
        {
            Assert.True(s.IsLongTermMember);
            Assert.True(s.TenureDays >= 30 || s.TotalAttendedCount >= 10 || s.PackageCount >= 2);
            Assert.True(s.PackageCount >= 0);
        });

        var overdueMemberSummary = longTerm.First(s => s.Member.Id == "mem-10");
        Assert.Equal(0, overdueMemberSummary.TotalRemainingSessions);
    }

    [Fact]
    public void VoucherRequiresCampaignName_AndAutoGeneratesCodeWhenCodeOmitted()
    {
        var now = FixedTodayUtc7();
        var today = DateOnly.FromDateTime(now.DateTime);
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        // Missing campaign name must fail for both single and batch creation
        var missingNameSingle = harness.OperationsService.CreateOrUpdateVoucher(new CreateOrUpdateVoucherRequest
        {
            Code = "",
            Name = "",
            UsageType = VoucherUsageType.MultiUse,
            DiscountType = VoucherDiscountType.Percent,
            DiscountValue = 15,
            MaxDiscountVnd = 500_000,
            ValidFrom = today,
            ValidUntil = today.AddDays(30),
            MaxTotalUses = 20
        });
        Assert.False(missingNameSingle.Success);

        var missingNameBatch = harness.OperationsService.GenerateSingleUseVoucherBatch(new BatchCreateVoucherRequest
        {
            Prefix = "",
            Name = "",
            Count = 5,
            DiscountType = VoucherDiscountType.FixedAmountVnd,
            DiscountValue = 400_000,
            ValidFrom = today,
            ValidUntil = today.AddDays(30)
        });
        Assert.False(missingNameBatch.Success);

        // With required campaign name & blank code -> auto-generates unique code
        var singleRes = harness.OperationsService.CreateOrUpdateVoucher(new CreateOrUpdateVoucherRequest
        {
            Code = "",
            Name = "Ưu đãi Thành viên Thân thiết",
            UsageType = VoucherUsageType.MultiUse,
            DiscountType = VoucherDiscountType.Percent,
            DiscountValue = 15,
            MaxDiscountVnd = 500_000,
            ValidFrom = today,
            ValidUntil = today.AddDays(30),
            MaxTotalUses = 20
        });
        Assert.True(singleRes.Success, singleRes.Message);
        var singleCreated = harness.Store.Vouchers.First(v => v.Id == singleRes.Data);
        Assert.False(string.IsNullOrWhiteSpace(singleCreated.Code));
        Assert.Equal("Ưu đãi Thành viên Thân thiết", singleCreated.CampaignName);

        // Batch of 5 single-use vouchers with blank Prefix & required Name -> auto-generates 5 unique codes under 1 campaign
        var batchRes = harness.OperationsService.GenerateSingleUseVoucherBatch(new BatchCreateVoucherRequest
        {
            Prefix = "",
            Name = "Ưu đãi Giáng Sinh",
            Count = 5,
            DiscountType = VoucherDiscountType.FixedAmountVnd,
            DiscountValue = 400_000,
            MinTuitionVnd = 2_000_000,
            ValidFrom = today,
            ValidUntil = today.AddDays(30)
        });
        Assert.True(batchRes.Success, batchRes.Message);
        Assert.Equal(5, batchRes.Data!.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var createdCodeList = batchRes.Data!;
        var createdVouchers = harness.Store.Vouchers.Where(v => createdCodeList.Contains(v.Code)).ToList();
        var campKey = createdVouchers[0].CampaignKey;
        Assert.All(createdVouchers, v => Assert.Equal(campKey, v.CampaignKey));

        var group = harness.OperationsService.GetVoucherGroups().First(g => g.CampaignKey == campKey);
        Assert.Equal(5, group.TotalCodeCount);
        Assert.Equal(0, group.UsedCount);
        Assert.Equal(5, group.UnusedCount);
        Assert.Equal(5, group.AvailableToDispenseCount);

        // Public registration suggestions never expose SingleUse codes
        Assert.DoesNotContain(harness.OperationsService.GetAvailableVouchersForRegistration(), v => v.UsageType == VoucherUsageType.SingleUse);
    }

    [Fact]
    public void DispenseVoucherCodes_EnforcesRemainingLimit_AndAllowsRedemptionAfterDispense()
    {
        var now = FixedTodayUtc7();
        var today = DateOnly.FromDateTime(now.DateTime);
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var batchRes = harness.OperationsService.GenerateSingleUseVoucherBatch(new BatchCreateVoucherRequest
        {
            Prefix = "",
            Name = "Lô Test Lấy Mã",
            Count = 4,
            DiscountType = VoucherDiscountType.FixedAmountVnd,
            DiscountValue = 300_000,
            MinTuitionVnd = 2_000_000,
            ValidFrom = today.AddDays(-1),
            ValidUntil = today.AddDays(30)
        });
        Assert.True(batchRes.Success);

        var campKey = harness.Store.Vouchers.First(v => v.Code == batchRes.Data![0]).CampaignKey;

        // Take 2 unused codes -> 2 left available
        var d1 = harness.OperationsService.DispenseVoucherCodes(campKey, 2);
        Assert.True(d1.Success, d1.Message);
        Assert.Equal(2, d1.Data!.Codes.Count);
        Assert.Equal(2, d1.Data.RemainingAvailableCount);

        // Requesting 3 (> remaining 2) must fail
        var exceed = harness.OperationsService.DispenseVoucherCodes(campKey, 3);
        Assert.False(exceed.Success);

        // Take remaining 2 -> 0 left available
        var d2 = harness.OperationsService.DispenseVoucherCodes(campKey, 2);
        Assert.True(d2.Success);
        Assert.Equal(0, d2.Data!.RemainingAvailableCount);
        Assert.Empty(d1.Data.Codes.Intersect(d2.Data.Codes));

        // Dispensed unused code is redeemable at checkout and updates UsedCount / UnusedCount
        var pkg14 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour && d.PriceVnd >= 3_000_000);
        var mem = harness.Store.Members[0];
        var reg = harness.OperationsService.RegisterPackageAndPay(new DirectPackageRegistrationRequest
        {
            BranchId = "br-hcm-01",
            MemberId = mem.Id,
            PackageDefinitionId = pkg14.Id,
            VoucherCode = d1.Data.Codes[0],
            PaidNowVnd = Math.Max(0, pkg14.PriceVnd - 300_000),
            PaymentMethod = PaymentMethod.VietQrTransfer
        });
        Assert.True(reg.Success, reg.Message);

        var updatedGroup = harness.OperationsService.GetVoucherGroups().First(g => g.CampaignKey == campKey);
        Assert.Equal(1, updatedGroup.UsedCount);
        Assert.Equal(3, updatedGroup.UnusedCount);
        Assert.Equal(0, updatedGroup.AvailableToDispenseCount);
    }

    [Fact]
    public void ExportVouchersExcel_ProducesValidXlsxArchive_WithUsedAndUnusedStatusColumn()
    {
        var harness = new TestStudioHarness(FixedTodayUtc7());
        harness.LoginAsManager();

        var xlsxBytes = harness.OperationsService.ExportVouchersExcel(campaignKey: "camp-vip-500k");
        Assert.NotNull(xlsxBytes);
        Assert.True(xlsxBytes.Length > 500);
        // Valid ZIP / XLSX signature ("PK")
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);

        using var ms = new MemoryStream(xlsxBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
        Assert.NotNull(zip.GetEntry("xl/styles.xml"));
        var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
        Assert.NotNull(sheetEntry);

        using var reader = new StreamReader(sheetEntry!.Open(), Encoding.UTF8);
        var sheetXml = reader.ReadToEnd();
        Assert.Contains("Đã sử dụng / Chưa sử dụng", sheetXml);
        Assert.Contains("Đã sử dụng", sheetXml);
        Assert.Contains("Chưa sử dụng", sheetXml);
        Assert.Contains("SORA1LAN-01", sheetXml);
        Assert.Contains("SORA1LAN-02", sheetXml);
    }

    [Fact]
    public void AdminCanEditMemberProfile_AndSyncsLinkedAccount_WhileStaffCannotEditExistingMember()
    {
        var harness = new TestStudioHarness(FixedTodayUtc7());
        harness.LoginAsManager();

        var created = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Phạm Thảo Nguyên",
            Phone = "0945111222",
            Email = "thaonguyen.old@gmail.com"
        });
        Assert.True(created.Success);
        var memberId = created.Data!;

        // Staff cannot edit an existing member's profile
        harness.LoginAsStaff();
        var staffUpdate = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            ExistingMemberId = memberId,
            BranchId = "br-hcm-01",
            FullName = "Phạm Thảo Nguyên (Staff Sửa)",
            Phone = "0945111333",
            Email = "staff@gmail.com"
        });
        Assert.False(staffUpdate.Success);

        // Admin edits member info and linked account updates in sync
        harness.LoginAsManager();
        var adminUpdate = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            ExistingMemberId = memberId,
            BranchId = "br-hcm-01",
            FullName = "Phạm Thảo Nguyên Mới",
            Phone = "0945999888",
            Email = "thaonguyen.new@gmail.com",
            Status = MemberStatus.Active,
            Source = "Giới thiệu",
            TagsCsv = "VIP, Pilates"
        });
        Assert.True(adminUpdate.Success, adminUpdate.Message);

        var updatedMember = harness.CrmService.GetMemberSummary(memberId)!.Member;
        var linkedAccount = harness.AccountService.GetAccountForMember(memberId)!;
        Assert.Equal("Phạm Thảo Nguyên Mới", updatedMember.FullName);
        Assert.Equal("0945999888", updatedMember.Phone);
        Assert.Equal("thaonguyen.new@gmail.com", updatedMember.Email);
        Assert.Equal("Phạm Thảo Nguyên Mới", linkedAccount.FullName);
        Assert.Equal("0945999888", linkedAccount.LoginPhone);
        Assert.Equal("thaonguyen.new@gmail.com", linkedAccount.Email);
    }

    [Fact]
    public void Notifications_HaveVietnameseEventLabels_NoCodeSyntax_AndSupportDeletePast()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        foreach (var ev in Enum.GetValues<NotificationEventType>())
        {
            var vi = PilatesStudio.Application.Security.StudioDisplayText.GetNotificationEventNameVi(ev);
            Assert.False(string.IsNullOrWhiteSpace(vi));
            Assert.NotEqual(ev.ToString(), vi);
        }

        Assert.All(harness.Store.NotificationTemplates, t =>
        {
            Assert.DoesNotContain("{{", t.TemplateVi);
            Assert.DoesNotContain("}}", t.TemplateVi);
        });

        var initialCount = harness.OperationsService.GetNotificationLogs("br-hcm-01").Count;
        Assert.True(initialCount > 0);

        var firstId = harness.OperationsService.GetNotificationLogs("br-hcm-01")[0].Id;
        var singleDel = harness.OperationsService.DeleteNotificationLog(firstId);
        Assert.True(singleDel.Success, singleDel.Message);
        Assert.Equal(initialCount - 1, harness.OperationsService.GetNotificationLogs("br-hcm-01").Count);

        var bulkDel = harness.OperationsService.DeletePastNotificationLogs("br-hcm-01");
        Assert.True(bulkDel.Success, bulkDel.Message);
        Assert.Empty(harness.OperationsService.GetNotificationLogs("br-hcm-01"));
    }
}

