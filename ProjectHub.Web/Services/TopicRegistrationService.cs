using System.Data;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public sealed record TopicRegistrationResult(bool Succeeded, string Message, int CurrentTeams, int MaxTeams);

public interface ITopicRegistrationService
{
    Task<TopicRegistrationResult> RegisterAsync(Guid topicId, Guid studentId, CancellationToken cancellationToken = default);
}

public sealed class TopicRegistrationService(AppDbContext db) : ITopicRegistrationService
{
    public async Task<TopicRegistrationResult> RegisterAsync(Guid topicId, Guid studentId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var topic = await db.Topics
                .FromSqlInterpolated($"SELECT * FROM [Topics] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [Id] = {topicId}")
                .FirstOrDefaultAsync(cancellationToken);
            if (topic is null)
                return new TopicRegistrationResult(false, "Không tìm thấy đề tài.", 0, 0);

            if (topic.ProposedByStudentId.HasValue)
                return new TopicRegistrationResult(false, "Đề tài sinh viên đề xuất chỉ được gán cho nhóm sau khi giảng viên duyệt.", topic.CurrentTeams, 1);

            if (topic.Status != TopicStatus.Open)
                return new TopicRegistrationResult(false, "Đề tài chưa mở đăng ký.", topic.CurrentTeams, 1);

            var now = DateTimeOffset.UtcNow;
            var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
            if (semester is null || semester.Kind != SemesterKind.Capstone || semester.IsArchived || !semester.IsActive || now < semester.RegistrationOpensAt || now > semester.RegistrationClosesAt)
                return new TopicRegistrationResult(false, "Đợt đăng ký của học kỳ này chưa mở hoặc đã kết thúc.", topic.CurrentTeams, 1);
            var student = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == studentId, cancellationToken);
            if (student is null || !student.IsActive
                || (semester.MinimumGpa.HasValue && (!student.GPA.HasValue || student.GPA.Value < semester.MinimumGpa.Value))
                || (semester.MinimumCredits.HasValue && (!student.CompletedCredits.HasValue || student.CompletedCredits.Value < semester.MinimumCredits.Value))
                || (!string.IsNullOrWhiteSpace(semester.Department) && student.Department != semester.Department)
                || (!semester.AllowsGroups() && !string.IsNullOrWhiteSpace(semester.Major) && student.Major != semester.Major))
                return new TopicRegistrationResult(false, "Hồ sơ của bạn chưa đạt điều kiện tham gia đợt đồ án.", topic.CurrentTeams, 1);

            var leaderRecord = await db.SemesterStudentRecords.AsNoTracking()
                .Include(r => r.Lecturer)
                .Include(r => r.CourseClass)
                .FirstOrDefaultAsync(item => item.SemesterId == semester.Id && item.StudentId == studentId, cancellationToken);
            if (leaderRecord is null)
                return new TopicRegistrationResult(false, "Bạn chưa có trong danh sách sinh viên của đợt đồ án.", topic.CurrentTeams, 1);
            if (!topic.CourseClassId.HasValue || leaderRecord.CourseClassId != topic.CourseClassId)
                return new TopicRegistrationResult(false, "Đề tài này dành cho lớp học phần khác với lớp bạn đã đăng ký.", topic.CurrentTeams, 1);

            // Ràng buộc: Sinh viên chỉ được đăng ký đề tài của 1 giảng viên hướng dẫn của mình
            var leaderAdvisorId = leaderRecord.LecturerId ?? leaderRecord.CourseClass?.LecturerId ?? semester.LecturerId;
            if (leaderAdvisorId.HasValue && leaderAdvisorId.Value != topic.LecturerId)
            {
                var advisorName = leaderRecord.Lecturer?.FullName ?? "được phân công";
                return new TopicRegistrationResult(false, $"Bạn chỉ được đăng ký đề tài của giảng viên hướng dẫn của mình ({advisorName}).", topic.CurrentTeams, 1);
            }

            var membership = await db.TeamMembers.AsNoTracking()
                .FirstOrDefaultAsync(item => item.StudentId == studentId && item.SemesterId == topic.SemesterId, cancellationToken);
            if (membership is null)
                return new TopicRegistrationResult(false, "Bạn cần tạo hoặc tham gia một nhóm trước khi đăng ký đề tài.", topic.CurrentTeams, 1);

            var team = await db.Teams
                .FromSqlInterpolated($"SELECT * FROM [Teams] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [Id] = {membership.TeamId}")
                .FirstOrDefaultAsync(cancellationToken);
            if (team is null)
                return new TopicRegistrationResult(false, "Không tìm thấy nhóm của bạn.", topic.CurrentTeams, 1);
            if (team.LeaderId != studentId) return new TopicRegistrationResult(false, "Chỉ nhóm trưởng mới được đăng ký đề tài cho nhóm.", topic.CurrentTeams, 1);
            if (team.TopicId is not null)
                return new TopicRegistrationResult(false, "Nhóm của bạn đã đăng ký một đề tài trong học kỳ này.", topic.CurrentTeams, 1);
            var memberIds = await db.TeamMembers.AsNoTracking().Where(item => item.TeamId == team.Id)
                .Select(item => item.StudentId).ToListAsync(cancellationToken);
            var memberCount = memberIds.Count;
            var members = await db.Users.AsNoTracking().Where(item => memberIds.Contains(item.Id)).ToListAsync(cancellationToken);
            var rosterRecords = await db.SemesterStudentRecords.AsNoTracking()
                .Include(r => r.Lecturer)
                .Include(r => r.CourseClass)
                .Include(r => r.Student)
                .Where(item => item.SemesterId == semester.Id && memberIds.Contains(item.StudentId))
                .ToListAsync(cancellationToken);

