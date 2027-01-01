using System.Net;
using System.Security.Cryptography;
using System.Text;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai Bước 8.2: Quản lý & Cấp tài khoản (CR-01a & Spec v1.2 mục 2 & 5.1.B).
/// - Học viên không tự đăng ký; Nhân viên hoặc Quản lý tạo tài khoản cho khách -> sinh mật khẩu tạm chỉ hiển thị 1 lần, lưu bản băm SHA-256.
/// - Quản lý tạo/khóa tài khoản Nhân viên và HLV.
/// - Học viên đăng nhập lần đầu bắt buộc đổi mật khẩu tạm.
/// </summary>
public sealed class AccountService : IAccountService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;
    private readonly ICrmAndPackageService _crmPkg;

    public AccountService(InMemoryStudioStore store, ICurrentUserContext user, ICrmAndPackageService crmPkg)
    {
        _store = store;
        _user = user;
        _crmPkg = crmPkg;
    }

    public IReadOnlyList<UserAccount> GetAccounts(string branchId, UserRole? roleFilter = null, string? searchKeyword = null)
    {
        // Nhân viên chỉ được xem danh sách tài khoản Học viên; Quản lý xem toàn bộ (kể cả Nhân viên & HLV)
        if (_user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            throw new SecurityAccessDeniedException("Bảo mật: Chỉ Quản lý và Nhân viên mới được truy cập danh sách tài khoản.");

        var query = _store.UserAccounts.Where(a => a.BranchId == branchId);
        if (_user.CurrentRole == UserRole.Staff)
            query = query.Where(a => a.Role == UserRole.Member);
        else if (roleFilter.HasValue)
            query = query.Where(a => a.Role == roleFilter.Value);

        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            query = query.Where(a => a.FullName.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || a.Email.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        return query.OrderByDescending(a => a.CreatedAtUtc).ToList();
    }

    public UserAccount? GetAccountForMember(string memberId)
        => _store.UserAccounts.FirstOrDefault(a => a.LinkedMemberId == memberId);

    public UserAccount? GetAccountById(string accountId)
        => string.IsNullOrWhiteSpace(accountId)
            ? null
            : _store.UserAccounts.FirstOrDefault(a => a.Id == accountId);

    public ServiceResult<IssuedAccountCredentialsDto> CreateMemberAccount(CreateMemberAccountRequest req)
    {
        try
        {
            // Kiểm tra quyền ở tầng Application: chỉ Nhân viên và Quản lý được tạo tài khoản cho khách (CR-01a)
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberAccountCreation, "Tạo tài khoản cho khách (Học viên)");

            if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Phone))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Họ tên và Số điện thoại là bắt buộc.");

            if (!req.BirthDate.HasValue)
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Vui lòng nhập ngày tháng năm sinh của học viên.");

            var cleanEmail = Sanitize(req.Email).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@') || !cleanEmail.Contains('.'))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Email đăng nhập hợp lệ là bắt buộc (khớp với quy định đăng ký tài khoản).");

            var customPassword = (req.InitialPassword ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(customPassword) && customPassword.Length < 6)
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Mật khẩu ban đầu phải có tối thiểu 6 ký tự (hoặc để trống để hệ thống tự sinh).");

            var cleanPhone = Sanitize(req.Phone);
            var normalizedPhone = NormalizePhone(cleanPhone);

            lock (_store.SyncLock)
            {
                var dupEmail = _store.UserAccounts.FirstOrDefault(a =>
                    !string.IsNullOrWhiteSpace(a.Email) &&
                    a.Email.Trim().Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
                if (dupEmail is not null)
                    return ServiceResult<IssuedAccountCredentialsDto>.Fail($"Email '{cleanEmail}' đã được đăng ký trên tài khoản '{dupEmail.FullName}'.");

                var dupAcc = _store.UserAccounts.FirstOrDefault(a => NormalizePhone(a.LoginPhone) == normalizedPhone);
                if (dupAcc is not null)
                    return ServiceResult<IssuedAccountCredentialsDto>.Fail($"Số điện thoại '{cleanPhone}' đã được cấp tài khoản cho '{dupAcc.FullName}'.");

                var dupMem = _store.Members.FirstOrDefault(m => NormalizePhone(m.Phone) == normalizedPhone);
                if (dupMem is not null)
                    return ServiceResult<IssuedAccountCredentialsDto>.Fail($"Số điện thoại '{cleanPhone}' đã tồn tại trên hồ sơ '{dupMem.FullName}'.");

                var newMember = new Member
                {
                    Id = $"mem-{Guid.NewGuid().ToString("N")[..6]}",
                    BranchId = req.BranchId,
                    FullName = Sanitize(req.FullName),
                    Phone = cleanPhone,
                    Email = cleanEmail,
                    BirthDate = req.BirthDate,
                    Gender = Sanitize(req.Gender),
                    EmergencyContact = Sanitize(req.EmergencyContact),
                    Source = Sanitize(req.Source),
                    Status = MemberStatus.Active,
                    Tags = new() { "Tài khoản mới" }
                };
                _store.Members.Insert(0, newMember);

                var plainTempPassword = string.IsNullOrWhiteSpace(customPassword)
                    ? GenerateOneTimeTempPassword()
                    : customPassword;
                var account = new UserAccount
                {
                    Id = $"acc-{newMember.Id}",
                    BranchId = req.BranchId,
                    LoginPhone = cleanPhone,
                    FullName = newMember.FullName,
                    Email = cleanEmail,
                    Role = UserRole.Member,
                    LinkedMemberId = newMember.Id,
                    PasswordHash = HashPassword(plainTempPassword),
                    MustChangePasswordOnFirstLogin = true,
                    IsLocked = false,
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                };
                _store.UserAccounts.Insert(0, account);

                // Tùy chọn: Đăng ký luôn gói tập ngay khi tạo tài khoản tại quầy
                var pkgSummary = "";
                if (!string.IsNullOrWhiteSpace(req.InitialPackageDefinitionId))
                {
                    var pkgRes = _crmPkg.AssignPackageToMember(new AssignPackageRequest
                    {
                        MemberId = newMember.Id,
                        PackageDefinitionId = req.InitialPackageDefinitionId,
                        Reason = "Đăng ký gói tập ngay khi tạo tài khoản mới tại quầy"
                    });
                    if (pkgRes.Success)
                        pkgSummary = $" Đã kích hoạt gói tập đi kèm ({pkgRes.Data}).";
                }

                // Ghi log thông báo gửi mật khẩu tạm cho học viên qua In-App Push / Email
                var cost = 0;
                _store.NotificationLogs.Insert(0, new NotificationLog
                {
                    BranchId = req.BranchId,
                    EventType = NotificationEventType.AccountCredentialsIssued,
                    Channel = req.SendCredentialsChannel,
                    RecipientName = newMember.FullName,
                    RecipientContact = cleanPhone,
                    Content = $"Chào mừng {newMember.FullName} đến với Sora Pilates & Yoga! Tài khoản học viên của bạn đã sẵn sàng hoạt động. Vui lòng đổi mật khẩu ở lần đăng nhập đầu tiên để bảo mật thông tin.",
                    DeliveryStatus = "Delivered",
                    CostVnd = cost,
                    SentAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                RecordAudit(
                    "CREATE_MEMBER_ACCOUNT",
                    "UserAccount",
                    account.Id,
                    $"Nhân viên tạo tài khoản học viên mới & gửi mật khẩu tạm qua {req.SendCredentialsChannel}",
                    "Trống",
                    $"{account.FullName} (SĐT: {account.LoginPhone}, MemberId: {newMember.Id})");

                _store.MarkChanged("members", "users", "notificationLogs", "auditLogs");

                var deliveryMsg = $"Đã gửi thông tin đăng nhập và mật khẩu tạm qua {StudioDisplayText.GetNotificationChannelVi(req.SendCredentialsChannel)}.{pkgSummary}";
                var dto = new IssuedAccountCredentialsDto(account, plainTempPassword, newMember.Id, null, deliveryMsg);

                return ServiceResult<IssuedAccountCredentialsDto>.Ok(
                    dto,
                    $"Đã tạo tài khoản học viên cho '{newMember.FullName}'. Mật khẩu tạm chỉ hiển thị 1 lần bên dưới!");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<IssuedAccountCredentialsDto>.Fail(ex.Message);
        }
    }

    public ServiceResult<IssuedAccountCredentialsDto> CreateStaffOrInstructorAccount(CreateStaffOrInstructorAccountRequest req)
    {
        try
        {
            // Bảo mật: Chỉ Quản lý mới được tạo tài khoản Nhân viên và HLV (Spec v1.2 mục 2)
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.UserAndSystemConfig, "Tạo tài khoản Nhân viên / HLV");

            if (req.Role is not (UserRole.Staff or UserRole.Instructor))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Chỉ cho phép tạo tài khoản vai trò Nhân viên (Staff) hoặc HLV (Instructor).");

            if (string.IsNullOrWhiteSpace(req.FullName))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Họ và tên là bắt buộc.");

            var cleanEmail = Sanitize(req.Email).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@') || !cleanEmail.Contains('.'))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Email đăng nhập hợp lệ là bắt buộc.");

            var cleanPhone = Sanitize(req.Phone);
            var normalizedPhone = NormalizePhone(cleanPhone);

            var customPassword = (req.InitialPassword ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(customPassword) && customPassword.Length < 6)
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Mật khẩu ban đầu phải có tối thiểu 6 ký tự (hoặc để trống để hệ thống tự sinh).");

            lock (_store.SyncLock)
            {
                var dupEmail = _store.UserAccounts.FirstOrDefault(a =>
                    !string.IsNullOrWhiteSpace(a.Email) &&
                    a.Email.Trim().Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
                if (dupEmail is not null)
                    return ServiceResult<IssuedAccountCredentialsDto>.Fail($"Email '{cleanEmail}' đã tồn tại trên tài khoản '{dupEmail.FullName}'.");

                if (!string.IsNullOrWhiteSpace(normalizedPhone))
                {
                    var dupAcc = _store.UserAccounts.FirstOrDefault(a => NormalizePhone(a.LoginPhone) == normalizedPhone);
                    if (dupAcc is not null)
                        return ServiceResult<IssuedAccountCredentialsDto>.Fail($"Số điện thoại '{cleanPhone}' đã tồn tại trên tài khoản '{dupAcc.FullName}'.");
                }

                string? linkedInsId = null;
                if (req.Role == UserRole.Instructor)
                {
                    var newIns = new Instructor
                    {
                        Id = $"ins-{Guid.NewGuid().ToString("N")[..5]}",
                        BranchId = req.BranchId,
                        FullName = Sanitize(req.FullName),
                        Phone = cleanPhone,
                        Email = cleanEmail,
                        Certifications = Sanitize(req.Certifications),
                        BaseRatePerSessionVnd = req.BaseRatePerSessionVnd,
                        AssistantRateVnd = 200_000,
                        PrivateCommissionPercent = 30,
                        Specialties = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.Private, ClassType.SemiPrivate }
                    };
                    _store.Instructors.Add(newIns);
                    linkedInsId = newIns.Id;
                }

                var plainTempPassword = string.IsNullOrWhiteSpace(customPassword)
                    ? GenerateOneTimeTempPassword()
                    : customPassword;
                var account = new UserAccount
                {
                    Id = $"acc-{Guid.NewGuid().ToString("N")[..6]}",
                    BranchId = req.BranchId,
                    LoginPhone = cleanPhone,
                    FullName = Sanitize(req.FullName),
                    Email = cleanEmail,
                    Role = req.Role,
                    LinkedInstructorId = linkedInsId,
                    PasswordHash = HashPassword(plainTempPassword),
                    MustChangePasswordOnFirstLogin = true,
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                };
                _store.UserAccounts.Insert(0, account);

                RecordAudit(
                    "CREATE_STAFF_ACCOUNT",
                    "UserAccount",
                    account.Id,
                    $"Quản lý cấp tài khoản nhân sự ({req.Role})",
                    "Trống",
                    $"{account.FullName} ({account.Email} - {account.Role})");

                _store.MarkChanged("users", "instructors", "auditLogs");

                var deliveryMsg = string.IsNullOrWhiteSpace(customPassword)
                    ? $"Đã cấp mật khẩu tạm tự sinh cho email {cleanEmail}."
                    : $"Đã tạo tài khoản với mật khẩu ban đầu cho email {cleanEmail}.";
                var dto = new IssuedAccountCredentialsDto(account, plainTempPassword, null, linkedInsId, deliveryMsg);
                return ServiceResult<IssuedAccountCredentialsDto>.Ok(dto, $"Đã tạo tài khoản {PermissionMatrix.GetRoleNameVi(req.Role)} cho '{account.FullName}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<IssuedAccountCredentialsDto>.Fail(ex.Message);
        }
    }

    public ServiceResult<IssuedAccountCredentialsDto> ResetTemporaryPassword(string accountId, string reason)
    {
        try
        {
            if (_user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Bảo mật: Không có quyền cấp lại mật khẩu tạm.");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<IssuedAccountCredentialsDto>.Fail("Bắt buộc nhập lý do khi cấp lại mật khẩu tạm.");

            lock (_store.SyncLock)
            {
                var acc = _store.UserAccounts.FirstOrDefault(a => a.Id == accountId);
                if (acc is null) return ServiceResult<IssuedAccountCredentialsDto>.Fail("Không tìm thấy tài khoản.");

                // Nhân viên chỉ được cấp lại mật khẩu tạm cho Học viên, không được reset tài khoản Quản lý/HLV
                if (_user.CurrentRole == UserRole.Staff && acc.Role != UserRole.Member)
                    return ServiceResult<IssuedAccountCredentialsDto>.Fail("Bảo mật: Nhân viên chỉ được cấp lại mật khẩu tạm cho Học viên.");

                var plainTemp = GenerateOneTimeTempPassword();
                acc.PasswordHash = HashPassword(plainTemp);
                acc.MustChangePasswordOnFirstLogin = true;

                RecordAudit("RESET_TEMP_PASSWORD", "UserAccount", acc.Id, reason, "OldHash", "NewHash (MustChangePassword=true)");
                _store.MarkChanged("users", "auditLogs");

                var targetContact = !string.IsNullOrWhiteSpace(acc.Email) ? acc.Email : acc.LoginPhone;
                var dto = new IssuedAccountCredentialsDto(acc, plainTemp, acc.LinkedMemberId, acc.LinkedInstructorId, $"Đã cấp lại mật khẩu tạm cho email {targetContact}.");
                return ServiceResult<IssuedAccountCredentialsDto>.Ok(dto, $"Đã cấp lại mật khẩu tạm mới cho '{acc.FullName}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<IssuedAccountCredentialsDto>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> ToggleAccountLock(string accountId, bool lockAccount, string reason)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.UserAndSystemConfig, "Khóa / Mở khóa tài khoản & Thu hồi phiên");
            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Bắt buộc nhập lý do khi khóa hoặc mở khóa tài khoản.");

            lock (_store.SyncLock)
            {
                var acc = _store.UserAccounts.FirstOrDefault(a => a.Id == accountId);
                if (acc is null) return ServiceResult<bool>.Fail("Không tìm thấy tài khoản.");

                acc.IsLocked = lockAccount;
                RecordAudit(
                    lockAccount ? "LOCK_ACCOUNT" : "UNLOCK_ACCOUNT",
                    "UserAccount",
                    acc.Id,
                    reason,
                    lockAccount ? "Active" : "Locked",
                    lockAccount ? "Locked & Session Revoked" : "Active");
                _store.MarkChanged("users", "auditLogs");

                return ServiceResult<bool>.Ok(
                    true,
                    lockAccount
                        ? $"Đã khóa tài khoản '{acc.FullName}' và thu hồi phiên đăng nhập ngay lập tức."
                        : $"Đã mở khóa tài khoản '{acc.FullName}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> CompleteFirstLoginPasswordChange(string accountId, string newPassword)
    {
        var pwdError = ValidateStrongPassword(newPassword);
        if (pwdError is not null)
            return ServiceResult<bool>.Fail(pwdError);

        lock (_store.SyncLock)
        {
            var acc = _store.UserAccounts.FirstOrDefault(a => a.Id == accountId);
            if (acc is null) return ServiceResult<bool>.Fail("Không tìm thấy tài khoản.");

            acc.PasswordHash = HashPassword(newPassword.Trim());
            acc.MustChangePasswordOnFirstLogin = false;
            acc.LastPasswordChangedAtUtc = _user.SimulatedNow.ToUniversalTime();

            RecordAudit("FIRST_LOGIN_PASSWORD_CHANGED", "UserAccount", acc.Id, "Người dùng đổi mật khẩu tạm lần đầu đăng nhập", "MustChange=true", "MustChange=false");
            _store.MarkChanged("users", "auditLogs");
            return ServiceResult<bool>.Ok(true, "Đã đổi mật khẩu lần đầu thành công! Tài khoản của bạn đã được bảo mật.");
        }
    }

    public ServiceResult<UserAccount> Authenticate(string phoneOrEmail, string password)
    {
        var key = (phoneOrEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(password))
            return ServiceResult<UserAccount>.Fail("Vui lòng nhập SĐT/Email và mật khẩu.");

        var normalized = NormalizePhone(key);
        var acc = _store.UserAccounts.FirstOrDefault(a =>
            NormalizePhone(a.LoginPhone ?? "").Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
            (a.Email ?? "").Trim().Equals(key, StringComparison.OrdinalIgnoreCase));

        if (acc is null)
            return ServiceResult<UserAccount>.Fail("Tài khoản không tồn tại trong hệ thống.");

        if (acc.IsLocked)
            return ServiceResult<UserAccount>.Fail("Tài khoản đang bị khóa. Vui lòng liên hệ Quản lý.");

        var nowUtc = DateTimeOffset.UtcNow;
        if (acc.LockoutEndUtc.HasValue && acc.LockoutEndUtc.Value > nowUtc)
        {
            var remainingMins = Math.Max(1, (int)Math.Ceiling((acc.LockoutEndUtc.Value - nowUtc).TotalMinutes));
            return ServiceResult<UserAccount>.Fail($"Tài khoản tạm khóa do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau {remainingMins} phút.");
        }

        if (!VerifyPassword(password, acc.PasswordHash, out var needsUpgrade))
        {
            acc.FailedLoginAttempts++;
            if (acc.FailedLoginAttempts >= 5)
            {
                acc.LockoutEndUtc = nowUtc.AddMinutes(15);
                acc.FailedLoginAttempts = 0;
                _store.MarkChanged("users");
                return ServiceResult<UserAccount>.Fail("Bạn đã nhập sai mật khẩu 5 lần liên tiếp. Tài khoản tạm khóa 15 phút để bảo vệ an toàn.");
            }
            _store.MarkChanged("users");
            return ServiceResult<UserAccount>.Fail($"Mật khẩu không chính xác (còn {5 - acc.FailedLoginAttempts} lần thử trước khi tạm khóa 15 phút).");
        }

        if (needsUpgrade)
        {
            acc.PasswordHash = HashPassword(password);
        }

        acc.FailedLoginAttempts = 0;
        acc.LockoutEndUtc = null;
        acc.LastLoginAtUtc = nowUtc;
        _store.MarkChanged("users");
        _user.SetAuthenticatedUser(acc);

        return ServiceResult<UserAccount>.Ok(acc, $"Đăng nhập thành công ({acc.FullName}).");
    }

    public async Task<ServiceResult<UserAccount>> AuthenticateAsync(
        string phoneOrEmail,
        string password,
        string? firebaseWebApiKey = null,
        CancellationToken ct = default)
    {
        var key = (phoneOrEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(password))
            return ServiceResult<UserAccount>.Fail("Vui lòng nhập SĐT/Email và mật khẩu.");

        var normalized = NormalizePhone(key);
        var acc = _store.UserAccounts.FirstOrDefault(a =>
            NormalizePhone(a.LoginPhone ?? "").Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
            (a.Email ?? "").Trim().Equals(key, StringComparison.OrdinalIgnoreCase));

        if (acc is null)
            return ServiceResult<UserAccount>.Fail("Tài khoản không tồn tại trong hệ thống.");

        if (acc.IsLocked)
            return ServiceResult<UserAccount>.Fail("Tài khoản đang bị khóa. Vui lòng liên hệ Quản lý.");

        var nowUtc = DateTimeOffset.UtcNow;
        if (acc.LockoutEndUtc.HasValue && acc.LockoutEndUtc.Value > nowUtc)
        {
            var remainingMins = Math.Max(1, (int)Math.Ceiling((acc.LockoutEndUtc.Value - nowUtc).TotalMinutes));
            return ServiceResult<UserAccount>.Fail($"Tài khoản tạm khóa do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau {remainingMins} phút.");
        }

        if (VerifyPassword(password, acc.PasswordHash, out var needsUpgrade))
        {
            if (needsUpgrade)
                acc.PasswordHash = HashPassword(password);

            acc.FailedLoginAttempts = 0;
            acc.LockoutEndUtc = null;
            acc.LastLoginAtUtc = nowUtc;
            _store.MarkChanged("users");
            _user.SetAuthenticatedUser(acc);
            return ServiceResult<UserAccount>.Ok(acc, $"Đăng nhập thành công ({acc.FullName}).");
        }

        // Nếu mật khẩu trong Firestore chưa khớp (do người dùng vừa đặt lại mật khẩu qua link email Firebase Auth),
        // kiểm tra qua Firebase Auth và tự động đồng bộ lại PasswordHash vào Firestore.
        if (!string.IsNullOrWhiteSpace(firebaseWebApiKey) && !string.IsNullOrWhiteSpace(acc.Email))
        {
            var fbOk = await VerifyPasswordWithFirebaseAsync(acc.Email.Trim(), password, firebaseWebApiKey.Trim(), ct);
            if (fbOk)
            {
                acc.PasswordHash = HashPassword(password);
                acc.MustChangePasswordOnFirstLogin = false;
                acc.FailedLoginAttempts = 0;
                acc.LockoutEndUtc = null;
                acc.LastLoginAtUtc = nowUtc;
                acc.LastPasswordChangedAtUtc = nowUtc;
                RecordAudit("SYNC_PASSWORD_FROM_FIREBASE", "UserAccount", acc.Id, "Đồng bộ mật khẩu mới sau khi khôi phục qua email Firebase", "OldHash", "SyncedFromFirebase");
                _store.MarkChanged("users", "auditLogs");
                _user.SetAuthenticatedUser(acc);
                return ServiceResult<UserAccount>.Ok(acc, $"Đăng nhập thành công ({acc.FullName}).");
            }
        }

        acc.FailedLoginAttempts++;
        if (acc.FailedLoginAttempts >= 5)
        {
            acc.LockoutEndUtc = nowUtc.AddMinutes(15);
            acc.FailedLoginAttempts = 0;
            _store.MarkChanged("users");
            return ServiceResult<UserAccount>.Fail("Bạn đã nhập sai mật khẩu 5 lần liên tiếp. Tài khoản tạm khóa 15 phút để bảo vệ an toàn.");
        }
        _store.MarkChanged("users");
        return ServiceResult<UserAccount>.Fail($"Mật khẩu không chính xác (còn {5 - acc.FailedLoginAttempts} lần thử trước khi tạm khóa 15 phút).");
    }

    public async Task EnsureFirebaseAuthUserAsync(
        string email,
        string? password,
        string? firebaseWebApiKey,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(firebaseWebApiKey))
            return;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var signUpUrl = $"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={Uri.EscapeDataString(firebaseWebApiKey.Trim())}";
            var pwd = string.IsNullOrWhiteSpace(password) || password.Length < 6
                ? $"Sora#{Guid.NewGuid():N}A1!"
                : password;
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                email = email.Trim(),
                password = pwd,
                returnSecureToken = false
            });
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            await http.PostAsync(signUpUrl, content, ct);
        }
        catch
        {
            // Bỏ qua nếu email đã tồn tại (EMAIL_EXISTS) hoặc mạng tạm thời gián đoạn
        }
    }

    private static async Task<bool> VerifyPasswordWithFirebaseAsync(string email, string password, string apiKey, CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={Uri.EscapeDataString(apiKey)}";
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                email,
                password,
                returnSecureToken = false
            });
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var resp = await http.PostAsync(url, content, ct);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public ServiceResult<bool> ChangePassword(string currentPassword, string newPassword)
    {
        if (!_user.IsAuthenticated)
            return ServiceResult<bool>.Fail("Vui lòng đăng nhập trước khi đổi mật khẩu.");

        var pwdError = ValidateStrongPassword(newPassword);
        if (pwdError is not null)
            return ServiceResult<bool>.Fail(pwdError);

        lock (_store.SyncLock)
        {
            var acc = _store.UserAccounts.FirstOrDefault(a =>
                a.Role == _user.CurrentRole &&
                (_user.CurrentRole != UserRole.Member || a.LinkedMemberId == _user.CurrentMemberId));
            if (acc is null)
                return ServiceResult<bool>.Fail("Không tìm thấy tài khoản hiện tại.");

            if (!VerifyPassword(currentPassword, acc.PasswordHash, out _))
                return ServiceResult<bool>.Fail("Mật khẩu hiện tại không chính xác.");

            acc.PasswordHash = HashPassword(newPassword.Trim());
            acc.MustChangePasswordOnFirstLogin = false;
            acc.LastPasswordChangedAtUtc = _user.SimulatedNow.ToUniversalTime();
            RecordAudit("CHANGE_PASSWORD", "UserAccount", acc.Id, "Người dùng tự đổi mật khẩu", "OldHash", "NewHash");
            _store.MarkChanged("users", "auditLogs");
            return ServiceResult<bool>.Ok(true, "Đổi mật khẩu thành công!");
        }
    }

    public static string? ValidateStrongPassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            return "Mật khẩu phải có tối thiểu 8 ký tự.";
        if (!password.Any(char.IsUpper))
            return "Mật khẩu phải có ít nhất 1 chữ cái viết hoa (A–Z).";
        if (!password.Any(char.IsLower))
            return "Mật khẩu phải có ít nhất 1 chữ cái viết thường (a–z).";
        if (!password.Any(char.IsDigit))
            return "Mật khẩu phải có ít nhất 1 chữ số (0–9).";
        if (!password.Any(ch => !char.IsLetterOrDigit(ch)))
            return "Mật khẩu phải có ít nhất 1 ký tự đặc biệt (VD: @, #, $, !, %...).";
        return null;
    }

    public ServiceResult<string> RequestTrialRegistration(string branchId, string fullName, string phone, string email, string goal)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return ServiceResult<string>.Fail("Vui lòng nhập Họ và tên.");

        var safePhone = (phone ?? "").Trim();
        var safeEmail = (email ?? "").Trim();
        var digits = new string(safePhone.Where(char.IsDigit).ToArray());
        var hasValidPhone = digits.Length == 10;
        var hasValidEmail = !string.IsNullOrWhiteSpace(safeEmail) && safeEmail.Contains('@') && safeEmail.Contains('.');
        if (!hasValidPhone && !hasValidEmail)
            return ServiceResult<string>.Fail("Vui lòng nhập Số điện thoại đúng 10 chữ số hoặc Email hợp lệ.");

        var cleanPhone = NormalizePhone(safePhone);
        if (!string.IsNullOrWhiteSpace(cleanPhone) && _store.Leads.Any(l => l.BranchId == branchId && NormalizePhone(l.Phone) == cleanPhone))
            return ServiceResult<string>.Fail("Số điện thoại này đã có hồ sơ đăng ký tại chi nhánh.");

        var lead = new Lead
        {
            BranchId = branchId,
            FullName = Sanitize(fullName),
            Phone = safePhone,
            Email = safeEmail,
            Source = "Website",
            GoalOrInterest = string.IsNullOrWhiteSpace(goal) ? "Đăng ký tập thử Pilates" : Sanitize(goal),
            Stage = LeadStage.NewLead,
            Notes = "Khách đăng ký qua cổng Đăng ký trực tuyến."
        };
        _store.Leads.Insert(0, lead);
        _store.MarkChanged("leads");

        return ServiceResult<string>.Ok(lead.Id, "Đăng ký thành công! Nhân viên Sora sẽ liên hệ xác nhận lịch tập thử và cấp tài khoản cho bạn.");
    }

    public ServiceResult<string> RequestPasswordReset(string phoneOrEmail)
    {
        var key = (phoneOrEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(key))
            return ServiceResult<string>.Fail("Vui lòng nhập SĐT hoặc Email đã đăng ký.");

        var normalized = NormalizePhone(key);
        var acc = _store.UserAccounts.FirstOrDefault(a =>
            NormalizePhone(a.LoginPhone).Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
            a.Email.Equals(key, StringComparison.OrdinalIgnoreCase));

        if (acc is null)
            return ServiceResult<string>.Fail("Không tìm thấy tài khoản khớp với thông tin đã nhập.");

        var tempPwd = GenerateOneTimeTempPassword();
        acc.PasswordHash = HashPassword(tempPwd);
        acc.MustChangePasswordOnFirstLogin = true;

        _store.NotificationLogs.Insert(0, new NotificationLog
        {
            BranchId = acc.BranchId,
            EventType = NotificationEventType.AccountCredentialsIssued,
            Channel = NotificationChannel.Email,
            RecipientName = acc.FullName,
            RecipientContact = string.IsNullOrWhiteSpace(acc.Email) ? acc.LoginPhone : acc.Email,
            Content = $"Chào {acc.FullName}, Studio đã cấp lại mật khẩu tạm thời mới: {tempPwd}. Bạn vui lòng đăng nhập và đổi sang mật khẩu riêng của mình.",
            DeliveryStatus = "Delivered",
            CostVnd = 0,
            SentAtUtc = DateTimeOffset.UtcNow
        });
        _store.MarkChanged("users", "notificationLogs");

        return ServiceResult<string>.Ok(tempPwd, $"Đã cấp mật khẩu khôi phục và gửi về Email/Ứng dụng. (Mã tạm thử nghiệm: {tempPwd})");
    }

    public async Task<ServiceResult<string>> RequestPasswordResetViaEmailAsync(
        string phoneOrEmail,
        string? firebaseWebApiKey,
        CancellationToken ct = default)
    {
        var key = (phoneOrEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(key))
            return ServiceResult<string>.Fail("Vui lòng nhập Email hoặc SĐT đã đăng ký.");

        var normalized = NormalizePhone(key);
        var acc = _store.UserAccounts.FirstOrDefault(a =>
            NormalizePhone(a.LoginPhone).Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
            a.Email.Equals(key, StringComparison.OrdinalIgnoreCase));

        if (acc is null)
            return ServiceResult<string>.Fail("Không tìm thấy tài khoản khớp với thông tin đã nhập.");

        if (string.IsNullOrWhiteSpace(acc.Email))
            return ServiceResult<string>.Fail("Tài khoản này chưa có Email đăng ký. Vui lòng liên hệ lễ tân Sora Pilates.");

        if (string.IsNullOrWhiteSpace(firebaseWebApiKey))
            return RequestPasswordReset(phoneOrEmail);

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var url = $"https://identitytoolkit.googleapis.com/v1/accounts:sendOobCode?key={Uri.EscapeDataString(firebaseWebApiKey.Trim())}";
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                requestType = "PASSWORD_RESET",
                email = acc.Email.Trim()
            });
            using var content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
            using var resp = await http.PostAsync(url, content, ct);

            if (resp.IsSuccessStatusCode)
            {
                _store.NotificationLogs.Insert(0, new NotificationLog
                {
                    BranchId = acc.BranchId,
                    EventType = NotificationEventType.AccountCredentialsIssued,
                    Channel = NotificationChannel.Email,
                    RecipientName = acc.FullName,
                    RecipientContact = acc.Email,
                    Content = $"Đã gửi email khôi phục mật khẩu qua Firebase Auth tới {acc.Email}.",
                    DeliveryStatus = "Delivered",
                    CostVnd = 0,
                    SentAtUtc = DateTimeOffset.UtcNow
                });
                _store.MarkChanged("notificationLogs");
                return ServiceResult<string>.Ok(acc.Email, $"Đã gửi mã/liên kết khôi phục mật khẩu tới {acc.Email}. Vui lòng kiểm tra hộp thư đến hoặc mục Spam.");
            }

            var errBody = await resp.Content.ReadAsStringAsync(ct);
            if (errBody.Contains("EMAIL_NOT_FOUND", StringComparison.OrdinalIgnoreCase))
            {
                // Tự động tạo email trên Firebase Auth (không cần add thủ công) rồi gửi lại email khôi phục ngay lập tức
                await EnsureFirebaseAuthUserAsync(acc.Email.Trim(), null, firebaseWebApiKey, ct);
                using var retryContent = new StringContent(payload, Encoding.UTF8, "application/json");
                using var retryResp = await http.PostAsync(url, retryContent, ct);
                if (retryResp.IsSuccessStatusCode)
                {
                    _store.NotificationLogs.Insert(0, new NotificationLog
                    {
                        BranchId = acc.BranchId,
                        EventType = NotificationEventType.AccountCredentialsIssued,
                        Channel = NotificationChannel.Email,
                        RecipientName = acc.FullName,
                        RecipientContact = acc.Email,
                        Content = $"Đã tự động đồng bộ Firebase Auth & gửi email khôi phục mật khẩu tới {acc.Email}.",
                        DeliveryStatus = "Delivered",
                        CostVnd = 0,
                        SentAtUtc = DateTimeOffset.UtcNow
                    });
                    _store.MarkChanged("notificationLogs");
                    return ServiceResult<string>.Ok(acc.Email, $"Đã gửi liên kết khôi phục mật khẩu tới {acc.Email}. Vui lòng kiểm tra hộp thư đến hoặc mục Spam.");
                }

                return ServiceResult<string>.Fail($"Không thể tự đồng bộ {acc.Email} lên Firebase Auth. Vui lòng kiểm tra bật Email/Password Sign-in trong Firebase Console.");
            }

            return ServiceResult<string>.Fail("Không thể gửi email khôi phục qua Firebase. Vui lòng kiểm tra lại cấu hình Firebase:WebApiKey.");
        }
        catch (Exception)
        {
            return ServiceResult<string>.Fail("Lỗi kết nối tới dịch vụ gửi email Firebase. Vui lòng thử lại sau.");
        }
    }

    public ServiceResult<UserAccount> RegisterMemberAccount(
        string branchId,
        string fullName,
        string phone,
        string email,
        DateOnly? birthDate,
        string gender,
        string password)
    {
        var cleanName = Sanitize(fullName);
        var cleanPhone = Sanitize(phone);
        var normalizedPhone = NormalizePhone(cleanPhone);
        var cleanEmail = Sanitize(email);

        if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length < 2)
            return ServiceResult<UserAccount>.Fail("Vui lòng nhập Họ và tên hợp lệ (tối thiểu 2 ký tự).");

        if (normalizedPhone.Length != 10)
            return ServiceResult<UserAccount>.Fail("Vui lòng nhập Số điện thoại đúng 10 chữ số.");

        if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@'))
            return ServiceResult<UserAccount>.Fail("Vui lòng nhập địa chỉ Email hợp lệ.");

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            return ServiceResult<UserAccount>.Fail("Mật khẩu phải có tối thiểu 6 ký tự.");

        lock (_store.SyncLock)
        {
            var dupPhoneAcc = _store.UserAccounts.FirstOrDefault(a => NormalizePhone(a.LoginPhone) == normalizedPhone);
            if (dupPhoneAcc is not null)
                return ServiceResult<UserAccount>.Fail($"Số điện thoại '{cleanPhone}' đã được đăng ký tài khoản.");

            var dupEmailAcc = _store.UserAccounts.FirstOrDefault(a =>
                !string.IsNullOrWhiteSpace(a.Email) &&
                a.Email.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
            if (dupEmailAcc is not null)
                return ServiceResult<UserAccount>.Fail($"Email '{cleanEmail}' đã được sử dụng cho tài khoản khác.");

            var dupMem = _store.Members.FirstOrDefault(m => NormalizePhone(m.Phone) == normalizedPhone);
            if (dupMem is not null)
                return ServiceResult<UserAccount>.Fail($"Số điện thoại '{cleanPhone}' đã tồn tại trên hồ sơ hội viên.");

            var newMember = new Member
            {
                Id = $"mem-{Guid.NewGuid().ToString("N")[..6]}",
                BranchId = string.IsNullOrWhiteSpace(branchId) ? "br-hcm-01" : branchId,
                FullName = cleanName,
                Phone = cleanPhone,
                Email = cleanEmail,
                BirthDate = birthDate,
                Gender = Sanitize(gender),
                Source = "Tự đăng ký Website",
                Status = MemberStatus.Active,
                Tags = new() { "Tài khoản mới" }
            };
            _store.Members.Insert(0, newMember);

            var account = new UserAccount
            {
                Id = $"acc-{newMember.Id}",
                BranchId = newMember.BranchId,
                LoginPhone = cleanPhone,
                FullName = newMember.FullName,
                Email = newMember.Email,
                Role = UserRole.Member,
                LinkedMemberId = newMember.Id,
                PasswordHash = HashPassword(password),
                MustChangePasswordOnFirstLogin = false,
                IsLocked = false,
                CreatedBy = cleanName,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            _store.UserAccounts.Insert(0, account);
            _store.MarkChanged("members", "users");

            return ServiceResult<UserAccount>.Ok(account, "Đăng ký tài khoản thành công!");
        }
    }

    public ServiceResult<bool> UpdateMyDisplayName(string newFullName)
    {
        if (!_user.IsAuthenticated)
            return ServiceResult<bool>.Fail("Vui lòng đăng nhập.");

        var cleanName = Sanitize(newFullName);
        if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length < 2)
            return ServiceResult<bool>.Fail("Tên hiển thị phải có tối thiểu 2 ký tự.");

        lock (_store.SyncLock)
        {
            var acc = _store.UserAccounts.FirstOrDefault(a =>
                (!string.IsNullOrWhiteSpace(_user.CurrentMemberId) && a.LinkedMemberId == _user.CurrentMemberId) ||
                (!string.IsNullOrWhiteSpace(_user.CurrentInstructorId) && a.LinkedInstructorId == _user.CurrentInstructorId) ||
                (a.FullName.Equals(_user.CurrentActorName, StringComparison.OrdinalIgnoreCase) && a.Role == _user.CurrentRole));

            if (acc is null)
                return ServiceResult<bool>.Fail("Không tìm thấy tài khoản đang đăng nhập.");

            acc.FullName = cleanName;
            if (!string.IsNullOrWhiteSpace(acc.LinkedMemberId))
            {
                var mem = _store.Members.FirstOrDefault(m => m.Id == acc.LinkedMemberId);
                if (mem is not null) mem.FullName = cleanName;
            }

            _store.MarkChanged("users", "members");
            _user.SetAuthenticatedUser(acc);
            return ServiceResult<bool>.Ok(true, $"Đã cập nhật tên hiển thị thành '{cleanName}'.");
        }
    }

    public static string GenerateOneTimeTempPassword()
    {
        var num = RandomNumberGenerator.GetInt32(1000, 9999);
        return $"Sora@{num}";
    }

    private const int Pbkdf2Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    /// <summary>
    /// Băm mật khẩu chuẩn sản xuất bằng PBKDF2-SHA256 kèm salt ngẫu nhiên 16 byte.
    /// </summary>
    public static string HashPassword(string raw)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(raw), salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"PBKDF2${Pbkdf2Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// Kiểm tra mật khẩu; hỗ trợ nâng cấp tự động các tài khoản legacy SHA-256 sang PBKDF2.
    /// </summary>
    public static bool VerifyPassword(string raw, string storedHash, out bool needsUpgrade)
    {
        needsUpgrade = false;
        if (string.IsNullOrWhiteSpace(raw) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        if (storedHash.StartsWith("PBKDF2$", StringComparison.Ordinal))
        {
            var parts = storedHash.Split('$');
            if (parts.Length == 4
                && int.TryParse(parts[1], out var iterations)
                && iterations >= 10_000)
            {
                try
                {
                    var salt = Convert.FromBase64String(parts[2]);
                    var expected = Convert.FromBase64String(parts[3]);
                    var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(raw), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                    return CryptographicOperations.FixedTimeEquals(actual, expected);
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }

        var legacyMatch = string.Equals(storedHash, ComputeSha256Hash(raw), StringComparison.OrdinalIgnoreCase);
        if (legacyMatch) needsUpgrade = true;
        return legacyMatch;
    }

    public static string ComputeSha256Hash(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return "SHA256:" + Convert.ToHexString(bytes)[..24];
    }

    private static string NormalizePhone(string phone)
        => phone.Replace(" ", "").Replace("-", "").Replace(".", "");

    private void RecordAudit(string action, string entityType, string entityId, string reason, string beforeVal, string afterVal)
    {
        _store.AppendAuditLog(new AuditLogEntry
        {
            BranchId = _user.CurrentBranchId,
            ActorName = _user.CurrentActorName,
            ActorRole = _user.CurrentRole,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Reason = Sanitize(reason),
            BeforeValue = beforeVal,
            AfterValue = afterVal
        });
    }

    private static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return WebUtility.HtmlDecode(input.Trim()).Replace("<", "‹").Replace(">", "›");
    }
}

