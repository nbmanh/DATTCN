using System.Data;

using Microsoft.AspNetCore.Authorization;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.Mvc.Rendering;

using Microsoft.EntityFrameworkCore;

using ProjectHub.Web.Data;

using ProjectHub.Web.Infrastructure;

using ProjectHub.Web.Models.Entities;

using ProjectHub.Web.Services;

using ProjectHub.Web.ViewModels;



namespace ProjectHub.Web.Areas.Student.Controllers;



[Area("Student")]

[Authorize(Roles = "Student")]

public sealed class TeamsController(AppDbContext db, SemesterEligibilityService eligibility) : Controller

{

    public async Task<IActionResult> Index(Guid? semesterId, CancellationToken cancellationToken)

    {

        SetPage("Nhóm của tôi");

        var studentId = User.GetUserId();

        var now = DateTimeOffset.UtcNow;

        var semesters = await db.Semesters.AsNoTracking().Where(item => item.Kind == SemesterKind.Capstone

                && ((item.IsActive && !item.IsArchived)

                    || db.TeamMembers.Any(member => member.SemesterId == item.Id && member.StudentId == studentId)

                    || db.SemesterStudentRecords.Any(record => record.SemesterId == item.Id && record.StudentId == studentId)))

            .OrderByDescending(item => item.RegistrationClosesAt).ThenBy(item => item.CourseName).ToListAsync(cancellationToken);

        if (semesters.Count == 0)

            return View("NoSemester");



        var semesterIds = semesters.Select(item => item.Id).ToArray();

        var myRecords = await db.SemesterStudentRecords.AsNoTracking()

            .Include(r => r.CourseClass)

            .Include(r => r.Lecturer)

            .Where(r => r.StudentId == studentId && semesterIds.Contains(r.SemesterId))

            .ToDictionaryAsync(r => r.SemesterId, cancellationToken);



        var myTeams = await db.Teams.AsNoTracking()

            .Include(item => item.Topic)

            .Include(item => item.Semester)

            .Include(item => item.Leader).ThenInclude(u => u.StudentProfile)

            .Include(item => item.Members).ThenInclude(item => item.Student).ThenInclude(u => u.StudentProfile)

            .Where(item => semesterIds.Contains(item.SemesterId) && item.Semester.Kind == SemesterKind.Capstone

                && item.Members.Any(member => member.StudentId == studentId))

            .ToDictionaryAsync(item => item.SemesterId, cancellationToken);



        var courseItems = new List<StudentCourseTeamItem>();

        foreach (var sem in semesters)

        {

            myRecords.TryGetValue(sem.Id, out var rec);

            myTeams.TryGetValue(sem.Id, out var tm);

            var canManage = sem.IsActive && !sem.IsArchived

                && sem.RegistrationOpensAt <= now && sem.RegistrationClosesAt >= now

                && await eligibility.IsEligibleAsync(studentId, sem, cancellationToken);

            var minTeamSize = rec?.CourseClass?.MinTeamSize is { } m && m >= 1 ? m : 2;

            var maxTeamSize = rec?.CourseClass?.MaxTeamSize is { } mx && mx >= minTeamSize ? mx : 3;

            var isFixed = rec?.CourseClass?.IsTeamSizeFixed ?? false;

            var allowSolo = !sem.AllowsGroups() || (rec?.AllowSolo == true)

                || (rec?.CourseClass?.AllowSolo == true)

                || (isFixed && maxTeamSize == 1)

                || (!isFixed && minTeamSize <= 1);



            courseItems.Add(new StudentCourseTeamItem(

                sem,

                rec?.CourseClass,

                rec?.Lecturer,

                tm,

                canManage,

                minTeamSize,

                maxTeamSize,

                isFixed,

                allowSolo));

        }



        var activeSelectedSemesterId = semesterId ?? (courseItems.FirstOrDefault(c => c.Team != null)?.Semester.Id ?? courseItems[0].Semester.Id);



        var model = new StudentTeamsPageViewModel

        {

            SelectedSemesterId = activeSelectedSemesterId,

            CourseTeams = courseItems

        };



        return View(model);

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> CreateSolo(Guid semesterId, CancellationToken cancellationToken)

    {

        var studentId = User.GetUserId();

        var now = DateTimeOffset.UtcNow;

        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == semesterId && item.IsActive && !item.IsArchived

            && item.Kind == SemesterKind.Capstone && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now, cancellationToken);

        if (semester is null)

        {

            TempData["Error"] = "Đợt đồ án không trong thời gian đăng ký.";

            return RedirectToAction(nameof(Index), new { semesterId });

        }

        if (!await eligibility.IsEligibleAsync(studentId, semester, cancellationToken))

        {

            TempData["Error"] = "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách của môn đồ án này.";

            return RedirectToAction(nameof(Index), new { semesterId });

        }



        var record = await db.SemesterStudentRecords

            .Include(r => r.CourseClass)

            .FirstOrDefaultAsync(r => r.SemesterId == semester.Id && r.StudentId == studentId, cancellationToken);



        var cc = record?.CourseClass;

        var allowSolo = (record?.AllowSolo == true)

            || (cc?.AllowSolo == true)

            || (cc != null && cc.IsTeamSizeFixed && cc.MaxTeamSize == 1)

            || (cc != null && !cc.IsTeamSizeFixed && cc.MinTeamSize <= 1);



        if (semester.AllowsGroups() && !allowSolo)

        {

            TempData["Error"] = "Lớp học phần này quy định thực hiện đồ án theo nhóm.";

            return RedirectToAction(nameof(Index), new { semesterId });

        }



        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try

        {

            if (await db.TeamMembers.AnyAsync(item => item.StudentId == studentId && item.SemesterId == semester.Id, cancellationToken))

            {

                await transaction.RollbackAsync(cancellationToken);

                TempData["Error"] = "Bạn đã có nhóm trong môn đồ án này.";

                return RedirectToAction(nameof(Index), new { semesterId });

            }



            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == studentId, cancellationToken);

            var fullName = user?.FullName ?? "Sinh viên";



            var team = new Team

            {

                Id = Guid.NewGuid(),

                Name = $"{fullName} (Cá nhân)",

                InviteCode = InviteCodes.New(),

                SemesterId = semester.Id,

                LeaderId = studentId,

                FormationMode = TeamFormationMode.StudentSelected,

                CreatedAt = DateTimeOffset.UtcNow

            };

            db.Teams.Add(team);

            db.TeamMembers.Add(new TeamMember

            {

                TeamId = team.Id,

                StudentId = studentId,

                SemesterId = semester.Id,

                JoinedAt = DateTimeOffset.UtcNow

            });

            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);



