using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Areas.Lecturer.Controllers;

[Area("Lecturer")]
[Authorize(Roles = "Lecturer")]
public sealed class SupervisedStudentsController(AppDbContext db) : Controller
{
    public sealed record SupervisedStudentItem(
        Guid StudentId,
        Guid SemesterId,
        string StudentCode,
        string FullName,
        string Email,
        string Major,
        string Cohort,
        string Period,
        string ProjectType,
        string SemesterKind,
        string CourseClassName,
        string AssignedTopicOrCompany,
        string TeamName,
        string Status,
        decimal? Score
    );

    public sealed class SupervisedStudentDetailsViewModel
    {
        public Guid StudentId { get; set; }
        public Guid SemesterId { get; set; }
        public AppUser Student { get; set; } = null!;
        public Semester Semester { get; set; } = null!;
        public SemesterStudentRecord? Record { get; set; }
        public InternshipPlacement? Placement { get; set; }
        public Team? Team { get; set; }
        public Topic? Topic { get; set; }
        public List<GuidanceMeeting> GuidanceMeetings { get; set; } = new();
        public List<Milestone> Milestones { get; set; } = new();
        public List<Submission> Submissions { get; set; } = new();
        public Rubric? Rubric { get; set; }
        public Evaluation? Evaluation { get; set; }
        public decimal? CurrentScore { get; set; }
        public List<Topic> AvailableTopics { get; set; } = new();
        public bool CanManageTopic { get; set; }
        public bool CanCreateIndividualTopic { get; set; }
        public bool CanEditAssignedTopic { get; set; }
    }

    public sealed record SupervisedProposalItem(
        Guid TopicId,
        Guid StudentId,
        Guid SemesterId,
        string StudentCode,
        string StudentName,
        string Major,
        string Cohort,
        string Period,
        string ProjectType,
        string Title,
        string Description,
        TopicStatus Status,
        string ReviewNote,
        bool HasDocument
    );

    public sealed record SupervisedStudentTopicRow(
        Guid StudentId,
        Guid SemesterId,
        string StudentCode,
        string FullName,
        string Major,
        string Cohort,
        string Period,
        string ProjectType,
        string TeamName,
        int TeamMemberCount,
        Guid? TopicId,
        string? TopicTitle,
        TopicStatus? TopicStatus,
        bool IsProposal,
        bool IsWritable
    );

    public sealed class SupervisedTopicsPageViewModel
    {
        public List<SupervisedProposalItem> Proposals { get; set; } = new();
        public List<SupervisedStudentTopicRow> StudentTopics { get; set; } = new();
    }

    [HttpGet("/Lecturer/SupervisedStudents")]
    [HttpGet("/Lecturer/SupervisedStudents/Index")]
    public async Task<IActionResult> Index(
        string? major,
        string? cohort,
        string? period,
        string? projectType,
        string? search,
        CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "supervised-students";
        ViewData["Title"] = "Sinh viên hướng dẫn";
        ViewData["Section"] = "Đồ án & Thực tập";

        var lecturerId = User.GetUserId();

        // 1. Capstone students with personal guidance assignment
        var capstoneRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.Student).ThenInclude(s => s.StudentProfile)
            .Include(r => r.Semester)
            .Include(r => r.CourseClass)
            .Where(r => (r.Semester.Kind == SemesterKind.Internship
                    || r.Semester.CourseName.Contains("chuyên ngành")
                    || r.Semester.CourseName.Contains("tốt nghiệp")
                    || r.Semester.CourseName.Contains("thực tập"))
                && (r.LecturerId == lecturerId
                    || db.TeamMembers.Any(tm => tm.SemesterId == r.SemesterId && tm.StudentId == r.StudentId && tm.Team.Topic != null && tm.Team.Topic.LecturerId == lecturerId)))
            .ToListAsync(cancellationToken);

        var studentIds = capstoneRecords.Select(r => r.StudentId).Distinct().ToList();
        var semesterIds = capstoneRecords.Select(r => r.SemesterId).Distinct().ToList();

        var teamMemberships = await db.TeamMembers.AsNoTracking()
            .Include(tm => tm.Team).ThenInclude(t => t.Topic)
            .Where(tm => semesterIds.Contains(tm.SemesterId) && studentIds.Contains(tm.StudentId))
            .ToListAsync(cancellationToken);

        var list = new List<SupervisedStudentItem>();

        foreach (var r in capstoneRecords)
        {
            var tm = teamMemberships.FirstOrDefault(t => t.SemesterId == r.SemesterId && t.StudentId == r.StudentId);
            var topicTitle = tm?.Team?.Topic?.Title ?? "Chưa đăng ký đề tài";
            var teamName = tm?.Team?.Name ?? "Chưa ghép nhóm";
            var studentCode = r.Student.StudentProfile?.StudentCode ?? r.Student.StudentCode ?? r.Student.UserName ?? "—";
            var courseClassName = r.CourseClass?.Name ?? (string.IsNullOrWhiteSpace(r.CourseClass?.Code) ? "—" : r.CourseClass.Code);
            var periodStr = r.Semester.AcademicYear + " · " + r.Semester.Name;
            var projType = string.IsNullOrWhiteSpace(r.Semester.CourseName) ? "Đồ án tốt nghiệp" : r.Semester.CourseName;

            var status = r.Score.HasValue ? "Đã có điểm" : (tm != null && tm.Team.TopicId != null ? "Đang thực hiện đồ án" : "Đang lập nhóm/đề tài");

            list.Add(new SupervisedStudentItem(
                r.StudentId,
                r.SemesterId,
                studentCode,
                r.Student.FullName,
                r.Student.Email ?? "",
                string.IsNullOrWhiteSpace(r.Semester.Major) ? "Chung" : r.Semester.Major,
                string.IsNullOrWhiteSpace(r.Semester.CohortName) ? "Chung" : r.Semester.CohortName,
                periodStr,
                projType,
                r.Semester.Kind == SemesterKind.Capstone ? "Đồ án" : "Thực tập",
                courseClassName,
                topicTitle,
                teamName,
                status,
                r.Score
            ));
        }

