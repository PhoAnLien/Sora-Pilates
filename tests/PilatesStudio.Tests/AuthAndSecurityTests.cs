using System.Security.Cryptography;
using System.Text;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Infrastructure.Services;
using PilatesStudio.Web.Extensions;

namespace PilatesStudio.Tests;

public class AuthAndSecurityTests
{
    [Fact]
    public void HashPassword_ProducesSaltedPbkdf2Format_WithUniqueSalts()
    {
        var hash1 = AccountService.HashPassword("Sora@2026!");
        var hash2 = AccountService.HashPassword("Sora@2026!");

        Assert.StartsWith("PBKDF2$100000$", hash1);
        Assert.NotEqual(hash1, hash2);
        Assert.True(AccountService.VerifyPassword("Sora@2026!", hash1, out var upgrade1));
        Assert.False(upgrade1);
        Assert.True(AccountService.VerifyPassword("Sora@2026!", hash2, out var upgrade2));
        Assert.False(upgrade2);
        Assert.False(AccountService.VerifyPassword("WrongPass!", hash1, out _));
    }

    [Fact]
    public void Authenticate_UpgradesLegacySha256Hash_ToSaltedPbkdf2()
    {
        var harness = new TestStudioHarness();
        var legacyHash = AccountService.ComputeSha256Hash("LegacyPass@123");

        var account = new UserAccount
        {
            Id = "acc-legacy-01",
            BranchId = "br-hcm-01",
            LoginPhone = "0999888777",
            Email = "legacy.upgrade999@sorapilates.vn",
            FullName = "Tài khoản Legacy",
            Role = UserRole.Member,
            PasswordHash = legacyHash,
            MustChangePasswordOnFirstLogin = false,
            IsLocked = false
        };
        harness.Store.UserAccounts.Add(account);

        var auth = harness.AccountService.Authenticate("0999888777", "LegacyPass@123");

        Assert.True(auth.Success, auth.Message);
        Assert.True(harness.UserContext.IsAuthenticated);
        Assert.StartsWith("PBKDF2$100000$", account.PasswordHash);
        Assert.True(AccountService.VerifyPassword("LegacyPass@123", account.PasswordHash, out var stillNeedsUpgrade));
        Assert.False(stillNeedsUpgrade);
    }

    [Fact]
    public void UnauthenticatedContext_IsBlockedFromSensitiveMutations()
    {
        var harness = new TestStudioHarness();
        harness.Logout();
        Assert.False(harness.UserContext.IsAuthenticated);

        var session = harness.Store.Sessions.First(s => !s.IsCancelled && s.StartTime > harness.UserContext.SimulatedNow);
        var member = harness.Store.Members.First();
        var order = harness.Store.RegistrationOrders.First();

        Assert.False(harness.ScheduleService.BookOrJoinWaitlist(session.Id, member.Id).Success);
        Assert.False(harness.ScheduleService.RespondToInstructorAssignment(session.Id, true, "test").Success);
        Assert.False(harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = harness.Store.Rooms.First().Id,
            InstructorId = harness.Store.Instructors.First().Id,
            TitleVi = "Lớp test guest",
            Format = ClassFormat.OneToFour,
            StartDate = DateOnly.FromDateTime(harness.UserContext.SimulatedNow.AddDays(5).DateTime),
            StartTimeOfDay = new TimeOnly(9, 0),
            RepeatWeeks = 1
        }).Success);
        Assert.False(harness.OperationsService.ReconcileOrderWithBank(order.Id).Success);
        Assert.False(harness.OperationsService.CloseCashierShift("br-hcm-01", "test").Success);
        Assert.False(harness.OperationsService.RegisterPackageAndPay(new DirectPackageRegistrationRequest
        {
            BranchId = "br-hcm-01",
            MemberId = member.Id,
            PackageDefinitionId = harness.Store.PackageDefinitions.First().Id,
            PaidNowVnd = 1_000_000
        }).Success);
        Assert.False(harness.AccountService.CreateMemberAccount(new CreateMemberAccountRequest
        {
            FullName = "Guest Attempt",
            Phone = "0901122334"
        }).Success);
    }

    [Fact]
    public void StaffCannotApproveRefundOrHideRatingComment_OnlyManagerCan()
    {
        var harness = new TestStudioHarness();
        var order = harness.Store.RegistrationOrders.First(o => o.Status != RegistrationPaymentStatus.Refunded);

        harness.LoginAsStaff();
        var propose = harness.OperationsService.ProposeRefund(new CreateRefundRequestDto
        {
            RegistrationOrderId = order.Id,
            RefundAmountVnd = 500_000,
            SessionsToRevoke = 1,
            Reason = "Khách chuyển công tác"
        });
        Assert.True(propose.Success);

        var staffReview = harness.OperationsService.ReviewRefund(propose.Data!, true, "Staff tự duyệt");
        Assert.False(staffReview.Success);

        if (harness.Store.ClassRatings.Count > 0)
        {
            var staffHide = harness.RatingService.HideOrRestoreRatingComment(harness.Store.ClassRatings.First().Id, true, "Test");
            Assert.False(staffHide.Success);
        }

        harness.LoginAsManager();
        var mgrReview = harness.OperationsService.ReviewRefund(propose.Data!, true, "Quản lý đồng ý hoàn");
        Assert.True(mgrReview.Success);
    }

    [Fact]
    public void CompleteFirstLoginPasswordChange_RejectsWeakPassword_AndAcceptsStrongPassword()
    {
        var harness = new TestStudioHarness();
        harness.LoginAsStaff();

        var created = harness.AccountService.CreateMemberAccount(new CreateMemberAccountRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Nguyễn Thu Hà",
            Phone = "0987654321",
            Email = "thuha@test.vn",
            BirthDate = new DateOnly(1998, 5, 12)
        });
        Assert.True(created.Success);
        var acc = created.Data!.Account;
        Assert.True(acc.MustChangePasswordOnFirstLogin);

        var weak = harness.AccountService.CompleteFirstLoginPasswordChange(acc.Id, "123456");
        Assert.False(weak.Success);

        var strong = harness.AccountService.CompleteFirstLoginPasswordChange(acc.Id, "SoraPilates#2026");
        Assert.True(strong.Success);
        Assert.False(acc.MustChangePasswordOnFirstLogin);

        var login = harness.AccountService.Authenticate(acc.LoginPhone, "SoraPilates#2026");
        Assert.True(login.Success);
    }

    [Fact]
    public void JwtSigningKey_ProductionModeRejectsMissingOrPlaceholderSecret()
    {
        Assert.Throws<InvalidOperationException>(() => JwtTokenService.ResolveSigningKey(null, isProduction: true));
        Assert.Throws<InvalidOperationException>(() => JwtTokenService.ResolveSigningKey("short-key", isProduction: true));
        Assert.Throws<InvalidOperationException>(() => JwtTokenService.ResolveSigningKey("CHANGE_THIS_VIA_ENV_VAR_MIN_32_CHARS_LONG", isProduction: true));

        var devKey = JwtTokenService.ResolveSigningKey(null, isProduction: false);
        Assert.False(string.IsNullOrWhiteSpace(devKey));

        var prodKey = JwtTokenService.ResolveSigningKey("SoraStudioProductionJwtSecretKey_2026_Secure!", isProduction: true);
        Assert.Equal("SoraStudioProductionJwtSecretKey_2026_Secure!", prodKey);
    }
}

