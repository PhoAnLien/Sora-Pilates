using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Hợp đồng dịch vụ Tài khoản, Xác thực và Khôi phục mật khẩu.
/// </summary>
public interface IAccountService
{
    IReadOnlyList<UserAccount> GetAccounts(string branchId, UserRole? roleFilter = null, string? searchKeyword = null);
    PagedResult<UserAccount> GetAccountsPaged(string branchId, int page, int pageSize, UserRole? roleFilter = null, string? searchKeyword = null)
        => GetAccounts(branchId, roleFilter, searchKeyword).ToPaged(page, pageSize);
    UserAccount? GetAccountForMember(string memberId);
    UserAccount? GetAccountById(string accountId);
    ServiceResult<IssuedAccountCredentialsDto> CreateMemberAccount(CreateMemberAccountRequest request);
    ServiceResult<IssuedAccountCredentialsDto> CreateStaffOrInstructorAccount(CreateStaffOrInstructorAccountRequest request);
    ServiceResult<IssuedAccountCredentialsDto> ResetTemporaryPassword(string accountId, string reason);
    ServiceResult<bool> ToggleAccountLock(string accountId, bool lockAccount, string reason);
    ServiceResult<bool> CompleteFirstLoginPasswordChange(string accountId, string newPassword);
    ServiceResult<bool> ChangePassword(string currentPassword, string newPassword);
    ServiceResult<UserAccount> Authenticate(string phoneOrEmail, string password);
    Task<ServiceResult<UserAccount>> AuthenticateAsync(string phoneOrEmail, string password, string? firebaseWebApiKey = null, CancellationToken ct = default);
    Task EnsureFirebaseAuthUserAsync(string email, string? password, string? firebaseWebApiKey, CancellationToken ct = default);
    ServiceResult<string> RequestTrialRegistration(string branchId, string fullName, string phone, string email, string goal);
    ServiceResult<string> RequestPasswordReset(string phoneOrEmail);
    Task<ServiceResult<string>> RequestPasswordResetViaEmailAsync(string phoneOrEmail, string? firebaseWebApiKey, CancellationToken ct = default);
    ServiceResult<UserAccount> RegisterMemberAccount(string branchId, string fullName, string phone, string email, DateOnly? birthDate, string gender, string password);
    ServiceResult<bool> UpdateMyDisplayName(string newFullName);
}

