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

            if (topic.Status != TopicStatus.Open)
                return new TopicRegistrationResult(false, "Đề tài chưa mở đăng ký.", topic.CurrentTeams, topic.MaxTeams);

            var now = DateTimeOffset.UtcNow;
            var semester = await db.Semesters.FirstOrDefaultAsync(item => item.Id == topic.SemesterId, cancellationToken);
            if (semester is null || semester.Kind != SemesterKind.Capstone || semester.IsArchived || !semester.IsActive || now < semester.RegistrationOpensAt || now > semester.RegistrationClosesAt)
                return new TopicRegistrationResult(false, "Đợt đăng ký của học kỳ này chưa mở hoặc đã kết thúc.", topic.CurrentTeams, topic.MaxTeams);
            var student = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == studentId, cancellationToken);
            if (student is null || !student.IsActive
                || (semester.MinimumGpa.HasValue && (!student.GPA.HasValue || student.GPA.Value < semester.MinimumGpa.Value))
                || (semester.MinimumCredits.HasValue && (!student.CompletedCredits.HasValue || student.CompletedCredits.Value < semester.MinimumCredits.Value))
                || (!string.IsNullOrWhiteSpace(semester.Department) && student.Department != semester.Department) || (!string.IsNullOrWhiteSpace(semester.Major) && student.Major != semester.Major))
                return new TopicRegistrationResult(false, "Hồ sơ của bạn chưa đạt điều kiện tham gia đợt đồ án.", topic.CurrentTeams, topic.MaxTeams);

            if (!await db.SemesterStudentRecords.AnyAsync(item => item.SemesterId == semester.Id && item.StudentId == studentId, cancellationToken))
                return new TopicRegistrationResult(false, "Bạn chưa có trong danh sách sinh viên của đợt đồ án.", topic.CurrentTeams, topic.MaxTeams);

            var membership = await db.TeamMembers.AsNoTracking()
                .FirstOrDefaultAsync(item => item.StudentId == studentId && item.SemesterId == topic.SemesterId, cancellationToken);
            if (membership is null)
                return new TopicRegistrationResult(false, "Bạn cần tạo hoặc tham gia một nhóm trước khi đăng ký đề tài.", topic.CurrentTeams, topic.MaxTeams);

            var team = await db.Teams
                .FromSqlInterpolated($"SELECT * FROM [Teams] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [Id] = {membership.TeamId}")
                .FirstOrDefaultAsync(cancellationToken);
            if (team is null)
                return new TopicRegistrationResult(false, "Không tìm thấy nhóm của bạn.", topic.CurrentTeams, topic.MaxTeams);
            if (team.LeaderId != studentId)
                return new TopicRegistrationResult(false, "Chỉ nhóm trưởng mới được đăng ký đề tài cho nhóm.", topic.CurrentTeams, topic.MaxTeams);
            if (team.TopicId is not null)
                return new TopicRegistrationResult(false, "Nhóm của bạn đã đăng ký một đề tài trong học kỳ này.", topic.CurrentTeams, topic.MaxTeams);
            var memberIds = await db.TeamMembers.AsNoTracking().Where(item => item.TeamId == team.Id)
                .Select(item => item.StudentId).ToListAsync(cancellationToken);
            var memberCount = memberIds.Count;
            if (memberCount is < 1 or > 3 || memberCount > topic.MaxMembersPerTeam)
                return new TopicRegistrationResult(false, "Sĩ số nhóm không phù hợp với giới hạn của đề tài.", topic.CurrentTeams, topic.MaxTeams);
            var members = await db.Users.AsNoTracking().Where(item => memberIds.Contains(item.Id)).ToListAsync(cancellationToken);
            var rosterIds = (await db.SemesterStudentRecords.AsNoTracking()
                .Where(item => item.SemesterId == semester.Id && memberIds.Contains(item.StudentId))
                .Select(item => item.StudentId).ToListAsync(cancellationToken)).ToHashSet();
            if (members.Count != memberIds.Count || members.Any(member => !member.IsActive || !rosterIds.Contains(member.Id)
                || (semester.MinimumGpa.HasValue && (!member.GPA.HasValue || member.GPA.Value < semester.MinimumGpa.Value))
                || (semester.MinimumCredits.HasValue && (!member.CompletedCredits.HasValue || member.CompletedCredits.Value < semester.MinimumCredits.Value))
                || (!string.IsNullOrWhiteSpace(semester.Department) && member.Department != semester.Department)
                || (!string.IsNullOrWhiteSpace(semester.Major) && member.Major != semester.Major)))
                return new TopicRegistrationResult(false, "Một thành viên chưa đủ điều kiện hoặc chưa có trong danh sách của đợt đồ án.", topic.CurrentTeams, topic.MaxTeams);
            var currentTeams = await db.Teams.CountAsync(item => item.TopicId == topic.Id, cancellationToken);
            topic.CurrentTeams = currentTeams;
            if (currentTeams >= topic.MaxTeams)
                return new TopicRegistrationResult(false, "Đề tài đã đủ số nhóm. Vui lòng chọn đề tài khác.", currentTeams, topic.MaxTeams);

            topic.CurrentTeams = currentTeams + 1;
            team.TopicId = topic.Id;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new TopicRegistrationResult(true, "Đăng ký đề tài thành công.", topic.CurrentTeams, topic.MaxTeams);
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
