using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Data;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        var password = configuration["DemoAccounts:Password"] ?? "Demo@123456789";
        var db = services.GetRequiredService<AppDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();

        // =========================================================================
        // 1. DANH MỤC CÂY ĐÀO TẠO (KHOA -> NGÀNH -> KHÓA -> LỚP & HỌC PHẦN)
        // =========================================================================
        var facultyEntry = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Department && item.Name == "Khoa Công nghệ Thông tin");
        if (facultyEntry is null)
        {
            facultyEntry = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Department,
                Name = "Khoa Công nghệ Thông tin",
                Code = "CNTT",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(facultyEntry);
            await db.SaveChangesAsync();
        }

        // Ngành Kỹ thuật phần mềm
        var majorKtpm = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Major && item.ParentId == facultyEntry.Id && item.Code == "KTPM");
        if (majorKtpm is null)
        {
            majorKtpm = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Major,
                ParentId = facultyEntry.Id,
                Name = "Kỹ thuật phần mềm",
                Code = "KTPM",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(majorKtpm);
            await db.SaveChangesAsync();
        }

        // Ngành Khoa học máy tính
        var majorKhmt = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Major && item.ParentId == facultyEntry.Id && item.Code == "KHMT");
        if (majorKhmt is null)
        {
            majorKhmt = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Major,
                ParentId = facultyEntry.Id,
                Name = "Khoa học máy tính",
                Code = "KHMT",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(majorKhmt);
            await db.SaveChangesAsync();
        }

        // Khóa K62 KTPM
        var cohortK62 = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Cohort && item.ParentId == majorKtpm.Id && item.Name == "K62");
        if (cohortK62 is null)
        {
            cohortK62 = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Cohort,
                ParentId = majorKtpm.Id,
                Name = "K62",
                Code = "K62-KTPM",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(cohortK62);
            await db.SaveChangesAsync();
        }

        // Lớp 62K1-KTPM & 62K2-KTPM
        var class62K1 = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.ParentId == cohortK62.Id && item.Name == "62K1-KTPM");
        if (class62K1 is null)
        {
            class62K1 = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.AdministrativeClass,
                ParentId = cohortK62.Id,
                Name = "62K1-KTPM",
                Code = "62K1",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(class62K1);
            await db.SaveChangesAsync();
        }

        var class62K2 = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.ParentId == cohortK62.Id && item.Name == "62K2-KTPM");
        if (class62K2 is null)
        {
            class62K2 = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.AdministrativeClass,
                ParentId = cohortK62.Id,
                Name = "62K2-KTPM",
                Code = "62K2",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(class62K2);
            await db.SaveChangesAsync();
        }

        // Khóa K64 KTPM (Năm 3)
        var cohortK64 = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Cohort && item.ParentId == majorKtpm.Id && item.Name == "K64");
        if (cohortK64 is null)
        {
            cohortK64 = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Cohort,
                ParentId = majorKtpm.Id,
                Name = "K64",
                Code = "K64-KTPM",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(cohortK64);
            await db.SaveChangesAsync();
        }

        // Học phần phân tầng theo tiến độ đào tạo
        var courseDoAnHocPhan = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Đồ án cơ sở ngành");
        if (courseDoAnHocPhan is not null)
        {
            var alreadyRenamed = await db.AcademicCatalogEntries.AnyAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Đồ án học phần");
            if (alreadyRenamed) courseDoAnHocPhan.IsActive = false;
            else courseDoAnHocPhan.Name = "Đồ án học phần";
        }
        else if (!await db.AcademicCatalogEntries.AnyAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Đồ án học phần"))
        {
            courseDoAnHocPhan = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Course,
                Name = "Đồ án học phần",
                Code = "IT3020",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(courseDoAnHocPhan);
        }
        var legacyCourseSemesters = await db.Semesters
            .Where(item => item.CourseName == "Đồ án cơ sở ngành")
            .ToListAsync();
        foreach (var legacySemester in legacyCourseSemesters)
            legacySemester.CourseName = "Đồ án học phần";

        var courseDoAn = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Đồ án chuyên ngành");
        if (courseDoAn is null)
        {
            courseDoAn = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Course,
                Name = "Đồ án chuyên ngành",
                Code = "IT4010",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(courseDoAn);
        }

        var courseThucTapCoSo = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Thực tập cơ sở");
        if (courseThucTapCoSo is null)
        {
            courseThucTapCoSo = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Course,
                Name = "Thực tập cơ sở",
                Code = "IT3030",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(courseThucTapCoSo);
        }

        var courseThucTap = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Thực tập chuyên ngành");
        if (courseThucTap is null)
        {
            courseThucTap = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Course,
                Name = "Thực tập chuyên ngành",
                Code = "IT4020",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(courseThucTap);
        }

        var courseKhoaLuan = await db.AcademicCatalogEntries
            .FirstOrDefaultAsync(item => item.Kind == AcademicCatalogKind.Course && item.Name == "Khóa luận tốt nghiệp");
        if (courseKhoaLuan is null)
        {
            courseKhoaLuan = new AcademicCatalogEntry
            {
                Id = Guid.NewGuid(),
                Kind = AcademicCatalogKind.Course,
                Name = "Khóa luận tốt nghiệp",
                Code = "IT5010",
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.AcademicCatalogEntries.Add(courseKhoaLuan);
        }
        await db.SaveChangesAsync();

        // =========================================================================
        // 2. PHÂN KỲ HỌC TẬP (ACADEMIC PERIODS)
        // =========================================================================
        var currentYear = DateTimeOffset.UtcNow.Year;
        var defaultAcademicYear = DateTimeOffset.UtcNow.Month >= 8 ? $"{currentYear}–{currentYear + 1}" : $"{currentYear - 1}–{currentYear}";
        var period = await db.AcademicPeriods
            .FirstOrDefaultAsync(item => item.AcademicYear == defaultAcademicYear && item.Name == "Học kỳ 1");
        if (period is null)
        {
            period = new AcademicPeriod
            {
                Id = Guid.NewGuid(),
                AcademicYear = defaultAcademicYear,
                Name = "Học kỳ 1",
                IsActive = true
            };
            db.AcademicPeriods.Add(period);
            await db.SaveChangesAsync();
        }

        // =========================================================================
        // 3. TÀI KHOẢN NGƯỜI DÙNG & VAI TRÒ
        // =========================================================================
        var dean = await EnsureUserAsync(userManager, db, "truongkhoa.cntt", "truongkhoa.cntt@projecthub.local", "PGS.TS. Trần Đình Quế",
            "DepartmentHead", password, department: "Khoa Công nghệ Thông tin", staffCode: "TK001", supervisorCapacity: 20);

        var lecturer = await EnsureUserAsync(userManager, db, "gv.nguyen", "gv.nguyen@projecthub.local", "ThS. Nguyễn Hoàng Nam",
            "Lecturer", password, department: "Khoa Công nghệ Thông tin", staffCode: "GV001", supervisorCapacity: 15);

        var lecturer2 = await EnsureUserAsync(userManager, db, "gv.tran", "gv.tran@projecthub.local", "TS. Lê Quang Dũng",
            "Lecturer", password, department: "Khoa Công nghệ Thông tin", staffCode: "GV002", supervisorCapacity: 15);

        var student1 = await EnsureUserAsync(userManager, db, "sv.minh", "sv.minh@projecthub.local", "Trần Quốc Minh",
            "Student", password, department: "Khoa Công nghệ Thông tin", studentCode: "22010001", major: "Kỹ thuật phần mềm",
            classId: class62K1.Id, gpa: 3.52m, credits: 125);

        var student2 = await EnsureUserAsync(userManager, db, "sv.linh", "sv.linh@projecthub.local", "Phạm Ngọc Linh",
            "Student", password, department: "Khoa Công nghệ Thông tin", studentCode: "22010002", major: "Kỹ thuật phần mềm",
            classId: class62K1.Id, gpa: 3.25m, credits: 118);

        var student3 = await EnsureUserAsync(userManager, db, "sv.an", "sv.an@projecthub.local", "Lê Gia An",
            "Student", password, department: "Khoa Công nghệ Thông tin", studentCode: "22010003", major: "Kỹ thuật phần mềm",
            classId: class62K2.Id, gpa: 3.10m, credits: 115);

        var student4 = await EnsureUserAsync(userManager, db, "sv.ha", "sv.ha@projecthub.local", "Nguyễn Thu Hà",
            "Student", password, department: "Khoa Công nghệ Thông tin", studentCode: "22010004", major: "Kỹ thuật phần mềm",
            classId: class62K1.Id, gpa: 3.35m, credits: 112);

        var enterprise = await EnsureEnterpriseTestUserAsync(userManager, password);

        // Doanh nghiệp đối tác
        var company = await db.Companies.FirstOrDefaultAsync(c => c.AccountUserId == enterprise.Id);
        if (company is null)
        {
            company = new Company
            {
                Id = Guid.NewGuid(),
                Name = "Công ty Cổ phần Phần mềm FPT (FPT Software)",
                Industry = "Công nghệ thông tin & Phát triển phần mềm",
                Address = "Khu Công nghệ cao, Hà Nội & Chi nhánh Vinh",
                ContactName = enterprise.FullName,
                ContactEmail = enterprise.Email ?? "dn.demo@projecthub.local",
                ContactPhone = "02473007575",
                AgreementReference = "MOU-FPT-VINHUNI-2025",
                AccountUserId = enterprise.Id,
                IsApproved = true,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Companies.Add(company);
            await db.SaveChangesAsync();
        }

        // =========================================================================
        // 4. ĐỢT MỞ HỌC PHẦN (SEMESTER / REGISTRATION BATCH)
        // =========================================================================
        var capstoneSemester = await db.Semesters
            .FirstOrDefaultAsync(item => item.AcademicPeriodId == period.Id && item.Kind == SemesterKind.Capstone && item.Major == "Kỹ thuật phần mềm");
        if (capstoneSemester is null)
        {
            capstoneSemester = new Semester
            {
                Id = Guid.NewGuid(),
                Name = "Học kỳ 1",
                AcademicYear = defaultAcademicYear,
                AcademicPeriodId = period.Id,
                AcademicCourseId = courseDoAn.Id,
                AcademicCohortId = cohortK62.Id,
                CourseName = "Đồ án chuyên ngành",
                CohortName = "K62",
                Department = "Khoa Công nghệ Thông tin",
                Major = "Kỹ thuật phần mềm",
                LecturerId = lecturer?.Id,
                RegistrationOpensAt = DateTimeOffset.UtcNow.AddDays(-14),
                RegistrationClosesAt = DateTimeOffset.UtcNow.AddMonths(3),
                IsActive = true,
                Kind = SemesterKind.Capstone,
                MinimumGpa = 2.0m,
                MinimumCredits = 100,
                PassingScore = 5.0m,
                AdvisorGradeWeight = 40m,
                ReviewerGradeWeight = 30m,
                DefenseGradeWeight = 30m
            };
            db.Semesters.Add(capstoneSemester);
            await db.SaveChangesAsync();
        }

        var internshipSemester = await db.Semesters
            .FirstOrDefaultAsync(item => item.AcademicPeriodId == period.Id && item.Kind == SemesterKind.Internship && item.Major == "Kỹ thuật phần mềm");
        if (internshipSemester is null)
        {
            internshipSemester = new Semester
            {
                Id = Guid.NewGuid(),
                Name = "Đợt thực tập doanh nghiệp",
                AcademicYear = defaultAcademicYear,
                AcademicPeriodId = period.Id,
                AcademicCourseId = courseThucTap.Id,
                AcademicCohortId = cohortK62.Id,
                CourseName = "Thực tập chuyên ngành",
                CohortName = "K62",
                Department = "Khoa Công nghệ Thông tin",
                Major = "Kỹ thuật phần mềm",
                RegistrationOpensAt = DateTimeOffset.UtcNow.AddDays(-14),
                RegistrationClosesAt = DateTimeOffset.UtcNow.AddMonths(3),
                IsActive = true,
                Kind = SemesterKind.Internship,
                MinimumGpa = 2.0m,
                MinimumCredits = 100,
                PassingScore = 5.0m,
                InternshipCompanyGradeWeight = 50m,
                InternshipFacultyGradeWeight = 50m
            };
            db.Semesters.Add(internshipSemester);
            await db.SaveChangesAsync();
        }

        // Lớp học phần cho đợt đồ án: IT4010-01 -> gv.nguyen, IT4010-02 -> gv.tran
        var courseClass1 = await db.CourseClasses
            .FirstOrDefaultAsync(cc => cc.SemesterId == capstoneSemester.Id && cc.Name == "IT4010-01");
        if (courseClass1 is null)
        {
            courseClass1 = new CourseClass
            {
                Id = Guid.NewGuid(),
                SemesterId = capstoneSemester.Id,
                Name = "IT4010-01",
                Code = "IT4010-01",
                LecturerId = lecturer?.Id,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.CourseClasses.Add(courseClass1);
        }
        var courseClass2 = await db.CourseClasses
            .FirstOrDefaultAsync(cc => cc.SemesterId == capstoneSemester.Id && cc.Name == "IT4010-02");
        if (courseClass2 is null)
        {
            courseClass2 = new CourseClass
            {
                Id = Guid.NewGuid(),
                SemesterId = capstoneSemester.Id,
                Name = "IT4010-02",
                Code = "IT4010-02",
                LecturerId = lecturer2?.Id,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.CourseClasses.Add(courseClass2);
        }
        await db.SaveChangesAsync();

        // Ghi danh sinh viên đủ điều kiện vào đợt (SemesterStudentRecords), nhận lớp học phần & GVHD tương ứng
        var studentCourseClasses = new (Guid StudentId, Guid CourseClassId, Guid? AdvisorId)[]
        {
            (student1.Id, courseClass1.Id, lecturer?.Id),
            (student2.Id, courseClass1.Id, lecturer?.Id),
            (student3.Id, courseClass2.Id, lecturer2?.Id),
            (student4.Id, courseClass1.Id, lecturer?.Id)
        };
        foreach (var (sId, ccId, advisorId) in studentCourseClasses)
        {
            var existingCap = await db.SemesterStudentRecords.FirstOrDefaultAsync(r => r.SemesterId == capstoneSemester.Id && r.StudentId == sId);
            if (existingCap is null)
            {
                db.SemesterStudentRecords.Add(new SemesterStudentRecord
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    StudentId = sId,
                    CourseClassId = ccId,
                    LecturerId = advisorId,
                    Score = null,
                    Note = "Đủ điều kiện làm đồ án chuyên ngành."
                });
            }
            else if (!existingCap.CourseClassId.HasValue)
            {
                existingCap.CourseClassId = ccId;
                existingCap.LecturerId = advisorId;
            }
            if (!await db.SemesterStudentRecords.AnyAsync(r => r.SemesterId == internshipSemester.Id && r.StudentId == sId))
            {
                db.SemesterStudentRecords.Add(new SemesterStudentRecord
                {
                    Id = Guid.NewGuid(),
                    SemesterId = internshipSemester.Id,
                    StudentId = sId,
                    Score = null,
                    Note = "Đủ điều kiện thực tập doanh nghiệp."
                });
            }
        }
        await db.SaveChangesAsync();

        // =========================================================================
        // 5. CÁC MỐC TIẾN ĐỘ (PROJECT MILESTONES)
        // =========================================================================
        if (!await db.Milestones.AnyAsync(m => m.SemesterId == capstoneSemester.Id))
        {
            db.Milestones.AddRange(
                new Milestone
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    Title = "Báo cáo đề cương và kế hoạch nhóm",
                    Description = "Nộp bản đề cương chi tiết, kiến trúc hệ thống và phân công vai trò thành viên.",
                    DueAt = DateTimeOffset.UtcNow.AddDays(14),
                    SortOrder = 1
                },
                new Milestone
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    Title = "Báo cáo tiến độ giai đoạn 1 (50% khối lượng)",
                    Description = "Báo cáo thiết kế cơ sở dữ liệu, API và bản demo giao diện chức năng cơ bản.",
                    DueAt = DateTimeOffset.UtcNow.AddDays(35),
                    SortOrder = 2
                },
                new Milestone
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    Title = "Nộp báo cáo toàn văn và mã nguồn nghiệm thu",
                    Description = "Nộp tài liệu báo cáo đầy đủ, đường dẫn repository mã nguồn và video demo sản phẩm hoàn thiện.",
                    DueAt = DateTimeOffset.UtcNow.AddDays(60),
                    SortOrder = 3
                });
            await db.SaveChangesAsync();
        }

        // =========================================================================
        // 6. ĐỀ TÀI ĐỒ ÁN (TOPICS)
        // =========================================================================
        if (!await db.Topics.AnyAsync(t => t.SemesterId == capstoneSemester.Id))
        {
            db.Topics.AddRange(
                new Topic
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    LecturerId = lecturer!.Id,
                    Title = "Xây dựng cổng thông tin quản lý đồ án và thực tập sinh viên dựa trên .NET 9 và Tabler UI",
                    Description = "Phân tích, thiết kế và phát triển hệ thống web quản lý vòng đời thực tập và đồ án sinh viên theo chuẩn quy trình đào tạo tín chỉ.",
                    Objectives = "Tự động hóa luồng đăng ký đề tài, nộp báo cáo định kỳ và đánh giá điểm số minh bạch theo Rubric.",
                    KnowledgeRequirements = "C# .NET 9, Entity Framework Core, SQL Server, HTML5/CSS3/JavaScript.",
                    Technologies = ".NET 9 MVC, EF Core, SQL Server, Tabler Dashboard, Chart.js",
                    Field = "Phát triển Web & Cloud",
                    MaxTeams = 2,
                    CurrentTeams = 0,
                    MaxMembersPerTeam = 3,
                    Status = TopicStatus.Open
                },
                new Topic
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    LecturerId = lecturer.Id,
                    Title = "Ứng dụng thuật toán Matching hai phía (Gale-Shapley & Hungarian) trong phân bổ đề tài tốt nghiệp",
                    Description = "Nghiên cứu cơ chế ghép cặp ổn định (Stable Marriage Problem) có xét đến thứ tự ưu tiên hai phía giữa sinh viên và giảng viên.",
                    Objectives = "Xây dựng engine tối ưu hóa tổng độ hài lòng và triệt tiêu các cặp bất ổn (blocking pairs).",
                    KnowledgeRequirements = "Cấu trúc dữ liệu và giải thuật, Tối ưu hóa tổ hợp, Lập trình C#.",
                    Technologies = "C# .NET 9, Thuật toán Gale-Shapley, Hungarian Algorithm, LINQ.",
                    Field = "Trí tuệ nhân tạo & Giải thuật",
                    MaxTeams = 2,
                    CurrentTeams = 0,
                    MaxMembersPerTeam = 2,
                    Status = TopicStatus.Open
                },
                new Topic
                {
                    Id = Guid.NewGuid(),
                    SemesterId = capstoneSemester.Id,
                    LecturerId = lecturer2!.Id,
                    Title = "Xây dựng giải pháp Single Sign-On (SSO) và kiểm soát truy cập dựa trên vai trò (RBAC) cho trường đại học",
                    Description = "Tích hợp xác thực phân tán, cấp quyền theo phạm vi dữ liệu (Data Scope) và bảo vệ an toàn danh tính người dùng.",
                    Objectives = "Bảo mật hệ thống thông tin, hỗ trợ đăng nhập một lần qua email trường (@vinhuni.edu.vn) và Google OAuth2.",
                    KnowledgeRequirements = "Identity Server, OAuth2 / OpenID Connect, An toàn thông tin.",
                    Technologies = "ASP.NET Core Identity, JWT, OAuth 2.0, SQL Server Security.",
                    Field = "An toàn thông tin & Mạng",
                    MaxTeams = 2,
                    CurrentTeams = 0,
                    MaxMembersPerTeam = 3,
                    Status = TopicStatus.Open
                });
            await db.SaveChangesAsync();
        }

        // =========================================================================
        // 7. VỊ TRÍ TUYỂN DỤNG THỰC TẬP (INTERNSHIP OPPORTUNITIES)
        // =========================================================================
        if (!await db.InternshipOpportunities.AnyAsync(o => o.SemesterId == internshipSemester.Id))
        {
            db.InternshipOpportunities.AddRange(
                new InternshipOpportunity
                {
                    Id = Guid.NewGuid(),
                    CompanyId = company.Id,
                    SemesterId = internshipSemester.Id,
                    Title = "Thực tập sinh Lập trình .NET / C# Backend",
                    Description = "Tham gia phát triển các dự án phần mềm doanh nghiệp trên nền tảng .NET Core và Microservices.",
                    Requirements = "Nắm vững OOP, C#, SQL Server, có kiến thức cơ bản về RESTful API và Git.",
                    Location = "TP. Vinh, Nghệ An (hoặc Remote)",
                    Benefits = "Hỗ trợ phụ cấp 4.000.000 VNĐ/tháng, cơ hội được nhận làm nhân viên chính thức sau kỳ thực tập.",
                    Capacity = 5,
                    StartsAt = DateTimeOffset.UtcNow.AddDays(7),
                    EndsAt = DateTimeOffset.UtcNow.AddMonths(3),
                    IsApproved = true,
                    IsOpen = true
                },
                new InternshipOpportunity
                {
                    Id = Guid.NewGuid(),
                    CompanyId = company.Id,
                    SemesterId = internshipSemester.Id,
                    Title = "Thực tập sinh Frontend ReactJS / TypeScript",
                    Description = "Xây dựng giao diện ứng dụng web hiện đại, thân thiện với người dùng và tối ưu trải nghiệm UI/UX.",
                    Requirements = "Thành thạo HTML5, CSS3, JavaScript/TypeScript, hiểu biết về React Hook và Redux/Zustand.",
                    Location = "Hà Nội / Chi nhánh Vinh",
                    Benefits = "Hỗ trợ 3.500.000 VNĐ/tháng, mentor hướng dẫn 1-1 nhiệt tình.",
                    Capacity = 3,
                    StartsAt = DateTimeOffset.UtcNow.AddDays(7),
                    EndsAt = DateTimeOffset.UtcNow.AddMonths(3),
                    IsApproved = true,
                    IsOpen = true
                });
            await db.SaveChangesAsync();
        }

        // =========================================================================
        // 8. KHUNG ĐÁNH GIÁ RUBRIC CHUẨN
        // =========================================================================
        if (!await db.Rubrics.AnyAsync())
        {
            var rubricAdvisor = new Rubric
            {
                Id = Guid.NewGuid(),
                Name = "Rubric Đánh giá Đồ án chuyên ngành (Giảng viên hướng dẫn)",
                Version = 1,
                Purpose = RubricPurpose.Capstone,
                IsPublished = true
            };
            db.Rubrics.Add(rubricAdvisor);
            await db.SaveChangesAsync();

            db.RubricCriteria.AddRange(
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricAdvisor.Id,
                    Name = "Thái độ làm việc & Tinh thần kỷ luật",
                    Description = "Đúng giờ trong các buổi họp, chủ động báo cáo tiến độ và tiếp thu ý kiến hướng dẫn.",
                    LevelDescriptions = "Xuất sắc (9-10): Luôn đúng hẹn, chủ động cao | Tốt (7-8): Đạt yêu cầu | Trung bình (5-6): Cần nhắc nhở | Kém (<5): Vắng họp",
                    WeightPercentage = 25m,
                    MaxScore = 10m
                },
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricAdvisor.Id,
                    Name = "Khối lượng và tiến độ hoàn thành",
                    Description = "Mức độ hoàn thành các chức năng theo đề cương được phê duyệt ban đầu.",
                    LevelDescriptions = "Xuất sắc (9-10): Hoàn thành 100% đúng hạn | Tốt (7-8): Đạt 80% | Trung bình (5-6): Đạt 60% | Kém (<5): Dưới 50%",
                    WeightPercentage = 35m,
                    MaxScore = 10m
                },
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricAdvisor.Id,
                    Name = "Chất lượng sản phẩm phần mềm",
                    Description = "Kiến trúc mã nguồn, tính ổn định, độ an toàn và trải nghiệm người dùng.",
                    LevelDescriptions = "Xuất sắc (9-10): Mã nguồn chuẩn, không lỗi, UI mượt mà | Tốt (7-8): Ổn định | Trung bình: Còn lỗi vặt | Kém: Lỗi nghiêm trọng",
                    WeightPercentage = 40m,
                    MaxScore = 10m
                });

            var rubricCompany = new Rubric
            {
                Id = Guid.NewGuid(),
                Name = "Rubric Đánh giá Thực tập Doanh nghiệp (Người hướng dẫn DN)",
                Version = 1,
                Purpose = RubricPurpose.InternshipCompany,
                IsPublished = true
            };
            db.Rubrics.Add(rubricCompany);
            await db.SaveChangesAsync();

            db.RubricCriteria.AddRange(
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricCompany.Id,
                    Name = "Ý thức kỷ luật & Chuyên cần",
                    Description = "Chấp hành nội quy công ty, giờ giấc làm việc và bảo mật thông tin dự án.",
                    WeightPercentage = 30m,
                    MaxScore = 10m
                },
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricCompany.Id,
                    Name = "Năng lực chuyên môn & Khả năng học hỏi",
                    Description = "Tốc độ nắm bắt công nghệ mới, hoàn thành nhiệm vụ được giao và giải quyết vấn đề.",
                    WeightPercentage = 40m,
                    MaxScore = 10m
                },
                new RubricCriterion
                {
                    Id = Guid.NewGuid(),
                    RubricId = rubricCompany.Id,
                    Name = "Kỹ năng giao tiếp & Làm việc nhóm",
                    Description = "Hợp tác tốt với đồng nghiệp, chủ động trao đổi và tích cực tham gia hoạt động nhóm.",
                    WeightPercentage = 30m,
                    MaxScore = 10m
                });

            await db.SaveChangesAsync();
        }

        await EnsureContentSeedAsync(db);
    }

    private static async Task<AppUser> EnsureUserAsync(
        UserManager<AppUser> userManager,
        AppDbContext db,
        string userName,
        string email,
        string fullName,
        string role,
        string password,
        string department = "",
        string? studentCode = null,
        string? staffCode = null,
        string? major = null,
        Guid? classId = null,
        decimal? gpa = null,
        int? credits = null,
        int? supervisorCapacity = null)
    {
        var existing = await userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            var profileAdded = false;
            if (existing.StudentProfile is null && studentCode is not null)
            {
                db.StudentProfiles.Add(CreateStudentProfile(existing.Id, studentCode, major, classId, gpa, credits));
                profileAdded = true;
            }
            if (existing.LecturerProfile is null && staffCode is not null)
            {
                db.LecturerProfiles.Add(CreateLecturerProfile(existing.Id, staffCode, supervisorCapacity));
                profileAdded = true;
            }
            if (profileAdded)
                await db.SaveChangesAsync();
            await EnsureUserRoleAsync(userManager, existing, role);
            return existing;
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = email,
            FullName = fullName,
            Department = department,
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Không thể tạo tài khoản {userName}: {string.Join("; ", result.Errors.Select(e => e.Description))}");

        await EnsureUserRoleAsync(userManager, user, role);

        if (studentCode is not null)
            db.StudentProfiles.Add(CreateStudentProfile(user.Id, studentCode, major, classId, gpa, credits));

        if (staffCode is not null)
            db.LecturerProfiles.Add(CreateLecturerProfile(user.Id, staffCode, supervisorCapacity));

        await db.SaveChangesAsync();
        return user;
    }

    private static StudentProfile CreateStudentProfile(Guid userId, string studentCode, string? major, Guid? classId, decimal? gpa, int? credits)
    {
        return new StudentProfile
        {
            UserId = userId,
            StudentCode = studentCode,
            Major = major ?? "",
            AcademicClassId = classId,
            GPA = gpa,
            CompletedCredits = credits
        };
    }

    private static LecturerProfile CreateLecturerProfile(Guid userId, string staffCode, int? supervisorCapacity)
    {
        return new LecturerProfile
        {
            UserId = userId,
            StaffCode = staffCode,
            SupervisorCapacity = supervisorCapacity ?? 15,
            ResearchAreas = "Phát triển phần mềm, Kiến trúc hệ thống, Trí tuệ nhân tạo"
        };
    }

    private static async Task EnsureUserRoleAsync(UserManager<AppUser> userManager, AppUser user, string role)
    {
        if (await userManager.IsInRoleAsync(user, role))
            return;

        var result = await userManager.AddToRoleAsync(user, role);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Không thể gán vai trò {role} cho tài khoản {user.UserName}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
    }

    private static async Task<AppUser> EnsureEnterpriseTestUserAsync(UserManager<AppUser> userManager, string password)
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
                FullName = "Đại diện Doanh nghiệp FPT",
                EmailConfirmed = true,
                IsActive = true
            };
            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
                throw new InvalidOperationException("Không thể tạo tài khoản doanh nghiệp thử nghiệm: " +
                    string.Join("; ", createResult.Errors.Select(error => error.Description)));
        }
        await EnsureUserRoleAsync(userManager, user, "EnterpriseMentor");

        return user;
    }

    private static async Task EnsureContentSeedAsync(AppDbContext db)
    {
        if (!await db.ContactSettings.AnyAsync())
        {
            db.ContactSettings.Add(new DepartmentContactSetting());
            await db.SaveChangesAsync();
        }

        if (!await db.BannerAds.AnyAsync())
        {
            db.BannerAds.AddRange(
                new BannerAd
                {
                    Title = "Tech Job Fair & Career Day 2026",
                    Subtitle = "HOT EVENT · TUYỂN DỤNG & THỰC TẬP",
                    Description = "Kết nối hơn 35+ tập đoàn công nghệ hàng đầu (FPT Software, Viettel, VNPT, VNG, RikkeiSoft). Hơn 500+ cơ hội thực tập và tuyển dụng kỹ sư phần mềm chất lượng cao.",
                    ActionText = "Khám phá sự kiện",
                    ExtraInfo = "📍 Hội trường A1 · 15/12/2026",
                    ThemeGradient = "blue",
                    GraphicIcon = "💼",
                    GraphicSub = "35+ Doanh nghiệp",
                    DetailsContent = "Ngày hội việc làm CNTT lớn nhất trong năm quy tụ hơn 35+ tập đoàn công nghệ hàng đầu tại Việt Nam. Cơ hội phỏng vấn thực tập sinh tại chỗ, nhận tư vấn CV từ HR Tech Lead.",
                    Order = 1
                },
                new BannerAd
                {
                    Title = "Bí quyết đạt điểm A+ Đồ án & Khóa luận tốt nghiệp",
                    Subtitle = "WORKSHOP CHUYÊN ĐỀ · MIỄN PHÍ",
                    Description = "Giao lưu cùng Trưởng bộ môn & Các thủ khoa tốt nghiệp: Kỹ năng quản lý tiến độ 12 tuần, viết báo cáo chuẩn IEEE và tự tin bảo vệ trước Hội đồng chấm điểm.",
                    ActionText = "Đăng ký nhận vé",
                    ExtraInfo = "🕒 08:30 Thứ Bảy · Trực tiếp & Zoom",
                    ThemeGradient = "emerald",
                    GraphicIcon = "🎓",
                    GraphicSub = "Hội đồng phản biện",
                    DetailsContent = "Buổi chia sẻ đặc biệt do Ban chủ nhiệm Khoa CNTT phối hợp cùng các Thủ khoa tốt nghiệp tổ chức nhằm trang bị kỹ năng làm slide và trả lời phản biện xuất sắc.",
                    Order = 2
                },
                new BannerAd
                {
                    Title = "Tech Innovation Challenge 2026",
                    Subtitle = "CUỘC THI SÁNG TẠO · GIẢI THƯỞNG 60.000.000Đ",
                    Description = "Sân chơi công nghệ thường niên dành cho sinh viên CNTT. Nhận tài trợ kinh phí nghiên cứu và cơ hội ươm tạo dự án khởi nghiệp công nghệ ngay từ đồ án môn học.",
                    ActionText = "Xem thể lệ thi đấu",
                    ExtraInfo = "⏳ Hạn đăng ký: 30/12/2026",
                    ThemeGradient = "amber",
                    GraphicIcon = "🏆",
                    GraphicSub = "Giải Nhất: 30 Triệu",
                    DetailsContent = "Cuộc thi tìm kiếm các giải pháp công nghệ ứng dụng AI, Web, Mobile App và IoT giải quyết bài toán thực tế đời sống với tổng giải thưởng lên tới 60 triệu đồng.",
                    Order = 3
                },
                new BannerAd
                {
                    Title = "Tài trợ Cloud Server AWS & GPU cho nhóm đồ án",
                    Subtitle = "HỌC BỔNG CÔNG NGHỆ · CLOUD CREDIT",
                    Description = "Chương trình liên kết doanh nghiệp: Cấp tài khoản AWS / Google Cloud miễn phí trị giá 100$ phục vụ huấn luyện AI, triển khai Microservices và Web/Mobile App.",
                    ActionText = "Nhận tài trợ máy chủ",
                    ExtraInfo = "⚡ Xét duyệt trong 24h",
                    ThemeGradient = "purple",
                    GraphicIcon = "☁️",
                    GraphicSub = "Miễn phí 100$ Credit",
                    DetailsContent = "Khoa CNTT kết hợp cùng đối tác AWS Academy & Google Cloud cung cấp tài nguyên điện toán đám mây cho sinh viên làm đồ án: cấp máy chủ EC2 và GPU huấn luyện AI.",
                    Order = 4
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.BlogPosts.AnyAsync())
        {
            db.BlogPosts.AddRange(
                new BlogPost
                {
                    Title = "Bí quyết chọn đề tài và phân chia công việc trong nhóm 12 tuần",
                    Category = "Phương pháp luận",
                    Summary = "Ứng dụng mô hình Agile/Scrum, thiết lập bảng phân rã công việc WBS và phân bổ theo thế mạnh của từng thành viên để tránh xung đột.",
                    Content = "<p>Trong giai đoạn đầu của đồ án, việc chọn đúng đề tài và thiết lập quy trình làm việc nhóm là yếu tố quyết định tới 60% thành công của cả kỳ học.</p><h4>1. Nguyên tắc chọn đề tài phù hợp</h4><p>Đừng chọn đề tài quá viển vông hoặc vượt quá khả năng công nghệ của nhóm trong 12 tuần. Một đề tài xuất sắc là đề tài giải quyết một bài toán thực tế rõ ràng, có kiến trúc hoàn chỉnh và có khả năng demo trơn tru.</p><h4>2. Áp dụng bảng phân rã WBS</h4><p>Chia dự án thành các Milestone 2 tuần/lần. Mỗi thành viên cần có phần việc độc lập rõ ràng (Frontend, Backend, Database, Test, Triển khai) để tránh việc dồn toàn bộ gánh nặng lên một người.</p>",
                    ReadTime = "5 phút đọc",
                    Author = "Ban Giáo vụ",
                    ThemeColor = "blue",
                    Emoji = "🚀",
                    Order = 1
                },
                new BlogPost
                {
                    Title = "Hướng dẫn viết báo cáo chuẩn IEEE, LaTeX & Tránh lỗi đạo văn",
                    Category = "Kỹ năng học thuật",
                    Summary = "Tổng hợp quy chuẩn font chữ, căn lề, trích dẫn tài liệu tham khảo chuẩn mực và cách sử dụng công cụ kiểm tra độ tương đồng trước khi nộp.",
                    Content = "<p>Quyển báo cáo đồ án tốt nghiệp là tài liệu lưu trữ chính thức của nhà trường và được các Thầy Cô trong Hội đồng chấm điểm rất kỹ lưỡng.</p><h4>1. Cấu trúc chuẩn của một quyển báo cáo đồ án</h4><p>Gồm 5 chương tiêu chuẩn: Chương 1 (Tổng quan & Khảo sát bài toán), Chương 2 (Cơ sở lý thuyết & Công nghệ áp dụng), Chương 3 (Phân tích & Thiết kế hệ thống), Chương 4 (Hiện thực hóa & Kiểm thử), Chương 5 (Kết luận & Hướng phát triển).</p><h4>2. Tránh vi phạm lỗi trùng lặp / đạo văn</h4><p>Mọi hình ảnh, bảng biểu hoặc đoạn trích lý thuyết từ tài liệu tham khảo đều phải được đánh số trích dẫn chuẩn IEEE ([1], [2]...).</p>",
                    ReadTime = "8 phút đọc",
                    Author = "TS. Nguyễn Nam",
                    ThemeColor = "emerald",
                    Emoji = "📝",
                    Order = 2
                },
                new BlogPost
                {
                    Title = "Quy trình phản biện chéo và cách trả lời những câu hỏi hóc búa",
                    Category = "Bảo vệ & Phản biện",
                    Summary = "Những điểm Giảng viên phản biện hay chú ý nhất: tính mới, cơ sở lý thuyết, kiến trúc hệ thống và cách xây dựng kịch bản trả lời tự tin.",
                    Content = "<p>Vòng phản biện chéo là giai đoạn kiểm tra độc lập nhằm bảo đảm tính khách quan và chất lượng học thuật của đồ án trước khi ra Hội đồng.</p><h4>1. Những nội dung Giảng viên phản biện hay hỏi:</h4><ul><li>Tại sao nhóm lại chọn công nghệ/kiến trúc này mà không phải giải pháp khác?</li><li>Hệ thống xử lý bài toán chịu tải hoặc bảo mật phân quyền người dùng như thế nào?</li><li>Đóng góp cụ thể của từng thành viên trong mã nguồn và tính năng là gì?</li></ul>",
                    ReadTime = "6 phút đọc",
                    Author = "CLB Nghiên cứu",
                    ThemeColor = "orange",
                    Emoji = "🎯",
                    Order = 3
                },
                new BlogPost
                {
                    Title = "Tuyệt chiêu thiết kế Slide thuyết trình đồ án và kịch bản demo live",
                    Category = "Kỹ năng thuyết trình",
                    Summary = "Cấu trúc 15 slide cho 15 phút bảo vệ: Tối giản chữ, làm nổi bật sơ đồ kiến trúc và cách quay video backup phòng khi demo live gặp sự cố.",
                    Content = "<p>Thời gian bảo vệ trước Hội đồng thường chỉ có từ 15 đến 20 phút cho toàn bộ nhóm. Hãy tận dụng từng giây để phô diễn những điểm sáng nhất của đồ án.</p><h4>1. Quy tắc 15 Slide cho 15 Phút</h4><p>Slide chỉ để minh họa, không phải để đọc văn bản. Ưu tiên biểu đồ kiến trúc, sơ đồ cơ sở dữ liệu và ảnh chụp màn hình tính năng chính.</p><h4>2. Luôn có kịch bản Demo dự phòng (Plan B)</h4><p>Hãy quay sẵn một video Full HD chất lượng cao ghi lại quá trình thao tác đầy đủ các luồng nghiệp vụ.</p>",
                    ReadTime = "7 phút đọc",
                    Author = "Cựu sinh viên K60",
                    ThemeColor = "purple",
                    Emoji = "📊",
                    Order = 4
                },
                new BlogPost
                {
                    Title = "Ứng dụng Git Flow & AI Tools hỗ trợ nhóm làm đồ án không xung đột code",
                    Category = "Công nghệ & Git",
                    Summary = "Quy tắc đặt tên nhánh, viết commit message chuyên nghiệp và cách tận dụng AI hỗ trợ viết Unit Test, sinh tài liệu kỹ thuật chuẩn xác.",
                    Content = "<p>Xung đột mã nguồn (Merge Conflict) vào phút chót là ác mộng của rất nhiều nhóm sinh viên làm đồ án.</p><h4>1. Thiết lập Git Flow chuẩn chỉnh</h4><p>Tuyệt đối không push trực tiếp vào nhánh <code>main</code> hoặc <code>develop</code>. Mỗi tính năng tạo riêng một branch và tạo Pull Request (PR) để các thành viên cùng review trước khi merge.</p>",
                    ReadTime = "9 phút đọc",
                    Author = "Tech Lead FPT",
                    ThemeColor = "teal",
                    Emoji = "💻",
                    Order = 5
                },
                new BlogPost
                {
                    Title = "Hành trang chuẩn bị thực tập doanh nghiệp & Hoàn thiện Portfolio",
                    Category = "Hướng nghiệp & CV",
                    Summary = "Cách đưa đồ án môn học vào CV để gây ấn tượng với nhà tuyển dụng, những kỹ năng mềm được đánh giá cao và lưu ý khi phỏng vấn kỹ thuật.",
                    Content = "<p>Kỳ thực tập tốt nghiệp là bước đệm vàng giúp sinh viên chuyển tiếp từ ghế nhà trường vào môi trường làm việc doanh nghiệp chuyên nghiệp.</p><h4>1. Đưa đồ án vào CV sao cho ấn tượng</h4><p>Mô tả đề tài theo công thức STAR (Tình huống - Nhiệm vụ - Hành động - Kết quả đạt được). Đính kèm link GitHub và link web demo thực tế có thể click vào trải nghiệm.</p>",
                    ReadTime = "6 phút đọc",
                    Author = "HR Viettel",
                    ThemeColor = "amber",
                    Emoji = "💼",
                    Order = 6
                },
                new BlogPost
                {
                    Title = "Phân tích chi tiết Rubric chấm điểm của Giảng viên hướng dẫn & Hội đồng",
                    Category = "Tiêu chí đánh giá",
                    Summary = "Hiểu rõ tỷ trọng điểm quá trình, điểm báo cáo, điểm bảo vệ và cách tối ưu hóa từng tiêu chí để đạt điểm tổng kết xuất sắc.",
                    Content = "<p>Mỗi thang điểm trong Rubric đều có tiêu chí cụ thể từ 0 đến 10:</p><ul><li><strong>Điểm quá trình (GVHD):</strong> Đánh giá thái độ, độ chuyên cần họp nhóm, khả năng tự nghiên cứu và tiến độ nộp bài mốc.</li><li><strong>Điểm báo cáo (GV phản biện):</strong> Đánh giá bố cục, tính khoa học của tài liệu và khả năng làm chủ công nghệ.</li><li><strong>Điểm bảo vệ (Hội đồng):</strong> Đánh giá kỹ năng thuyết trình, sự ăn ý của nhóm và độ mượt mà của sản phẩm demo.</li></ul>",
                    ReadTime = "5 phút đọc",
                    Author = "Ban Chấm điểm",
                    ThemeColor = "rose",
                    Emoji = "⚖️",
                    Order = 7
                },
                new BlogPost
                {
                    Title = "Cách xử lý khi đề tài gặp bế tắc kỹ thuật hoặc trễ hạn nộp",
                    Category = "Quản trị rủi ro",
                    Summary = "Quy trình xin ý kiến GVHD, cách cắt giảm phạm vi chức năng (MVP) kịp thời mà vẫn đảm bảo tính hoàn chỉnh của đề tài đồ án.",
                    Content = "<p>Khi công nghệ mới gặp lỗi hoặc thời gian không còn nhiều, hãy bình tĩnh thực hiện các bước sau:</p><h4>1. Định nghĩa lại sản phẩm khả dụng tối thiểu (MVP)</h4><p>Tập trung làm thật trơn tru 3 luồng nghiệp vụ cốt lõi nhất thay vì làm dang dở 10 tính năng phụ.</p><h4>2. Báo cáo trung thực với Giảng viên hướng dẫn</h4><p>Thầy Cô là người có kinh nghiệm dày dặn sẽ lập tức định hướng giải pháp thay thế phù hợp hoặc cho phép bạn điều chỉnh phạm vi đề tài kịp thời.</p>",
                    ReadTime = "7 phút đọc",
                    Author = "Cố vấn học tập",
                    ThemeColor = "sky",
                    Emoji = "🛡️",
                    Order = 8
                },
                new BlogPost
                {
                    Title = "Từ đồ án tốt nghiệp đến bài báo khoa học và sản phẩm thương mại",
                    Category = "Phát triển tương lai",
                    Summary = "Các bước phát triển đồ án thành công trình nghiên cứu khoa học sinh viên hoặc đưa lên các kho ứng dụng để xây dựng sản phẩm khởi nghiệp.",
                    Content = "<p>Rất nhiều startup công nghệ thành công xuất phát từ chính đồ án môn học hoặc khóa luận tốt nghiệp của sinh viên.</p><p>Nếu đề tài của bạn có tính mới và dữ liệu thực nghiệm phong phú, hãy đề xuất với Giảng viên hướng dẫn để chuyển thể thành bài báo khoa học đăng tại các hội thảo sinh viên hoặc tạp chí khoa học uy tín.</p>",
                    ReadTime = "8 phút đọc",
                    Author = "Viện Nghiên cứu",
                    ThemeColor = "indigo",
                    Emoji = "✨",
                    Order = 9
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Teams.AnyAsync())
        {
            var svMinh = await db.Users.FirstOrDefaultAsync(u => u.UserName == "sv.minh");
            var svLinh = await db.Users.FirstOrDefaultAsync(u => u.UserName == "sv.linh");
            var openTopic = await db.Topics.Include(t => t.Semester)
                .FirstOrDefaultAsync(t => t.Status == TopicStatus.Open && t.Semester.Kind == SemesterKind.Capstone && t.Semester.IsActive && !t.Semester.IsArchived);

            if (svMinh is not null && openTopic is not null)
            {
                var team = new Team
                {
                    Id = Guid.NewGuid(),
                    Name = "Nhóm 01 · KTPM",
                    SemesterId = openTopic.SemesterId,
                    TopicId = openTopic.Id,
                    LeaderId = svMinh.Id,
                    InviteCode = "N01KTPM",
                    CreatedAt = DateTimeOffset.UtcNow.AddDays(-5)
                };
                db.Teams.Add(team);
                db.TeamMembers.Add(new TeamMember { TeamId = team.Id, StudentId = svMinh.Id, SemesterId = openTopic.SemesterId, JoinedAt = DateTimeOffset.UtcNow.AddDays(-5) });
                if (svLinh is not null)
                    db.TeamMembers.Add(new TeamMember { TeamId = team.Id, StudentId = svLinh.Id, SemesterId = openTopic.SemesterId, JoinedAt = DateTimeOffset.UtcNow.AddDays(-4) });

                openTopic.CurrentTeams = 1;

                var milestone = await db.Milestones.Where(m => m.SemesterId == openTopic.SemesterId).OrderBy(m => m.SortOrder).FirstOrDefaultAsync();
                if (milestone is not null)
                {
                    db.Submissions.Add(new Submission
                    {
                        Id = Guid.NewGuid(),
                        TeamId = team.Id,
                        MilestoneId = milestone.Id,
                        SubmittedById = svMinh.Id,
                        VersionNumber = 1,
                        StoredFileName = "demo-report.pdf",
                        OriginalFileName = "BaoCao_TienDo_Nhom01.pdf",
                        ReviewStatus = SubmissionReviewStatus.Accepted,
                        Feedback = "Đạt yêu cầu, tiếp tục triển khai phần hiện thực.",
                        ProgressScore = 8.5m,
                        SubmittedAt = DateTimeOffset.UtcNow.AddDays(-1)
                    });
                }

                db.GuidanceMeetings.Add(new GuidanceMeeting
                {
                    Id = Guid.NewGuid(),
                    TeamId = team.Id,
                    RequestedById = openTopic.LecturerId,
                    StartsAt = DateTimeOffset.UtcNow.AddDays(2),
                    EndsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                    Location = "Phòng C302",
                    Agenda = "Kiểm tra tiến độ đề cương và phân tích thiết kế.",
                    Status = GuidanceMeetingStatus.Confirmed
                });

                await db.SaveChangesAsync();
            }
        }

        var gvNguyen = await db.Users.FirstOrDefaultAsync(u => u.UserName == "gv.nguyen");
        if (gvNguyen is not null)
        {
            var gvTeams = await db.Teams
                .Include(t => t.Members)
                .Include(t => t.Topic)
                .Where(t => t.TopicId != null && t.Topic!.LecturerId == gvNguyen.Id && t.SemesterId != Guid.Empty)
                .Take(5)
                .ToListAsync();

            var gvTeamIds = gvTeams.Select(t => t.Id).ToList();
            var existingSubmissionTeamIds = await db.Submissions
                .Where(s => gvTeamIds.Contains(s.TeamId))
                .Select(s => s.TeamId)
                .Distinct()
                .ToListAsync();

            var semesterIds = gvTeams.Select(t => t.SemesterId).Distinct().ToList();
            var milestones = await db.Milestones
                .Where(m => semesterIds.Contains(m.SemesterId))
                .OrderBy(m => m.DueAt)
                .ToListAsync();

            var added = false;
            foreach (var team in gvTeams.Where(t => !existingSubmissionTeamIds.Contains(t.Id)))
            {
                var milestone = milestones.FirstOrDefault(m => m.SemesterId == team.SemesterId);
                var submitterId = team.LeaderId != Guid.Empty
                    ? team.LeaderId
                    : team.Members.Select(m => m.StudentId).FirstOrDefault();

                if (milestone is null || submitterId == Guid.Empty)
                {
                    continue;
                }

                db.Submissions.Add(new Submission
                {
                    Id = Guid.NewGuid(),
                    TeamId = team.Id,
                    MilestoneId = milestone.Id,
                    SubmittedById = submitterId,
                    VersionNumber = 1,
                    StoredFileName = "demo-report.pdf",
                    OriginalFileName = "BaoCao_DoAn_Nhom.pdf",
                    SubmittedAt = DateTimeOffset.UtcNow.AddDays(-1)
                });
                added = true;
            }

            if (added)
            {
                await db.SaveChangesAsync();
            }
        }
    }
}
