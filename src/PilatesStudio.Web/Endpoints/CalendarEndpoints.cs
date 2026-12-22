using System.Text;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Web.Endpoints;

/// <summary>
/// Chuẩn xuất lịch iCalendar RFC 5545 (.ics) — học hỏi từ Cal.com & Easy!Appointments.
/// Học viên/HLV bấm 1 chạm để lưu buổi tập vào Apple Calendar, Google Calendar hoặc Outlook kèm nhắc nhở 30 phút trước giờ tập.
/// </summary>
public static class CalendarEndpoints
{
    private const string StudioAddress = "SORA Pilates & Yoga - P20 Đường D4, Trấn Biên, Biên Hòa";

    public static WebApplication MapStudioCalendarEndpoints(this WebApplication app)
    {
        app.MapGet("/api/calendar/session/{sessionId}.ics", (string sessionId, InMemoryStudioStore store) =>
        {
            ClassSession? session;
            Room? room;
            Instructor? instructor;
            lock (store.SyncLock)
            {
                session = store.Sessions.FirstOrDefault(s => s.Id == sessionId);
                if (session is null) return Results.NotFound();
                room = store.Rooms.FirstOrDefault(r => r.Id == session.RoomId);
                instructor = store.Instructors.FirstOrDefault(i => i.Id == session.InstructorId);
            }

            var ics = BuildIcsCalendar(
                $"SORA Pilates - {session.TitleVi}",
                new[] { (session, room?.Name ?? "Studio SORA", instructor?.FullName ?? "Giảng viên SORA") });

            var bytes = Encoding.UTF8.GetBytes(ics);
            return Results.File(bytes, "text/calendar; charset=utf-8", $"sora-class-{session.Id}.ics");
        }).AllowAnonymous();

        app.MapGet("/api/calendar/member/{memberId}.ics", (string memberId, InMemoryStudioStore store) =>
        {
            var items = new List<(ClassSession Session, string RoomName, string InstructorName)>();
            string memberName;
            var nowUtc = DateTimeOffset.UtcNow;

            lock (store.SyncLock)
            {
                var member = store.Members.FirstOrDefault(m => m.Id == memberId);
                if (member is null) return Results.NotFound();
                memberName = member.FullName;

                var bookings = store.Bookings
                    .Where(b => b.MemberId == memberId && b.Status == BookingStatus.Confirmed)
                    .ToList();

                foreach (var bk in bookings)
                {
                    var ses = store.Sessions.FirstOrDefault(s => s.Id == bk.SessionId && !s.IsCancelled && s.EndTime.ToUniversalTime() >= nowUtc);
                    if (ses is null) continue;
                    var room = store.Rooms.FirstOrDefault(r => r.Id == ses.RoomId);
                    var ins = store.Instructors.FirstOrDefault(i => i.Id == ses.InstructorId);
                    items.Add((ses, room?.Name ?? "Studio SORA", ins?.FullName ?? "Giảng viên SORA"));
                }
            }

            var ics = BuildIcsCalendar(
                $"Lịch tập SORA Pilates - {memberName}",
                items.OrderBy(x => x.Session.StartTime));

            var bytes = Encoding.UTF8.GetBytes(ics);
            return Results.File(bytes, "text/calendar; charset=utf-8", $"sora-lich-tap-{memberId}.ics");
        }).AllowAnonymous();

        return app;
    }

    public static string BuildGoogleCalendarUrl(ClassSession session, string roomName, string instructorName)
    {
        var start = session.StartTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
        var end = session.EndTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
        var text = Uri.EscapeDataString($"[SORA Pilates] {session.TitleVi}");
        var location = Uri.EscapeDataString($"{StudioAddress} ({roomName})");
        var details = Uri.EscapeDataString($"Giảng viên: {instructorName}\nPhòng tập: {roomName}\nGhi chú: {session.MemberNote}");
        return $"https://calendar.google.com/calendar/render?action=TEMPLATE&text={text}&dates={start}/{end}&location={location}&details={details}";
    }

    private static string BuildIcsCalendar(
        string calendarName,
        IEnumerable<(ClassSession Session, string RoomName, string InstructorName)> events)
    {
        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//SORA Pilates & Yoga//Booking Calendar//VI\r\n");
        sb.Append("CALSCALE:GREGORIAN\r\n");
        sb.Append("METHOD:PUBLISH\r\n");
        sb.Append($"X-WR-CALNAME:{EscapeIcs(calendarName)}\r\n");
        sb.Append("X-WR-TIMEZONE:Asia/Ho_Chi_Minh\r\n");

        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
        foreach (var (ses, roomName, insName) in events)
        {
            var startUtc = ses.StartTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
            var endUtc = ses.EndTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
            var desc = $"Giảng viên: {insName}\\nPhòng tập: {roomName}\\nGhi chú: {ses.MemberNote}";

            sb.Append("BEGIN:VEVENT\r\n");
            sb.Append($"UID:{EscapeIcs(ses.Id)}@sorapilates.vn\r\n");
            sb.Append($"DTSTAMP:{stamp}\r\n");
            sb.Append($"DTSTART:{startUtc}\r\n");
            sb.Append($"DTEND:{endUtc}\r\n");
            sb.Append($"SUMMARY:{EscapeIcs($"[SORA Pilates] {ses.TitleVi}")}\r\n");
            sb.Append($"LOCATION:{EscapeIcs($"{StudioAddress} ({roomName})")}\r\n");
            sb.Append($"DESCRIPTION:{EscapeIcs(desc)}\r\n");
            sb.Append("BEGIN:VALARM\r\n");
            sb.Append("TRIGGER:-PT30M\r\n");
            sb.Append("ACTION:DISPLAY\r\n");
            sb.Append($"DESCRIPTION:{EscapeIcs($"Nhắc lịch: Lớp {ses.TitleVi} sắp bắt đầu sau 30 phút tại {roomName}")}\r\n");
            sb.Append("END:VALARM\r\n");
            sb.Append("END:VEVENT\r\n");
        }

        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }

    private static string EscapeIcs(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return input
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace("\r\n", "\\n")
            .Replace("\n", "\\n");
    }
}

