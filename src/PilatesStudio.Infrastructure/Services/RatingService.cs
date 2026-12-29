using System.Net;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Domain.Rules;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai toàn bộ nghiệp vụ Bước 8.8: Đánh giá lớp học (Spec v1.2 mục 3.8, RT-01..RT-07).
/// - Chỉ học viên đã điểm danh 'Có mặt' (Attended) mới đánh giá được trong vòng 7 ngày, sửa trong 24 giờ.
/// - Nhận xét ẩn danh với HLV (Quản lý vẫn xem đầy đủ).
/// - Đánh giá thấp (<= 2 sao) tự động sinh cảnh báo chăm sóc (RatingFollowUp: Mới -> Đang xử lý -> Đã xử lý).
/// - Quản lý có quyền ẩn nhận xét vi phạm kèm lý do và ghi Audit Log.
/// </summary>
public sealed class RatingService : IRatingService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;

    public RatingService(InMemoryStudioStore store, ICurrentUserContext user)
    {
        _store = store;
        _user = user;
    }

    public IReadOnlyList<MemberAttendableRatingItemDto> GetMemberRatingItems(string memberId)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.ClassRating, "Danh sách lớp đánh giá của học viên");

        if (_user.CurrentRole == UserRole.Member && memberId != _user.CurrentMemberId)
            throw new SecurityAccessDeniedException("Bảo mật: Học viên chỉ được xem danh sách đánh giá lớp của chính mình.");

        var now = _user.SimulatedNow;
        var bookings = _store.Bookings
            .Where(b => b.MemberId == memberId && b.Status is BookingStatus.Attended or BookingStatus.NoShow)
            .ToList();

        var results = new List<MemberAttendableRatingItemDto>();
        foreach (var bk in bookings)
        {
            var session = _store.Sessions.FirstOrDefault(s => s.Id == bk.SessionId);
            if (session is null) continue;

            var room = _store.Rooms.FirstOrDefault(r => r.Id == session.RoomId)
                       ?? new Room { Id = session.RoomId, Name = "Studio" };
            var ins = _store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId)
                      ?? new Instructor { Id = session.InstructorId, FullName = "HLV" };
            var existingRating = _store.ClassRatings.FirstOrDefault(r => r.BookingId == bk.Id);
            var state = RatingRules.ComputeEligibilityState(bk, session, existingRating, now);
            var deadline = session.EndTime.AddDays(RatingRules.RatingWindowDays);

            results.Add(new MemberAttendableRatingItemDto(bk, session, room, ins, existingRating, state, deadline));
        }

        return results
            .OrderBy(x => x.EligibilityState == "PendingRating" ? 0 : 1)
            .ThenByDescending(x => x.Session.StartTime)
            .ToList();
    }

    public ServiceResult<string> SubmitOrUpdateRating(SubmitOrUpdateRatingRequest req, bool isEditAllowed = false)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để gửi đánh giá lớp học.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ClassRating, "Gửi đánh giá lớp học");

            lock (_store.SyncLock)
            {
                var booking = _store.Bookings.FirstOrDefault(b => b.Id == req.BookingId);
                if (booking is null)
                    return ServiceResult<string>.Fail("Không tìm thấy lượt đặt chỗ.");

                if (_user.CurrentRole == UserRole.Member && booking.MemberId != _user.CurrentMemberId)
                    return ServiceResult<string>.Fail("Bạn chỉ được đánh giá buổi học của chính mình.");

                var session = _store.Sessions.FirstOrDefault(s => s.Id == booking.SessionId);
                if (session is null)
                    return ServiceResult<string>.Fail("Không tìm thấy buổi học.");

                var existing = _store.ClassRatings.FirstOrDefault(r => r.BookingId == booking.Id);
                if (existing is not null && !isEditAllowed)
                    return ServiceResult<string>.Fail("Buổi học này đã được đánh giá. Bạn có thể chỉnh sửa đánh giá trong vòng 24 giờ sau khi gửi.");

                var (allowed, errMsg) = RatingRules.ValidateRatingSubmission(
                    booking,
                    session,
                    existing,
                    req.ClassStars,
                    req.InstructorStars,
                    req.Comment,
                    _user.SimulatedNow);

                if (!allowed)
                    return ServiceResult<string>.Fail(errMsg);

                var cleanComment = Sanitize(req.Comment);
                var cleanTags = req.SelectedTags
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Select(Sanitize)
                    .Distinct()
                    .ToList();

                var ins = _store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId);
                var member = _store.Members.FirstOrDefault(m => m.Id == booking.MemberId);

                if (existing is null)
                {
                    var rating = new ClassRating
                    {
                        Id = $"rt-{Guid.NewGuid().ToString("N")[..6]}",
                        BranchId = session.BranchId,
                        BookingId = booking.Id,
                        SessionId = session.Id,
                        MemberId = booking.MemberId,
                        InstructorId = session.InstructorId, // RT-07 / Biên: Tính cho HLV thực tế của lớp
                        Format = session.Format,
                        ClassStars = req.ClassStars,
                        InstructorStars = req.InstructorStars,
                        Tags = cleanTags,
                        Comment = cleanComment,
                        IsAnonymousToInstructor = req.IsAnonymousToInstructor,
                        SubmittedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    };
                    _store.ClassRatings.Insert(0, rating);

                    // RT-05: Nếu <= 2 sao -> tự động tạo cảnh báo xử lý cho Quản lý & Nhân viên
                    if (rating.IsLowRating)
                    {
                        CreateOrReopenLowRatingAlert(rating, session, ins, member);
                    }

                    _store.MarkChanged("classRatings", "ratingFollowUps");
                    return ServiceResult<string>.Ok(
                        rating.Id,
                        $"🌟 Cảm ơn bạn đã gửi đánh giá ({rating.ClassStars}★ lớp / {rating.InstructorStars}★ HLV) cho buổi học '{session.TitleVi}'!");
                }
                else
                {
                    existing.ClassStars = req.ClassStars;
                    existing.InstructorStars = req.InstructorStars;
                    existing.Tags = cleanTags;
                    existing.Comment = cleanComment;
                    existing.IsAnonymousToInstructor = req.IsAnonymousToInstructor;
                    existing.LastEditedAtUtc = _user.SimulatedNow.ToUniversalTime();

                    if (existing.IsLowRating)
                    {
                        CreateOrReopenLowRatingAlert(existing, session, ins, member);
                    }

                    _store.MarkChanged("classRatings", "ratingFollowUps");
                    return ServiceResult<string>.Ok(
                        existing.Id,
                        $"✓ Đã cập nhật đánh giá buổi học '{session.TitleVi}'.");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<ClassRatingViewDto> GetRatings(
        string branchId,
        string? instructorId = null,
        ClassFormat? formatFilter = null,
        int? maxStarsFilter = null,
        bool onlyLowRatingAlerts = false)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.ClassRating, "Danh sách đánh giá lớp học");

        var query = _store.ClassRatings.Where(r => r.BranchId == branchId);

        // Bảo mật phạm vi theo vai trò (Spec mục 3.8):
        // - HLV: chỉ xem đánh giá của chính mình (own)
        // - Học viên: chỉ xem đánh giá của chính mình (own)
        if (_user.CurrentRole == UserRole.Instructor)
        {
            query = query.Where(r => r.InstructorId == _user.CurrentInstructorId);
        }
        else if (_user.CurrentRole == UserRole.Member)
        {
            query = query.Where(r => r.MemberId == _user.CurrentMemberId);
        }
        else if (!string.IsNullOrWhiteSpace(instructorId))
        {
            query = query.Where(r => r.InstructorId == instructorId);
        }

        if (formatFilter.HasValue)
            query = query.Where(r => r.Format == formatFilter.Value);

        if (maxStarsFilter.HasValue)
            query = query.Where(r => Math.Min(r.ClassStars, r.InstructorStars) <= maxStarsFilter.Value);

        if (onlyLowRatingAlerts)
            query = query.Where(r => r.IsLowRating);

        return query
            .OrderByDescending(r => r.SubmittedAtUtc)
            .Select(BuildRatingView)
            .ToList();
    }

    public StudioRatingOverviewDto GetStudioRatingOverview(string branchId)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.ClassRating, "Tổng hợp điểm đánh giá Studio");

        var ratings = _store.ClassRatings.Where(r => r.BranchId == branchId).ToList();
        var attendedCount = _store.Bookings.Count(b => b.Status == BookingStatus.Attended);
        var responseRate = attendedCount > 0 ? Math.Min(100, (int)Math.Round(100.0 * ratings.Count / attendedCount)) : 0;

        var avgClass = ratings.Count > 0 ? Math.Round(ratings.Average(r => r.ClassStars), 2) : 0;
        var avgIns = ratings.Count > 0 ? Math.Round(ratings.Average(r => r.InstructorStars), 2) : 0;

        var pendingLowAlerts = _store.RatingFollowUps.Count(f =>
            f.BranchId == branchId && f.Status != RatingFollowUpStatus.Resolved);

        var dist = new Dictionary<int, int> { [5] = 0, [4] = 0, [3] = 0, [2] = 0, [1] = 0 };
        foreach (var r in ratings)
        {
            var rounded = (int)Math.Round(r.AverageStars, MidpointRounding.AwayFromZero);
            var key = Math.Clamp(rounded, 1, 5);
            dist[key]++;
        }

        var instructors = _store.Instructors.Where(i => i.BranchId == branchId).ToList();
        if (_user.CurrentRole == UserRole.Instructor)
            instructors = instructors.Where(i => i.Id == _user.CurrentInstructorId).ToList();

        var insSummaries = instructors
            .Select(i => BuildInstructorSummary(i, ratings))
            .OrderByDescending(s => s.AverageInstructorStars)
            .ToList();

        return new StudioRatingOverviewDto(
            ratings.Count,
            attendedCount,
            responseRate,
            avgClass,
            avgIns,
            pendingLowAlerts,
            dist,
            insSummaries);
    }

    public InstructorRatingSummaryDto? GetInstructorRatingSummary(string instructorId)
    {
        var ins = _store.Instructors.FirstOrDefault(i => i.Id == instructorId);
        if (ins is null) return null;
        var ratings = _store.ClassRatings.Where(r => r.InstructorId == instructorId).ToList();
        return BuildInstructorSummary(ins, ratings);
    }

    public ServiceResult<bool> UpdateLowRatingFollowUp(string ratingId, RatingFollowUpStatus newStatus, string note)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý hoặc Nhân viên CSKH đã đăng nhập mới được cập nhật trạng thái xử lý đánh giá thấp.");

            if (string.IsNullOrWhiteSpace(note))
                return ServiceResult<bool>.Fail("Bắt buộc nhập ghi chú chăm sóc học viên khi cập nhật trạng thái xử lý.");

            lock (_store.SyncLock)
            {
                var rating = _store.ClassRatings.FirstOrDefault(r => r.Id == ratingId);
                if (rating is null) return ServiceResult<bool>.Fail("Không tìm thấy đánh giá.");

                var followUp = _store.RatingFollowUps.FirstOrDefault(f => f.RatingId == ratingId);
                var beforeStatus = followUp?.Status.ToString() ?? "None";

                if (followUp is null)
                {
                    followUp = new RatingFollowUp
                    {
                        Id = $"rfu-{Guid.NewGuid().ToString("N")[..5]}",
                        RatingId = ratingId,
                        BranchId = rating.BranchId
                    };
                    _store.RatingFollowUps.Add(followUp);
                }

                followUp.Status = newStatus;
                followUp.Note = Sanitize(note);
                followUp.HandledBy = _user.CurrentActorName;
                followUp.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();

                _store.AppendAuditLog(new AuditLogEntry
                {
                    BranchId = _user.CurrentBranchId,
                    ActorName = _user.CurrentActorName,
                    ActorRole = _user.CurrentRole,
                    Action = "FOLLOWUP_LOW_RATING",
                    EntityType = "ClassRating",
                    EntityId = ratingId,
                    Reason = followUp.Note,
                    BeforeValue = beforeStatus,
                    AfterValue = $"{newStatus} ({_user.CurrentActorName})"
                });

                _store.MarkChanged("ratingFollowUps", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã cập nhật trạng thái chăm sóc đánh giá #{ratingId} sang '{newStatus}' ({_user.CurrentActorName}).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> HideOrRestoreRatingComment(string ratingId, bool hide, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
                return ServiceResult<bool>.Fail("Chỉ Quản lý mới có quyền ẩn hoặc khôi phục nội dung nhận xét.");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi ẩn hoặc khôi phục nhận xét.");

            lock (_store.SyncLock)
            {
                var rating = _store.ClassRatings.FirstOrDefault(r => r.Id == ratingId);
                if (rating is null) return ServiceResult<bool>.Fail("Không tìm thấy đánh giá.");

                rating.IsCommentHiddenByManager = hide;
                rating.HiddenReason = hide ? Sanitize(reason) : null;
                rating.HiddenBy = hide ? _user.CurrentActorName : null;

                _store.AppendAuditLog(new AuditLogEntry
                {
                    BranchId = _user.CurrentBranchId,
                    ActorName = _user.CurrentActorName,
                    ActorRole = _user.CurrentRole,
                    Action = hide ? "HIDE_RATING_COMMENT" : "RESTORE_RATING_COMMENT",
                    EntityType = "ClassRating",
                    EntityId = rating.Id,
                    Reason = Sanitize(reason),
                    BeforeValue = hide ? "Visible" : "Hidden",
                    AfterValue = hide ? $"Hidden ({reason}) – Điểm sao vẫn được tính" : "Visible"
                });

                _store.MarkChanged("classRatings", "auditLogs");
                return ServiceResult<bool>.Ok(
                    true,
                    hide
                        ? "Đã ẩn nội dung nhận xét không phù hợp (điểm sao vẫn được giữ nguyên)."
                        : "Đã khôi phục hiển thị nhận xét.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    private void CreateOrReopenLowRatingAlert(ClassRating rating, ClassSession session, Instructor? ins, Member? member)
    {
        var followUp = _store.RatingFollowUps.FirstOrDefault(f => f.RatingId == rating.Id);
        if (followUp is null)
        {
            followUp = new RatingFollowUp
            {
                Id = $"rfu-{Guid.NewGuid().ToString("N")[..5]}",
                RatingId = rating.Id,
                BranchId = rating.BranchId,
                Status = RatingFollowUpStatus.New,
                Note = $"Đánh giá thấp ({rating.ClassStars}★ lớp / {rating.InstructorStars}★ HLV) cần gọi chăm sóc học viên.",
                UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime()
            };
            _store.RatingFollowUps.Insert(0, followUp);
        }
        else if (followUp.Status == RatingFollowUpStatus.Resolved)
        {
            followUp.Status = RatingFollowUpStatus.InProgress;
            followUp.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
        }

        _store.NotificationLogs.Insert(0, new NotificationLog
        {
            BranchId = rating.BranchId,
            EventType = NotificationEventType.LowRatingAlert,
            Channel = NotificationChannel.InAppPush,
            RecipientName = "Quản lý & Nhân viên CSKH",
            RecipientContact = "Nội bộ Studio",
            Content = $"Lớp '{session.TitleVi}' ({ins?.FullName ?? "Giảng viên"}) vừa nhận đánh giá {Math.Min(rating.ClassStars, rating.InstructorStars)} sao từ học viên {member?.FullName ?? "của lớp"}. Bộ phận CSKH vui lòng liên hệ hỏi thăm kịp thời.",
            DeliveryStatus = "Delivered",
            CostVnd = 0,
            SentAtUtc = _user.SimulatedNow.ToUniversalTime()
        });
    }

    private ClassRatingViewDto BuildRatingView(ClassRating r)
    {
        var session = _store.Sessions.FirstOrDefault(s => s.Id == r.SessionId)
                      ?? new ClassSession { Id = r.SessionId, TitleVi = "Buổi học Pilates", Format = r.Format };
        var room = _store.Rooms.FirstOrDefault(rm => rm.Id == session.RoomId)
                   ?? new Room { Id = session.RoomId, Name = "Studio" };
        var ins = _store.Instructors.FirstOrDefault(i => i.Id == r.InstructorId)
                  ?? new Instructor { Id = r.InstructorId, FullName = "HLV" };
        var member = _store.Members.FirstOrDefault(m => m.Id == r.MemberId);
        var followUp = _store.RatingFollowUps.FirstOrDefault(f => f.RatingId == r.Id);

        // Bảo vệ tính ẩn danh với HLV (Spec mục 3.8):
        // Nếu học viên bật IsAnonymousToInstructor = true thì HLV chỉ thấy "Học viên ẩn danh", trong khi Quản lý, Nhân viên (khi xử lý CSKH) và chính học viên đó vẫn thấy tên.
        string displayMemberName;
        if (_user.CurrentRole == UserRole.Instructor && r.IsAnonymousToInstructor)
        {
            displayMemberName = "🔒 Học viên ẩn danh";
        }
        else
        {
            displayMemberName = member is not null
                ? $"{member.FullName} {(r.IsAnonymousToInstructor ? "(Ẩn danh với HLV)" : "")}".Trim()
                : r.MemberId;
        }

        string displayComment;
        if (r.IsCommentHiddenByManager)
        {
            displayComment = _user.CurrentRole == UserRole.Manager
                ? $"[ĐÃ ẨN BỞI QUẢN LÝ – Lý do: {r.HiddenReason}] Nội dung gốc: {r.Comment}"
                : "🚫 [Nhận xét đã được Quản lý ẩn do không phù hợp quy chuẩn cộng đồng – Điểm sao vẫn được ghi nhận]";
        }
        else
        {
            displayComment = string.IsNullOrWhiteSpace(r.Comment) ? "(Không có nhận xét chữ)" : r.Comment;
        }

        return new ClassRatingViewDto(r, session, room, ins, displayMemberName, displayComment, followUp);
    }

    private static InstructorRatingSummaryDto BuildInstructorSummary(Instructor ins, IEnumerable<ClassRating> allBranchRatings)
    {
        var list = allBranchRatings.Where(r => r.InstructorId == ins.Id).ToList();
        var count = list.Count;
        var hasEnough = count >= RatingRules.MinRatingsForPublicInstructorAverage; // RT-04: >= 3 đánh giá
        var avgIns = count > 0 ? Math.Round(list.Average(r => r.InstructorStars), 2) : 0;
        var avgClass = count > 0 ? Math.Round(list.Average(r => r.ClassStars), 2) : 0;
        var lowCount = list.Count(r => r.IsLowRating);

        return new InstructorRatingSummaryDto(ins, count, hasEnough, avgIns, avgClass, lowCount);
    }

    private static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return WebUtility.HtmlDecode(input.Trim()).Replace("<", "‹").Replace(">", "›");
    }
}

