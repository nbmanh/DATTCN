using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Data;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        var password = configuration["DemoAccounts:Password"];
        if (string.IsNullOrWhiteSpace(password))
            return;

        var db = services.GetRequiredService<AppDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();

        var lecturer = await EnsureUserAsync(userManager, "gv.nguyen", "gv.nguyen@projecthub.local", "Nguyễn Hoàng Nam", "Lecturer", password, staffCode: "GV001");
        await EnsureUserAsync(userManager, "sv.minh", "sv.minh@projecthub.local", "Trần Quốc Minh", "Student", password, studentCode: "SV001");
        await EnsureUserAsync(userManager, "sv.linh", "sv.linh@projecthub.local", "Phạm Ngọc Linh", "Student", password, studentCode: "SV002");
        await EnsureUserAsync(userManager, "sv.an", "sv.an@projecthub.local", "Lê Gia An", "Student", password, studentCode: "SV003");

        var enterprise = await EnsureEnterpriseTestUserAsync(userManager, password);
        if (enterprise is not null && !await db.Companies.AnyAsync(company => company.AccountUserId == enterprise.Id))
        {
            db.Companies.Add(new Company
            {
                Id = Guid.NewGuid(),
                Name = "Đối tác thử nghiệm ProjectHub",
                Industry = "Công nghệ thông tin",
                ContactName = enterprise.FullName,
                ContactEmail = enterprise.Email ?? "dn.demo@projecthub.local",
                AccountUserId = enterprise.Id,
                IsApproved = true,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        if (!await db.Semesters.AnyAsync())
        {
            db.Semesters.Add(new Semester
            {
                Id = Guid.NewGuid(),
                Name = "Học kỳ 1",
                AcademicYear = "2026–2027",
                CourseName = "Đồ án chuyên ngành",
                CohortName = "K64",
                LecturerId = lecturer?.Id,
                RegistrationOpensAt = DateTimeOffset.UtcNow.AddDays(-7),
                RegistrationClosesAt = DateTimeOffset.UtcNow.AddMonths(3),
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        if (!await db.Semesters.AnyAsync(item => item.Kind == SemesterKind.Internship))
        {
            db.Semesters.Add(new Semester
            {
                Id = Guid.NewGuid(),
                Name = "Đợt thực tập thử nghiệm",
                AcademicYear = "2026–2027",
                CourseName = "Thực tập chuyên ngành",
                CohortName = "K64",
                RegistrationOpensAt = DateTimeOffset.UtcNow.AddDays(-7),
                RegistrationClosesAt = DateTimeOffset.UtcNow.AddMonths(3),
                IsActive = true,
                Kind = SemesterKind.Internship
            });
            await db.SaveChangesAsync();
        }

        var semester = await db.Semesters.FirstAsync(item => item.IsActive);
        var semesterChanged = false;
        if (semester.LecturerId is null && lecturer is not null)
        {
            semester.LecturerId = lecturer.Id;
            semesterChanged = true;
        }
        if (semester.CohortName == "Chưa phân lớp")
        {
            semester.CohortName = "K64";
            semesterChanged = true;
        }
        if (semesterChanged)
            await db.SaveChangesAsync();
        if (!await db.Milestones.AnyAsync())
        {
            db.Milestones.AddRange(
                new Milestone
                {
                    Id = Guid.NewGuid(),
                    SemesterId = semester.Id,
                    Title = "Báo cáo tiến độ lần 1",
                    Description = "Nộp đề cương và phân công công việc của nhóm.",
                    DueAt = DateTimeOffset.UtcNow.AddDays(21),
                    SortOrder = 1
                },
                new Milestone
                {
                    Id = Guid.NewGuid(),
                    SemesterId = semester.Id,
                    Title = "Báo cáo giữa kỳ",
                    Description = "Nộp bản prototype và nhật ký công việc.",
                    DueAt = DateTimeOffset.UtcNow.AddDays(56),
                    SortOrder = 2
                });
            await db.SaveChangesAsync();
        }

        if (!await db.Rubrics.AnyAsync())
        {
            db.Rubrics.Add(new Rubric
            {
                Id = Guid.NewGuid(),
                Name = "Rubric đồ án chuyên ngành",
                Version = 1,
                IsPublished = true,
                Criteria =
                [
                    new RubricCriterion { Id = Guid.NewGuid(), Name = "Tính mới và ý nghĩa thực tiễn", WeightPercentage = 25, MaxScore = 10 },
                    new RubricCriterion { Id = Guid.NewGuid(), Name = "Thiết kế và hiện thực kỹ thuật", WeightPercentage = 35, MaxScore = 10 },
                    new RubricCriterion { Id = Guid.NewGuid(), Name = "Báo cáo và trình bày", WeightPercentage = 20, MaxScore = 10 },
                    new RubricCriterion { Id = Guid.NewGuid(), Name = "Làm việc nhóm", WeightPercentage = 20, MaxScore = 10 }
                ]
            });
            await db.SaveChangesAsync();
        }

        if (lecturer is not null && !await db.Topics.AnyAsync())
        {
            db.Topics.AddRange(
                new Topic
                {
                    Id = Guid.NewGuid(),
                    Title = "Hệ thống quản lý đồ án chuyên ngành",
                    Description = "Xây dựng cổng đăng ký đề tài, lập nhóm, nộp báo cáo và chấm điểm theo rubric.",
                    LecturerId = lecturer.Id,
                    SemesterId = semester.Id,
                    MaxTeams = 4,
                    CurrentTeams = 0,
                    MaxMembersPerTeam = 3,
                    Status = TopicStatus.Open
                },
                new Topic
                {
                    Id = Guid.NewGuid(),
                    Title = "Trợ lý học tập dùng mô hình ngôn ngữ",
                    Description = "Ứng dụng mô hình ngôn ngữ để gợi ý tài liệu và lịch ôn tập cho sinh viên.",
                    LecturerId = lecturer.Id,
                    SemesterId = semester.Id,
                    MaxTeams = 3,
                    CurrentTeams = 0,
                    MaxMembersPerTeam = 3,
                    Status = TopicStatus.Open
                });
            await db.SaveChangesAsync();
        }
    }

    private static async Task<AppUser?> EnsureUserAsync(
        UserManager<AppUser> userManager,
        string userName,
        string email,
        string fullName,
        string role,
        string password,
        string? studentCode = null,
        string? staffCode = null)
    {
        var existing = await userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            return existing;
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = email,
            FullName = fullName,
            StudentCode = studentCode,
            StaffCode = staffCode,
            EmailConfirmed = true,
            IsActive = true
        };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            return null;
        await userManager.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task<AppUser?> EnsureEnterpriseTestUserAsync(UserManager<AppUser> userManager, string password)
    {
        const string userName = "dn.demo";
        const string email = "dn.demo@projecthub.local";
        var user = await userManager.FindByNameAsync(userName);
        if (user is null)
        {
            user = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = userName,
                Email = email,
                FullName = "Doanh nghiệp thử nghiệm",
                EmailConfirmed = true,
                IsActive = true
            };
            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
                throw new InvalidOperationException("Không thể tạo tài khoản doanh nghiệp thử nghiệm: " +
                    string.Join("; ", createResult.Errors.Select(error => error.Description)));
        }
        if (!await userManager.IsInRoleAsync(user, "EnterpriseMentor"))
        {
            var roleResult = await userManager.AddToRoleAsync(user, "EnterpriseMentor");
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("Không thể gán vai trò doanh nghiệp cho tài khoản thử nghiệm.");
        }

        return user;
    }
}
