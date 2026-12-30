using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class TopicsController(AppDbContext db, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(string? major, string? cohort, Guid? periodId, Guid? semesterId, Guid? courseClassId, string? source, CancellationToken cancellationToken)
    {
        SetPage("Quản lý đề tài");
        var lecturerId = User.GetUserId();

        var baseCoursesQuery = db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone
            && !item.CourseName.Contains("chuyên ngành")
            && !item.CourseName.Contains("tốt nghiệp")
            && !item.CourseName.Contains("thực tập")
            && item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId));

        var allCourses = await baseCoursesQuery
            .OrderBy(item => item.Major).ThenByDescending(item => item.CohortName).ThenByDescending(item => item.AcademicYear).ThenByDescending(item => item.Name).ThenBy(item => item.CourseName)
            .Select(item => new {
                item.Id,
                Major = string.IsNullOrWhiteSpace(item.Major) ? "Chung" : item.Major,
                CohortName = string.IsNullOrWhiteSpace(item.CohortName) ? "Chung" : item.CohortName,
                item.AcademicPeriodId,
                Label = (string.IsNullOrWhiteSpace(item.Major) ? "" : item.Major + " · ") + "Khóa " + item.CohortName + " · " + item.AcademicYear + " " + item.Name + " · " + item.CourseName
            })
            .ToListAsync(cancellationToken);

        ViewBag.Majors = allCourses.Select(c => c.Major).Distinct().OrderBy(m => m).ToList();
        ViewBag.Cohorts = allCourses.Select(c => c.CohortName).Distinct().OrderByDescending(c => c).ToList();

        var filteredCourses = allCourses
            .Where(item => string.IsNullOrWhiteSpace(major) || item.Major == major.Trim())
            .Where(item => string.IsNullOrWhiteSpace(cohort) || item.CohortName == cohort.Trim())
            .Where(item => !periodId.HasValue || item.AcademicPeriodId == periodId)
            .ToList();

        ViewBag.CanCreate = await db.Semesters.AnyAsync(item => item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)
                || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                || db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.LecturerId == lecturerId)), cancellationToken);
        ViewBag.Courses = new SelectList(filteredCourses, "Id", "Label", semesterId);
        ViewBag.Periods = new SelectList(await db.AcademicPeriods.AsNoTracking().Where(period => period.IsActive
                && db.Semesters.Any(item => item.AcademicPeriodId == period.Id && item.Kind == SemesterKind.Capstone
                    && (item.LecturerId == lecturerId || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)
                        || item.Topics.Any(topic => topic.LecturerId == lecturerId)
                        || db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.LecturerId == lecturerId))))
            .OrderByDescending(period => period.AcademicYear).ThenBy(period => period.Name)
            .Select(period => new { period.Id, Label = period.Name + " · " + period.AcademicYear }).ToListAsync(cancellationToken), "Id", "Label", periodId);

        var classesQuery = db.CourseClasses.AsNoTracking()
            .Include(cc => cc.Semester)
            .Where(cc => cc.LecturerId == lecturerId || (cc.Semester != null && (cc.Semester.LecturerId == lecturerId || cc.Semester.Topics.Any(t => t.LecturerId == lecturerId))));

        if (!string.IsNullOrWhiteSpace(major))
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.Major == major.Trim());
        if (!string.IsNullOrWhiteSpace(cohort))
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.CohortName == cohort.Trim());
        if (periodId.HasValue)
            classesQuery = classesQuery.Where(cc => cc.Semester != null && cc.Semester.AcademicPeriodId == periodId.Value);
        if (semesterId.HasValue)
            classesQuery = classesQuery.Where(cc => cc.SemesterId == semesterId.Value);

        var myClasses = await classesQuery
            .OrderBy(cc => cc.Code)
            .Select(cc => new {
                cc.Id,
                Label = cc.Code
                    + (string.IsNullOrWhiteSpace(cc.Name) || cc.Name == cc.Code ? "" : " - " + cc.Name)
                    + (cc.Semester != null ? " (" + cc.Semester.CourseName + " - " + cc.Semester.CohortName + ")" : "")
            })
            .ToListAsync(cancellationToken);

        if (courseClassId.HasValue && !myClasses.Any(c => c.Id == courseClassId.Value))
        {
            courseClassId = null;
        }

        ViewBag.CourseClasses = new SelectList(myClasses, "Id", "Label", courseClassId);

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedPeriodId = periodId;
        ViewBag.SelectedCourseClassId = courseClassId;
        ViewBag.SelectedSource = source;
        ViewBag.CanImportExcel = semesterId.HasValue && await db.Semesters.AnyAsync(item => item.Id == semesterId.Value
            && item.Kind == SemesterKind.Capstone && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)
                || item.Topics.Any(topic => topic.LecturerId == lecturerId)), cancellationToken)
            && !await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId.Value, cancellationToken);

        var topicsQuery = db.Topics.AsNoTracking()
            .Include(item => item.Semester)
            .Include(item => item.CourseClass)
            .Include(item => item.Teams).ThenInclude(team => team.Members).ThenInclude(member => member.Student).ThenInclude(student => student.StudentProfile)
            .Where(item => item.LecturerId == lecturerId)
            .Where(item => string.IsNullOrWhiteSpace(major) || item.Semester.Major == major.Trim())
            .Where(item => string.IsNullOrWhiteSpace(cohort) || item.Semester.CohortName == cohort.Trim())
            .Where(item => !periodId.HasValue || item.Semester.AcademicPeriodId == periodId)
            .Where(item => !semesterId.HasValue || item.SemesterId == semesterId.Value)
            .Where(item => !courseClassId.HasValue || item.CourseClassId == courseClassId.Value);

        if (source == "lecturer")
            topicsQuery = topicsQuery.Where(item => item.ProposedByStudentId == null);
        else if (source == "student")
            topicsQuery = topicsQuery.Where(item => item.ProposedByStudentId != null);

        var rawTopics = await topicsQuery
            .OrderByDescending(item => item.ProposedByStudentId != null && item.Status == TopicStatus.Draft)
            .ThenByDescending(item => item.Status == TopicStatus.Open)
            .ThenBy(item => item.Title)
            .ToListAsync(cancellationToken);

        var proposedStudentIds = rawTopics
            .Where(t => t.ProposedByStudentId.HasValue)
            .Select(t => t.ProposedByStudentId!.Value)
            .Distinct()
            .ToList();

        var studentsDict = await db.Users.AsNoTracking()
            .Include(u => u.StudentProfile)
            .Where(u => proposedStudentIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new {
                u.FullName,
                StudentCode = u.StudentProfile?.StudentCode ?? u.StudentCode ?? u.UserName ?? "—"
            }, cancellationToken);

        var recipientStudentIds = rawTopics.SelectMany(topic => topic.Teams).SelectMany(team => team.Members)
            .Select(member => member.StudentId).Distinct().ToList();
        var recipientSemesterIds = rawTopics.Select(topic => topic.SemesterId).Distinct().ToList();
        var classLookup = await db.SemesterStudentRecords.AsNoTracking().Include(record => record.CourseClass)
            .Where(record => recipientStudentIds.Contains(record.StudentId) && recipientSemesterIds.Contains(record.SemesterId))
            .ToDictionaryAsync(record => (record.SemesterId, record.StudentId), record => record.CourseClass == null
                ? "Chưa xếp lớp"
                : (string.IsNullOrWhiteSpace(record.CourseClass.Code) ? record.CourseClass.Name : record.CourseClass.Code), cancellationToken);

        var items = rawTopics.Select(item =>
        {
            var studentName = "";
            var studentCode = "";
            if (item.ProposedByStudentId.HasValue && studentsDict.TryGetValue(item.ProposedByStudentId.Value, out var sInfo))
            {
                studentName = sInfo.FullName;
                studentCode = sInfo.StudentCode;
            }

            var assignedTeams = item.Teams.Select(team => new TopicTeamRecipient(
                team.Name,
                $"NH-{team.Id.ToString("N")[..8].ToUpperInvariant()}",
                string.Join(", ", team.Members.Select(member => classLookup.GetValueOrDefault((team.SemesterId, member.StudentId), "Chưa xếp lớp")).Distinct()),
                team.Members.Count,
                team.Members.OrderBy(member => member.Student.FullName).Select(member =>
                    member.Student.FullName + " (" + (member.Student.StudentProfile?.StudentCode ?? member.Student.StudentCode ?? member.Student.UserName ?? "—") + ")").ToList()))
                .OrderBy(team => team.Name).ToList();

            return new TopicListItem(
                item.Id,
                item.Title,
                "",
                (string.IsNullOrWhiteSpace(item.Semester.Major) ? "" : item.Semester.Major + " · ") + "Khóa " + item.Semester.CohortName + " · " + item.Semester.AcademicYear + " " + item.Semester.Name + " · " + item.Semester.CourseName,
                item.CurrentTeams,
                1,
                item.Status,
                item.ReviewNote,
                item.ReferenceStoredFileName != null,
                Guid.Empty,
                item.ProposedByStudentId != null,
                false,
                null,
                item.Semester.IsActive && !item.Semester.IsArchived,
                item.ProposalStoredFileName != null,
                item.IsTeamSizeFixed,
                item.MaxMembersPerTeam,
                studentName,
                studentCode,
                assignedTeams.FirstOrDefault()?.Name ?? "",
                item.ProposedByStudentId,
                assignedTeams,
                item.Description,
                item.Objectives,
                item.KnowledgeRequirements,
                item.Technologies,
                item.Field,
                item.CourseClass == null ? "Chưa gán lớp" : (string.IsNullOrWhiteSpace(item.CourseClass.Code) ? item.CourseClass.Name : item.CourseClass.Code)
            );
        }).ToList();

        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveProposal(Guid id, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null) return NotFound();

        if (topic.ProposedByStudentId is null)
        {
            TempData["Error"] = "Đề tài này không phải do sinh viên đề xuất.";
            return RedirectToAction(nameof(Index));
        }

        var semester = await db.Semesters.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể duyệt đề tài.";
            return RedirectToAction(nameof(Index));
        }

        // Student proposals are assigned to their proposing student, not published to the shared topic pool.
        topic.Status = TopicStatus.Closed;
        topic.ReviewNote = "";

        // 2. Gán đề tài vào nhóm của sinh viên đề xuất
        var studentId = topic.ProposedByStudentId.Value;
        var existingMember = await db.TeamMembers
            .Include(m => m.Team)
            .FirstOrDefaultAsync(m => m.SemesterId == topic.SemesterId && m.StudentId == studentId, cancellationToken);

        string assignedTeamName;
        if (existingMember != null)
        {
            existingMember.Team.TopicId = topic.Id;
            existingMember.Team.FormationMode = TeamFormationMode.StudentSelected;
            assignedTeamName = existingMember.Team.Name;
        }
        else
        {
            var student = await db.Users.FindAsync(new object[] { studentId }, cancellationToken);
            var teamName = $"Nhóm {student?.FullName ?? "SV"}";
            var newTeam = new Team
            {
                Id = Guid.NewGuid(),
                SemesterId = topic.SemesterId,
                TopicId = topic.Id,
                LeaderId = studentId,
                Name = teamName,
                InviteCode = InviteCodes.New(),
                FormationMode = TeamFormationMode.StudentSelected
            };
            newTeam.Members.Add(new TeamMember
            {
                TeamId = newTeam.Id,
                StudentId = studentId,
                SemesterId = topic.SemesterId
            });
            db.Teams.Add(newTeam);
            assignedTeamName = teamName;
        }

        topic.CurrentTeams = 1;

        // 3. Thông báo cho sinh viên
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(),
            UserId = studentId,
            SemesterId = topic.SemesterId,
            Title = "Đề tài đề xuất đã được giảng viên chấp nhận",
            Body = $"Giảng viên đã chấp nhận đề tài '{topic.Title}' và chính thức gán cho nhóm '{assignedTeamName}'.",
            Link = "/Student/Topics",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã duyệt đề tài '{topic.Title}' và gán cho nhóm '{assignedTeamName}'. Đề tài không được đưa vào kho đăng ký chung.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectProposal(Guid id, string reviewNote, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null) return NotFound();

        if (string.IsNullOrWhiteSpace(reviewNote))
        {
            TempData["Error"] = "Vui lòng nhập lý do không chấp nhận đề tài.";
            return RedirectToAction(nameof(Index));
        }

        topic.Status = TopicStatus.Rejected;
        topic.ReviewNote = reviewNote.Trim();

        if (topic.ProposedByStudentId is Guid studentId)
        {
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                UserId = studentId,
                SemesterId = topic.SemesterId,
                Title = "Đề tài đề xuất không được chấp nhận",
                Body = $"Đề tài '{topic.Title}' không được chấp nhận. Lý do: {topic.ReviewNote}",
                Link = "/Student/Topics",
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã từ chối đề tài '{topic.Title}'. Lý do đã được gửi tới sinh viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestRevision(Guid id, string reviewNote, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null) return NotFound();

        if (string.IsNullOrWhiteSpace(reviewNote))
        {
            TempData["Error"] = "Vui lòng nhập lý do yêu cầu chỉnh sửa đề tài.";
            return RedirectToAction(nameof(Index));
        }

        topic.Status = TopicStatus.RevisionRequested;
        topic.ReviewNote = reviewNote.Trim();

        if (topic.ProposedByStudentId is Guid studentId)
        {
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(),
                UserId = studentId,
                SemesterId = topic.SemesterId,
                Title = "Đề tài đề xuất cần chỉnh sửa",
                Body = $"Đề tài '{topic.Title}' được yêu cầu chỉnh sửa: {topic.ReviewNote}",
                Link = "/Student/Topics",
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = $"Đã yêu cầu sinh viên chỉnh sửa đề tài '{topic.Title}'.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> TopicExcelTemplate(Guid semesterId, CancellationToken ct)
    {
        if (!await CanManageSemesterAsync(semesterId, ct)) return NotFound();
        if (await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId, ct))
        {
            TempData["Error"] = "Đợt đã chạy ghép; không thể nhập đề tài mới.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        IReadOnlyList<IReadOnlyList<string>> rows = new IReadOnlyList<string>[]
        {
            new[] { "TenDeTai", "MoTa", "MucTieu", "KienThuc", "CongNghe", "LinhVuc", "SoNhomToiDa", "SoSinhVienToiDa", "BatBuoc" }
        };
        return File(SimpleXlsxExporter.Create(("De tai", rows)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Mau-de-tai.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> ImportExcel(Guid semesterId, IFormFile? file, CancellationToken ct)
    {
        if (!await CanManageSemesterAsync(semesterId, ct)) return NotFound();
        if (await db.MatchingRuns.AnyAsync(item => item.SemesterId == semesterId, ct))
        {
            TempData["Error"] = "Đợt đã chạy ghép; không thể nhập đề tài mới.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        if (file is null || file.Length is <= 0 or > 5 * 1024 * 1024
            || !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Chọn file Excel .xlsx không vượt quá 5 MB.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        IReadOnlyList<Topic> imported;
        try
        {
            await using var stream = file.OpenReadStream();
            var table = XlsxTableReader.Read(stream);
            var titleColumn = table.FindHeader("TenDeTai", "Title", "TopicTitle");
            if (titleColumn < 0) throw new InvalidDataException("Thiếu cột TenDeTai trong file mẫu.");
            var descriptionColumn = table.FindHeader("MoTa", "Description");
            var objectivesColumn = table.FindHeader("MucTieu", "Objectives");
            var knowledgeColumn = table.FindHeader("KienThuc", "KnowledgeRequirements");
            var technologiesColumn = table.FindHeader("CongNghe", "Technologies");
            var fieldColumn = table.FindHeader("LinhVuc", "Field");
            var maxTeamsColumn = table.FindHeader("SoNhomToiDa", "MaxTeams");
            var maxMembersColumn = table.FindHeader("SoSinhVienToiDa", "MaxMembersPerTeam");
            var fixedColumn = table.FindHeader("BatBuoc", "IsTeamSizeFixed");
            string Cell(IReadOnlyDictionary<int, string> row, int column) => column < 0 ? "" : row.GetValueOrDefault(column, "").Trim();
            var lecturerId = User.GetUserId();
            imported = table.Rows.Select(row =>
            {
                var title = Cell(row, titleColumn);
                if (string.IsNullOrWhiteSpace(title) || title.Length > 250)
                    throw new InvalidDataException("Mỗi dòng cần có tên đề tài không quá 250 ký tự.");
                var maxTeams = int.TryParse(Cell(row, maxTeamsColumn), out var teams) ? teams : 3;
                var maxMembers = int.TryParse(Cell(row, maxMembersColumn), out var members) ? members : 3;
                if (maxTeams is < 1 or > 20 || maxMembers is < 1 or > 15)
                    throw new InvalidDataException($"Đề tài '{title}': số nhóm phải từ 1–20, sĩ số từ 1–15.");
                var fixedText = XlsxTable.Normalize(Cell(row, fixedColumn));
                var isFixed = fixedText is "1" or "true" or "yes" or "batbuoc" or "codinh" or "fixed";
                return new Topic
                {
                    Id = Guid.NewGuid(), Title = title, Description = Cell(row, descriptionColumn),
                    Objectives = Cell(row, objectivesColumn), KnowledgeRequirements = Cell(row, knowledgeColumn),
                    Technologies = Cell(row, technologiesColumn), Field = Cell(row, fieldColumn),
                    SemesterId = semesterId, LecturerId = lecturerId, MaxTeams = maxTeams,
                    MaxMembersPerTeam = maxMembers, MinMembersPerTeam = isFixed ? maxMembers : 1,
                    IsTeamSizeFixed = isFixed, Status = TopicStatus.Draft
                };
            }).ToList();
        }
        catch (InvalidDataException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        catch
        {
            TempData["Error"] = "Không đọc được file Excel. Hãy tải mẫu và nhập lại dữ liệu.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }

        var titles = imported.Select(topic => topic.Title.Trim().ToLowerInvariant()).ToList();
        if (titles.Count == 0 || titles.Count != titles.Distinct().Count()
            || await db.Topics.AnyAsync(topic => topic.SemesterId == semesterId && titles.Contains(topic.Title.ToLower()), ct))
        {
            TempData["Error"] = "File trống hoặc có tên đề tài bị trùng trong file/đợt học phần.";
            return RedirectToAction(nameof(Index), new { semesterId });
        }
        db.Topics.AddRange(imported);
        await db.SaveChangesAsync(ct);
        TempData["Status"] = $"Đã nhập {imported.Count} đề tài ở trạng thái chờ duyệt.";
        return RedirectToAction(nameof(Index), new { semesterId });
    }

    private Task<bool> CanManageSemesterAsync(Guid semesterId, CancellationToken ct)
    {
        var lecturerId = User.GetUserId();
        return db.Semesters.AnyAsync(item => item.Id == semesterId && item.Kind == SemesterKind.Capstone
            && item.IsActive && !item.IsArchived
            && (item.LecturerId == lecturerId || item.Topics.Any(topic => topic.LecturerId == lecturerId)), ct);
    }

    [HttpGet]
    public async Task<IActionResult> Create(Guid? semesterId, CancellationToken cancellationToken)
    {
        SetPage("Đăng đề tài");
        await PopulateCoursesAsync(cancellationToken, semesterId);
        await PopulateResearchFieldsAsync(cancellationToken);
        return View(new TopicFormViewModel { SemesterId = semesterId ?? Guid.Empty });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Create(TopicFormViewModel model, IFormFile? referenceFile, CancellationToken cancellationToken)
    {
        SetPage("Đăng đề tài");
        var semester = model.SemesterId == Guid.Empty ? null : await db.Semesters.FirstOrDefaultAsync(
            item => item.Id == model.SemesterId && item.Kind == SemesterKind.Capstone && !item.IsArchived
                && (item.LecturerId == User.GetUserId() || item.Topics.Any(topic => topic.LecturerId == User.GetUserId())), cancellationToken);
        if (semester is null || !semester.IsActive)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn một khóa/lớp môn đang được phân công và mở.");
        var courseClass = model.CourseClassId.HasValue
            ? await db.CourseClasses.FirstOrDefaultAsync(item => item.Id == model.CourseClassId && item.SemesterId == model.SemesterId
                && (item.LecturerId == User.GetUserId() || item.Semester.LecturerId == User.GetUserId()), cancellationToken)
            : null;
        if (courseClass is null)
            ModelState.AddModelError(nameof(model.CourseClassId), "Chọn lớp học phần được phân công.");
        if (semester is not null && courseClass is not null && await db.Topics.AnyAsync(x => x.CourseClassId == courseClass.Id && x.Title.ToLower() == model.Title.Trim().ToLower(), cancellationToken))
            ModelState.AddModelError(nameof(model.Title), "Đợt này đã có đề tài trùng tên. Hãy tra cứu kho đề tài hoặc đổi tên để tránh tạo bản ghi trùng.");
        if (referenceFile is not null && (!IsAllowedReference(referenceFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(referenceFile, cancellationToken)))
            ModelState.AddModelError("ReferenceFile", "Tệp phải đúng định dạng PDF, Word hoặc ZIP và tối đa 10 MB.");
        if (!ModelState.IsValid)
        {
            await PopulateCoursesAsync(cancellationToken, model.SemesterId);
            await PopulateResearchFieldsAsync(cancellationToken);
            return View(model);
        }

        var isFixed = model.IsTeamSizeFixed;
        var maxMembers = Math.Clamp(model.MaxMembersPerTeam, 1, 15);
        var minMembers = isFixed ? maxMembers : 1;

        var storedReference = referenceFile is null ? null : await StoreReferenceAsync(referenceFile, cancellationToken);
        db.Topics.Add(new Topic
        {
            Id = Guid.NewGuid(),
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Objectives = model.Objectives.Trim(),
            KnowledgeRequirements = model.KnowledgeRequirements.Trim(),
            Technologies = model.Technologies.Trim(),
            Field = model.Field.Trim(),
            ReferenceStoredFileName = storedReference,
            LecturerId = User.GetUserId(),
            SemesterId = semester!.Id,
            CourseClassId = courseClass!.Id,
            MaxTeams = 1,
            CurrentTeams = 0,
            MinMembersPerTeam = minMembers,
            MaxMembersPerTeam = maxMembers,
            IsTeamSizeFixed = isFixed,
            Status = TopicStatus.Draft
        });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch { if (storedReference is not null) DeleteReference(storedReference); throw; }
        TempData["Status"] = "Đã gửi đề tài. Giáo vụ sẽ duyệt trước khi sinh viên đăng ký.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        SetPage("Sửa đề tài");
        var topic = await db.Topics.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        if (!await db.Semesters.AnyAsync(item => item.Id == topic.SemesterId && item.IsActive && !item.IsArchived, cancellationToken))
        {
            TempData["Error"] = "Đợt đã đóng; đề tài chỉ được xem.";
            return RedirectToAction(nameof(Index));
        }
        await PopulateResearchFieldsAsync(cancellationToken);
        await PopulateCourseClassesAsync(topic.SemesterId, topic.CourseClassId, cancellationToken);
        ViewBag.CourseLabel = await db.Semesters.Where(item => item.Id == topic.SemesterId)
            .Select(item => (string.IsNullOrWhiteSpace(item.Major) ? "" : item.Major + " · ") + "Khóa " + item.CohortName + " · " + item.AcademicYear + " " + item.Name + " · " + item.CourseName)
            .FirstOrDefaultAsync(cancellationToken);
        ViewBag.TopicHasTeams = await db.Teams.AnyAsync(item => item.TopicId == topic.Id, cancellationToken);
        return View(new TopicFormViewModel
        {
            Id = topic.Id,
            SemesterId = topic.SemesterId,
            CourseClassId = topic.CourseClassId,
            Title = topic.Title,
            Description = topic.Description,
            Objectives = topic.Objectives,
            KnowledgeRequirements = topic.KnowledgeRequirements,
            Technologies = topic.Technologies,
            Field = topic.Field,
            ReviewNote = topic.ReviewNote,
            HasReference = topic.ReferenceStoredFileName is not null,
            MaxTeams = topic.MaxTeams,
            MinMembersPerTeam = topic.MinMembersPerTeam,
            MaxMembersPerTeam = topic.MaxMembersPerTeam,
            IsTeamSizeFixed = topic.IsTeamSizeFixed
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Edit(Guid id, TopicFormViewModel model, IFormFile? referenceFile, CancellationToken cancellationToken)
    {
        SetPage("Sửa đề tài");
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        if (topic.Status == TopicStatus.Rejected)
        { TempData["Error"] = "Đề tài đã bị từ chối; không thể chỉnh sửa."; return RedirectToAction(nameof(Index)); }
        var semester = await db.Semesters.FirstAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (!semester.IsActive || semester.IsArchived)
        { TempData["Error"] = "Đợt đã đóng; đề tài chỉ được xem."; return RedirectToAction(nameof(Index)); }
        model.MaxTeams = topic.MaxTeams;
        var registeredTeams = await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken);
        var courseClass = model.CourseClassId.HasValue
            ? await db.CourseClasses.FirstOrDefaultAsync(item => item.Id == model.CourseClassId && item.SemesterId == topic.SemesterId
                && (item.LecturerId == User.GetUserId() || item.Semester.LecturerId == User.GetUserId()), cancellationToken)
            : null;
        if (courseClass is null)
            ModelState.AddModelError(nameof(model.CourseClassId), "Chọn lớp học phần được phân công.");
        if (registeredTeams > 0 && topic.CourseClassId != model.CourseClassId)
            ModelState.AddModelError(nameof(model.CourseClassId), "Không thể chuyển đề tài sang lớp khác sau khi đã có nhóm đăng ký.");
        if (semester.LecturerId is null)
            semester.LecturerId = User.GetUserId();
        ViewBag.CourseLabel = await db.Semesters.Where(item => item.Id == topic.SemesterId)
            .Select(item => (string.IsNullOrWhiteSpace(item.Major) ? "" : item.Major + " · ") + "Khóa " + item.CohortName + " · " + item.AcademicYear + " " + item.Name + " · " + item.CourseName)
            .FirstOrDefaultAsync(cancellationToken);
        if (model.MaxTeams < topic.CurrentTeams)
            ModelState.AddModelError(nameof(model.MaxTeams), $"Đề tài hiện đã có {topic.CurrentTeams} nhóm.");
        if (courseClass is not null && await db.Topics.AnyAsync(x => x.CourseClassId == courseClass.Id && x.Id != topic.Id && x.Title.ToLower() == model.Title.Trim().ToLower(), cancellationToken))
            ModelState.AddModelError(nameof(model.Title), "Đợt này đã có đề tài trùng tên. Hãy tra cứu kho đề tài hoặc đổi tên để tránh tạo bản ghi trùng.");
        if (referenceFile is not null && (!IsAllowedReference(referenceFile)
            || !await UploadedFileValidator.HasExpectedContentAsync(referenceFile, cancellationToken)))
            ModelState.AddModelError("ReferenceFile", "Tệp phải đúng định dạng PDF, Word hoặc ZIP và tối đa 10 MB.");

        if (!ModelState.IsValid)
        {
            model.Id = id;
            await PopulateResearchFieldsAsync(cancellationToken);
            await PopulateCourseClassesAsync(topic.SemesterId, model.CourseClassId, cancellationToken);
            ViewBag.TopicHasTeams = registeredTeams > 0;
            return View(model);
        }

        var isFixed = model.IsTeamSizeFixed;
        var maxMembers = Math.Clamp(model.MaxMembersPerTeam, 1, 15);
        var minMembers = isFixed ? maxMembers : 1;

        var oldReference = topic.ReferenceStoredFileName;
        var newReference = referenceFile is null ? oldReference : await StoreReferenceAsync(referenceFile, cancellationToken);
        topic.Title = model.Title.Trim();
        topic.CourseClassId = courseClass!.Id;
        topic.Description = model.Description.Trim();
        topic.Objectives = model.Objectives.Trim(); topic.KnowledgeRequirements = model.KnowledgeRequirements.Trim(); topic.Technologies = model.Technologies.Trim(); topic.Field = model.Field.Trim();
        topic.MinMembersPerTeam = minMembers;
        topic.MaxMembersPerTeam = maxMembers;
        topic.IsTeamSizeFixed = isFixed;
        topic.ReferenceStoredFileName = newReference;
        if (topic.Status == TopicStatus.RevisionRequested) { topic.Status = TopicStatus.Draft; topic.ReviewNote = ""; }
        try { await db.SaveChangesAsync(cancellationToken); }
        catch { if (referenceFile is not null && newReference is not null) DeleteReference(newReference); throw; }
        if (referenceFile is not null && oldReference is not null) DeleteReference(oldReference);
        TempData["Status"] = "Đã cập nhật đề tài.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> DownloadReference(Guid id, CancellationToken ct)
    {
        var topic = await db.Topics.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.LecturerId == User.GetUserId(), ct);
        if (topic?.ReferenceStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(topic.ReferenceStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", $"Tai-lieu-{topic.Id}{Path.GetExtension(path)}");
    }

    public async Task<IActionResult> DownloadProposal(Guid id, CancellationToken ct)
    {
        var topic = await db.Topics.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id
            && item.LecturerId == User.GetUserId() && item.ProposalStoredFileName != null, ct);
        if (topic?.ProposalStoredFileName is null) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-proposals", Path.GetFileName(topic.ProposalStoredFileName));
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", topic.ProposalOriginalFileName ?? "De-xuat-de-tai.docx");
    }

    private static bool IsAllowedReference(IFormFile file) => file.Length is > 0 and <= 10 * 1024 * 1024 && (Path.GetExtension(file.FileName).ToLowerInvariant() is ".pdf" or ".doc" or ".docx" or ".zip");

    private async Task<string> StoreReferenceAsync(IFormFile file, CancellationToken ct)
    {
        var folder = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references");
        Directory.CreateDirectory(folder);
        var stored = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var stream = System.IO.File.Create(Path.Combine(folder, stored));
        await file.CopyToAsync(stream, ct);
        return stored;
    }

    private void DeleteReference(string stored)
    {
        var path = Path.Combine(environment.ContentRootPath, "App_Data", "topic-references", Path.GetFileName(stored));
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    private async Task PopulateCoursesAsync(CancellationToken cancellationToken, Guid? selectedSemesterId = null)
    {
        var lecturerId = User.GetUserId();
        var rawCourses = await db.Semesters.AsNoTracking()
            .Where(item => item.Kind == SemesterKind.Capstone && !item.IsArchived
                && (item.LecturerId == lecturerId || item.CourseClasses.Any(courseClass => courseClass.LecturerId == lecturerId)
                    || item.Topics.Any(topic => topic.LecturerId == lecturerId))
                && item.IsActive)
            .OrderBy(item => item.Major)
            .ThenByDescending(item => item.CohortName)
            .ThenByDescending(item => item.AcademicYear)
            .ThenByDescending(item => item.Name)
            .ThenBy(item => item.CourseName)
            .Select(item => new
            {
                item.Id,
                Major = string.IsNullOrWhiteSpace(item.Major) ? "Chung" : item.Major,
                CohortName = string.IsNullOrWhiteSpace(item.CohortName) ? "Chung" : item.CohortName,
                item.AcademicYear,
                item.Name,
                item.CourseName,
                Label = (string.IsNullOrWhiteSpace(item.Major) ? "" : item.Major + " · ")
                    + "Khóa " + item.CohortName + " · "
                    + item.AcademicYear + " " + item.Name + " · "
                    + item.CourseName
            })
            .ToListAsync(cancellationToken);

        ViewBag.CourseListDetailed = rawCourses;
        ViewBag.Courses = new SelectList(rawCourses, "Id", "Label", selectedSemesterId);
        ViewBag.Majors = rawCourses.Select(c => c.Major).Distinct().OrderBy(m => m).ToList();
        ViewBag.Cohorts = rawCourses.Select(c => c.CohortName).Distinct().OrderByDescending(c => c).ToList();
        ViewBag.Periods = rawCourses.Select(c => c.AcademicYear + " · " + c.Name).Distinct().OrderByDescending(p => p).ToList();
        await PopulateCourseClassesAsync(selectedSemesterId, null, cancellationToken);
    }

    private async Task PopulateCourseClassesAsync(Guid? semesterId, Guid? selectedClassId, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var classes = await db.CourseClasses.AsNoTracking()
            .Where(item => (!semesterId.HasValue || item.SemesterId == semesterId.Value)
                && (item.LecturerId == lecturerId || item.Semester.LecturerId == lecturerId
                    || item.Semester.Topics.Any(topic => topic.LecturerId == lecturerId)))
            .OrderBy(item => item.Code).ThenBy(item => item.Name)
            .Select(item => new
            {
                item.Id,
                item.SemesterId,
                Label = (string.IsNullOrWhiteSpace(item.Code) ? item.Name : item.Code + " · " + item.Name)
            }).ToListAsync(cancellationToken);
        ViewBag.TopicCourseClasses = classes;
        ViewBag.SelectedTopicCourseClassId = selectedClassId;
    }

    private async Task PopulateResearchFieldsAsync(CancellationToken ct)
    {
        ViewBag.ResearchFields = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.ResearchField && item.IsActive)
            .OrderBy(item => item.Name).Select(item => item.Name).ToListAsync(ct);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(Guid id, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();

        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể thay đổi trạng thái đề tài.";
            return RedirectToAction(nameof(Index));
        }

        if (topic.Status == TopicStatus.Open)
        {
            topic.Status = TopicStatus.Closed;
            await db.SaveChangesAsync(cancellationToken);
            TempData["Status"] = $"Đã đóng nhận đăng ký cho đề tài '{topic.Title}'.";
        }
        else if (topic.Status == TopicStatus.Closed)
        {
            topic.Status = TopicStatus.Open;
            await db.SaveChangesAsync(cancellationToken);
            TempData["Status"] = $"Đã mở lại nhận đăng ký cho đề tài '{topic.Title}'.";
        }
        else
        {
            TempData["Error"] = "Chỉ có thể đóng hoặc mở lại đề tài đã được duyệt.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var topic = await db.Topics
            .FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == User.GetUserId(), cancellationToken);
        if (topic is null)
            return NotFound();
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể xóa đề tài.";
            return RedirectToAction(nameof(Index));
        }
        if (topic.CurrentTeams > 0
            || await db.Teams.AnyAsync(item => item.TopicId == id, cancellationToken)
            || await db.TopicPreferences.AnyAsync(item => item.TopicId == id, cancellationToken)
            || await db.MatchingAssignments.AnyAsync(item => item.TopicId == id, cancellationToken))
        {
            TempData["Error"] = "Không thể xóa đề tài đã có nhóm đăng ký hoặc có nguyện vọng.";
            return RedirectToAction(nameof(Index));
        }

        var storedReference = topic.ReferenceStoredFileName;
        db.Topics.Remove(topic);
        await db.SaveChangesAsync(cancellationToken);
        if (storedReference is not null) DeleteReference(storedReference);
        TempData["Status"] = "Đã xóa đề tài.";
        return RedirectToAction(nameof(Index));
    }

    private void SetPage(string title)
    {
        ViewData["Nav"] = "topics";
        ViewData["Title"] = title;
        ViewData["Section"] = "Quản lý đề tài";
    }
}
