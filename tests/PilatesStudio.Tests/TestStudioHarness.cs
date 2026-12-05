using PilatesStudio.Application.Interfaces;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Tests;

internal sealed class TestStudioHarness
{
    public InMemoryStudioStore Store { get; }
    public CurrentUserContext UserContext { get; }
    public CrmAndPackageService CrmService { get; }
    public AccountService AccountService { get; }
    public StudioScheduleService ScheduleService { get; }
    public StudioOperationsService OperationsService { get; }
    public NewsService NewsService { get; }
    public RatingService RatingService { get; }

    public TestStudioHarness(DateTimeOffset? fixedNow = null)
    {
        Store = new InMemoryStudioStore();
        UserContext = new CurrentUserContext();
        if (fixedNow.HasValue)
        {
            UserContext.SetSimulatedNow(fixedNow.Value);
        }

        CrmService = new CrmAndPackageService(Store, UserContext);
        AccountService = new AccountService(Store, UserContext, CrmService);
        ScheduleService = new StudioScheduleService(Store, UserContext);
        OperationsService = new StudioOperationsService(Store, UserContext, CrmService);
        NewsService = new NewsService(Store, UserContext);
        RatingService = new RatingService(Store, UserContext);
    }

    public void LoginAsManager() => UserContext.SwitchRole(UserRole.Manager);
    public void LoginAsStaff() => UserContext.SwitchRole(UserRole.Staff);
    public void LoginAsInstructor(string? instructorId = null)
        => UserContext.SwitchRole(UserRole.Instructor, specificInstructorId: instructorId ?? Store.Instructors.First().Id);
    public void LoginAsMember(string? memberId = null)
        => UserContext.SwitchRole(UserRole.Member, specificMemberId: memberId ?? Store.Members.First().Id);
    public void Logout() => UserContext.Logout();
}