            TempData["Status"] = $"Đã đăng ký đồ án cá nhân cho học phần {semester.CourseName}.";

            return RedirectToAction(nameof(Index), new { semesterId });

        }

        catch (DbUpdateException)

        {

            await transaction.RollbackAsync(cancellationToken);

            TempData["Error"] = "Yêu cầu đăng ký bị trùng lặp hoặc đã được tạo. Vui lòng tải lại trang.";

            return RedirectToAction(nameof(Index), new { semesterId });

        }

    }



    [HttpGet]

    public async Task<IActionResult> Create(Guid? semesterId, CancellationToken cancellationToken)

    {

        SetPage("Tạo nhóm");

        await PopulateCoursesAsync(cancellationToken);

        return View(new TeamFormViewModel { SemesterId = semesterId ?? Guid.Empty });

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> Create(TeamFormViewModel model, CancellationToken cancellationToken)

    {

        SetPage("Tạo nhóm");

        var now = DateTimeOffset.UtcNow;

        var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == model.SemesterId && item.IsActive && !item.IsArchived

            && item.Kind == SemesterKind.Capstone && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now, cancellationToken);

        if (semester is null)
            ModelState.AddModelError(nameof(model.SemesterId), "Hãy chọn đợt đồ án đang trong thời gian đăng ký.");
        else if (!semester.AllowsGroups())
            ModelState.AddModelError(nameof(model.SemesterId), "Học phần này không tổ chức nhóm; hãy đăng ký thực hiện cá nhân.");

        var studentId = User.GetUserId();

        if (semester is not null && !await eligibility.IsEligibleAsync(studentId, semester, cancellationToken))

            ModelState.AddModelError(string.Empty, "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách sinh viên của đợt này.");

        if (!ModelState.IsValid)

        {

            await PopulateCoursesAsync(cancellationToken);

            return View(model);

        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try

        {

            if (await db.TeamMembers.AnyAsync(item => item.StudentId == studentId && item.SemesterId == semester!.Id, cancellationToken))

            {

                await transaction.RollbackAsync(cancellationToken);

                ModelState.AddModelError(string.Empty, "Bạn đã thuộc một nhóm trong khóa/lớp môn này.");

                await PopulateCoursesAsync(cancellationToken);

                return View(model);

            }



            var team = new Team

            {

                Id = Guid.NewGuid(),

                Name = model.Name.Trim(),

                InviteCode = InviteCodes.New(),

                SemesterId = semester!.Id,

                LeaderId = studentId,

                FormationMode = TeamFormationMode.StudentSelected,

                CreatedAt = DateTimeOffset.UtcNow

            };

            db.Teams.Add(team);

            db.TeamMembers.Add(new TeamMember

            {

                TeamId = team.Id,

                StudentId = studentId,

                SemesterId = semester.Id,

                JoinedAt = DateTimeOffset.UtcNow

            });

            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

        }

        catch (DbUpdateException)

        {

            await transaction.RollbackAsync(cancellationToken);

            ModelState.AddModelError(string.Empty, "Tài khoản đã được thêm vào một nhóm khác. Hãy tải lại trang.");

            await PopulateCoursesAsync(cancellationToken);

            return View(model);

        }

        TempData["Status"] = "Đã tạo nhóm. Hãy gửi mã mời cho bạn cùng nhóm.";

        return RedirectToAction(nameof(Index));

    }



    [HttpGet]

    public IActionResult Join()

    {

        SetPage("Tham gia nhóm");

        return View(new JoinTeamViewModel());

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> Join(JoinTeamViewModel model, CancellationToken cancellationToken)

    {

        SetPage("Tham gia nhóm");

        if (string.IsNullOrWhiteSpace(model.InviteCode))

        {

            TempData["Error"] = "Vui lòng nhập mã mời (8 ký tự).";

            return RedirectToAction(nameof(Index));

        }



        var studentId = User.GetUserId();

        var code = model.InviteCode.Trim().ToUpperInvariant();

        var now = DateTimeOffset.UtcNow;



        var team = await db.Teams.Include(item => item.Members).Include(item => item.Topic).Include(item => item.Semester)

            .FirstOrDefaultAsync(item => item.InviteCode == code

                && item.Semester.IsActive && !item.Semester.IsArchived && item.Semester.Kind == SemesterKind.Capstone

                && item.Semester.RegistrationOpensAt <= now && item.Semester.RegistrationClosesAt >= now, cancellationToken);



        if (team is null)

        {

            TempData["Error"] = "Không tìm thấy nhóm với mã mời này hoặc đợt đồ án không trong thời gian đăng ký.";

            return RedirectToAction(nameof(Index));

        }

        if (!team.Semester.AllowsGroups())
        {
            TempData["Error"] = "Học phần này không tổ chức nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });
        }



        if (team.FormationMode == TeamFormationMode.LecturerRandom)

        {

            TempData["Error"] = "Nhóm này do giảng viên phân công ngẫu nhiên; không thể tham gia bằng mã mời.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (!await eligibility.IsEligibleAsync(studentId, team.Semester, cancellationToken))

        {

            TempData["Error"] = "Bạn chưa đủ điều kiện hoặc chưa có trong danh sách sinh viên của đợt này.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var myRecord = await db.SemesterStudentRecords.AsNoTracking().Include(r => r.CourseClass).Include(r => r.Lecturer)
            .FirstOrDefaultAsync(r => r.StudentId == studentId && r.SemesterId == team.SemesterId, cancellationToken);

        var leaderRecord = await db.SemesterStudentRecords.AsNoTracking().Include(r => r.CourseClass).Include(r => r.Lecturer)
            .FirstOrDefaultAsync(r => r.StudentId == team.LeaderId && r.SemesterId == team.SemesterId, cancellationToken);

        if (team.Semester.AllowsGroups() && (leaderRecord?.CourseClassId == null || myRecord?.CourseClassId == null || myRecord.CourseClassId != leaderRecord.CourseClassId))

        {

            TempData["Error"] = "Bạn không cùng lớp học phần với nhóm này.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }

        var leaderAdvisorId = leaderRecord?.LecturerId ?? leaderRecord?.CourseClass?.LecturerId ?? team.Semester.LecturerId;
        var studentAdvisorId = myRecord?.LecturerId ?? myRecord?.CourseClass?.LecturerId ?? team.Semester.LecturerId;
        if ((leaderAdvisorId.HasValue || studentAdvisorId.HasValue) && studentAdvisorId != leaderAdvisorId)
        {
            TempData["Error"] = "Bạn chỉ có thể tham gia nhóm cùng giảng viên hướng dẫn.";
            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });
        }



        if (team.TopicId is not null)

        {

            TempData["Error"] = "Nhóm này đã chốt đề tài nên không thể nhận thêm thành viên.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var isOptional = leaderRecord?.CourseClass?.AllowSolo == true;

        var maxAllowed = isOptional

            ? (team.Topic?.MaxMembersPerTeam ?? 10)

            : (leaderRecord?.CourseClass?.MaxTeamSize ?? team.Topic?.MaxMembersPerTeam ?? 3);

        if (team.Semester.AllowsGroups())
        {
            var memberIds = team.Members.Select(member => member.StudentId).Append(studentId).ToArray();
            var classMaxSizes = await db.SemesterStudentRecords.AsNoTracking()
                .Where(record => record.SemesterId == team.SemesterId && memberIds.Contains(record.StudentId) && record.CourseClass != null)
                .Select(record => record.CourseClass!.MaxTeamSize).ToListAsync(cancellationToken);
            if (classMaxSizes.Count > 0)
                maxAllowed = Math.Min(maxAllowed, classMaxSizes.Min());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try

        {

            // Re-verify current member count inside the transaction with locking to prevent race conditions

            var currentMemberCount = await db.TeamMembers.CountAsync(m => m.TeamId == team.Id, cancellationToken);

            if (currentMemberCount >= maxAllowed)

            {

                await transaction.RollbackAsync(cancellationToken);

                TempData["Error"] = $"Nhóm đã đủ sĩ số tối đa ({maxAllowed} bạn) của lớp học phần này.";

                return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

            }



            // Handle existing team in this semester

            var existingTeam = await db.Teams.Include(t => t.Members)

                .FirstOrDefaultAsync(t => t.SemesterId == team.SemesterId && t.Members.Any(m => m.StudentId == studentId), cancellationToken);



            if (existingTeam != null)

            {

                if (existingTeam.Id == team.Id)

                {

                    await transaction.RollbackAsync(cancellationToken);

                    TempData["Status"] = "Bạn đã ở trong nhóm này rồi.";

                    return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

                }



                // If user is currently in an unsubmitted solo team, auto-dissolve to switch

                if (existingTeam.TopicId == null && existingTeam.Members.Count == 1)

                {

                    db.TeamMembers.RemoveRange(existingTeam.Members);

                    db.Teams.Remove(existingTeam);

                }

                else

                {

                    await transaction.RollbackAsync(cancellationToken);

                    TempData["Error"] = "Bạn đang thuộc một nhóm khác trong môn này. Hãy rời nhóm cũ trước khi tham gia nhóm mới.";

                    return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

                }

            }



            db.TeamMembers.Add(new TeamMember

            {

                TeamId = team.Id,

                StudentId = studentId,

                SemesterId = team.SemesterId,

                JoinedAt = DateTimeOffset.UtcNow

            });

            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

        }

        catch (DbUpdateException)

        {

            await transaction.RollbackAsync(cancellationToken);

            TempData["Error"] = "Không thể tham gia nhóm do tranh chấp dữ liệu đồng thời. Hãy thử lại.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        TempData["Status"] = $"Bạn đã tham gia nhóm {team.Name} thành công.";

        return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> Leave(Guid teamId, CancellationToken cancellationToken)

    {

        var studentId = User.GetUserId();

        var team = await db.Teams.Include(t => t.Members).Include(t => t.Semester)

            .FirstOrDefaultAsync(t => t.Id == teamId && t.Members.Any(m => m.StudentId == studentId), cancellationToken);



        if (team is null)

        {

            TempData["Error"] = "Không tìm thấy nhóm.";

            return RedirectToAction(nameof(Index));

        }



        if (team.TopicId != null)

        {

            TempData["Error"] = "Nhóm đã đăng ký đề tài nên không thể tự ý rời nhóm.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (team.FormationMode == TeamFormationMode.LecturerRandom)

        {

            TempData["Error"] = "Nhóm do giảng viên xếp ngẫu nhiên; không thể tự ý rời.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var myMember = team.Members.FirstOrDefault(m => m.StudentId == studentId);
        if (myMember is null) return RedirectToAction(nameof(Index));
        db.TeamMembers.Remove(myMember);



        if (team.Members.Count <= 1)

        {

            db.Teams.Remove(team);

            TempData["Status"] = "Đã hủy nhóm thành công.";

        }

        else

        {

            if (team.LeaderId == studentId)

            {

                var nextLeader = team.Members.FirstOrDefault(m => m.StudentId != studentId);
                if (nextLeader is not null)
                    team.LeaderId = nextLeader.StudentId;

            }

            TempData["Status"] = "Đã rời khỏi nhóm.";

        }



        await db.SaveChangesAsync(cancellationToken);

        return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> AddMemberByCode(Guid teamId, string studentCode, CancellationToken ct)

    {

        var studentId = User.GetUserId();

        var code = (studentCode ?? "").Trim();

        if (string.IsNullOrWhiteSpace(code))

        {

            TempData["Error"] = "Vui lòng nhập mã sinh viên.";

            return RedirectToAction(nameof(Index));

        }



        var team = await db.Teams

            .Include(t => t.Members)

            .Include(t => t.Semester)

            .Include(t => t.Topic)

            .FirstOrDefaultAsync(t => t.Id == teamId, ct);

        if (team is null) return NotFound();

        if (!team.Semester.AllowsGroups())
        {
            TempData["Error"] = "Học phần này không tổ chức nhóm.";
            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });
        }



        if (team.LeaderId != studentId)

        {

            TempData["Error"] = "Chỉ nhóm trưởng mới có quyền thêm thành viên vào nhóm.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (team.TopicId is not null)

        {

            TempData["Error"] = "Nhóm đã đăng ký đề tài; không thể thay đổi thành viên.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var now = DateTimeOffset.UtcNow;

        if (!team.Semester.IsActive || team.Semester.IsArchived

            || now < team.Semester.RegistrationOpensAt || now > team.Semester.RegistrationClosesAt)

        {

            TempData["Error"] = "Đợt đăng ký đồ án hiện không mở.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var leaderRecord = await db.SemesterStudentRecords.AsNoTracking()

            .Include(r => r.CourseClass)

            .Include(r => r.Lecturer)

            .FirstOrDefaultAsync(r => r.SemesterId == team.SemesterId && r.StudentId == studentId, ct);



        var isOptional = leaderRecord?.CourseClass?.AllowSolo == true;

        var maxTeamSize = isOptional

            ? (team.Topic?.MaxMembersPerTeam ?? 10)

            : (leaderRecord?.CourseClass?.MaxTeamSize ?? (team.Topic?.MaxMembersPerTeam ?? 3));

        if (team.Members.Count >= maxTeamSize)

        {

            TempData["Error"] = $"Nhóm đã đạt sĩ số tối đa ({maxTeamSize} sinh viên) theo quy định của lớp học phần.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var candidate = await db.Users.AsNoTracking()

            .Include(u => u.StudentProfile)

            .FirstOrDefaultAsync(u => u.IsActive && (

                (u.StudentProfile != null && u.StudentProfile.StudentCode == code) ||

                u.UserName == code ||

                u.Email == code), ct);



        if (candidate is null)

        {

            TempData["Error"] = $"Không tìm thấy sinh viên có mã '{code}'.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var candidateRecord = await db.SemesterStudentRecords.AsNoTracking()

            .Include(r => r.CourseClass)

            .Include(r => r.Lecturer)

            .FirstOrDefaultAsync(r => r.SemesterId == team.SemesterId && r.StudentId == candidate.Id, ct);



        if (candidateRecord is null)

        {

            TempData["Error"] = $"Sinh viên {candidate.FullName} ({code}) không có trong danh sách đợt đồ án này.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (!await eligibility.IsEligibleAsync(candidate.Id, team.Semester, ct))

        {

            TempData["Error"] = $"Sinh viên {candidate.FullName} chưa đủ điều kiện tham gia đợt đồ án này.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        // Ràng buộc cùng Lớp học phần & cùng GVHD

        if (team.Semester.AllowsGroups() && (leaderRecord?.CourseClassId == null || candidateRecord.CourseClassId == null || candidateRecord.CourseClassId != leaderRecord.CourseClassId))

        {

            var otherClassName = candidateRecord.CourseClass?.Name ?? "khác";

            TempData["Error"] = $"Sinh viên {candidate.FullName} thuộc lớp học phần {otherClassName}. Toàn bộ thành viên nhóm phải cùng học chung lớp học phần {leaderRecord.CourseClass?.Name}.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var leaderAdvisorId = leaderRecord?.LecturerId ?? leaderRecord?.CourseClass?.LecturerId ?? team.Semester.LecturerId;
        var candidateAdvisorId = candidateRecord.LecturerId ?? candidateRecord.CourseClass?.LecturerId ?? team.Semester.LecturerId;
        if ((leaderAdvisorId.HasValue || candidateAdvisorId.HasValue) && candidateAdvisorId != leaderAdvisorId)

        {

            var otherAdvName = candidateRecord.Lecturer?.FullName ?? "khác";

            TempData["Error"] = $"Sinh viên {candidate.FullName} có giảng viên hướng dẫn khác ({otherAdvName}). Toàn nhóm phải cùng một giảng viên hướng dẫn.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (await db.TeamMembers.AnyAsync(m => m.SemesterId == team.SemesterId && m.StudentId == candidate.Id, ct))

        {

            TempData["Error"] = $"Sinh viên {candidate.FullName} đã thuộc một nhóm khác trong đợt này.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        db.TeamMembers.Add(new TeamMember

        {

            TeamId = team.Id,

            StudentId = candidate.Id,

            SemesterId = team.SemesterId,

            JoinedAt = DateTimeOffset.UtcNow

        });



        await db.SaveChangesAsync(ct);

        TempData["Status"] = $"Đã thêm sinh viên {candidate.FullName} ({code}) vào nhóm.";

        return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

    }



    [HttpPost, ValidateAntiForgeryToken]

    public async Task<IActionResult> RemoveMember(Guid teamId, Guid studentId, CancellationToken ct)

    {

        var currentUserId = User.GetUserId();

        var team = await db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == teamId, ct);

        if (team is null) return NotFound();



        if (team.LeaderId != currentUserId)

        {

            TempData["Error"] = "Chỉ nhóm trưởng mới có quyền xóa thành viên.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (team.TopicId is not null)

        {

            TempData["Error"] = "Nhóm đã đăng ký đề tài; không thể thay đổi thành viên.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        if (studentId == team.LeaderId)

        {

            TempData["Error"] = "Nhóm trưởng không thể tự xóa chính mình khỏi nhóm.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        var member = team.Members.FirstOrDefault(m => m.StudentId == studentId);

        if (member is null)

        {

            TempData["Error"] = "Thành viên không còn trong nhóm.";

            return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

        }



        db.TeamMembers.Remove(member);

        await db.SaveChangesAsync(ct);

        TempData["Status"] = "Đã xóa thành viên khỏi nhóm.";

        return RedirectToAction(nameof(Index), new { semesterId = team.SemesterId });

    }



    private async Task PopulateCoursesAsync(CancellationToken cancellationToken)

    {

        var now = DateTimeOffset.UtcNow;

        var candidates = await db.Semesters.AsNoTracking().Where(item => item.IsActive && !item.IsArchived && item.Kind == SemesterKind.Capstone

                && item.RegistrationOpensAt <= now && item.RegistrationClosesAt >= now)

            .OrderByDescending(item => item.AcademicYear).ThenByDescending(item => item.Name).ThenBy(item => item.CourseName).ThenBy(item => item.CohortName)

            .ToListAsync(cancellationToken);

        var studentId = User.GetUserId();

        var courses = new List<(Guid Id, string Label)>();

        foreach (var semester in candidates)

            if (await eligibility.IsEligibleAsync(studentId, semester, cancellationToken))

                courses.Add((semester.Id, $"{semester.CourseName} — {semester.Name} ({semester.AcademicYear})"));

        ViewBag.Courses = new SelectList(courses, "Id", "Label");

        ViewBag.HasEligibleCourses = courses.Count > 0;

    }



    private void SetPage(string title)

    {

        ViewData["Nav"] = "teams";

        ViewData["Title"] = title;

        ViewData["Section"] = "Nhóm của tôi";

    }

}

