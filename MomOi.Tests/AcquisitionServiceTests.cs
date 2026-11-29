using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MomOi.API.Constants;
using MomOi.API.Data;
using MomOi.API.DTOs.Acquisition;
using MomOi.API.Models.Identity;
using MomOi.API.Repositories;
using MomOi.API.Services.Acquisition;

namespace MomOi.Tests;

public class AcquisitionServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("CamNang", "camnang")]
    [InlineData("  facebook ", "facebook")]
    [InlineData("dau hieu tram cam", "dau-hieu-tram-cam")]
    [InlineData("cta_giua", "cta_giua")]
    [InlineData("<script>", "script")]
    [InlineData("   ", null)]
    [InlineData("!!!", null)]
    public void CleanNormalisesUtmValues(string input, string? expected)
    {
        Assert.Equal(expected, AcquisitionService.Clean(input));
    }

    [Fact]
    public void BuildForRegistrationSkipsWhenThereIsNoSource()
    {
        Assert.Null(AcquisitionService.BuildForRegistration("u1", null, Now));
        Assert.Null(AcquisitionService.BuildForRegistration("u1", new RegisterAcquisitionDto { Medium = "article" }, Now));
    }

    [Fact]
    public void BuildForRegistrationDropsFirstSeenOutsideNinetyDays()
    {
        var future = AcquisitionService.BuildForRegistration("u1",
            new RegisterAcquisitionDto { Source = "camnang", FirstSeenAt = Now.AddDays(1) }, Now);
        var old = AcquisitionService.BuildForRegistration("u1",
            new RegisterAcquisitionDto { Source = "camnang", FirstSeenAt = Now.AddDays(-120) }, Now);
        var recent = AcquisitionService.BuildForRegistration("u1",
            new RegisterAcquisitionDto { Source = "camnang", FirstSeenAt = Now.AddDays(-3) }, Now);

        Assert.Null(future!.FirstSeenAt);
        Assert.Null(old!.FirstSeenAt);
        Assert.Equal(Now.AddDays(-3), recent!.FirstSeenAt);
    }

    [Fact]
    public async Task ReportCountsOnlyMomsAndPaidPlansFromRealRecords()
    {
        var (service, db) = CreateService();
        AddMom(db, "m1", Now.AddDays(-2), "camnang", "article", "an-dam");
        AddMom(db, "m2", Now.AddDays(-2), "camnang", "article", "an-dam");
        AddMom(db, "m3", Now.AddDays(-1), "facebook", "group", "thang12");
        AddMom(db, "m4", Now.AddDays(-1), null, null, null);
        AddUser(db, "admin", Now.AddDays(-1), AppRoles.Admin);
        db.UserAcquisitions.Add(new UserAcquisition { UserId = "admin", Source = "camnang" });

        Pay(db, "m1", 99_000m, "MOM_HIEN_DAI_1M", PaymentStatus.Completed);
        Pay(db, "m2", 5_000m, DoctorCallbackPricing.FeePlanCode, PaymentStatus.Completed); // phí gọi lại: không tính
        Pay(db, "m3", 199_000m, "SUPER_VIP_1M", PaymentStatus.Pending);                     // chưa thanh toán
        db.SaveChanges();

        var report = (await service.GetReportAsync(null, null)).Data!;

        Assert.Equal(4, report.Totals.Signups);
        Assert.Equal(3, report.Totals.Attributed);
        Assert.Equal(1, report.Totals.PaidUsers);
        Assert.Equal(99_000m, report.Totals.Revenue);

        var camnang = Assert.Single(report.BySource, r => r.Source == "camnang");
        Assert.Equal(2, camnang.Signups);
        Assert.Equal(1, camnang.PaidUsers);
        Assert.Single(report.BySource, r => r.Source == null && r.Signups == 1);

        var article = Assert.Single(report.ByCampaign, r => r.Campaign == "an-dam");
        Assert.Equal(2, article.Signups);
    }

    [Fact]
    public async Task ReportFiltersByRegistrationDateWithExclusiveEnd()
    {
        var (service, db) = CreateService();
        AddMom(db, "old", new DateTime(2026, 10, 31, 23, 0, 0, DateTimeKind.Utc), "camnang", null, null);
        AddMom(db, "in", new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc), "camnang", null, null);
        AddMom(db, "edge", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), "camnang", null, null);
        db.SaveChanges();

        var report = (await service.GetReportAsync(
            new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc))).Data!;

        Assert.Equal(1, report.Totals.Signups);
    }

    [Fact]
    public async Task UsersFilterSupportsUnknownSource()
    {
        var (service, db) = CreateService();
        AddMom(db, "m1", Now, "camnang", "article", "an-dam");
        AddMom(db, "m2", Now, null, null, null);
        db.SaveChanges();

        var unknown = (await service.GetUsersAsync(null, null, AcquisitionService.UnknownSourceFilter, null)).Data!;
        var byCampaign = (await service.GetUsersAsync(null, null, "camnang", "an-dam")).Data!;

        Assert.Equal("m2", Assert.Single(unknown).UserId);
        Assert.Equal("m1", Assert.Single(byCampaign).UserId);
    }

    [Fact]
    public async Task UpdateChangesSourceAndRecordsHistory()
    {
        var (service, db) = CreateService();
        AddMom(db, "m1", Now, null, null, null);
        AddUser(db, "admin", Now, AppRoles.Admin, "Quản trị viên");
        db.SaveChanges();

        var response = await service.UpdateAsync("admin", "m1", new UpdateAcquisitionDto
        {
            Source = "Facebook",
            Medium = "group",
            Campaign = "thang12",
            Reason = "Mẹ cho biết bấm link trong group Facebook"
        });

        Assert.True(response.Success);
        var stored = Assert.Single(db.UserAcquisitions);
        Assert.Equal("facebook", stored.Source);
        Assert.True(stored.EditedByAdmin);

        var history = (await service.GetHistoryAsync("m1")).Data!;
        var change = Assert.Single(history);
        Assert.Null(change.OldSource);
        Assert.Equal("facebook", change.NewSource);
        Assert.Equal("Quản trị viên", change.ChangedBy);
    }

    [Fact]
    public async Task UpdateKeepsOldValuesInHistory()
    {
        var (service, db) = CreateService();
        AddMom(db, "m1", Now, "camnang", "article", "an-dam");
        db.SaveChanges();

        await service.UpdateAsync("admin", "m1", new UpdateAcquisitionDto { Source = "zalo", Reason = "Ghi nhận sai kênh" });

        var change = Assert.Single(db.UserAcquisitionChanges);
        Assert.Equal("camnang", change.OldSource);
        Assert.Equal("an-dam", change.OldCampaign);
        Assert.Equal("zalo", change.NewSource);
        Assert.Single(db.UserAcquisitions);
    }

    [Fact]
    public async Task UpdateRejectsMissingReasonAndUnknownUser()
    {
        var (service, db) = CreateService();
        AddMom(db, "m1", Now, null, null, null);
        db.SaveChanges();

        var noReason = await service.UpdateAsync("admin", "m1", new UpdateAcquisitionDto { Source = "zalo", Reason = "  " });
        var noUser = await service.UpdateAsync("admin", "ghost", new UpdateAcquisitionDto { Source = "zalo", Reason = "Lý do hợp lệ" });
        var badSource = await service.UpdateAsync("admin", "m1", new UpdateAcquisitionDto { Source = "!!!", Reason = "Lý do hợp lệ" });

        Assert.Equal("REASON_REQUIRED", noReason.ErrorCode);
        Assert.Equal("USER_NOT_FOUND", noUser.ErrorCode);
        Assert.Equal("INVALID_SOURCE", badSource.ErrorCode);
        Assert.Empty(db.UserAcquisitions);
        Assert.Empty(db.UserAcquisitionChanges);
    }

    // ─── helpers ────────────────────────────────────────────────────────────

    private static (AcquisitionService Service, AppDbContext Db) CreateService()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Roles.Add(new IdentityRole { Id = "role-mom", Name = AppRoles.Mom });
        db.Roles.Add(new IdentityRole { Id = "role-admin", Name = AppRoles.Admin });
        db.SaveChanges();
        return (new AcquisitionService(new UnitOfWork(db)), db);
    }

    private static void AddUser(AppDbContext db, string id, DateTime createdAt, string role, string? name = null)
    {
        db.Users.Add(new AppUser { Id = id, FullName = name ?? id, Email = $"{id}@test.vn", CreatedAt = createdAt });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role == AppRoles.Mom ? "role-mom" : "role-admin" });
    }

    private static void AddMom(AppDbContext db, string id, DateTime createdAt, string? source, string? medium, string? campaign)
    {
        AddUser(db, id, createdAt, AppRoles.Mom);
        if (source != null)
        {
            db.UserAcquisitions.Add(new UserAcquisition { UserId = id, Source = source, Medium = medium, Campaign = campaign });
        }
    }

    private static void Pay(AppDbContext db, string userId, decimal amount, string planCode, PaymentStatus status)
    {
        db.PaymentTransactions.Add(new PaymentTransaction
        {
            UserId = userId,
            Amount = amount,
            PlanCode = planCode,
            Status = status,
            OrderCode = Guid.NewGuid().ToString("N")
        });
    }
}
