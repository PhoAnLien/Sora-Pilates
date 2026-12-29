using PilatesStudio.Application.Interfaces;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Infrastructure.Services;

public sealed class CurrentUserContext : ICurrentUserContext
{
    public bool IsAuthenticated { get; private set; } = false;
    public string CurrentAccountId { get; private set; } = "";
    public UserRole CurrentRole { get; private set; } = UserRole.Member;
    public string CurrentBranchId { get; private set; } = "br-hcm-01";
    public string CurrentInstructorId { get; private set; } = "";
    public string CurrentMemberId { get; private set; } = "";
    private DateTimeOffset? _simulatedNowOverride;
    public DateTimeOffset SimulatedNow => _simulatedNowOverride ?? DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));

    private string? _authenticatedDisplayName;
    public string CurrentActorName => !string.IsNullOrWhiteSpace(_authenticatedDisplayName)
        ? _authenticatedDisplayName
        : CurrentRole switch
        {
            UserRole.Manager => "Quản lý",
            UserRole.Staff => "Nhân viên",
            UserRole.Instructor => "Giảng viên",
            UserRole.Member => "Học viên",
            _ => "Khách"
        };

    public event Action? OnContextChanged;

    public void SetAuthenticatedUser(PilatesStudio.Domain.Entities.UserAccount account)
    {
        IsAuthenticated = true;
        CurrentAccountId = account.Id;
        CurrentRole = account.Role;
        CurrentBranchId = account.BranchId;
        _authenticatedDisplayName = account.FullName;
        CurrentMemberId = !string.IsNullOrWhiteSpace(account.LinkedMemberId) ? account.LinkedMemberId : "";
        CurrentInstructorId = !string.IsNullOrWhiteSpace(account.LinkedInstructorId) ? account.LinkedInstructorId : "";
        OnContextChanged?.Invoke();
    }

    public void SwitchRole(UserRole role, string? specificMemberId = null, string? specificInstructorId = null)
    {
        IsAuthenticated = true;
        CurrentRole = role;
        _authenticatedDisplayName = null;
        if (!string.IsNullOrWhiteSpace(specificMemberId))
            CurrentMemberId = specificMemberId;
        if (!string.IsNullOrWhiteSpace(specificInstructorId))
            CurrentInstructorId = specificInstructorId;
        OnContextChanged?.Invoke();
    }

    public void SwitchBranch(string branchId)
    {
        CurrentBranchId = branchId;
        OnContextChanged?.Invoke();
    }

    public void SetSimulatedNow(DateTimeOffset simulatedNow)
    {
        _simulatedNowOverride = simulatedNow;
        OnContextChanged?.Invoke();
    }

    public void Logout()
    {
        IsAuthenticated = false;
        CurrentAccountId = "";
        CurrentRole = UserRole.Member;
        CurrentMemberId = "";
        CurrentInstructorId = "";
        _authenticatedDisplayName = null;
        OnContextChanged?.Invoke();
    }
}
