using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Quản lý ngữ cảnh người dùng & vai trò đang đăng nhập.
/// </summary>
public interface ICurrentUserContext
{
    bool IsAuthenticated { get; }
    string CurrentAccountId { get; }
    UserRole CurrentRole { get; }
    string CurrentBranchId { get; }
    string CurrentActorName { get; }
    string CurrentInstructorId { get; }
    string CurrentMemberId { get; }
    DateTimeOffset SimulatedNow { get; }
    event Action? OnContextChanged;

    void SwitchRole(UserRole role, string? specificMemberId = null, string? specificInstructorId = null);
    void SetAuthenticatedUser(PilatesStudio.Domain.Entities.UserAccount account);
    void SwitchBranch(string branchId);
    void SetSimulatedNow(DateTimeOffset simulatedNow);
    void Logout();
}

