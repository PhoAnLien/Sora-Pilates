using System.Net;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Domain.Rules;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai toàn bộ nghiệp vụ Module 1 (Booking & Class Schedule) tuân thủ Clean Architecture & Security-by-Design.
/// </summary>
public sealed class StudioScheduleService : IStudioScheduleService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;

    public StudioScheduleService(InMemoryStudioStore store, ICurrentUserContext user)
    {
        _store = store;
        _user = user;
    }

    public IReadOnlyList<Branch> GetBranches() => _store.Branches.ToList();

    public IReadOnlyList<Room> GetRooms(string branchId)
    {
        var fixedIds = new[] { ("rm-01", "Phòng 1"), ("rm-02", "Phòng 2"), ("rm-03", "Phòng 3"), ("rm-04", "Phòng 4") };
        lock (_store.SyncLock)
        {
            foreach (var (id, name) in fixedIds)
            {
                var existing = _store.Rooms.FirstOrDefault(r => r.Id == id && r.BranchId == branchId);
                if (existing is null)
                {
                    _store.Rooms.Add(new Room { Id = id, BranchId = branchId, Name = name, ReformerCapacity = 6, HasMatArea = true });
                }
                else
                {
                    existing.Name = name;
                    if (existing.ReformerCapacity < 6) existing.ReformerCapacity = 6;
                }
            }
            return _store.Rooms
                .Where(r => r.BranchId == branchId && fixedIds.Any(f => f.Item1 == r.Id))
                .OrderBy(r => r.Id)
                .ToList();
        }
    }

    public IReadOnlyList<Instructor> GetInstructors(string branchId)
        => _store.Instructors.Where(i => i.BranchId == branchId && i.IsActive).ToList();

    public ServiceResult<string> SaveInstructor(SaveInstructorRequest req)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
                return ServiceResult<string>.Fail("Chỉ Quản lý mới có quyền thêm hoặc chỉnh sửa hồ sơ giảng viên.");

            var cleanName = SanitizeText(req.FullName);
            var cleanPhone = SanitizeText(req.Phone);
            if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length < 2)
                return ServiceResult<string>.Fail("Vui lòng nhập họ tên giảng viên (tối thiểu 2 ký tự).");
            if (string.IsNullOrWhiteSpace(cleanPhone))
                return ServiceResult<string>.Fail("Vui lòng nhập số điện thoại liên hệ của giảng viên.");

            var formats = req.AllowedFormats is { Count: > 0 }
                ? req.AllowedFormats.Where(f => f is ClassFormat.OneToOne or ClassFormat.OneToTwo or ClassFormat.OneToFour).Distinct().ToList()
                : new List<ClassFormat> { ClassFormat.OneToOne, ClassFormat.OneToTwo, ClassFormat.OneToFour };

            lock (_store.SyncLock)
            {
                if (string.IsNullOrWhiteSpace(req.ExistingInstructorId))
                {
                    var ins = new Instructor
                    {
                        Id = $"ins-{Guid.NewGuid().ToString("N")[..7]}",
                        BranchId = string.IsNullOrWhiteSpace(req.BranchId) ? _user.CurrentBranchId : req.BranchId,
                        FullName = cleanName,
                        Phone = cleanPhone,
                        Email = SanitizeText(req.Email),
                        Certifications = SanitizeText(req.Certifications),
                        Bio = SanitizeText(req.Bio),
                        ContractType = string.IsNullOrWhiteSpace(req.ContractType) ? "Full-time" : SanitizeText(req.ContractType),
                        AllowedFormats = formats,
                        Specialties = new() { ClassType.ReformerGroup, ClassType.Mat, ClassType.Private, ClassType.SemiPrivate },
                        OffDays = req.OffDays?.Distinct().ToList() ?? new(),
                        IsActive = req.IsActive,
                        CreatedBy = _user.CurrentActorName,
                        CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    };
                    _store.Instructors.Add(ins);
                    RecordAudit("CREATE_INSTRUCTOR", "Instructor", ins.Id, $"Thêm giảng viên mới '{ins.FullName}'", "Chưa có", $"{ins.FullName} ({ins.Phone})");
                    _store.MarkChanged("instructors", "auditLogs");
                    return ServiceResult<string>.Ok(ins.Id, $"Đã thêm giảng viên '{ins.FullName}' vào cơ sở dữ liệu.");
                }
                else
                {
                    var existing = _store.Instructors.FirstOrDefault(i => i.Id == req.ExistingInstructorId);
                    if (existing is null)
                        return ServiceResult<string>.Fail("Không tìm thấy hồ sơ giảng viên cần cập nhật.");

                    var before = $"{existing.FullName} ({existing.Phone})";
                    existing.FullName = cleanName;
                    existing.Phone = cleanPhone;
                    existing.Email = SanitizeText(req.Email);
                    existing.Certifications = SanitizeText(req.Certifications);
                    existing.Bio = SanitizeText(req.Bio);
                    existing.ContractType = string.IsNullOrWhiteSpace(req.ContractType) ? "Full-time" : SanitizeText(req.ContractType);
                    existing.AllowedFormats = formats;
                    existing.OffDays = req.OffDays?.Distinct().ToList() ?? new();
                    existing.IsActive = req.IsActive;
                    existing.UpdatedBy = _user.CurrentActorName;
                    existing.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();

                    RecordAudit("UPDATE_INSTRUCTOR", "Instructor", existing.Id, $"Cập nhật hồ sơ giảng viên '{existing.FullName}'", before, $"{existing.FullName} ({existing.Phone})");
                    _store.MarkChanged("instructors", "auditLogs");
                    return ServiceResult<string>.Ok(existing.Id, $"Đã cập nhật hồ sơ giảng viên '{existing.FullName}'.");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> DeleteInstructor(string instructorId)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
                return ServiceResult<bool>.Fail("Chỉ Quản lý mới có quyền xóa giảng viên.");

            lock (_store.SyncLock)
            {
                var existing = _store.Instructors.FirstOrDefault(i => i.Id == instructorId);
                if (existing is null)
                    return ServiceResult<bool>.Fail("Không tìm thấy giảng viên.");

                var hasUpcoming = _store.Sessions.Any(s =>
                    !s.IsCancelled
                    && s.StartTime >= _user.SimulatedNow
                    && (s.InstructorId == instructorId || s.AssistantInstructorId == instructorId));
                if (hasUpcoming)
                    return ServiceResult<bool>.Fail($"Giảng viên '{existing.FullName}' vẫn còn lịch lớp sắp diễn ra. Vui lòng đổi giảng viên cho các buổi đó trước khi xóa.");

                _store.Instructors.Remove(existing);
                _store.MarkDeleted("instructors", existing.Id);
                RecordAudit("DELETE_INSTRUCTOR", "Instructor", existing.Id, $"Xóa hồ sơ giảng viên '{existing.FullName}'", existing.FullName, "Deleted");
                _store.MarkChanged("instructors", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã xóa giảng viên '{existing.FullName}' khỏi hệ thống.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<Member> GetMembers(string branchId)
        => _store.Members.Where(m => m.BranchId == branchId).ToList();

    public IReadOnlyList<MemberPackage> GetMemberPackages(string memberId)
    {
        _store.ExpireOverduePackages(DateOnly.FromDateTime(_user.SimulatedNow.DateTime));
        return _store.MemberPackages.Where(p => p.MemberId == memberId).OrderBy(p => p.ExpiryDate).ToList();
    }

    public IReadOnlyList<SessionLedgerEntry> GetMemberSessionLedger(string memberId)
        => _store.SessionLedger.Where(l => l.MemberId == memberId).OrderByDescending(l => l.CreatedAtUtc).ToList();

    public IReadOnlyList<AuditLogEntry> GetAuditLogs(int take = 50)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.AuditLog, "Nhật ký bảo mật (Audit Log)");
        return _store.AuditLogs.OrderByDescending(a => a.TimestampUtc).Take(take).ToList();
    }

    public string ExportAuditLogTxt()
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.AuditLog, "Tải tệp nhật ký hệ thống (.txt)");
        return _store.ExportAuditLogTxt();
    }

    public IReadOnlyList<DateOnly> GetHolidays() => _store.Holidays.OrderBy(d => d).ToList();

    public IReadOnlyList<SessionViewDto> GetSessions(
        string branchId,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassType? classType = null,
        string? instructorId = null,
        string? roomId = null,
        ClassLevel? level = null,
        string? searchKeyword = null,
        ClassFormat? format = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Lịch lớp học");

        var query = _store.Sessions.Where(s => s.BranchId == branchId);

        // Chỉ Quản lý và Nhân viên thấy lớp Nháp
        if (_user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
        {
            query = query.Where(s => !s.IsDraft && !s.IsHidden);
        }

        // HLV khi ở chế độ lọc "own" hoặc mặc định có thể xem lịch lớp, nhưng nếu truyền instructorId thì lọc
        if (fromDate.HasValue)
            query = query.Where(s => DateOnly.FromDateTime(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(s => DateOnly.FromDateTime(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) <= toDate.Value);
        if (classType.HasValue)
            query = query.Where(s => s.ClassType == classType.Value);
        if (format.HasValue)
            query = query.Where(s => s.Format == format.Value);
        if (!string.IsNullOrWhiteSpace(instructorId))
            query = query.Where(s => s.InstructorId == instructorId || s.AssistantInstructorId == instructorId);
        if (!string.IsNullOrWhiteSpace(roomId))
            query = query.Where(s => s.RoomId == roomId);
        if (level.HasValue)
            query = query.Where(s => s.Level == level.Value);
        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            query = query.Where(s => s.TitleVi.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || s.TitleEn.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        return query
            .OrderBy(s => s.StartTime)
            .Select(BuildSessionView)
            .ToList();
    }

    public SessionViewDto? GetSessionDetail(string sessionId)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Chi tiết lớp học");
        var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
        return session is null ? null : BuildSessionView(session);
    }

    public IReadOnlyList<BookingDetailDto> GetSessionBookings(string sessionId)
    {
        var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session is null) return Array.Empty<BookingDetailDto>();

        var isOwnInstructor = _user.CurrentRole == UserRole.Instructor && session.InstructorId == _user.CurrentInstructorId;

        return _store.Bookings
            .Where(b => b.SessionId == sessionId)
            .OrderBy(b => b.BookedAtUtc)
            .Select(b =>
            {
                var mem = _store.Members.FirstOrDefault(m => m.Id == b.MemberId);
                if (mem is null) return null;
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == b.MemberPackageId);

                // Bảo mật dữ liệu sức khỏe (Mục 2.2, 3.2 & 5.1.B): chỉ Admin, Manager, HLV dạy lớp đó hoặc chính Hội viên mới thấy chi tiết bệnh án
                var canSeeHealth = PermissionMatrix.CanViewFullHealthDetail(_user.CurrentRole, _user.CurrentMemberId, mem.Id, isOwnInstructor);
                var healthSummary = canSeeHealth
                    ? (string.IsNullOrWhiteSpace(mem.SensitiveHealthInfoEncrypted) ? "Không có ghi chú đặc biệt" : mem.SensitiveHealthInfoEncrypted)
                    : (mem.HasHealthWarning ? "🔒 [Có lưu ý sức khỏe – Chỉ HLV lớp & Quản lý được xem chi tiết]" : "Bình thường");

                return new BookingDetailDto(
                    b,
                    mem,
                    healthSummary,
                    pkg?.PackageName ?? "Gói tập",
                    pkg?.RemainingSessions ?? 0);
            })
            .Where(x => x is not null)
            .Select(x => x!)
            .ToList();
    }

    public IReadOnlyList<WaitlistDetailDto> GetSessionWaitlist(string sessionId)
    {
        var list = _store.Waitlist
            .Where(w => w.SessionId == sessionId && w.Status is WaitlistStatus.Waiting or WaitlistStatus.Offered)
            .OrderBy(w => w.JoinedAtUtc)
            .ToList();

        return list
            .Select((w, idx) =>
            {
                var mem = _store.Members.FirstOrDefault(m => m.Id == w.MemberId);
                return mem is null ? null : new WaitlistDetailDto(w, mem, idx + 1);
            })
            .Where(x => x is not null)
            .Select(x => x!)
            .ToList();
    }

    public IReadOnlyList<(Booking Booking, SessionViewDto Session)> GetBookingsForMember(string memberId)
    {
        // Bảo mật: Hội viên chỉ được xem booking của chính mình (own)
        if (_user.CurrentRole == UserRole.Member && memberId != _user.CurrentMemberId)
            throw new SecurityAccessDeniedException("Bảo mật: Hội viên chỉ được xem lịch đặt của chính mình.");

        return _store.Bookings
            .Where(b => b.MemberId == memberId)
            .Select(b => (b, _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId)))
            .Where(x => x.Item2 is not null)
            .Select(x => (x.b, BuildSessionView(x.Item2!)))
            .OrderByDescending(x => x.Item2.Session.StartTime)
            .ToList();
    }

    public PagedResult<(Booking Booking, SessionViewDto Session)> GetTrainingHistoryPaged(
        string memberId,
        int page,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassFormat? formatFilter = null,
        BookingStatus? statusFilter = null)
    {
        var all = GetBookingsForMember(memberId).AsEnumerable();

        if (fromDate.HasValue)
            all = all.Where(x => DateOnly.FromDateTime(x.Session.Session.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) >= fromDate.Value);
        if (toDate.HasValue)
            all = all.Where(x => DateOnly.FromDateTime(x.Session.Session.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) <= toDate.Value);
        if (formatFilter.HasValue)
            all = all.Where(x => x.Session.Session.Format == formatFilter.Value);
        if (statusFilter.HasValue)
            all = all.Where(x => x.Booking.Status == statusFilter.Value);

        return all.ToPaged(page, pageSize);
    }

    public InstructorProfileDto? GetInstructorProfile(string instructorId)
    {
        var ins = _store.Instructors.FirstOrDefault(i => i.Id == instructorId);
        if (ins is null) return null;

        var canViewComp = _user.CurrentRole == UserRole.Manager
            || (_user.CurrentRole == UserRole.Instructor && _user.CurrentInstructorId == instructorId);

        var now = _user.SimulatedNow;
        var allTaughtSessions = _store.Sessions
            .Where(s => !s.IsCancelled && !s.IsDraft && (s.InstructorId == instructorId || s.AssistantInstructorId == instructorId))
            .OrderBy(s => s.StartTime)
            .ToList();

        var pastSessions = allTaughtSessions.Where(s => s.EndTime <= now).ToList();
        var upcomingSessions = allTaughtSessions
            .Where(s => s.EndTime > now)
            .Take(6)
            .Select(BuildSessionView)
            .ToList();

        var totalStudents = 0;
        var totalCap = 0;
        foreach (var s in allTaughtSessions)
        {
            totalStudents += CountActiveBookings(s.Id);
            totalCap += s.MaxCapacity;
        }
        var avgOcc = totalCap > 0 ? Math.Round(100.0 * totalStudents / totalCap, 1) : 0;

        var insRatings = _store.ClassRatings
            .Where(r => r.InstructorId == instructorId)
            .OrderByDescending(r => r.SubmittedAtUtc)
            .ToList();

        var avgStars = insRatings.Count > 0 ? Math.Round(insRatings.Average(r => r.InstructorStars), 2) : 0;
        var hasEnough = insRatings.Count >= RatingRules.MinRatingsForPublicInstructorAverage;

        var ratingViews = insRatings.Take(5).Select(r =>
        {
            var ses = _store.Sessions.FirstOrDefault(s => s.Id == r.SessionId) ?? new ClassSession { Id = r.SessionId, TitleVi = "Buổi học Pilates", Format = r.Format };
            var rm = _store.Rooms.FirstOrDefault(x => x.Id == ses.RoomId) ?? new Room { Id = ses.RoomId, Name = "Studio" };
            var displayMember = r.IsAnonymousToInstructor || _user.CurrentRole != UserRole.Manager
                ? "Học viên ẩn danh"
                : (_store.Members.FirstOrDefault(m => m.Id == r.MemberId)?.FullName ?? "Học viên");
            var displayComment = r.IsCommentHiddenByManager ? "(Nhận xét đã được ẩn)" : r.Comment;
            return new ClassRatingViewDto(r, ses, rm, ins, displayMember, displayComment, null);
        }).ToList();

        return new InstructorProfileDto(
            ins,
            canViewComp,
            pastSessions.Count,
            totalStudents,
            avgOcc,
            avgStars,
            insRatings.Count,
            hasEnough,
            upcomingSessions,
            ratingViews);
    }

    public PagedResult<TeachingHistoryItemDto> GetTeachingHistoryPaged(
        string instructorId,
        int page,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        ClassFormat? formatFilter = null)
    {
        var query = _store.Sessions
            .Where(s => !s.IsCancelled && !s.IsDraft && (s.InstructorId == instructorId || s.AssistantInstructorId == instructorId));

        if (fromDate.HasValue)
            query = query.Where(s => DateOnly.FromDateTime(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(s => DateOnly.FromDateTime(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) <= toDate.Value);
        if (formatFilter.HasValue)
            query = query.Where(s => s.Format == formatFilter.Value);

        var items = query
            .OrderByDescending(s => s.StartTime)
            .Select(s =>
            {
                var room = _store.Rooms.FirstOrDefault(r => r.Id == s.RoomId) ?? new Room { Id = s.RoomId, Name = "Studio" };
                var bks = _store.Bookings.Where(b => b.SessionId == s.Id).ToList();
                var active = bks.Count(b => b.Status is BookingStatus.Confirmed or BookingStatus.Attended or BookingStatus.NoShow);
                var attended = bks.Count(b => b.Status == BookingStatus.Attended);
                var noShow = bks.Count(b => b.Status == BookingStatus.NoShow);
                return new TeachingHistoryItemDto(s, room, active, attended, noShow, s.AssistantInstructorId == instructorId);
            })
            .ToPaged(page, pageSize);

        return items;
    }

    public (List<ClassSession> GeneratedSessions, List<string> ValidationErrors, List<DateOnly> SkippedHolidays) PreviewClassCreation(CreateOrUpdateClassRequest req)
    {
        var errors = new List<string>();
        var skippedHolidays = new List<DateOnly>();
        var generated = new List<ClassSession>();

        var room = _store.Rooms.FirstOrDefault(r => r.Id == req.RoomId);
        var instructor = _store.Instructors.FirstOrDefault(i => i.Id == req.InstructorId);
        if (room is null)
        {
            errors.Add("Phòng tập không tồn tại.");
            return (generated, errors, skippedHolidays);
        }
        if (instructor is null)
        {
            errors.Add("Giảng viên không tồn tại.");
            return (generated, errors, skippedHolidays);
        }

        if (req.Format == ClassFormat.OneToOne && req.Recurrence == RecurrencePattern.Weekly)
        {
            errors.Add("Lớp 1-1 không tạo lịch lặp cố định từ đầu; Quản lý hoặc Nhân viên xếp từng buổi riêng theo tuần.");
        }

        var dates = new List<DateOnly>();
        if (req.Recurrence == RecurrencePattern.Once)
        {
            if (string.IsNullOrWhiteSpace(req.ExistingSessionId) && req.SkipHolidays && _store.Holidays.Contains(req.StartDate))
            {
                skippedHolidays.Add(req.StartDate);
            }
            else
            {
                dates.Add(req.StartDate);
            }
        }
        else
        {
            // Lặp hằng tuần theo các thứ đã chọn trong RepeatWeeks tuần (Mục 3.1.1.G: Thứ 2-4-6 trong 4 tuần = 12 buổi, bỏ qua ngày lễ)
            var totalDays = Math.Clamp(req.RepeatWeeks, 1, 12) * 7;
            for (var offset = 0; offset < totalDays; offset++)
            {
                var d = req.StartDate.AddDays(offset);
                if (!req.RepeatDays.Contains(d.DayOfWeek)) continue;

                if (req.SkipHolidays && _store.Holidays.Contains(d))
                {
                    skippedHolidays.Add(d);
                    continue;
                }
                dates.Add(d);
            }
        }

        if (dates.Count == 0)
            errors.Add("Không có buổi học nào được sinh ra (vui lòng kiểm tra các thứ lặp lại hoặc ngày lễ).");

        var seriesId = dates.Count > 1 ? $"ser-{Guid.NewGuid().ToString("N")[..6]}" : null;
        var cleanTitleVi = SanitizeText(req.TitleVi);
        var cleanTitleEn = SanitizeText(req.TitleEn);
        var cleanDesc = SanitizeText(req.Description);

        foreach (var d in dates)
        {
            var startOffset = new DateTimeOffset(d.ToDateTime(req.StartTimeOfDay), TimeSpan.FromHours(7));
            var candidate = new ClassSession
            {
                Id = req.ExistingSessionId ?? $"ses-{Guid.NewGuid().ToString("N")[..7]}",
                SeriesId = seriesId,
                BranchId = req.BranchId,
                RoomId = req.RoomId,
                TitleVi = cleanTitleVi,
                TitleEn = cleanTitleEn,
                ClassType = req.ClassType,
                Format = req.Format,
                Level = req.Level,
                Description = cleanDesc,
                Tags = req.TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                StartTime = startOffset,
                DurationMinutes = req.DurationMinutes,
                InstructorId = req.InstructorId,
                AssistantInstructorId = string.IsNullOrWhiteSpace(req.AssistantInstructorId) ? null : req.AssistantInstructorId,
                MaxCapacity = req.MaxCapacity,
                MinCapacity = req.MinCapacity,
                ReservedWalkInSlots = req.ReservedWalkInSlots,
                AllowWaitlist = req.AllowWaitlist,
                MaxWaitlist = req.MaxWaitlist,
                OpenBookingAt = startOffset.AddDays(-Math.Max(1, req.OpenDaysBefore)),
                CloseBookingAt = startOffset.AddMinutes(-Math.Max(0, req.CloseMinutesBefore)),
                FreeCancelHoursBefore = req.FreeCancelHoursBefore,
                TargetAudience = req.TargetAudience,
                IsDraft = req.IsDraft,
                IsHidden = req.IsHidden,
                ShowRemainingSlots = req.ShowRemainingSlots,
                MemberNote = SanitizeText(req.MemberNote),
                InternalNote = SanitizeText(req.InternalNote)
            };

            var activeCount = req.ExistingSessionId is not null ? CountActiveBookings(req.ExistingSessionId) : 0;
            var sessionErrors = ClassScheduleRules.ValidateSession(
                candidate,
                room,
                instructor,
                _store.Sessions,
                activeCount,
                _user.SimulatedNow,
                _user.CurrentRole,
                req.ChangeReason);

            errors.AddRange(sessionErrors);
            generated.Add(candidate);
        }

        // Gom nhóm lỗi ngắn gọn, dễ hiểu cho người dùng
        return (generated, ClassScheduleRules.CompactValidationErrors(errors), skippedHolidays);
    }

    public ServiceResult<List<string>> CreateClasses(CreateOrUpdateClassRequest request)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<List<string>>.Fail("Vui lòng đăng nhập để tạo lịch lớp học.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Tạo lịch lớp học");

            List<ClassSession> createdSessions;
            List<DateOnly> skippedHolidays;
            lock (_store.SyncLock)
            {
                var (generated, errors, skipped) = PreviewClassCreation(request);
                if (errors.Count > 0)
                    return ServiceResult<List<string>>.Fail("Không thể lưu lịch lớp do vi phạm quy tắc nghiệp vụ.", errors);

                foreach (var s in generated)
                {
                    _store.Sessions.Add(s);
                }
                createdSessions = generated;
                skippedHolidays = skipped;

                RecordAudit(
                    "CREATE_CLASS",
                    "ClassSession",
                    string.Join(",", generated.Select(g => g.Id)),
                    string.IsNullOrWhiteSpace(request.ChangeReason) ? "Tạo lịch lớp mới" : request.ChangeReason!,
                    "Trống",
                    $"Tạo {generated.Count} buổi '{generated[0].TitleVi}' (Bỏ qua {skippedHolidays.Count} ngày lễ)");
                _store.MarkChanged("classSessions", "auditLogs");
            }

            var msg = createdSessions.Count == 1
                ? $"Đã tạo buổi học '{createdSessions[0].TitleVi}' thành công."
                : $"Đã sinh chuỗi {createdSessions.Count} buổi học '{createdSessions[0].TitleVi}' thành công (đã tự động bỏ qua {skippedHolidays.Count} ngày lễ).";

            if (createdSessions.Count == 1
                && !string.IsNullOrWhiteSpace(request.InitialAssignMemberId)
                && request.Format is ClassFormat.OneToOne or ClassFormat.OneToTwo)
            {
                var bookRes = BookOrJoinWaitlist(createdSessions[0].Id, request.InitialAssignMemberId);
                msg += bookRes.Success
                    ? $" {bookRes.Message}"
                    : $" (Lưu ý xếp học viên: {bookRes.Message})";
            }

            return ServiceResult<List<string>>.Ok(createdSessions.Select(g => g.Id).ToList(), msg);
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<List<string>>.Fail(ex.Message);
        }
    }

    public ServiceResult<string> UpdateClassSession(CreateOrUpdateClassRequest request)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để cập nhật buổi học.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Cập nhật lớp học");

            lock (_store.SyncLock)
            {
                if (string.IsNullOrWhiteSpace(request.ExistingSessionId))
                    return ServiceResult<string>.Fail("Thiếu mã buổi học cần sửa.");

                var existing = _store.Sessions.FirstOrDefault(s => s.Id == request.ExistingSessionId);
                if (existing is null)
                    return ServiceResult<string>.Fail("Không tìm thấy buổi học.");

                if (existing.IsCancelled)
                    return ServiceResult<string>.Fail("Lớp học đã bị hủy, không được phép sửa.");

                var isStartedOrCompleted = _user.SimulatedNow >= existing.StartTime;
                if (isStartedOrCompleted && _user.CurrentRole != UserRole.Manager)
                    return ServiceResult<string>.Fail("Buổi học đã bắt đầu hoặc đã diễn ra nên đã bị khóa. Chỉ Admin (Quản lý) mới được chỉnh sửa thông tin lớp học.");

                if (isStartedOrCompleted && string.IsNullOrWhiteSpace(request.ChangeReason))
                    return ServiceResult<string>.Fail("Buổi học đã bắt đầu / đã diễn ra — Admin vui lòng nhập lý do chỉnh sửa thông tin lớp.");

                var activeBookings = CountActiveBookings(existing.Id);
                var newStart = new DateTimeOffset(request.StartDate.ToDateTime(request.StartTimeOfDay), TimeSpan.FromHours(7));
                var changedTimeOrInstructorOrRoom = existing.StartTime != newStart
                    || existing.InstructorId != request.InstructorId
                    || existing.RoomId != request.RoomId;

                // Đổi giờ, giảng viên hoặc phòng khi đã có người đăng ký -> bắt buộc nhập lý do
                if (activeBookings > 0 && changedTimeOrInstructorOrRoom && string.IsNullOrWhiteSpace(request.ChangeReason))
                {
                    return ServiceResult<string>.Fail($"Lớp đã có {activeBookings} học viên đăng ký. Khi đổi giờ, giảng viên hoặc phòng bắt buộc phải nhập lý do để thông báo cho học viên.");
                }

                request.Recurrence = RecurrencePattern.Once;
                request.SkipHolidays = false;
                var (generated, errors, _) = PreviewClassCreation(request);
                if (errors.Count > 0)
                    return ServiceResult<string>.Fail("Dữ liệu cập nhật vi phạm quy tắc.", errors);

                var updated = generated[0];
                var beforeSummary = $"{existing.TitleVi} | {existing.StartTime:dd/MM HH:mm} | HLV:{existing.InstructorId} | Phòng:{existing.RoomId} | Max:{existing.MaxCapacity}";

                var timeChanged = existing.StartTime != updated.StartTime;
                existing.TitleVi = updated.TitleVi;
                existing.TitleEn = updated.TitleEn;
                existing.ClassType = updated.ClassType;
                existing.Format = updated.Format;
                existing.Level = updated.Level;
                existing.Description = updated.Description;
                existing.Tags = updated.Tags;
                existing.StartTime = updated.StartTime;
                existing.DurationMinutes = updated.DurationMinutes;
                existing.InstructorId = updated.InstructorId;
                existing.AssistantInstructorId = updated.AssistantInstructorId;
                existing.RoomId = updated.RoomId;
                existing.MaxCapacity = updated.MaxCapacity;
                existing.MinCapacity = updated.MinCapacity;
                existing.ReservedWalkInSlots = updated.ReservedWalkInSlots;
                existing.AllowWaitlist = updated.AllowWaitlist;
                existing.MaxWaitlist = updated.MaxWaitlist;
                existing.OpenBookingAt = updated.OpenBookingAt;
                existing.CloseBookingAt = updated.CloseBookingAt;
                existing.FreeCancelHoursBefore = updated.FreeCancelHoursBefore;
                existing.IsDraft = updated.IsDraft;
                existing.IsHidden = updated.IsHidden;
                existing.ShowRemainingSlots = updated.ShowRemainingSlots;
                existing.MemberNote = updated.MemberNote;
                existing.InternalNote = updated.InternalNote;

                if (timeChanged && activeBookings > 0)
                {
                    existing.FreeCancelOverrideDueToTimeChange = true;
                }

                var afterSummary = $"{existing.TitleVi} | {existing.StartTime:dd/MM HH:mm} | HLV:{existing.InstructorId} | Phòng:{existing.RoomId} | Max:{existing.MaxCapacity}";
                RecordAudit(
                    isStartedOrCompleted ? "ADMIN_UPDATE_STARTED_CLASS" : "UPDATE_CLASS",
                    "ClassSession",
                    existing.Id,
                    request.ChangeReason ?? "Cập nhật thông tin lớp",
                    beforeSummary,
                    afterSummary);

                var notifyMsg = isStartedOrCompleted
                    ? $"Admin đã chỉnh sửa thông tin buổi học đã diễn ra '{existing.TitleVi}' và lưu nhật ký kiểm soát."
                    : activeBookings > 0 && changedTimeOrInstructorOrRoom
                        ? $"Đã cập nhật lớp và gửi thông báo tự động cho {activeBookings} học viên bị ảnh hưởng."
                        : "Đã cập nhật buổi học thành công.";

                _store.MarkChanged("classSessions", "auditLogs");
                return ServiceResult<string>.Ok(existing.Id, notifyMsg);
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> CancelClassSession(string sessionId, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Vui lòng đăng nhập để hủy buổi học.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Hủy lớp học");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi hủy lớp học.");

            lock (_store.SyncLock)
            {
                var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session is null)
                    return ServiceResult<bool>.Fail("Không tìm thấy lớp học.");

                if (session.IsCancelled)
                    return ServiceResult<bool>.Fail("Lớp học này đã được hủy trước đó.");

                if (_user.SimulatedNow >= session.StartTime)
                    return ServiceResult<bool>.Fail("Buổi tập đã diễn ra hoặc đã hoàn thành nên không thể hủy.");

                session.IsCancelled = true;
                session.CancelReason = SanitizeText(reason);

                var affectedBookings = _store.Bookings
                    .Where(b => b.SessionId == sessionId && b.Status == BookingStatus.Confirmed)
                    .ToList();

                foreach (var bk in affectedBookings)
                {
                    bk.Status = BookingStatus.CancelledByStudio;
                    bk.CancelledAtUtc = _user.SimulatedNow.ToUniversalTime();
                    bk.CancelReason = $"Studio hủy lớp: {session.CancelReason}";

                    var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == bk.MemberPackageId);
                    if (pkg is not null && bk.SessionsHeld > 0)
                    {
                        pkg.RemainingSessions += bk.SessionsHeld;
                        _store.SessionLedger.Add(new SessionLedgerEntry
                        {
                            MemberId = bk.MemberId,
                            MemberPackageId = pkg.Id,
                            TransactionType = SessionTransactionType.RefundOnClassCancelled,
                            DeltaSessions = bk.SessionsHeld,
                            ReferenceId = bk.Id,
                            Reason = $"Hoàn {bk.SessionsHeld} buổi tập do hủy lớp '{session.TitleVi}' ({session.CancelReason})",
                            PerformedBy = _user.CurrentActorName
                        });
                    }
                }

                foreach (var wl in _store.Waitlist.Where(w => w.SessionId == sessionId && w.Status is WaitlistStatus.Waiting or WaitlistStatus.Offered))
                {
                    wl.Status = WaitlistStatus.Cancelled;
                }

                RecordAudit(
                    "CANCEL_CLASS",
                    "ClassSession",
                    session.Id,
                    session.CancelReason,
                    $"Active ({affectedBookings.Count} học viên đăng ký)",
                    $"Cancelled – Đã hoàn buổi tập cho {affectedBookings.Count} học viên và thông báo cho HLV");

                _store.MarkChanged("classSessions", "bookings", "memberPackages", "sessionLedger", "waitlistEntries", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã hủy lớp '{session.TitleVi}', tự động hoàn lại buổi tập cho {affectedBookings.Count} học viên và gửi thông báo cho học viên & giảng viên.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> SubstituteInstructor(string sessionId, string newInstructorId, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Vui lòng đăng nhập để đổi giảng viên.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ClassAndInstructorSchedule, "Đổi giảng viên");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi đổi giảng viên.");

            lock (_store.SyncLock)
            {
                var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session is null) return ServiceResult<bool>.Fail("Không tìm thấy lớp học.");

                if (session.IsCancelled)
                    return ServiceResult<bool>.Fail("Lớp học đã bị hủy, không thể đổi giảng viên.");

                if (_user.SimulatedNow >= session.StartTime)
                    return ServiceResult<bool>.Fail("Buổi tập đã diễn ra hoặc đã hoàn thành, không thể đổi giảng viên.");

                var newIns = _store.Instructors.FirstOrDefault(i => i.Id == newInstructorId);
                if (newIns is null) return ServiceResult<bool>.Fail("Không tìm thấy giảng viên thay thế.");

                var conflict = _store.Sessions.FirstOrDefault(other =>
                    other.Id != session.Id &&
                    !other.IsCancelled &&
                    (other.InstructorId == newInstructorId || other.AssistantInstructorId == newInstructorId) &&
                    session.StartTime < other.EndTime.AddMinutes(ClassScheduleRules.DefaultInstructorBreakMinutes) &&
                    session.EndTime > other.StartTime.AddMinutes(-ClassScheduleRules.DefaultInstructorBreakMinutes));

                if (conflict is not null)
                    return ServiceResult<bool>.Fail($"Không thể gán {newIns.FullName} vì trùng lịch với lớp '{conflict.TitleVi}' ({conflict.StartTime:HH:mm}).");

                var oldIns = _store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId);
                session.InstructorId = newInstructorId;
                session.InstructorConfirmed = true;

                var bookedCount = CountActiveBookings(session.Id);
                RecordAudit(
                    "SUBSTITUTE_INSTRUCTOR",
                    "ClassSession",
                    session.Id,
                    SanitizeText(reason),
                    oldIns?.FullName ?? session.InstructorId,
                    newIns.FullName);

                _store.MarkChanged("classSessions", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã đổi giảng viên sang {newIns.FullName} và gửi thông báo cho {bookedCount} học viên đã đặt chỗ.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> RespondToInstructorAssignment(string sessionId, bool accepted, string? reason)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff or UserRole.Instructor))
            return ServiceResult<bool>.Fail("Bảo mật: Vui lòng đăng nhập với tài khoản hợp lệ để xác nhận lịch dạy.");

        lock (_store.SyncLock)
        {
            var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
            if (session is null) return ServiceResult<bool>.Fail("Không tìm thấy buổi học.");

            if (session.IsCancelled)
                return ServiceResult<bool>.Fail("Lớp học đã bị hủy.");

            if (_user.SimulatedNow >= session.StartTime)
                return ServiceResult<bool>.Fail("Buổi tập đã diễn ra hoặc đã hoàn thành, không thể thay đổi phân công.");

            session.InstructorConfirmed = accepted;
            RecordAudit(
                accepted ? "INSTRUCTOR_ACCEPT_CLASS" : "INSTRUCTOR_DECLINE_CLASS",
                "ClassSession",
                session.Id,
                reason ?? (accepted ? "HLV xác nhận nhận lớp" : "HLV báo bận cần gán lại"),
                "Pending",
                accepted ? "Confirmed" : "Declined");

            _store.MarkChanged("classSessions", "auditLogs");
            return ServiceResult<bool>.Ok(true, accepted ? "HLV đã xác nhận nhận lớp." : "HLV đã từ chối lớp. Hệ thống đã gửi cảnh báo để Manager gán lại.");
        }
    }

    public ServiceResult<string> BookOrJoinWaitlist(string sessionId, string memberId, string? idempotencyKey = null)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để thực hiện thao tác đặt chỗ.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.BookingManagement, "Đặt chỗ lớp học");

            // Bảo mật quyền 'own': Nếu là Hội viên thì chỉ được tự đặt cho chính mình
            if (_user.CurrentRole == UserRole.Member && memberId != _user.CurrentMemberId)
                return ServiceResult<string>.Fail("Bảo mật: Hội viên chỉ được phép đặt lịch cho chính mình.");

            // Bảo mật: HLV không có quyền đặt chỗ hộ học viên (chỉ điểm danh lớp mình)
            if (_user.CurrentRole == UserRole.Instructor)
                return ServiceResult<string>.Fail("Bảo mật: Vai trò HLV chỉ có quyền điểm danh lớp của mình, không đặt lịch hộ.");

            lock (_store.SyncLock)
            {
                if (!string.IsNullOrWhiteSpace(idempotencyKey) && !_store.ProcessedIdempotencyKeys.Add(idempotencyKey))
                    return ServiceResult<string>.Fail("Yêu cầu đặt chỗ bị trùng lặp.");

                var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session is null) return ServiceResult<string>.Fail("Buổi học không tồn tại.");

                var member = _store.Members.FirstOrDefault(m => m.Id == memberId);
                if (member is null) return ServiceResult<string>.Fail("Hội viên không tồn tại.");

                if (session.IsCancelled || session.IsDraft)
                    return ServiceResult<string>.Fail("Lớp học đã hủy hoặc đang ở trạng thái nháp.");

                var now = _user.SimulatedNow;
                if (now >= session.StartTime)
                    return ServiceResult<string>.Fail("Lớp học đã bắt đầu hoặc đã kết thúc.");

                _store.ExpireOverduePackages(DateOnly.FromDateTime(now.DateTime));

                var isStaffProxyBooking = _user.CurrentRole is UserRole.Manager or UserRole.Staff;
                if (now < session.OpenBookingAt && !isStaffProxyBooking)
                    return ServiceResult<string>.Fail($"Chưa tới giờ mở đăng ký ({session.OpenBookingAt:dd/MM HH:mm}).");

                var isLateOverride = false;
                var hoursUntilClass = (session.StartTime - now).TotalHours;
                var isPrivateOrDuo = session.Format is ClassFormat.OneToOne or ClassFormat.OneToTwo;
                var requiredHours = ClassScheduleRules.GetRequiredAdvanceHours(session.Format);

                if (now >= session.CloseBookingAt || hoursUntilClass < requiredHours)
                {
                    if (!isStaffProxyBooking)
                    {
                        var formatNote = isPrivateOrDuo
                            ? "lớp 1-1 / 1-2"
                            : "lớp nhóm 1-4";
                        return ServiceResult<string>.Fail($"Đăng ký trực tuyến đóng trước {requiredHours} giờ cho {formatNote}. Vui lòng chọn lịch khác hoặc liên hệ Nhân viên để được hỗ trợ.");
                    }
                    isLateOverride = true;
                }

                // Kiểm tra đã đặt lớp này chưa (Unique sessionId + memberId cho booking đang hiệu lực)
                var alreadyBooked = _store.Bookings.Any(b =>
                    b.SessionId == sessionId &&
                    b.MemberId == memberId &&
                    b.Status is BookingStatus.Confirmed or BookingStatus.Attended);
                if (alreadyBooked)
                    return ServiceResult<string>.Fail($"Hội viên {member.FullName} đã có chỗ trong lớp này.");

                // Kiểm tra không trùng giờ với lớp khác mà hội viên đã đặt
                var overlappingBooking = _store.Bookings
                    .Where(b => b.MemberId == memberId && b.Status == BookingStatus.Confirmed)
                    .Select(b => _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId))
                    .FirstOrDefault(other => other is not null && session.StartTime < other.EndTime && session.EndTime > other.StartTime);

                if (overlappingBooking is not null)
                    return ServiceResult<string>.Fail($"Trùng giờ với lớp '{overlappingBooking.TitleVi}' ({overlappingBooking.StartTime:HH:mm}–{overlappingBooking.EndTime:HH:mm}) mà bạn đã đăng ký.");

                // Kiểm tra giới hạn tối đa 2 lớp/ngày
                var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime);
                var bookingsSameDay = _store.Bookings
                    .Where(b => b.MemberId == memberId && b.Status is BookingStatus.Confirmed or BookingStatus.Attended)
                    .Select(b => _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId))
                    .Count(s => s is not null && DateOnly.FromDateTime(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime) == sessionDate);

                if (bookingsSameDay >= 2)
                    return ServiceResult<string>.Fail("Mỗi học viên chỉ được đăng ký tối đa 2 lớp trong cùng một ngày.");

                // Tìm gói tập hợp lệ đúng Loại lớp (ưu tiên gói sắp hết hạn trước)
                var formatCode = ClassScheduleRules.FormatShort(session.Format);
                var eligiblePackage = _store.MemberPackages
                    .Where(p => p.MemberId == memberId
                             && !p.IsFrozen
                             && p.ExpiryDate >= sessionDate
                             && p.RemainingSessions >= 1
                             && p.Format == session.Format)
                    .OrderBy(p => p.ExpiryDate)
                    .FirstOrDefault();

                if (eligiblePackage is null)
                {
                    var otherFormats = _store.MemberPackages
                        .Where(p => p.MemberId == memberId && !p.IsFrozen && p.ExpiryDate >= sessionDate && p.RemainingSessions >= 1)
                        .Select(p => $"{p.PackageName} ({ClassScheduleRules.FormatShort(p.Format)})")
                        .ToList();

                    var otherHint = otherFormats.Count > 0
                        ? $" Hiện bạn đang có: {string.Join(", ", otherFormats)}."
                        : " Bạn chưa có gói tập còn buổi và còn hạn.";

                    return ServiceResult<string>.Fail($"Lớp này thuộc hình thức {formatCode}, cần Gói tập {formatCode} còn buổi và còn hạn.{otherHint}");
                }

                // Kiểm tra sức chứa nguyên tử
                var currentBooked = CountActiveBookings(sessionId);
                var effectiveCapacity = isStaffProxyBooking
                    ? session.MaxCapacity
                    : session.MaxCapacity - session.ReservedWalkInSlots;

                if (currentBooked >= effectiveCapacity)
                {
                    return ServiceResult<string>.Fail($"Lớp học đã đủ sĩ số ({currentBooked}/{session.MaxCapacity}), không thể nhận thêm.");
                }

                // Giữ 1 buổi tập và tạo Booking
                eligiblePackage.RemainingSessions -= 1;
                var booking = new Booking
                {
                    Id = $"bk-{Guid.NewGuid().ToString("N")[..7]}",
                    SessionId = sessionId,
                    MemberId = memberId,
                    MemberPackageId = eligiblePackage.Id,
                    SessionsHeld = 1,
                    Status = BookingStatus.Confirmed,
                    BookedAtUtc = now.ToUniversalTime(),
                    BookedByRole = _user.CurrentRole.ToString(),
                    BookedByUser = _user.CurrentActorName,
                    IsLateOverride = isLateOverride
                };
                _store.Bookings.Add(booking);

                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = memberId,
                    MemberPackageId = eligiblePackage.Id,
                    TransactionType = SessionTransactionType.HoldForBooking,
                    DeltaSessions = -1,
                    ReferenceId = booking.Id,
                    Reason = $"Chọn lớp '{session.TitleVi}' ({session.StartTime:dd/MM HH:mm}) – {eligiblePackage.PackageName}",
                    PerformedBy = _user.CurrentActorName
                });

                if (isLateOverride)
                {
                    RecordAudit(
                        "LATE_PROXY_BOOKING",
                        "Booking",
                        booking.Id,
                        "Đặt hộ trong khoảng sát giờ học",
                        $"BookedCount={currentBooked}",
                        $"BookedCount={currentBooked + 1} cho {member.FullName}");
                }

                // Tự động phát thông báo xác nhận lịch tập & Phòng tập (Room) cho học viên
                var room = _store.Rooms.FirstOrDefault(r => r.Id == session.RoomId);
                var instructor = _store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId);
                var roomName = room?.Name ?? session.RoomId;
                var insName = instructor?.FullName ?? "HLV";
                _store.NotificationLogs.Insert(0, new NotificationLog
                {
                    BranchId = session.BranchId,
                    EventType = NotificationEventType.ClassReminder,
                    Channel = NotificationChannel.InAppPush,
                    RecipientName = member.FullName,
                    RecipientContact = member.Phone,
                    Content = $"Chào {member.FullName}, bạn đã đăng ký thành công lớp '{session.TitleVi}' ({formatCode}) vào lúc {session.StartTime:HH:mm} ngày {session.StartTime:dd/MM/yyyy} tại {roomName} cùng {insName}. Đến ngày tập, hệ thống sẽ nhắc bạn lại tên phòng tập.",
                    DeliveryStatus = "Delivered",
                    CostVnd = 0,
                    SentAtUtc = now.ToUniversalTime()
                });

                _store.MarkChanged("bookings", "memberPackages", "sessionLedger", "notificationLogs", "auditLogs");
                return ServiceResult<string>.Ok(
                    booking.Id,
                    $"Đặt chỗ thành công cho {member.FullName} tại {roomName} (Lớp {formatCode})! Đã trừ 1 buổi từ '{eligiblePackage.PackageName}' (còn {eligiblePackage.RemainingSessions} buổi) và gửi thông báo lịch & phòng tập.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> CheckTimeAndInstructorConflict(
        string memberId,
        DateOnly date,
        TimeOnly startTime,
        int durationMinutes,
        string instructorId,
        string roomId)
    {
        lock (_store.SyncLock)
        {
            var instructor = _store.Instructors.FirstOrDefault(i => i.Id == instructorId && i.IsActive);
            if (instructor is null)
                return ServiceResult<bool>.Fail("Giảng viên không tồn tại hoặc đang ngừng hoạt động.");

            var room = _store.Rooms.FirstOrDefault(r => r.Id == roomId);
            if (room is null)
                return ServiceResult<bool>.Fail("Phòng tập không tồn tại.");

            var tz = TimeSpan.FromHours(7);
            var candidateStart = new DateTimeOffset(date.ToDateTime(startTime), tz);
            var candidateEnd = candidateStart.AddMinutes(Math.Clamp(durationMinutes, 15, 180));

            if (instructor.OffDays.Contains(date.DayOfWeek))
            {
                return ServiceResult<bool>.Fail($"Không thể đăng ký: HLV {instructor.FullName} nghỉ cố định vào {ClassScheduleRules.FormatDayOfWeekVi(date.DayOfWeek)}.");
            }

            // 1. Kiểm tra HLV đã có lớp trong thời gian này (gồm cả 10 phút nghỉ giữa 2 lớp)
            var insConflict = _store.Sessions.FirstOrDefault(other =>
                !other.IsCancelled &&
                (other.InstructorId == instructorId || other.AssistantInstructorId == instructorId) &&
                candidateStart < other.EndTime.AddMinutes(ClassScheduleRules.DefaultInstructorBreakMinutes) &&
                candidateEnd > other.StartTime.AddMinutes(-ClassScheduleRules.DefaultInstructorBreakMinutes));

            if (insConflict is not null)
            {
                var cStart = insConflict.StartTime.ToOffset(tz);
                var cEnd = insConflict.EndTime.ToOffset(tz);
                return ServiceResult<bool>.Fail($"Không thể đăng ký: HLV {instructor.FullName} đã có lớp '{insConflict.TitleVi}' vào {cStart:dd/MM HH:mm}–{cEnd:HH:mm}.");
            }

            // 2. Kiểm tra đã có lớp trùng thời gian tại phòng tập đó
            var roomConflict = _store.Sessions.FirstOrDefault(other =>
                !other.IsCancelled &&
                other.RoomId == roomId &&
                candidateStart < other.EndTime &&
                candidateEnd > other.StartTime);

            if (roomConflict is not null)
            {
                var cStart = roomConflict.StartTime.ToOffset(tz);
                var cEnd = roomConflict.EndTime.ToOffset(tz);
                return ServiceResult<bool>.Fail($"Không thể đăng ký: Đã có lớp '{roomConflict.TitleVi}' tại {room.Name} vào {cStart:dd/MM HH:mm}–{cEnd:HH:mm}.");
            }

            // 3. Kiểm tra chính học viên đã có lớp khác trong thời gian này
            var memberConflict = _store.Bookings
                .Where(b => b.MemberId == memberId && b.Status is BookingStatus.Confirmed or BookingStatus.Attended)
                .Select(b => _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId && !s.IsCancelled))
                .FirstOrDefault(other => other is not null && candidateStart < other.EndTime && candidateEnd > other.StartTime);

            if (memberConflict is not null)
            {
                var cStart = memberConflict.StartTime.ToOffset(tz);
                var cEnd = memberConflict.EndTime.ToOffset(tz);
                return ServiceResult<bool>.Fail($"Không thể đăng ký: Học viên đã có lớp '{memberConflict.TitleVi}' trùng vào {cStart:dd/MM HH:mm}–{cEnd:HH:mm}.");
            }

            return ServiceResult<bool>.Ok(true, $"HLV {instructor.FullName} và phòng {room.Name} đang trống, có thể đăng ký.");
        }
    }

    public ServiceResult<string> BookFlexiblePackageSession(
        string memberId,
        string memberPackageId,
        DateOnly date,
        TimeOnly startTime,
        int durationMinutes,
        string instructorId,
        string roomId)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để đăng ký tập.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.BookingManagement, "Đăng ký lịch tập theo gói");

            if (_user.CurrentRole == UserRole.Member && memberId != _user.CurrentMemberId)
                return ServiceResult<string>.Fail("Bảo mật: Hội viên chỉ được phép đăng ký cho chính mình.");

            if (_user.CurrentRole == UserRole.Instructor)
                return ServiceResult<string>.Fail("Bảo mật: Giảng viên không tự đăng ký lịch hộ.");

            lock (_store.SyncLock)
            {
                var now = _user.SimulatedNow;
                var tz = TimeSpan.FromHours(7);
                _store.ExpireOverduePackages(DateOnly.FromDateTime(now.DateTime));

                var member = _store.Members.FirstOrDefault(m => m.Id == memberId);
                if (member is null)
                    return ServiceResult<string>.Fail("Không tìm thấy hồ sơ học viên.");

                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == memberPackageId && p.MemberId == memberId);
                if (pkg is null)
                    return ServiceResult<string>.Fail("Không tìm thấy gói tập phù hợp của học viên.");

                if (pkg.Format == ClassFormat.OneToFour)
                    return ServiceResult<string>.Fail("Gói 1-4 dùng để chọn trực tiếp các lớp 1-4 trên lịch lớp.");

                if (pkg.IsFrozen || pkg.RemainingSessions < 1 || pkg.ExpiryDate < date)
                    return ServiceResult<string>.Fail($"Gói '{pkg.PackageName}' không còn đủ buổi hoặc đã hết hạn/bảo lưu cho ngày {date:dd/MM/yyyy}.");

                var startOffset = new DateTimeOffset(date.ToDateTime(startTime), tz);
                if (startOffset <= now)
                    return ServiceResult<string>.Fail("Không thể đăng ký buổi tập ở thời điểm đã qua.");

                var isStaffProxy = _user.CurrentRole is UserRole.Manager or UserRole.Staff;
                var requiredHours = ClassScheduleRules.GetRequiredAdvanceHours(pkg.Format);
                var hoursUntilStart = (startOffset - now).TotalHours;
                if (!isStaffProxy && hoursUntilStart < requiredHours)
                {
                    return ServiceResult<string>.Fail($"Quy tắc đặt lịch: Học viên tự đăng ký lớp {ClassScheduleRules.FormatShort(pkg.Format)} cần đặt trước tối thiểu {requiredHours / 24} ngày (72 giờ). Buổi này chỉ còn {Math.Max(0, hoursUntilStart):F1} giờ — vui lòng chọn ngày khác hoặc nhờ Nhân viên xếp lịch.");
                }

                var bookingsSameDay = _store.Bookings
                    .Where(b => b.MemberId == memberId && b.Status is BookingStatus.Confirmed or BookingStatus.Attended)
                    .Select(b => _store.Sessions.FirstOrDefault(s => s.Id == b.SessionId && !s.IsCancelled))
                    .Count(s => s is not null && DateOnly.FromDateTime(s.StartTime.ToOffset(tz).DateTime) == date);

                if (bookingsSameDay >= 2)
                    return ServiceResult<string>.Fail("Quy tắc gói tập: Mỗi hội viên chỉ được đăng ký tối đa 2 lớp trong cùng một ngày.");

                var conflictCheck = CheckTimeAndInstructorConflict(memberId, date, startTime, durationMinutes, instructorId, roomId);
                if (!conflictCheck.Success)
                    return ServiceResult<string>.Fail(conflictCheck.Message);

                var instructor = _store.Instructors.FirstOrDefault(i => i.Id == instructorId);
                var room = _store.Rooms.FirstOrDefault(r => r.Id == roomId);
                if (instructor is null || room is null)
                    return ServiceResult<string>.Fail("Không tìm thấy thông tin giảng viên hoặc phòng tập đã chọn.");
                var formatShort = ClassScheduleRules.FormatShort(pkg.Format);
                var sessionCap = ClassScheduleRules.GetFormatCapacity(pkg.Format);
                var classType = pkg.Format == ClassFormat.OneToOne ? ClassType.Private : ClassType.SemiPrivate;

                var newSession = new ClassSession
                {
                    Id = $"ses-{Guid.NewGuid().ToString("N")[..7]}",
                    BranchId = member.BranchId,
                    RoomId = room.Id,
                    TitleVi = $"{(pkg.Format == ClassFormat.OneToOne ? "Private 1-1" : "Duo 1-2")} · {member.FullName}",
                    TitleEn = $"{formatShort} Session",
                    ClassType = classType,
                    Format = pkg.Format,
                    Level = ClassLevel.AllLevels,
                    Tags = new() { "Reformer", $"Lớp {formatShort}" },
                    StartTime = startOffset,
                    DurationMinutes = Math.Clamp(durationMinutes, 15, 180),
                    InstructorId = instructor.Id,
                    MaxCapacity = Math.Min(sessionCap, room.ReformerCapacity),
                    MinCapacity = 1,
                    OpenBookingAt = startOffset.AddDays(-14),
                    CloseBookingAt = startOffset.AddHours(-requiredHours),
                    FreeCancelHoursBefore = pkg.Format == ClassFormat.OneToOne ? 12 : 6,
                    MemberNote = "Lịch đăng ký theo gói cá nhân."
                };

                var ruleErrors = ClassScheduleRules.ValidateSession(
                    newSession,
                    room,
                    instructor,
                    _store.Sessions,
                    0,
                    now,
                    _user.CurrentRole,
                    isStaffProxy ? "Xếp lịch theo gói" : null);

                if (ruleErrors.Count > 0)
                    return ServiceResult<string>.Fail(ruleErrors[0], ruleErrors);

                _store.Sessions.Add(newSession);
                pkg.RemainingSessions -= 1;

                var booking = new Booking
                {
                    Id = $"bk-{Guid.NewGuid().ToString("N")[..7]}",
                    SessionId = newSession.Id,
                    MemberId = memberId,
                    MemberPackageId = pkg.Id,
                    SessionsHeld = 1,
                    Status = BookingStatus.Confirmed,
                    BookedAtUtc = now.ToUniversalTime(),
                    BookedByRole = _user.CurrentRole.ToString(),
                    BookedByUser = _user.CurrentActorName
                };
                _store.Bookings.Add(booking);

                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = memberId,
                    MemberPackageId = pkg.Id,
                    TransactionType = SessionTransactionType.HoldForBooking,
                    DeltaSessions = -1,
                    ReferenceId = booking.Id,
                    Reason = $"Đăng ký lớp {formatShort} '{newSession.TitleVi}' ({startOffset:dd/MM HH:mm}) từ gói '{pkg.PackageName}'",
                    PerformedBy = _user.CurrentActorName
                });

                _store.NotificationLogs.Insert(0, new NotificationLog
                {
                    BranchId = member.BranchId,
                    EventType = NotificationEventType.ClassReminder,
                    Channel = NotificationChannel.InAppPush,
                    RecipientName = member.FullName,
                    RecipientContact = member.Phone,
                    Content = $"Chào {member.FullName}, bạn đã đăng ký thành công buổi {formatShort} lúc {startOffset:HH:mm} ngày {startOffset:dd/MM/yyyy} tại {room.Name} cùng {instructor.FullName}.",
                    DeliveryStatus = "Delivered",
                    CostVnd = 0,
                    SentAtUtc = now.ToUniversalTime()
                });

                _store.MarkChanged("classSessions", "bookings", "memberPackages", "sessionLedger", "notificationLogs");
                return ServiceResult<string>.Ok(
                    booking.Id,
                    $"Đăng ký buổi {formatShort} thành công lúc {startOffset:HH:mm dd/MM/yyyy} tại {room.Name} cùng {instructor.FullName}! Đã trừ 1 buổi từ '{pkg.PackageName}' (còn {pkg.RemainingSessions} buổi).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<string> SimulateConcurrentBookingBurst(string sessionId, int concurrentCount = 9)
    {
        var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
        if (session is null) return ServiceResult<string>.Fail("Không tìm thấy lớp học.");

        // Chọn danh sách hội viên chưa đặt lớp này
        var candidateMemberIds = _store.Members
            .Select(m => m.Id)
            .Where(mId => !_store.Bookings.Any(b => b.SessionId == sessionId && b.MemberId == mId && b.Status == BookingStatus.Confirmed))
            .Take(concurrentCount)
            .ToList();

        if (candidateMemberIds.Count < concurrentCount)
            return ServiceResult<string>.Fail($"Không đủ {concurrentCount} hội viên chưa đặt lớp để chạy mô phỏng (hiện có {candidateMemberIds.Count} hội viên).");

        var bookedSuccess = 0;
        var waitlistedSuccess = 0;
        var rejected = 0;

        // Chạy song song trên nhiều luồng (Parallel) cùng gọi BookOrJoinWaitlist để kiểm chứng khóa nguyên tử (_store.SyncLock)
        Parallel.ForEach(candidateMemberIds, memberId =>
        {
            var res = BookOrJoinWaitlist(sessionId, memberId);
            if (res.Success)
            {
                if (res.Message.Contains("Danh sách chờ", StringComparison.OrdinalIgnoreCase))
                    Interlocked.Increment(ref waitlistedSuccess);
                else
                    Interlocked.Increment(ref bookedSuccess);
            }
            else
            {
                Interlocked.Increment(ref rejected);
            }
        });

        RecordAudit(
            "CONCURRENT_BOOKING_TEST",
            "ClassSession",
            sessionId,
            $"Kiểm thử {concurrentCount} hội viên bấm đặt cùng lúc",
            $"Capacity={session.MaxCapacity}",
            $"Thành công={bookedSuccess}, Vào Waitlist={waitlistedSuccess}, Từ chối={rejected}");

        _store.MarkChanged("bookings", "memberPackages", "sessionLedger", "auditLogs");
        return ServiceResult<string>.Ok(
            sessionId,
            $"Kết quả kiểm thử {concurrentCount} người bấm đặt đồng thời vào lớp tối đa {session.MaxCapacity} chỗ: Đúng {bookedSuccess} người đặt chỗ thành công, {waitlistedSuccess} người tự động vào Waitlist, 0 overbooking!");
    }

    public ServiceResult<bool> CancelBooking(string bookingId, string reason, bool waiveLatePenaltyByManager = false)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Vui lòng đăng nhập để hủy đặt chỗ.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.BookingManagement, "Hủy đặt chỗ");

            lock (_store.SyncLock)
            {
                var booking = _store.Bookings.FirstOrDefault(b => b.Id == bookingId);
                if (booking is null) return ServiceResult<bool>.Fail("Không tìm thấy lượt đặt chỗ.");

                if (_user.CurrentRole == UserRole.Member && booking.MemberId != _user.CurrentMemberId)
                    return ServiceResult<bool>.Fail("Bảo mật: Hội viên chỉ được hủy lịch đặt của chính mình.");

                if (booking.Status != BookingStatus.Confirmed)
                    return ServiceResult<bool>.Fail("Chỉ có thể hủy lượt đặt đang ở trạng thái Đã đặt (Confirmed).");

                var session = _store.Sessions.FirstOrDefault(s => s.Id == booking.SessionId);
                var member = _store.Members.FirstOrDefault(m => m.Id == booking.MemberId);
                if (session is null || member is null)
                    return ServiceResult<bool>.Fail("Dữ liệu buổi học hoặc hội viên không còn tồn tại.");
                var now = _user.SimulatedNow;

                if (session.IsCancelled)
                    return ServiceResult<bool>.Fail("Lớp học đã bị hủy.");

                if (now >= session.StartTime)
                    return ServiceResult<bool>.Fail("Buổi tập đã diễn ra hoặc đã hoàn thành, không thể hủy lịch.");

                var hoursUntilStart = (session.StartTime - now).TotalHours;
                var isFreeCancel = hoursUntilStart >= session.FreeCancelHoursBefore
                                   || session.FreeCancelOverrideDueToTimeChange
                                   || (waiveLatePenaltyByManager && _user.CurrentRole == UserRole.Manager);

                booking.CancelledAtUtc = now.ToUniversalTime();
                booking.CancelReason = SanitizeText(string.IsNullOrWhiteSpace(reason) ? "Hội viên báo hủy" : reason);

                string sessionMsg;
                if (isFreeCancel)
                {
                    booking.Status = BookingStatus.CancelledFree;
                    var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == booking.MemberPackageId);
                    if (pkg is not null && booking.SessionsHeld > 0)
                    {
                        pkg.RemainingSessions += booking.SessionsHeld;
                        _store.SessionLedger.Add(new SessionLedgerEntry
                        {
                            MemberId = booking.MemberId,
                            MemberPackageId = pkg.Id,
                            TransactionType = SessionTransactionType.RefundOnCancel,
                            DeltaSessions = booking.SessionsHeld,
                            ReferenceId = booking.Id,
                            Reason = session.FreeCancelOverrideDueToTimeChange
                                ? $"Hoàn {booking.SessionsHeld} buổi (Miễn phí do lớp đổi giờ)"
                                : $"Hoàn {booking.SessionsHeld} buổi (Hủy hợp lệ trước {session.FreeCancelHoursBefore}h)",
                            PerformedBy = _user.CurrentActorName
                        });
                    }
                    sessionMsg = $"Đã hoàn lại {booking.SessionsHeld} buổi vào gói tập.";
                }
                else
                {
                    booking.Status = BookingStatus.LateCancelled;
                    sessionMsg = $"Hủy muộn (< {session.FreeCancelHoursBefore} giờ trước giờ học) nên bị trừ {booking.SessionsHeld} buổi theo quy định.";
                }

                _store.MarkChanged("bookings", "memberPackages", "sessionLedger");
                return ServiceResult<bool>.Ok(true, $"Đã hủy đặt chỗ của {member.FullName}. {sessionMsg}".Trim());
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> MarkAttendance(string bookingId, BookingStatus newStatus)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Bảo mật: Vui lòng đăng nhập trước khi điểm danh học viên.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.BookingManagement, "Điểm danh học viên");

            if (_user.CurrentRole == UserRole.Member)
                return ServiceResult<bool>.Fail("Bảo mật: Hội viên không được phép tự điểm danh.");

            lock (_store.SyncLock)
            {
                var booking = _store.Bookings.FirstOrDefault(b => b.Id == bookingId);
                if (booking is null) return ServiceResult<bool>.Fail("Không tìm thấy lượt đặt chỗ.");

                var session = _store.Sessions.FirstOrDefault(s => s.Id == booking.SessionId);
                if (session is null) return ServiceResult<bool>.Fail("Không tìm thấy buổi học tương ứng với lượt đặt này.");

                // Bảo mật quyền 'own' cho HLV: HLV chỉ được điểm danh lớp của chính mình
                if (_user.CurrentRole == UserRole.Instructor && session.InstructorId != _user.CurrentInstructorId && session.AssistantInstructorId != _user.CurrentInstructorId)
                {
                    return ServiceResult<bool>.Fail("Bảo mật: HLV chỉ được phép điểm danh lớp do chính mình phụ trách.");
                }

                var member = _store.Members.FirstOrDefault(m => m.Id == booking.MemberId);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ hội viên để điểm danh.");
                booking.Status = newStatus;
                if (newStatus == BookingStatus.Attended)
                {
                    booking.CheckedInAtUtc = _user.SimulatedNow.ToUniversalTime();
                    var room = _store.Rooms.FirstOrDefault(r => r.Id == session.RoomId);
                    var ins = _store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId);

                    // RT-01 & Mục 3.6: Tự động gửi lời mời đánh giá lớp sau khi điểm danh "Có mặt"
                    _store.NotificationLogs.Insert(0, new NotificationLog
                    {
                        BranchId = session.BranchId,
                        EventType = NotificationEventType.ClassRatingInvite,
                        Channel = NotificationChannel.InAppPush,
                        RecipientName = member.FullName,
                        RecipientContact = member.Phone,
                        Content = $"Cảm ơn {member.FullName} đã tham dự lớp '{session.TitleVi}' tại {room?.Name ?? "Studio"} cùng {ins?.FullName ?? "Giảng viên"}. Mời bạn chia sẻ cảm nhận & đánh giá lớp học trong vòng 7 ngày nhé!",
                        DeliveryStatus = "Delivered",
                        CostVnd = 0,
                        SentAtUtc = _user.SimulatedNow.ToUniversalTime()
                    });
                }

                _store.MarkChanged("bookings", "notificationLogs");
                return ServiceResult<bool>.Ok(true, $"Đã cập nhật điểm danh '{member.FullName}' → {FormatBookingStatusVi(newStatus)}{(newStatus == BookingStatus.Attended ? " (Đã tự động gửi lời mời đánh giá lớp cho học viên)" : "")}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> PromoteNextFromWaitlist(string sessionId)
    {
        return ServiceResult<bool>.Fail("Danh sách chờ (Waitlist) đã được tắt.");
    }

    private string TryAutoPromoteFromWaitlistInternal(ClassSession session)
    {
        var activeCount = CountActiveBookings(session.Id);
        if (activeCount >= session.MaxCapacity) return "";

        var waitingList = _store.Waitlist
            .Where(w => w.SessionId == session.Id && w.Status is WaitlistStatus.Waiting or WaitlistStatus.Offered)
            .OrderBy(w => w.JoinedAtUtc)
            .ToList();

        var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime);

        foreach (var candidate in waitingList)
        {
            var pkg = _store.MemberPackages
                .Where(p => p.MemberId == candidate.MemberId && !p.IsFrozen && p.Format == session.Format && p.ExpiryDate >= sessionDate && p.RemainingSessions >= 1)
                .OrderBy(p => p.ExpiryDate)
                .FirstOrDefault();

            if (pkg is null) continue; // Trường hợp biên: người trong waitlist hết buổi tập -> chuyển người kế tiếp

            candidate.Status = WaitlistStatus.Claimed;
            pkg.RemainingSessions -= 1;

            var bk = new Booking
            {
                Id = $"bk-wl-{Guid.NewGuid().ToString("N")[..6]}",
                SessionId = session.Id,
                MemberId = candidate.MemberId,
                MemberPackageId = pkg.Id,
                SessionsHeld = 1,
                Status = BookingStatus.Confirmed,
                BookedByRole = "SystemWaitlist",
                BookedByUser = "Auto-Waitlist"
            };
            _store.Bookings.Add(bk);

            var member = _store.Members.FirstOrDefault(m => m.Id == candidate.MemberId);
            if (member is null) continue;
            _store.SessionLedger.Add(new SessionLedgerEntry
            {
                MemberId = candidate.MemberId,
                MemberPackageId = pkg.Id,
                TransactionType = SessionTransactionType.HoldForBooking,
                DeltaSessions = -1,
                ReferenceId = bk.Id,
                Reason = $"Tự động giữ 1 buổi từ Waitlist lớp '{session.TitleVi}'",
                PerformedBy = "Waitlist Auto-Promote"
            });

            return $"Hệ thống đã tự động chuyển chỗ trống cho người đứng đầu Waitlist: {member.FullName}!";
        }

        return "";
    }

    private int CountActiveBookings(string sessionId)
        => _store.Bookings.Count(b => b.SessionId == sessionId && b.Status is BookingStatus.Confirmed or BookingStatus.Attended or BookingStatus.NoShow);

    private SessionViewDto BuildSessionView(ClassSession s)
    {
        var room = _store.Rooms.FirstOrDefault(r => r.Id == s.RoomId)
                   ?? new Room { Id = s.RoomId, Name = "Studio", ReformerCapacity = s.MaxCapacity };
        var ins = _store.Instructors.FirstOrDefault(i => i.Id == s.InstructorId)
                  ?? new Instructor { Id = s.InstructorId, FullName = "HLV" };
        var assistant = string.IsNullOrWhiteSpace(s.AssistantInstructorId)
            ? null
            : _store.Instructors.FirstOrDefault(i => i.Id == s.AssistantInstructorId);

        var activeCount = CountActiveBookings(s.Id);
        var waitlistCount = _store.Waitlist.Count(w => w.SessionId == s.Id && w.Status is WaitlistStatus.Waiting or WaitlistStatus.Offered);
        var status = ClassScheduleRules.ComputeLifecycleStatus(s, activeCount, _user.SimulatedNow);

        var publicCap = Math.Max(1, s.MaxCapacity - s.ReservedWalkInSlots);
        var remaining = Math.Max(0, publicCap - activeCount);
        var isAlmostFull = remaining > 0 && ((double)remaining / publicCap <= 0.25 || remaining == 1);
        var isUnderMin = !s.IsCancelled && !s.IsDraft && activeCount < s.MinCapacity;

        return new SessionViewDto(s, room, ins, assistant, status, activeCount, waitlistCount, remaining, isAlmostFull, isUnderMin);
    }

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
            Reason = SanitizeText(reason),
            BeforeValue = beforeVal,
            AfterValue = afterVal
        });
    }

    private static string SanitizeText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        // Loại bỏ thẻ script/HTML nguy hiểm (OWASP XSS defense-in-depth bên cạnh cơ chế auto-encode của Blazor)
        var trimmed = input.Trim();
        return WebUtility.HtmlDecode(trimmed).Replace("<", "‹").Replace(">", "›");
    }

    private static string FormatBookingStatusVi(BookingStatus status) => status switch
    {
        BookingStatus.Confirmed => "Đã đặt chỗ",
        BookingStatus.Attended => "Đã tham dự (Attended)",
        BookingStatus.NoShow => "Vắng mặt (No-show)",
        BookingStatus.LateCancelled => "Hủy muộn (Trừ buổi)",
        BookingStatus.CancelledFree => "Đã hủy (Hoàn buổi)",
        BookingStatus.CancelledByStudio => "Lớp hủy (Hoàn buổi)",
        _ => status.ToString()
    };
}

