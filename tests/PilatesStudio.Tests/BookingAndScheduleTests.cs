using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Tests;

public class BookingAndScheduleTests
{
    private static DateTimeOffset FixedTodayUtc7() =>
        new(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year,
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Month,
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Day,
            10, 0, 0, TimeSpan.FromHours(7));

    [Fact]
    public void CurrentUserContext_DefaultsToUtcPlus7LiveClock_AndSupportsTestOverride()
    {
        var harness = new TestStudioHarness();
        var liveUtc7 = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));

        Assert.Equal(TimeSpan.FromHours(7), harness.UserContext.SimulatedNow.Offset);
        Assert.True((harness.UserContext.SimulatedNow - liveUtc7).Duration() < TimeSpan.FromSeconds(5));

        var fixedClock = new DateTimeOffset(2026, 12, 15, 9, 30, 0, TimeSpan.FromHours(7));
        harness.UserContext.SetSimulatedNow(fixedClock);
        Assert.Equal(fixedClock, harness.UserContext.SimulatedNow);
    }

    [Fact]
    public void CreateClasses_OneToFourAllowsMultiWeekMonthlySeries_WhileOneToOneRejectsMultiWeek()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var targetDate = DateOnly.FromDateTime(now.AddDays(7).DateTime);
        var roomId = harness.Store.Rooms.First(r => r.ReformerCapacity >= 4).Id;
        var insId = harness.Store.Instructors.First().Id;

        var multiWeekOneToOne = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Lớp 1-1 cố định sai quy tắc",
            ClassType = ClassType.Private,
            Format = ClassFormat.OneToOne,
            StartDate = targetDate,
            StartTimeOfDay = new TimeOnly(14, 0),
            DurationMinutes = 55,
            Recurrence = RecurrencePattern.Weekly,
            RepeatDays = new() { targetDate.DayOfWeek },
            RepeatWeeks = 4,
            MaxCapacity = 1,
            MinCapacity = 1
        });
        Assert.False(multiWeekOneToOne.Success);

        var fixedMonthly14 = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Reformer 1-4 Tháng Mới",
            ClassType = ClassType.ReformerGroup,
            Format = ClassFormat.OneToFour,
            StartDate = targetDate,
            StartTimeOfDay = new TimeOnly(19, 30),
            DurationMinutes = 55,
            Recurrence = RecurrencePattern.Weekly,
            RepeatDays = new() { targetDate.DayOfWeek },
            RepeatWeeks = 4,
            SkipHolidays = false,
            MaxCapacity = 4,
            MinCapacity = 1
        });
        Assert.True(fixedMonthly14.Success);
        Assert.Equal(4, fixedMonthly14.Data!.Count);
    }

    [Fact]
    public void CreateClasses_BlocksInstructorAndRoomConflict()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var date = DateOnly.FromDateTime(now.AddDays(6).DateTime);
        var rooms = harness.Store.Rooms.Where(r => r.BranchId == "br-hcm-01").ToList();
        var instructors = harness.Store.Instructors.Where(i => i.BranchId == "br-hcm-01").ToList();

        var first = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = rooms[0].Id,
            InstructorId = instructors[0].Id,
            TitleVi = "Lớp gốc 10h",
            Format = ClassFormat.OneToFour,
            StartDate = date,
            StartTimeOfDay = new TimeOnly(10, 0),
            DurationMinutes = 60,
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1
        });
        Assert.True(first.Success);

        // Same room, different instructor -> room conflict
        if (instructors.Count > 1)
        {
            var roomConflict = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
            {
                BranchId = "br-hcm-01",
                RoomId = rooms[0].Id,
                InstructorId = instructors[1].Id,
                TitleVi = "Trùng phòng",
                Format = ClassFormat.OneToFour,
                StartDate = date,
                StartTimeOfDay = new TimeOnly(10, 30),
                DurationMinutes = 55,
                Recurrence = RecurrencePattern.Once,
                RepeatWeeks = 1,
                MaxCapacity = 4,
                MinCapacity = 1
            });
            Assert.False(roomConflict.Success);
        }

        // Different room, same instructor -> instructor conflict
        if (rooms.Count > 1)
        {
            var insConflict = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
            {
                BranchId = "br-hcm-01",
                RoomId = rooms[1].Id,
                InstructorId = instructors[0].Id,
                TitleVi = "Trùng HLV",
                Format = ClassFormat.OneToFour,
                StartDate = date,
                StartTimeOfDay = new TimeOnly(10, 15),
                DurationMinutes = 55,
                Recurrence = RecurrencePattern.Once,
                RepeatWeeks = 1,
                MaxCapacity = 4,
                MinCapacity = 1
            });
            Assert.False(insConflict.Success);
        }
    }

    [Fact]
    public void BookOrJoinWaitlist_ValidatesPackageFormat_PreventsDoubleBooking_AndDeductsSession()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var futureDate = DateOnly.FromDateTime(now.AddDays(5).DateTime);
        var rooms = harness.Store.Rooms.Where(r => r.BranchId == "br-hcm-01").ToList();
        var instructors = harness.Store.Instructors.Where(i => i.BranchId == "br-hcm-01").ToList();

        // Create two overlapping 1-4 classes in different rooms with different instructors
        var s1 = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = rooms[0].Id,
            InstructorId = instructors[0].Id,
            TitleVi = "Reformer A",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = new TimeOnly(16, 0),
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 10
        }).Data![0];

        var s2 = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = rooms.Count > 1 ? rooms[1].Id : rooms[0].Id,
            InstructorId = instructors.Count > 1 ? instructors[1].Id : instructors[0].Id,
            TitleVi = "Reformer B",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = rooms.Count > 1 ? new TimeOnly(16, 15) : new TimeOnly(17, 30),
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 10
        }).Data![0];

        // Fresh member with a 1-4 package
        var memRes = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Học viên Test Book",
            Phone = "0911222333",
            Email = "book@test.vn",
            Status = MemberStatus.Active
        });
        Assert.True(memRes.Success);
        var memberId = memRes.Data!;

        var pkg14 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour);
        var assign = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = memberId,
            PackageDefinitionId = pkg14.Id,
            Reason = "Test assign"
        });
        Assert.True(assign.Success);
        var pkg = harness.Store.MemberPackages.First(p => p.Id == assign.Data);
        var beforeRemaining = pkg.RemainingSessions;

        harness.LoginAsMember(memberId);
        var book1 = harness.ScheduleService.BookOrJoinWaitlist(s1, memberId);
        Assert.True(book1.Success);
        Assert.Equal(beforeRemaining - 1, pkg.RemainingSessions);

        // If overlapping session s2 exists, member double-booking at same time must fail
        if (rooms.Count > 1 && instructors.Count > 1)
        {
            var doubleBook = harness.ScheduleService.BookOrJoinWaitlist(s2, memberId);
            Assert.False(doubleBook.Success);
        }

        // Duplicate booking on same session also fails
        var duplicate = harness.ScheduleService.BookOrJoinWaitlist(s1, memberId);
        Assert.False(duplicate.Success);
    }

    [Fact]
    public void CompletedSession_LocksStaffAndCancel_AllowsOnlyAdminWithReason()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        var completedSession = harness.Store.Sessions.FirstOrDefault(s =>
                !s.IsCancelled && s.StartTime <= now &&
                !harness.Store.Instructors.First(i => i.Id == s.InstructorId).OffDays.Contains(s.StartTime.ToOffset(TimeSpan.FromHours(7)).DayOfWeek))
            ?? harness.Store.Sessions.First(s => !s.IsCancelled && s.StartTime <= now);

        harness.LoginAsManager();
        Assert.False(harness.ScheduleService.CancelClassSession(completedSession.Id, "Thử hủy lớp đã xong").Success);

        var otherIns = harness.Store.Instructors.First(i => i.Id != completedSession.InstructorId);
        Assert.False(harness.ScheduleService.SubstituteInstructor(completedSession.Id, otherIns.Id, "Thử đổi HLV").Success);
        Assert.False(harness.ScheduleService.RespondToInstructorAssignment(completedSession.Id, false, "Báo bận").Success);

        var bookingInCompleted = harness.Store.Bookings.FirstOrDefault(b => b.SessionId == completedSession.Id);
        if (bookingInCompleted is not null)
        {
            Assert.False(harness.ScheduleService.CancelBooking(bookingInCompleted.Id, "Thử hủy booking").Success);
        }

        // Staff must stay blocked from editing started/completed class info
        harness.LoginAsStaff();
        var staffEdit = harness.ScheduleService.UpdateClassSession(new CreateOrUpdateClassRequest
        {
            ExistingSessionId = completedSession.Id,
            BranchId = completedSession.BranchId,
            RoomId = completedSession.RoomId,
            InstructorId = completedSession.InstructorId,
            TitleVi = "Nhân viên thử sửa lớp đã xong",
            TitleEn = completedSession.TitleEn,
            ClassType = completedSession.ClassType,
            Format = completedSession.Format,
            StartDate = DateOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            StartTimeOfDay = TimeOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            DurationMinutes = completedSession.DurationMinutes,
            MaxCapacity = completedSession.MaxCapacity,
            MinCapacity = completedSession.MinCapacity,
            ChangeReason = "Nhân viên thử sửa"
        });
        Assert.False(staffEdit.Success);

        // Admin cannot edit without reason, succeeds with reason
        harness.LoginAsManager();
        var adminNoReason = harness.ScheduleService.UpdateClassSession(new CreateOrUpdateClassRequest
        {
            ExistingSessionId = completedSession.Id,
            BranchId = completedSession.BranchId,
            RoomId = completedSession.RoomId,
            InstructorId = completedSession.InstructorId,
            TitleVi = "Admin sửa thiếu lý do",
            TitleEn = completedSession.TitleEn,
            ClassType = completedSession.ClassType,
            Format = completedSession.Format,
            StartDate = DateOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            StartTimeOfDay = TimeOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            DurationMinutes = completedSession.DurationMinutes,
            MaxCapacity = completedSession.MaxCapacity,
            MinCapacity = completedSession.MinCapacity,
            ChangeReason = ""
        });
        Assert.False(adminNoReason.Success);

        var adminWithReason = harness.ScheduleService.UpdateClassSession(new CreateOrUpdateClassRequest
        {
            ExistingSessionId = completedSession.Id,
            BranchId = completedSession.BranchId,
            RoomId = completedSession.RoomId,
            InstructorId = completedSession.InstructorId,
            TitleVi = "Reformer 1-4 (Admin cập nhật)",
            TitleEn = completedSession.TitleEn,
            ClassType = completedSession.ClassType,
            Format = completedSession.Format,
            StartDate = DateOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            StartTimeOfDay = TimeOnly.FromDateTime(completedSession.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime),
            DurationMinutes = completedSession.DurationMinutes,
            MaxCapacity = completedSession.MaxCapacity,
            MinCapacity = completedSession.MinCapacity,
            ChangeReason = "Admin điều chỉnh tên lớp ghi nhận thực tế"
        });
        Assert.True(adminWithReason.Success, adminWithReason.Message);
        Assert.Equal("Reformer 1-4 (Admin cập nhật)", completedSession.TitleVi);
    }

    [Fact]
    public void AtomicConcurrency_PreventsOverbookingBeyondMaxCapacity()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var futureDate = DateOnly.FromDateTime(now.AddDays(8).DateTime);
        var roomId = harness.Store.Rooms.First().Id;
        var insId = harness.Store.Instructors.First().Id;

        var sesId = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Concurrency Stress 1-4",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = new TimeOnly(20, 0),
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 10
        }).Data![0];

        var burst = harness.ScheduleService.SimulateConcurrentBookingBurst(sesId, 6);
        Assert.True(burst.Success);

        var confirmedCount = harness.Store.Bookings.Count(b => b.SessionId == sesId && b.Status == BookingStatus.Confirmed);
        Assert.True(confirmedCount <= 4);
    }

    [Fact]
    public void FreezeMemberPackage_ExtendsExpiry_AndCancelsFutureBookingsInFreezeWindow()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var memberRes = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Học viên Bảo Lưu",
            Phone = "0933444555",
            Email = "freeze@test.vn",
            Status = MemberStatus.Active
        });
        var memberId = memberRes.Data!;
        var pkg14 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour);
        var mpId = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = memberId,
            PackageDefinitionId = pkg14.Id,
            Reason = "Gán gói test freeze"
        }).Data!;
        var pkg = harness.Store.MemberPackages.First(p => p.Id == mpId);
        var originalExpiry = pkg.ExpiryDate;

        var futureDate = DateOnly.FromDateTime(now.AddDays(3).DateTime);
        var sesId = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = harness.Store.Rooms.First().Id,
            InstructorId = harness.Store.Instructors.First().Id,
            TitleVi = "Lớp trước khi bảo lưu",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = new TimeOnly(11, 30),
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 5
        }).Data![0];

        var bkId = harness.ScheduleService.BookOrJoinWaitlist(sesId, memberId).Data!;
        var remainingAfterBook = pkg.RemainingSessions;

        var freeze = harness.CrmService.FreezeMemberPackage(new FreezePackageRequest
        {
            MemberPackageId = mpId,
            FreezeDays = 10,
            Reason = "Công tác 10 ngày"
        });
        Assert.True(freeze.Success);
        Assert.True(pkg.IsFrozen);
        Assert.Equal(originalExpiry.AddDays(10), pkg.ExpiryDate);
        Assert.Equal(remainingAfterBook + 1, pkg.RemainingSessions);
        Assert.Equal(BookingStatus.CancelledFree, harness.Store.Bookings.First(b => b.Id == bkId).Status);

        // Cannot book while frozen
        Assert.False(harness.ScheduleService.BookOrJoinWaitlist(sesId, memberId).Success);
    }

    [Fact]
    public void OneToTwoPackage_AllowsWeeklyClassesAndDirectClassSelection()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var futureDate = DateOnly.FromDateTime(now.AddDays(6).DateTime);
        var roomId = harness.Store.Rooms.First(r => r.ReformerCapacity >= 4).Id;
        var insId = harness.Store.Instructors.First().Id;

        var weekly12 = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Reformer 1-2 Theo tuần",
            ClassType = ClassType.ReformerGroup,
            Format = ClassFormat.OneToTwo,
            StartDate = futureDate,
            StartTimeOfDay = new TimeOnly(21, 0),
            DurationMinutes = 55,
            Recurrence = RecurrencePattern.Weekly,
            RepeatDays = new() { futureDate.DayOfWeek },
            RepeatWeeks = 4,
            SkipHolidays = false,
            MaxCapacity = 2,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 120
        });
        Assert.True(weekly12.Success, weekly12.Message);
        Assert.Equal(4, weekly12.Data!.Count);

        var session14Res = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Reformer 1-4 Kiểm tra phân loại",
            ClassType = ClassType.ReformerGroup,
            Format = ClassFormat.OneToFour,
            StartDate = futureDate.AddDays(1),
            StartTimeOfDay = new TimeOnly(21, 15),
            DurationMinutes = 55,
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 120
        });
        Assert.True(session14Res.Success, session14Res.Message);
        var session14 = session14Res.Data![0];

        var memberId = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "Học viên Gói 1-2",
            Phone = "0988111222",
            Email = "duo12@test.vn",
            Status = MemberStatus.Active
        }).Data!;

        var pkg12 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToTwo);
        var mpId = harness.CrmService.AssignPackageToMember(new AssignPackageRequest
        {
            MemberId = memberId,
            PackageDefinitionId = pkg12.Id,
            Reason = "Đăng ký gói 1-2 (1 tháng)"
        }).Data!;

        var mp = harness.Store.MemberPackages.First(p => p.Id == mpId);
        Assert.Equal(mp.PurchasedDate.AddDays(30), mp.ExpiryDate);
        var initialRemaining = mp.RemainingSessions;

        harness.LoginAsMember(memberId);
        Assert.False(harness.ScheduleService.BookOrJoinWaitlist(session14, memberId).Success);
        Assert.True(harness.ScheduleService.BookOrJoinWaitlist(weekly12.Data[0], memberId).Success);
        Assert.Equal(initialRemaining - 1, mp.RemainingSessions);
    }

    [Fact]
    public void StaffAndAdmin_CanBookClassForMember_FollowingPackageRules()
    {
        var now = FixedTodayUtc7();
        var harness = new TestStudioHarness(now);
        harness.LoginAsManager();

        var futureDate = DateOnly.FromDateTime(now.AddDays(4).DateTime);
        var roomId = harness.Store.Rooms.First(r => r.ReformerCapacity >= 4).Id;
        var insId = harness.Store.Instructors.First().Id;
        var sesId = harness.ScheduleService.CreateClasses(new CreateOrUpdateClassRequest
        {
            BranchId = "br-hcm-01",
            RoomId = roomId,
            InstructorId = insId,
            TitleVi = "Lớp NV & Admin đăng ký hộ",
            Format = ClassFormat.OneToFour,
            StartDate = futureDate,
            StartTimeOfDay = new TimeOnly(14, 0),
            Recurrence = RecurrencePattern.Once,
            RepeatWeeks = 1,
            MaxCapacity = 4,
            MinCapacity = 1,
            OpenDaysBefore = 30,
            CloseMinutesBefore = 120
        }).Data![0];

        var pkg14 = harness.Store.PackageDefinitions.First(d => d.Format == ClassFormat.OneToFour);
        var m1 = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "HV Staff Đặt",
            Phone = "0931000111"
        }).Data!;
        var m2 = harness.CrmService.CreateOrUpdateMember(new CreateOrUpdateMemberRequest
        {
            BranchId = "br-hcm-01",
            FullName = "HV Admin Đặt",
            Phone = "0931000222"
        }).Data!;
        harness.CrmService.AssignPackageToMember(new AssignPackageRequest { MemberId = m1, PackageDefinitionId = pkg14.Id, Reason = "Test" });
        harness.CrmService.AssignPackageToMember(new AssignPackageRequest { MemberId = m2, PackageDefinitionId = pkg14.Id, Reason = "Test" });

        harness.LoginAsStaff();
        var staffBook = harness.ScheduleService.BookOrJoinWaitlist(sesId, m1);
        Assert.True(staffBook.Success, staffBook.Message);

        harness.LoginAsManager();
        var adminBook = harness.ScheduleService.BookOrJoinWaitlist(sesId, m2);
        Assert.True(adminBook.Success, adminBook.Message);
    }
}