            var classRules = rosterRecords.Select(record => record.CourseClass).Where(courseClass => courseClass is not null).ToList();
            var fixedClassSizes = classRules.Where(courseClass => courseClass!.IsTeamSizeFixed)
                .Select(courseClass => courseClass!.MaxTeamSize).Distinct().ToList();
            var minimumClassSize = classRules.Where(courseClass => !courseClass!.AllowSolo)
                .Select(courseClass => courseClass!.MinTeamSize).DefaultIfEmpty(1).Max();
            var maximumClassSize = classRules.Select(courseClass => courseClass!.MaxTeamSize)
                .DefaultIfEmpty(topic.MaxMembersPerTeam).Min();

            if (topic.IsTeamSizeFixed)
            {
                if (memberCount != topic.MaxMembersPerTeam
                    || fixedClassSizes.Count > 1
                    || fixedClassSizes.Count == 1 && memberCount != fixedClassSizes[0]
                    || memberCount < minimumClassSize || memberCount > maximumClassSize)
                {
                    return new TopicRegistrationResult(false, $"Đề tài này quy định sĩ số nhóm cố định đúng {topic.MaxMembersPerTeam} sinh viên. Nhóm của bạn hiện có {memberCount} thành viên.", topic.CurrentTeams, 1);
                }
            }
            else
            {
                var minAllowed = Math.Max(topic.MinMembersPerTeam > 0 ? topic.MinMembersPerTeam : 1, minimumClassSize);
                var maxAllowed = Math.Min(topic.MaxMembersPerTeam, maximumClassSize);
                if (memberCount < minAllowed || memberCount > maxAllowed)
                {
                    return new TopicRegistrationResult(false, $"Sĩ số nhóm ({memberCount} bạn) không phù hợp với quy định của đề tài (cho phép từ {minAllowed} đến {maxAllowed} bạn).", topic.CurrentTeams, 1);
                }
            }
            var rosterIds = rosterRecords.Select(item => item.StudentId).ToHashSet();

            // Kiểm tra từng thành viên xem có ai bị lệch giảng viên hướng dẫn không
            foreach (var memRecord in rosterRecords)
            {
                var memberAdvisorId = memRecord.LecturerId ?? memRecord.CourseClass?.LecturerId ?? semester.LecturerId;
                if (memberAdvisorId.HasValue && memberAdvisorId.Value != topic.LecturerId)
                {
                    var advName = memRecord.Lecturer?.FullName ?? "khác";
                    var memName = memRecord.Student?.FullName ?? "trong nhóm";
                    return new TopicRegistrationResult(false, $"Thành viên {memName} có giảng viên hướng dẫn khác ({advName}). Toàn nhóm phải cùng một giảng viên hướng dẫn.", topic.CurrentTeams, 1);
                }
            }

            if (members.Count != memberIds.Count || members.Any(member => !member.IsActive || !rosterIds.Contains(member.Id)
                || (semester.MinimumGpa.HasValue && (!member.GPA.HasValue || member.GPA.Value < semester.MinimumGpa.Value))
                || (semester.MinimumCredits.HasValue && (!member.CompletedCredits.HasValue || member.CompletedCredits.Value < semester.MinimumCredits.Value))
                || (!string.IsNullOrWhiteSpace(semester.Department) && member.Department != semester.Department)
                || (!semester.AllowsGroups() && !string.IsNullOrWhiteSpace(semester.Major) && member.Major != semester.Major)))
                return new TopicRegistrationResult(false, "Một thành viên chưa đủ điều kiện hoặc chưa có trong danh sách của đợt đồ án.", topic.CurrentTeams, 1);
            var currentTeams = await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken);
            topic.CurrentTeams = currentTeams;
            const int maxGroupsPerTopic = 1;
            if (currentTeams >= maxGroupsPerTopic)
                return new TopicRegistrationResult(false, "Đề tài đã có sinh viên hoặc nhóm khác thực hiện. Mỗi đề tài chỉ do 1 sinh viên hoặc 1 nhóm thực hiện.", currentTeams, maxGroupsPerTopic);

            topic.MaxTeams = maxGroupsPerTopic;
            topic.CurrentTeams = currentTeams + 1;
            team.TopicId = topic.Id;

            // Đồng bộ giảng viên hướng dẫn cho các thành viên trong nhóm nếu chưa gán
            var recordsToAssign = await db.SemesterStudentRecords
                .Where(item => item.SemesterId == semester.Id && memberIds.Contains(item.StudentId) && item.LecturerId == null)
                .ToListAsync(cancellationToken);
            foreach (var rec in recordsToAssign)
            {
                rec.LecturerId = topic.LecturerId;
            }
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new TopicRegistrationResult(true, "Đăng ký đề tài thành công.", topic.CurrentTeams, maxGroupsPerTopic);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new TopicRegistrationResult(false, "Đề tài vừa được nhóm khác đăng ký hết chỗ. Vui lòng chọn đề tài khác.", 0, 0);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new TopicRegistrationResult(false, "Không thể hoàn tất đăng ký vì ràng buộc dữ liệu. Vui lòng thử lại.", 0, 0);
        }
    }
}