        // 2. Internship placements with personal supervisor assignment
        var internshipPlacements = await db.InternshipPlacements.AsNoTracking()
            .Include(p => p.Student).ThenInclude(s => s.StudentProfile)
            .Include(p => p.Semester)
            .Include(p => p.Company)
            .Include(p => p.Opportunity)
            .Where(p => p.FacultyAdvisorId == lecturerId)
            .ToListAsync(cancellationToken);

        foreach (var p in internshipPlacements)
        {
            var studentCode = p.Student.StudentProfile?.StudentCode ?? p.Student.StudentCode ?? p.Student.UserName ?? "—";
            var periodStr = p.Semester.AcademicYear + " · " + p.Semester.Name;
            var projType = string.IsNullOrWhiteSpace(p.Semester.CourseName) ? "Đồ án thực tập tốt nghiệp" : p.Semester.CourseName;
            var companyInfo = p.Company.Name + (p.Opportunity != null ? " (" + p.Opportunity.Title + ")" : "");
            var status = p.Status == InternshipPlacementStatus.Approved ? "Đang thực tập" : p.Status.ToString();

            list.Add(new SupervisedStudentItem(
                p.StudentId,
                p.SemesterId,
                studentCode,
                p.Student.FullName,
                p.Student.Email ?? "",
                string.IsNullOrWhiteSpace(p.Semester.Major) ? "Chung" : p.Semester.Major,
                string.IsNullOrWhiteSpace(p.Semester.CohortName) ? "Chung" : p.Semester.CohortName,
                periodStr,
                projType,
                "Thực tập",
                "—",
                companyInfo,
                "Cá nhân",
                status,
                null
            ));
        }

        // Distinct list
        var allItems = list
            .GroupBy(x => new { x.StudentId, x.Period, x.ProjectType })
            .Select(g => g.First())
            .ToList();

        // Populate filter dropdown lists
        ViewBag.Majors = allItems.Select(x => x.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allItems.Select(x => x.Cohort).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allItems.Select(x => x.Period).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.ProjectTypes = allItems.Select(x => x.ProjectType).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedProjectType = projectType;
        ViewBag.SelectedSearch = search;

        // Apply filters
        var query = allItems.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(major))
            query = query.Where(x => x.Major.Equals(major.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(cohort))
            query = query.Where(x => x.Cohort.Equals(cohort.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(period))
            query = query.Where(x => x.Period.Equals(period.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(projectType))
            query = query.Where(x => x.ProjectType.Equals(projectType.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.StudentCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var result = query.OrderBy(x => x.FullName).ThenBy(x => x.StudentCode).ToList();
        return View(result);
    }

    [HttpGet("/Lecturer/SupervisedStudents/Topics")]
    public async Task<IActionResult> Topics(
        string? major,
        string? cohort,
        string? period,
        string? projectType,
        string? topicStatus,
        string? search,
        CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "supervised-topics";
        ViewData["Title"] = "Quản lý đề tài sinh viên hướng dẫn";
        ViewData["Section"] = "Đồ án & Thực tập";

        var lecturerId = User.GetUserId();

        var capstoneRecords = await db.SemesterStudentRecords.AsNoTracking()
            .Include(r => r.Student).ThenInclude(s => s.StudentProfile)
            .Include(r => r.Semester)
            .Include(r => r.CourseClass)
            .Where(r => r.Semester.Kind == SemesterKind.Capstone
                && (r.Semester.CourseName.Contains("chuyên ngành")
                    || r.Semester.CourseName.Contains("tốt nghiệp")
                    || r.Semester.CourseName.Contains("thực tập"))
                && (r.LecturerId == lecturerId
                    || r.Semester.LecturerId == lecturerId
                    || db.TeamMembers.Any(tm => tm.SemesterId == r.SemesterId && tm.StudentId == r.StudentId && tm.Team.Topic != null && tm.Team.Topic.LecturerId == lecturerId)))
            .ToListAsync(cancellationToken);

        var studentIds = capstoneRecords.Select(r => r.StudentId).Distinct().ToList();
        var semesterIds = capstoneRecords.Select(r => r.SemesterId).Distinct().ToList();

        var teamMemberships = await db.TeamMembers.AsNoTrackingWithIdentityResolution()
            .Include(tm => tm.Team).ThenInclude(t => t.Topic)
            .Include(tm => tm.Team).ThenInclude(t => t.Members)
            .Where(tm => semesterIds.Contains(tm.SemesterId) && studentIds.Contains(tm.StudentId))
            .ToListAsync(cancellationToken);

        var proposals = await db.Topics.AsNoTracking()
            .Include(t => t.Semester)
            .Where(t => t.ProposedByStudentId != null
                && t.LecturerId == lecturerId
                && semesterIds.Contains(t.SemesterId)
                && studentIds.Contains(t.ProposedByStudentId.Value))
            .OrderByDescending(t => t.Status == TopicStatus.Draft || t.Status == TopicStatus.RevisionRequested)
            .ThenBy(t => t.Title)
            .ToListAsync(cancellationToken);

        var proposerIds = proposals.Select(t => t.ProposedByStudentId!.Value).Distinct().ToList();
        var proposersDict = proposerIds.Count > 0
            ? await db.Users.AsNoTracking()
                .Include(u => u.StudentProfile)
                .Where(u => proposerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, cancellationToken)
            : new Dictionary<Guid, AppUser>();

        var allStudentRows = capstoneRecords
            .GroupBy(r => new { r.StudentId, r.SemesterId })
            .Select(g => g.First())
            .Select(r =>
            {
                var tm = teamMemberships.FirstOrDefault(t => t.SemesterId == r.SemesterId && t.StudentId == r.StudentId);
                var team = tm?.Team;
                var topic = team?.Topic;
                var studentCode = r.Student.StudentProfile?.StudentCode ?? r.Student.StudentCode ?? r.Student.UserName ?? "—";
                var periodStr = r.Semester.AcademicYear + " · " + r.Semester.Name;
                var projType = string.IsNullOrWhiteSpace(r.Semester.CourseName) ? "Đồ án tốt nghiệp" : r.Semester.CourseName;
                var teamName = team?.Name ?? "Cá nhân (chưa tạo nhóm)";
                var memberCount = team?.Members.Count ?? 1;

                return new SupervisedStudentTopicRow(
                    r.StudentId,
                    r.SemesterId,
                    studentCode,
                    r.Student.FullName,
                    string.IsNullOrWhiteSpace(r.Semester.Major) ? "Chung" : r.Semester.Major,
                    string.IsNullOrWhiteSpace(r.Semester.CohortName) ? "Chung" : r.Semester.CohortName,
                    periodStr,
                    projType,
                    teamName,
                    memberCount,
                    topic?.Id,
                    topic?.Title,
                    topic?.Status,
                    topic?.ProposedByStudentId != null,
                    r.Semester.IsActive && !r.Semester.IsArchived
                );
            })
            .ToList();

        var allProposalRows = proposals.Select(t =>
        {
            var stuId = t.ProposedByStudentId!.Value;
            proposersDict.TryGetValue(stuId, out var stu);
            var studentCode = stu?.StudentProfile?.StudentCode ?? stu?.StudentCode ?? stu?.UserName ?? "—";
            var periodStr = t.Semester.AcademicYear + " · " + t.Semester.Name;
            var projType = string.IsNullOrWhiteSpace(t.Semester.CourseName) ? "Đồ án tốt nghiệp" : t.Semester.CourseName;
            return new SupervisedProposalItem(
                t.Id,
                stuId,
                t.SemesterId,
                studentCode,
                stu?.FullName ?? "Sinh viên",
                string.IsNullOrWhiteSpace(t.Semester.Major) ? "Chung" : t.Semester.Major,
                string.IsNullOrWhiteSpace(t.Semester.CohortName) ? "Chung" : t.Semester.CohortName,
                periodStr,
                projType,
                t.Title,
                t.Description,
                t.Status,
                t.ReviewNote,
                !string.IsNullOrWhiteSpace(t.ProposalStoredFileName)
            );
        }).ToList();

        ViewBag.Majors = allStudentRows.Select(x => x.Major).Distinct().OrderBy(x => x).ToList();
        ViewBag.Cohorts = allStudentRows.Select(x => x.Cohort).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.Periods = allStudentRows.Select(x => x.Period).Distinct().OrderByDescending(x => x).ToList();
        ViewBag.ProjectTypes = allStudentRows.Select(x => x.ProjectType).Distinct().OrderBy(x => x).ToList();

        ViewBag.SelectedMajor = major;
        ViewBag.SelectedCohort = cohort;
        ViewBag.SelectedPeriod = period;
        ViewBag.SelectedProjectType = projectType;
        ViewBag.SelectedTopicStatus = topicStatus;
        ViewBag.SelectedSearch = search;

        var filteredStudents = allStudentRows.AsEnumerable();
        var filteredProposals = allProposalRows.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(major))
        {
            var m = major.Trim();
            filteredStudents = filteredStudents.Where(x => x.Major.Equals(m, StringComparison.OrdinalIgnoreCase));
            filteredProposals = filteredProposals.Where(x => x.Major.Equals(m, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(cohort))
        {
            var c = cohort.Trim();
            filteredStudents = filteredStudents.Where(x => x.Cohort.Equals(c, StringComparison.OrdinalIgnoreCase));
            filteredProposals = filteredProposals.Where(x => x.Cohort.Equals(c, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(period))
        {
            var p = period.Trim();
            filteredStudents = filteredStudents.Where(x => x.Period.Equals(p, StringComparison.OrdinalIgnoreCase));
            filteredProposals = filteredProposals.Where(x => x.Period.Equals(p, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(projectType))
        {
            var pt = projectType.Trim();
            filteredStudents = filteredStudents.Where(x => x.ProjectType.Equals(pt, StringComparison.OrdinalIgnoreCase));
            filteredProposals = filteredProposals.Where(x => x.ProjectType.Equals(pt, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(topicStatus))
        {
            filteredStudents = topicStatus switch
            {
                "unassigned" => filteredStudents.Where(x => x.TopicId == null),
                "assigned" => filteredStudents.Where(x => x.TopicId != null),
                _ => filteredStudents
            };
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filteredStudents = filteredStudents.Where(x => x.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.StudentCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (x.TopicTitle?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
            filteredProposals = filteredProposals.Where(x => x.StudentName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.StudentCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || x.Title.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var vm = new SupervisedTopicsPageViewModel
        {
            Proposals = filteredProposals.ToList(),
            StudentTopics = filteredStudents.OrderBy(x => x.TopicId != null).ThenBy(x => x.FullName).ToList()
        };
        return View(vm);
    }

    [HttpPost("/Lecturer/SupervisedStudents/ApproveProposal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveProposal(Guid id, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var topic = await db.Topics.FirstOrDefaultAsync(t => t.Id == id && t.LecturerId == lecturerId, cancellationToken);
        if (topic is null || topic.ProposedByStudentId is null)
        {
            TempData["Error"] = "Không tìm thấy đề tài do sinh viên đề xuất.";
            return RedirectToAction(nameof(Topics));
        }

        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.Id == topic.SemesterId, cancellationToken);
        if (semester is null || !semester.IsActive || semester.IsArchived)
        {
            TempData["Error"] = "Đợt đã đóng; không thể duyệt đề tài.";
            return RedirectToAction(nameof(Topics));
        }

        var studentId = topic.ProposedByStudentId.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);

        if (topic.Status == TopicStatus.Closed)
        {
            TempData["Error"] = "Đề tài này đã được duyệt và giao trước đó.";
            return RedirectToAction(nameof(Topics));
        }

        var duplicateExists = await db.Topics.AnyAsync(t =>
            t.Id != topic.Id
            && t.SemesterId == topic.SemesterId
            && t.Status == TopicStatus.Closed
            && t.Title.ToLower() == topic.Title.ToLower(), cancellationToken);
        if (duplicateExists)
        {
            TempData["Error"] = "Tên đề tài này đã trùng với một đề tài khác đang thực hiện trong đợt.";
            return RedirectToAction(nameof(Topics));
        }

        var membership = await db.TeamMembers.Include(m => m.Team)
            .FirstOrDefaultAsync(m => m.SemesterId == topic.SemesterId && m.StudentId == studentId, cancellationToken);

        if (membership?.Team != null && membership.Team.TopicId.HasValue && membership.Team.TopicId != topic.Id
            && await db.Submissions.AnyAsync(s => s.TeamId == membership.Team.Id, cancellationToken))
        {
            TempData["Error"] = "Sinh viên/nhóm đã có bài nộp cho đề tài trước đó; không thể thay đổi.";
            return RedirectToAction(nameof(Topics));
        }

        topic.Status = TopicStatus.Closed;
        topic.MaxTeams = 1;
        topic.CurrentTeams = 1;
        topic.ReviewNote = "";

        string assignedTargetName;
        if (membership?.Team != null)
        {
            membership.Team.TopicId = topic.Id;
            assignedTargetName = membership.Team.Name;
        }
        else
        {
            var student = await db.Users.FindAsync([studentId], cancellationToken);
            var teamName = $"Cá nhân · {student?.FullName ?? "Sinh viên"}";
            var team = new Team
            {
                Id = Guid.NewGuid(),
                SemesterId = topic.SemesterId,
                TopicId = topic.Id,
                LeaderId = studentId,
                Name = teamName,
                InviteCode = InviteCodes.New(),
                CreatedAt = DateTimeOffset.UtcNow,
                FormationMode = TeamFormationMode.StudentSelected
            };
            team.Members.Add(new TeamMember { TeamId = team.Id, StudentId = studentId, SemesterId = topic.SemesterId, JoinedAt = DateTimeOffset.UtcNow });
            db.Teams.Add(team);
            assignedTargetName = teamName;
        }

        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(),
            UserId = studentId,
            SemesterId = topic.SemesterId,
            Title = "Đề tài đề xuất đã được giảng viên chấp nhận",
            Body = $"Giảng viên đã chấp nhận đề tài “{topic.Title}” cho {assignedTargetName}.",
            Link = "/Student/Topics",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = $"Đã chấp nhận đề tài “{topic.Title}” và gán riêng cho {assignedTargetName}.";
        return RedirectToAction(nameof(Topics));
    }

    [HttpPost("/Lecturer/SupervisedStudents/RejectProposal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectProposal(Guid id, string reviewNote, string? actionType, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var topic = await db.Topics.FirstOrDefaultAsync(t => t.Id == id && t.LecturerId == lecturerId, cancellationToken);
        if (topic is null || topic.ProposedByStudentId is null)
        {
            TempData["Error"] = "Không tìm thấy đề tài do sinh viên đề xuất.";
            return RedirectToAction(nameof(Topics));
        }

        if (string.IsNullOrWhiteSpace(reviewNote))
        {
            TempData["Error"] = "Vui lòng nhập lý do hoặc nội dung góp ý.";
            return RedirectToAction(nameof(Topics));
        }

        var isRevision = actionType == "revision";
        topic.Status = isRevision ? TopicStatus.RevisionRequested : TopicStatus.Rejected;
        topic.ReviewNote = reviewNote.Trim();

        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(),
            UserId = topic.ProposedByStudentId.Value,
            SemesterId = topic.SemesterId,
            Title = isRevision ? "Giảng viên yêu cầu chỉnh sửa đề tài đề xuất" : "Đề tài đề xuất không được chấp nhận",
            Body = $"Đề tài “{topic.Title}”: {topic.ReviewNote}",
            Link = "/Student/Topics",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = isRevision ? "Đã gửi yêu cầu chỉnh sửa đề tài." : "Đã từ chối đề tài đề xuất.";
        return RedirectToAction(nameof(Topics));
    }

    [HttpGet("/Lecturer/SupervisedStudents/Details")]
    public async Task<IActionResult> Details(Guid studentId, Guid semesterId, CancellationToken cancellationToken)
    {
        ViewData["Nav"] = "supervised-students";
        ViewData["Title"] = "Hồ sơ hướng dẫn sinh viên";
        ViewData["Section"] = "Đồ án & Thực tập";

        var lecturerId = User.GetUserId();

        var student = await db.Users
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.Id == studentId, cancellationToken);

        if (student == null)
            return NotFound("Không tìm thấy sinh viên.");

        var semester = await db.Semesters
            .FirstOrDefaultAsync(s => s.Id == semesterId, cancellationToken);

        if (semester == null)
            return NotFound("Không tìm thấy học kỳ/đợt đồ án.");

        var record = await db.SemesterStudentRecords
            .Include(r => r.CourseClass)
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);

        var placement = await db.InternshipPlacements
            .Include(p => p.Company)
            .Include(p => p.Opportunity)
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.SemesterId == semesterId, cancellationToken);

        var teamMember = await db.TeamMembers
            .Include(tm => tm.Team).ThenInclude(t => t.Topic).ThenInclude(tp => tp!.Lecturer)
            .Include(tm => tm.Team).ThenInclude(t => t.Members).ThenInclude(m => m.Student)
            .FirstOrDefaultAsync(tm => tm.SemesterId == semesterId && tm.StudentId == studentId, cancellationToken);

        var isAuthorized = (record != null && record.LecturerId == lecturerId)
            || (record?.CourseClass?.LecturerId == lecturerId)
            || (record != null && semester.LecturerId == lecturerId)
            || (placement != null && placement.FacultyAdvisorId == lecturerId)
            || (teamMember?.Team?.Topic?.LecturerId == lecturerId);

        if (!isAuthorized)
        {
            TempData["Error"] = "Bạn không có quyền quản lý sinh viên này.";
            return RedirectToAction(nameof(Index));
        }

        var team = teamMember?.Team;
        var topic = team?.Topic;
        var studentCourseClassId = record?.CourseClassId;

        // Guidance Meetings
        var meetings = team != null
            ? await db.GuidanceMeetings.AsNoTracking()
                .Include(m => m.RequestedBy)
                .Include(m => m.ReviewedBy)
                .Where(m => m.TeamId == team.Id)
                .OrderByDescending(m => m.StartsAt)
                .ToListAsync(cancellationToken)
            : new List<GuidanceMeeting>();

        // Milestones
        var milestones = await db.Milestones.AsNoTracking()
            .Where(m => m.SemesterId == semesterId)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.DueAt)
            .ToListAsync(cancellationToken);

        // Submissions
        var submissions = team != null
            ? await db.Submissions.AsNoTracking()
                .Include(s => s.Milestone)
                .Include(s => s.SubmittedBy)
                .Include(s => s.FeedbackBy)
                .Include(s => s.Comments).ThenInclude(c => c.Author)
                .Where(s => s.TeamId == team.Id)
                .OrderByDescending(s => s.SubmittedAt)
                .ToListAsync(cancellationToken)
            : new List<Submission>();

        // Rubric & Existing Advisor Evaluation
        var rubric = await db.Rubrics.AsNoTracking()
            .Include(r => r.Criteria).ThenInclude(c => c.Levels)
            .FirstOrDefaultAsync(r => r.IsPublished
                && (r.Purpose == RubricPurpose.Capstone || r.Purpose == RubricPurpose.InternshipFaculty), cancellationToken);

        Evaluation? evaluation = null;
        if (team != null && rubric != null)
        {
            evaluation = await db.Evaluations.AsNoTracking()
                .Include(e => e.Grades).ThenInclude(g => g.Criterion)
                .FirstOrDefaultAsync(e => e.TeamId == team.Id && e.LecturerId == lecturerId && e.Kind == EvaluationKind.Advisor, cancellationToken);
        }

        var vm = new SupervisedStudentDetailsViewModel
        {
            StudentId = studentId,
            SemesterId = semesterId,
            Student = student,
            Semester = semester,
            Record = record,
            Placement = placement,
            Team = team,
            Topic = topic,
            GuidanceMeetings = meetings,
            Milestones = milestones,
            Submissions = submissions,
            Rubric = rubric,
            Evaluation = evaluation,
            CurrentScore = record?.Score ?? evaluation?.TotalScore,
            AvailableTopics = semester.Kind == SemesterKind.Capstone && studentCourseClassId.HasValue
                ? await db.Topics.AsNoTracking().Include(t => t.Teams)
                    .Where(t => t.SemesterId == semesterId && t.LecturerId == lecturerId && t.ProposedByStudentId == null
                        && t.CourseClassId == studentCourseClassId.Value && t.Status == TopicStatus.Open
                        && ((topic != null && t.Id == topic.Id) || t.Teams.Count == 0))
                    .OrderBy(t => t.Title).ToListAsync(cancellationToken)
                : new List<Topic>(),
            CanManageTopic = semester.Kind == SemesterKind.Capstone && placement is null,
            CanCreateIndividualTopic = semester.Kind == SemesterKind.Capstone && placement is null
                && semester.IsActive && !semester.IsArchived && record?.CourseClassId.HasValue == true
                && (record.LecturerId == lecturerId || record.CourseClass?.LecturerId == lecturerId || semester.LecturerId == lecturerId),
            CanEditAssignedTopic = topic is not null && semester.IsActive && !semester.IsArchived
                && team?.Members.Count == 1 && submissions.Count == 0
                && (topic.LecturerId == lecturerId || record?.LecturerId == lecturerId || record?.CourseClass?.LecturerId == lecturerId)
        };

        return View(vm);
    }

    [HttpPost("/Lecturer/SupervisedStudents/CreateIndividualTopic")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIndividualTopic(
        Guid studentId,
        Guid semesterId,
        string title,
        string? description,
        CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        title = title?.Trim() ?? "";
        description = description?.Trim() ?? "";
        var record = await db.SemesterStudentRecords.Include(r => r.CourseClass)
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);
        var semester = await db.Semesters.FirstOrDefaultAsync(s => s.Id == semesterId && s.Kind == SemesterKind.Capstone
            && s.IsActive && !s.IsArchived, cancellationToken);
        var placementExists = await db.InternshipPlacements.AnyAsync(p => p.StudentId == studentId && p.SemesterId == semesterId, cancellationToken);
        var authorized = record is not null && semester is not null && !placementExists
            && record.CourseClassId.HasValue
            && (record.LecturerId == lecturerId || record.CourseClass?.LecturerId == lecturerId || semester.LecturerId == lecturerId);
        if (!authorized)
        {
            TempData["Error"] = "Chỉ giảng viên được phân công mới có thể tạo đề tài cho sinh viên trong lớp học phần.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        if (title.Length is < 3 or > 250 || description.Length > 5000)
        {
            TempData["Error"] = "Tên đề tài cần từ 3 đến 250 ký tự; mô tả tối đa 5.000 ký tự.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var membership = await db.TeamMembers.Include(m => m.Team).ThenInclude(t => t!.Members)
            .FirstOrDefaultAsync(m => m.StudentId == studentId && m.SemesterId == semesterId, cancellationToken);
        if (membership?.Team is { Members.Count: > 1 })
        {
            TempData["Error"] = "Sinh viên đang thuộc nhóm nhiều thành viên. Hãy quản lý đề tài tại trang Lớp học phần.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        var team = membership?.Team;
        if (team is null)
        {
            var student = await db.Users.FindAsync([studentId], cancellationToken);
            team = new Team
            {
                Id = Guid.NewGuid(), SemesterId = semesterId, Name = $"Cá nhân · {student?.FullName ?? "Sinh viên"}",
                LeaderId = studentId, InviteCode = InviteCodes.New(), CreatedAt = DateTimeOffset.UtcNow,
                FormationMode = TeamFormationMode.LecturerManual
            };
            db.Teams.Add(team);
            db.TeamMembers.Add(new TeamMember { TeamId = team.Id, SemesterId = semesterId, StudentId = studentId, JoinedAt = DateTimeOffset.UtcNow });
        }
        if (team.TopicId.HasValue && await db.Submissions.AnyAsync(s => s.TeamId == team.Id, cancellationToken))
        {
            TempData["Error"] = "Sinh viên đã có bài nộp. Không thể thay đề tài để bảo toàn lịch sử báo cáo.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        if (await db.Topics.AnyAsync(t => (t.CourseClassId == record!.CourseClassId || (t.SemesterId == semesterId && t.LecturerId == lecturerId)) && t.Title.ToLower() == title.ToLower(), cancellationToken))
        {
            TempData["Error"] = "Đề tài này đã trùng tên trong đợt hoặc lớp học phần. Mỗi đề tài chỉ được giao cho 1 sinh viên/nhóm.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var oldTopicId = team.TopicId;
        var newTopic = new Topic
        {
            Id = Guid.NewGuid(), Title = title, Description = description, LecturerId = lecturerId,
            SemesterId = semesterId, CourseClassId = record!.CourseClassId, MaxTeams = 1,
            CurrentTeams = 1, MinMembersPerTeam = 1, MaxMembersPerTeam = 1,
            IsTeamSizeFixed = true, Status = TopicStatus.Closed
        };
        team.TopicId = newTopic.Id;
        team.Topic = newTopic;
        newTopic.Teams.Add(team);
        if (oldTopicId.HasValue)
        {
            var oldTopic = await db.Topics.FirstOrDefaultAsync(t => t.Id == oldTopicId.Value, cancellationToken);
            if (oldTopic is not null)
                oldTopic.CurrentTeams = Math.Max(0, await db.Teams.CountAsync(t => t.TopicId == oldTopic.Id, cancellationToken) - 1);
        }
        if (record.LecturerId is null) record.LecturerId = lecturerId;
        db.Topics.Add(newTopic);
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(), UserId = studentId, SemesterId = semesterId,
            Title = "Giảng viên đã giao đề tài", Body = $"Đề tài “{newTopic.Title}” đã được giao cho bạn.",
            Link = "/Student/Topics", CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = "Đã tạo và giao đề tài riêng cho sinh viên.";
        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }

    [HttpPost("/Lecturer/SupervisedStudents/UpdateAssignedTopic")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAssignedTopic(Guid studentId, Guid semesterId, Guid topicId, string title, string? description, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var semesterWritable = await db.Semesters.AnyAsync(s => s.Id == semesterId && s.IsActive && !s.IsArchived, cancellationToken);
        title = title?.Trim() ?? "";
        description = description?.Trim() ?? "";
        var record = await db.SemesterStudentRecords.Include(r => r.CourseClass)
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);
        var courseClassId = record?.CourseClassId;
        var topic = await db.Topics.FirstOrDefaultAsync(t => t.Id == topicId && t.SemesterId == semesterId
            && t.CourseClassId == courseClassId, cancellationToken);
        var team = await db.Teams.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.SemesterId == semesterId && t.TopicId == topicId && t.Members.Any(m => m.StudentId == studentId), cancellationToken);
        var authorized = topic is not null && team?.Members.Count == 1
            && (topic.LecturerId == lecturerId || record?.LecturerId == lecturerId || record?.CourseClass?.LecturerId == lecturerId);
        if (!semesterWritable || !authorized || await db.Submissions.AnyAsync(s => s.TeamId == team!.Id, cancellationToken))
        {
            TempData["Error"] = "Không thể sửa đề tài này. Kiểm tra phân công hoặc bài nộp đã tồn tại.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        if (title.Length is < 3 or > 250 || description.Length > 5000)
        {
            TempData["Error"] = "Tên đề tài cần từ 3 đến 250 ký tự; mô tả tối đa 5.000 ký tự.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        if (await db.Topics.AnyAsync(t => t.CourseClassId == topic!.CourseClassId && t.Id != topicId
            && t.Title.ToLower() == title.ToLower(), cancellationToken))
        {
            TempData["Error"] = "Lớp học phần đã có đề tài trùng tên.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        topic!.Title = title;
        topic.Description = description;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã cập nhật đề tài.";
        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }

    [HttpPost("/Lecturer/SupervisedStudents/RemoveAssignedTopic")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAssignedTopic(Guid studentId, Guid semesterId, Guid topicId, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var semesterWritable = await db.Semesters.AnyAsync(s => s.Id == semesterId && s.IsActive && !s.IsArchived, cancellationToken);
        var record = await db.SemesterStudentRecords.Include(r => r.CourseClass)
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);
        var topic = await db.Topics.FirstOrDefaultAsync(t => t.Id == topicId && t.SemesterId == semesterId, cancellationToken);
        var team = await db.Teams.Include(t => t.Members)
            .FirstOrDefaultAsync(t => t.SemesterId == semesterId && t.TopicId == topicId && t.Members.Any(m => m.StudentId == studentId), cancellationToken);
        var authorized = topic is not null && team?.Members.Count == 1
            && (topic.LecturerId == lecturerId || record?.LecturerId == lecturerId || record?.CourseClass?.LecturerId == lecturerId);
        if (!semesterWritable || !authorized || await db.Submissions.AnyAsync(s => s.TeamId == team!.Id, cancellationToken))
        {
            TempData["Error"] = "Không thể gỡ đề tài. Nếu đã có bài nộp, hãy giữ nguyên đề tài để bảo toàn tiến độ.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }
        team!.TopicId = null;
        topic!.CurrentTeams = Math.Max(0, await db.Teams.CountAsync(t => t.TopicId == topicId, cancellationToken) - 1);
        await db.SaveChangesAsync(cancellationToken);
        TempData["Status"] = "Đã gỡ đề tài khỏi sinh viên; thông tin đề tài vẫn được lưu trong lớp học phần.";
        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }

    [HttpPost("/Lecturer/SupervisedStudents/AssignTopic")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignTopic(Guid studentId, Guid semesterId, Guid topicId, CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();
        var record = await db.SemesterStudentRecords.FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);
        var placement = await db.InternshipPlacements.FirstOrDefaultAsync(p => p.StudentId == studentId && p.SemesterId == semesterId, cancellationToken);
        var membership = await db.TeamMembers.Include(m => m.Team).ThenInclude(t => t!.Members)
            .FirstOrDefaultAsync(m => m.StudentId == studentId && m.SemesterId == semesterId, cancellationToken);
        var authorized = record?.LecturerId == lecturerId || placement?.FacultyAdvisorId == lecturerId
            || membership?.Team?.Topic?.LecturerId == lecturerId;
        if (!authorized || placement is not null)
        {
            TempData["Error"] = "Bạn không có quyền gán đề tài cho sinh viên này.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.Id == semesterId
            && s.Kind == SemesterKind.Capstone && s.IsActive && !s.IsArchived, cancellationToken);
        if (semester is null)
        {
            TempData["Error"] = "Học phần đã đóng hoặc không nhận đồ án; không thể giao đề tài.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var selectedTopic = await db.Topics.FromSqlInterpolated($"SELECT * FROM [Topics] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [Id] = {topicId}")
            .FirstOrDefaultAsync(t => t.SemesterId == semesterId && t.LecturerId == lecturerId && t.ProposedByStudentId == null, cancellationToken);
        if (selectedTopic is null || selectedTopic.Status != TopicStatus.Open || selectedTopic.CourseClassId != record?.CourseClassId)
        {
            TempData["Error"] = "Đề tài không còn mở hoặc không thuộc học phần này.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        if (membership?.Team is { Members.Count: > 1 })
        {
            TempData["Error"] = "Sinh viên đang thuộc nhóm nhiều thành viên. Không thể gán đề tài hướng dẫn cá nhân vào nhóm đó.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var team = membership?.Team;
        if (team is null)
        {
            var student = await db.Users.FindAsync([studentId], cancellationToken);
            team = new Team
            {
                Id = Guid.NewGuid(), SemesterId = semesterId, Name = $"Nhóm {student?.FullName ?? "SV"}",
                LeaderId = studentId, InviteCode = InviteCodes.New(), CreatedAt = DateTimeOffset.UtcNow,
                FormationMode = TeamFormationMode.LecturerManual
            };
            db.Teams.Add(team);
            db.TeamMembers.Add(new TeamMember { TeamId = team.Id, SemesterId = semesterId, StudentId = studentId, JoinedAt = DateTimeOffset.UtcNow });
        }

        var oldTopicId = team.TopicId;
        if (oldTopicId != selectedTopic.Id && await db.Submissions.AnyAsync(s => s.TeamId == team.Id, cancellationToken))
        {
            TempData["Error"] = "Đã có bài nộp; không thể đổi đề tài để giữ nguyên lịch sử tiến độ.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var actualCount = await db.Teams.CountAsync(t => t.TopicId == selectedTopic.Id, cancellationToken);
        if (oldTopicId != selectedTopic.Id && actualCount >= 1)
        {
            TempData["Error"] = "Đề tài này đã có sinh viên hoặc nhóm khác thực hiện. Mỗi đề tài chỉ do 1 sinh viên hoặc 1 nhóm thực hiện.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        if (oldTopicId != selectedTopic.Id)
        {
            team.TopicId = selectedTopic.Id;
            selectedTopic.MaxTeams = 1;
            selectedTopic.CurrentTeams = actualCount + 1;
            if (oldTopicId.HasValue)
            {
                var oldTopic = await db.Topics.FirstOrDefaultAsync(t => t.Id == oldTopicId.Value, cancellationToken);
                if (oldTopic is not null) oldTopic.CurrentTeams = Math.Max(0, await db.Teams.CountAsync(t => t.TopicId == oldTopic.Id, cancellationToken) - 1);
            }
            if (record is not null && record.LecturerId is null) record.LecturerId = lecturerId;
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        TempData["Status"] = "Đã gán đề tài cho sinh viên hướng dẫn.";
        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }

    [HttpPost("/Lecturer/SupervisedStudents/ReviewMilestone")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewMilestone(
        Guid submissionId,
        Guid studentId,
        Guid semesterId,
        string feedback,
        string actionType,
        CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();

        var submission = await db.Submissions
            .Include(s => s.Milestone)
            .Include(s => s.Team).ThenInclude(t => t.Topic)
            .Include(s => s.Team).ThenInclude(t => t.Semester)
            .FirstOrDefaultAsync(s => s.Id == submissionId, cancellationToken);

        if (submission == null)
        {
            TempData["Error"] = "Không tìm thấy bài nộp.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var isAuthorized = submission.Team.Topic?.LecturerId == lecturerId
            || submission.Team.Semester.LecturerId == lecturerId
            || await db.SemesterStudentRecords.AnyAsync(r =>
                r.SemesterId == submission.Team.SemesterId
                && r.StudentId == studentId
                && (r.LecturerId == lecturerId || (r.CourseClass != null && r.CourseClass.LecturerId == lecturerId)), cancellationToken);

        if (!isAuthorized)
        {
            return Forbid();
        }

        submission.Feedback = feedback?.Trim() ?? "";
        submission.FeedbackById = lecturerId;
        submission.FeedbackAt = DateTimeOffset.UtcNow;

        var isRevision = actionType == "revision";
        var commentPrefix = isRevision ? "⚠️ [Yêu cầu chỉnh sửa / nộp lại]: " : "✅ [Xác nhận hoàn thành]: ";

        submission.Comments.Add(new SubmissionComment
        {
            Id = Guid.NewGuid(),
            SubmissionId = submission.Id,
            AuthorId = lecturerId,
            Body = commentPrefix + submission.Feedback,
            CreatedAt = DateTimeOffset.UtcNow
        });

        // Add notification for the student
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(),
            UserId = studentId,
            SemesterId = semesterId,
            Title = isRevision ? "Yêu cầu chỉnh sửa bài nộp" : "Bài nộp đã được xác nhận hoàn thành",
            Body = $"Giảng viên hướng dẫn đã nhận xét mốc '{submission.Milestone.Title}': {submission.Feedback}",
            Link = "/Student/Submissions",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);

        TempData["Status"] = isRevision
            ? "Đã gửi nhận xét và yêu cầu sinh viên chỉnh sửa/nộp lại."
            : "Đã xác nhận hoàn thành mốc nộp bài của sinh viên.";

        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }

    [HttpPost("/Lecturer/SupervisedStudents/SaveAdvisorGrade")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAdvisorGrade(
        Guid studentId,
        Guid semesterId,
        Guid rubricId,
        decimal totalScore,
        string comment,
        CancellationToken cancellationToken)
    {
        var lecturerId = User.GetUserId();

        var teamMember = await db.TeamMembers
            .Include(tm => tm.Team)
            .FirstOrDefaultAsync(tm => tm.SemesterId == semesterId && tm.StudentId == studentId, cancellationToken);

        Team team;
        if (teamMember?.Team != null)
        {
            team = teamMember.Team;
        }
        else
        {
            // Auto create an individual team for this student if missing
            var student = await db.Users.FindAsync([studentId], cancellationToken);
            team = new Team
            {
                Id = Guid.NewGuid(),
                SemesterId = semesterId,
                Name = $"Nhóm {student?.FullName ?? "SV"}",
                LeaderId = studentId,
                InviteCode = InviteCodes.New(),
                CreatedAt = DateTimeOffset.UtcNow,
                FormationMode = TeamFormationMode.LecturerManual
            };
            db.Teams.Add(team);
            db.TeamMembers.Add(new TeamMember
            {
                TeamId = team.Id,
                SemesterId = semesterId,
                StudentId = studentId,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        var rubric = await db.Rubrics.Include(r => r.Criteria)
            .FirstOrDefaultAsync(r => r.Id == rubricId, cancellationToken);

        if (rubric == null)
        {
            TempData["Error"] = "Không tìm thấy Rubric chấm điểm.";
            return RedirectToAction(nameof(Details), new { studentId, semesterId });
        }

        var eval = await db.Evaluations
            .Include(e => e.Grades)
            .FirstOrDefaultAsync(e => e.TeamId == team.Id && e.LecturerId == lecturerId && e.Kind == EvaluationKind.Advisor, cancellationToken);

        if (eval == null)
        {
            eval = new Evaluation
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                LecturerId = lecturerId,
                RubricId = rubricId,
                RubricVersion = rubric.Version,
                Kind = EvaluationKind.Advisor,
                EvaluatedAt = DateTimeOffset.UtcNow,
                TotalScore = Math.Clamp(totalScore, 0m, 10m),
                IsPublished = true
            };
            db.Evaluations.Add(eval);
        }
        else
        {
            eval.TotalScore = Math.Clamp(totalScore, 0m, 10m);
            eval.EvaluatedAt = DateTimeOffset.UtcNow;
            eval.IsPublished = true;
        }

        // Update SemesterStudentRecord
        var record = await db.SemesterStudentRecords
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == semesterId, cancellationToken);
        if (record != null)
        {
            record.Score = eval.TotalScore;
            record.UpdatedAt = DateTimeOffset.UtcNow;
            if (!string.IsNullOrWhiteSpace(comment))
            {
                record.Note = comment.Trim();
            }
        }

        // Notification
        db.AppNotifications.Add(new AppNotification
        {
            Id = Guid.NewGuid(),
            UserId = studentId,
            SemesterId = semesterId,
            Title = "Điểm đánh giá của Giảng viên hướng dẫn",
            Body = $"Giảng viên hướng dẫn đã nhập điểm đồ án của bạn: {eval.TotalScore:0.0} điểm. Nhận xét: {comment}",
            Link = "/Student/Grades",
            CreatedAt = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);

        TempData["Status"] = $"Đã lưu điểm hướng dẫn ({eval.TotalScore:0.0} điểm) thành công.";
        return RedirectToAction(nameof(Details), new { studentId, semesterId });
    }
}
