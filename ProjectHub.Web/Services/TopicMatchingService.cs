using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class TopicMatchingService(AppDbContext db, UserManager<AppUser> users)
{
    public async Task<MatchingRun> PreviewAsync(Guid semesterId, MatchingStrategy strategy, Guid runById, Guid? baseRunId, MatchingCriteria criteria, CancellationToken ct)
    {
        var weights = new[] { criteria.StudentPreferenceWeight, criteria.LecturerPreferenceWeight, criteria.GpaWeight, criteria.RegistrationTimeWeight, criteria.SkillFitWeight };
        if (weights.Any(weight => weight is < 0 or > 100) || criteria.TotalWeight != 100)
            throw new InvalidOperationException("Tổng tỷ trọng tiêu chí ghép phải bằng 100%.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == semesterId && x.Kind == SemesterKind.Capstone, ct)
            ?? throw new InvalidOperationException("Không tìm thấy đợt đồ án.");
        if (semester.IsArchived || !semester.IsActive) throw new InvalidOperationException("Đợt đã khóa hoặc lưu trữ, không thể chạy ghép mới.");
        var topics = await db.Topics.Where(x => x.SemesterId == semesterId && x.Status == TopicStatus.Open)
            .OrderBy(x => x.Title).ToListAsync(ct);
        var roster = await GetEligibleRosterIdsAsync(semester, ct);
        var allStudents = (await users.GetUsersInRoleAsync("Student")).Where(x => x.IsActive);
        var students = allStudents.Where(x => roster.Contains(x.Id))
            .Where(x => (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa) && (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits)
                && (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department)
                && (semester.AllowsGroups() || string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major))
            .OrderByDescending(x => x.GPA ?? 0).ThenBy(x => x.UserName).ToList();
        if (students.Count == 0) throw new InvalidOperationException("Đợt này chưa có sinh viên đủ điều kiện trong danh sách.");

        var prefs = await db.TopicPreferences.Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.Rank).ToListAsync(ct);
        var registrationOrder = BuildRegistrationPriority(students, prefs);
        var openIds = topics.Select(x => x.Id).ToHashSet();
        var preferences = students.ToDictionary(s => s.Id, s => prefs.Where(p => p.StudentId == s.Id && openIds.Contains(p.TopicId))
            .OrderBy(p => p.Rank).Select(p => p.TopicId).ToList());
        var advisorRanks = await db.AdvisorStudentPreferences.Where(x => x.SemesterId == semesterId)
            .Select(x => new { x.LecturerId, x.StudentId, x.Rank }).ToDictionaryAsync(x => (x.LecturerId, x.StudentId), x => x.Rank, ct);
        var registeredTeams = await db.Teams.Include(x => x.Members).Where(x => x.SemesterId == semesterId && x.TopicId != null).ToListAsync(ct);
        var eligibleIds = students.Select(x => x.Id).ToHashSet();
        var locked = registeredTeams.SelectMany(team => team.Members.Where(m => eligibleIds.Contains(m.StudentId)).Select(member => (StudentId: member.StudentId, TopicId: team.TopicId!.Value)))
            .GroupBy(x => x.StudentId).ToDictionary(x => x.Key, x => x.First().TopicId);
        var currentTeamCounts = registeredTeams.GroupBy(x => x.TopicId!.Value).ToDictionary(x => x.Key, x => x.Count());
        var capacities = topics.ToDictionary(x => x.Id, x => Math.Max(0, (x.MaxTeams - currentTeamCounts.GetValueOrDefault(x.Id)) * x.MaxMembersPerTeam));
        var topicOwners = await db.Topics.AsNoTracking().Where(x => x.SemesterId == semesterId)
            .Select(x => new { x.Id, x.LecturerId, x.Lecturer.FullName, SupervisorCapacity = x.Lecturer.LecturerProfile == null ? null : x.Lecturer.LecturerProfile.SupervisorCapacity }).ToDictionaryAsync(x => x.Id, ct);
        var semesterCapacityOverrides = await db.SemesterLecturerCapacities.AsNoTracking()
            .Where(x => x.SemesterId == semesterId)
            .ToDictionaryAsync(x => x.LecturerId, x => (int?)x.AdvisorCapacity, ct);
        foreach (var topicGroup in topics.GroupBy(topic => topic.LecturerId))
        {
            var lecturer = topicOwners[topicGroup.First().Id];
            var advisorCapacity = semesterCapacityOverrides.GetValueOrDefault(lecturer.LecturerId) ?? lecturer.SupervisorCapacity;
            if (!advisorCapacity.HasValue) continue;
            var existingStudents = registeredTeams.Where(team => team.TopicId.HasValue
                    && topicOwners.TryGetValue(team.TopicId.Value, out var owner) && owner.LecturerId == lecturer.LecturerId)
                .SelectMany(team => team.Members).Select(member => member.StudentId).Distinct().Count();
            var remainingCapacity = Math.Max(0, advisorCapacity.Value - existingStudents);
            var openTopics = topicGroup.OrderBy(topic => topic.Title, StringComparer.Ordinal).ToList();
            var allocated = openTopics.ToDictionary(topic => topic.Id, _ => 0);
            while (remainingCapacity > 0)
            {
                var allocatedInPass = false;
                foreach (var topic in openTopics)
                {
                    if (allocated[topic.Id] >= capacities[topic.Id]) continue;
                    allocated[topic.Id]++;
                    remainingCapacity--;
                    allocatedInPass = true;
                    if (remainingCapacity == 0) break;
                }
                if (!allocatedInPass) break;
            }
            foreach (var topic in openTopics) capacities[topic.Id] = allocated[topic.Id];
        }
        var metricCapacities = topics.ToDictionary(x => x.Id, x => capacities[x.Id] + currentTeamCounts.GetValueOrDefault(x.Id) * x.MaxMembersPerTeam);
        var seats = new Dictionary<Guid, int>(capacities);
        var unassignedTeams = await db.Teams.Include(x => x.Members)
            .Where(x => x.SemesterId == semesterId && x.TopicId == null && x.Members.Count > 0).ToListAsync(ct);
        if (baseRunId is Guid sourceId)
        {
            var source = await db.MatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == sourceId && x.SemesterId == semesterId && !x.IsPublished, ct)
                ?? throw new InvalidOperationException("Chỉ có thể tiếp tục một bản chạy thử chưa công bố trong cùng đợt.");
            foreach (var pair in source.Assignments.Where(x => x.IsLocked))
            {
                if (!eligibleIds.Contains(pair.StudentId)) throw new InvalidOperationException("Một cặp đã khóa không còn sinh viên đủ điều kiện.");
                if (locked.TryGetValue(pair.StudentId, out var existingTopic))
                {
                    if (existingTopic != pair.TopicId) throw new InvalidOperationException("Một cặp đã khóa xung đột với đề tài mà nhóm đã đăng ký.");
                    continue;
                }
                if (!openIds.Contains(pair.TopicId)) throw new InvalidOperationException("Một cặp đã khóa không còn đề tài mở hợp lệ.");
                locked[pair.StudentId] = pair.TopicId;
                seats[pair.TopicId]--;
                if (seats[pair.TopicId] < 0) throw new InvalidOperationException("Các cặp đã khóa vượt quá sức chứa của đề tài.");
            }
        }
        foreach (var team in unassignedTeams)
        {
            var members = team.Members.Select(member => member.StudentId).ToList();
            var fixedTopics = members.Where(locked.ContainsKey).Select(studentId => locked[studentId]).Distinct().ToList();
            if (fixedTopics.Count == 0) continue;
            if (fixedTopics.Count > 1) throw new InvalidOperationException($"Nhóm {team.Name} có các cặp đã khóa ở nhiều đề tài. Mở khóa nhóm rồi chạy lại.");
            var topicId = fixedTopics[0];
            if (members.Any(studentId => !eligibleIds.Contains(studentId)))
                throw new InvalidOperationException($"Nhóm {team.Name} có thành viên không còn đủ điều kiện để giữ phân công đã khóa.");
            if (!openIds.Contains(topicId)) throw new InvalidOperationException($"Đề tài khóa của nhóm {team.Name} không còn mở. Hãy mở khóa nhóm trước.");
            foreach (var memberId in members)
            {
                if (!locked.ContainsKey(memberId))
                {
                    seats[topicId]--;
                    if (seats[topicId] < 0) throw new InvalidOperationException($"Nhóm {team.Name} vượt số chỗ còn lại của đề tài đã khóa.");
                    locked[memberId] = topicId;
                }
            }
        }
        var remainingStudents = students.Where(x => !locked.ContainsKey(x.Id)).ToList();
        var computed = strategy switch
        {
            MatchingStrategy.GaleShapleyStudentProposing => DeferredAcceptance(remainingStudents, topics, preferences, seats, advisorRanks, criteria, registrationOrder),
            MatchingStrategy.GaleShapleyTopicProposing => DeferredAcceptanceTopics(remainingStudents, topics, preferences, seats, advisorRanks, criteria, registrationOrder),
            MatchingStrategy.SerialDictatorshipByGpa => SerialByGpa(remainingStudents, topics, preferences, seats, criteria, registrationOrder),
            MatchingStrategy.HungarianMaximumPreference => HungarianByPreference(remainingStudents, topics, preferences, seats, advisorRanks, criteria, registrationOrder),
            _ => throw new InvalidOperationException("Thuật toán ghép không được hỗ trợ.")
        };
        var assigned = new Dictionary<Guid, Guid>(locked);
        foreach (var pair in computed) assigned[pair.Key] = pair.Value;
        NormalizeTeamAssignments(unassignedTeams, registeredTeams, students, topics, preferences,
            capacities, currentTeamCounts, assigned, eligibleIds, locked);

        var ranked = assigned.Where(pair => preferences[pair.Key].Contains(pair.Value)).Select(pair => preferences[pair.Key].IndexOf(pair.Value) + 1).ToList();
        var firstChoiceRate = students.Count == 0 ? 0 : ranked.Count(x => x == 1) * 100m / students.Count;
        var topThreeRate = students.Count == 0 ? 0 : ranked.Count(x => x <= 3) * 100m / students.Count;
        var blockingPairs = CountBlockingPairs(students, topics, preferences, metricCapacities, assigned, advisorRanks, criteria, registrationOrder, locked.Keys.ToHashSet());
        var parameters = JsonNode.Parse(JsonSerializer.Serialize(criteria))!.AsObject();
        parameters["InputFingerprint"] = await ComputeInputFingerprintAsync(semesterId, ct);
        var run = new MatchingRun
        {
            Id = Guid.NewGuid(), SemesterId = semesterId, RunById = runById, Strategy = strategy, ParametersJson = parameters.ToJsonString(),
            CreatedAt = DateTimeOffset.UtcNow,
            Summary = $"Đã xếp {assigned.Count}/{students.Count}; giữ {locked.Count} cặp đã khóa; chưa ghép {students.Count - assigned.Count}; nguyện vọng 1: {firstChoiceRate:0.0}%; nguyện vọng 1–3: {topThreeRate:0.0}%; cặp bất ổn: {blockingPairs}; thứ hạng trung bình {(ranked.Count == 0 ? "—" : ranked.Average().ToString("0.0"))}."
        };
        foreach (var (studentId, topicId) in assigned)
        {
            var rank = preferences[studentId].IndexOf(topicId) + 1;
            run.Assignments.Add(new MatchingAssignment { Id = Guid.NewGuid(), MatchingRunId = run.Id, StudentId = studentId, TopicId = topicId, PreferenceRank = rank, IsLocked = locked.ContainsKey(studentId) });
        }
        db.MatchingRuns.Add(run);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return run;
    }

    public async Task PublishAsync(Guid runId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var run = await db.MatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy lần chạy ghép.");
        if (run.IsPublished) throw new InvalidOperationException("Lần chạy này đã được công bố.");
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == run.SemesterId && x.Kind == SemesterKind.Capstone, ct)
            ?? throw new InvalidOperationException("Không tìm thấy đợt đồ án.");
        if (semester.IsArchived || !semester.IsActive)
            throw new InvalidOperationException("Đợt đã khóa hoặc lưu trữ, không thể công bố phân công mới.");
        if (DateTimeOffset.UtcNow < semester.RegistrationClosesAt)
            throw new InvalidOperationException("Đợt vẫn đang nhận nguyện vọng. Chỉ công bố sau khi đăng ký đóng.");
        var savedParameters = JsonNode.Parse(run.ParametersJson)?.AsObject();
        var expectedFingerprint = savedParameters?["InputFingerprint"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(expectedFingerprint))
            throw new InvalidOperationException("Bản chạy thử cũ chưa lưu dữ liệu đầu vào. Hãy tạo bản chạy mới trước khi công bố.");
        var currentFingerprint = await ComputeInputFingerprintAsync(run.SemesterId, ct);
        if (!string.Equals(expectedFingerprint, currentFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Nguyện vọng, danh sách sinh viên, đề tài hoặc phân công nhóm đã đổi sau lần chạy này. Hãy tạo và rà soát bản chạy mới.");
        await ValidatePublishCapacityAsync(run, ct);
        var assignments = run.Assignments.GroupBy(x => x.TopicId).ToList();
        foreach (var group in assignments)
        {
            var topic = await db.Topics.FirstAsync(x => x.Id == group.Key, ct);
            var chosenStudents = group.Select(x => x.StudentId).ToHashSet();
            var existingTeams = await db.Teams.Include(x => x.Members).Where(x => x.SemesterId == run.SemesterId && x.Members.Any(m => chosenStudents.Contains(m.StudentId))).ToListAsync(ct);
            foreach (var team in existingTeams)
            {
                if (team.Members.All(m => chosenStudents.Contains(m.StudentId))) team.TopicId = topic.Id;
            }
            var alreadyGrouped = existingTeams.SelectMany(x => x.Members).Select(x => x.StudentId).ToHashSet();
            var newStudents = chosenStudents.Where(x => !alreadyGrouped.Contains(x)).ToList();
            foreach (var chunk in newStudents.Chunk(Math.Max(1, topic.MaxMembersPerTeam)))
            {
                var profiles = new List<AppUser>();
                foreach (var studentId in chunk) { var profile = await users.FindByIdAsync(studentId.ToString()); if (profile is not null) profiles.Add(profile); }
                if (profiles.Count == 0) continue;
                var team = new Team { Id = Guid.NewGuid(), Name = $"Nhóm {profiles[0].FullName}", InviteCode = InviteCodes.New(), TopicId = topic.Id, SemesterId = run.SemesterId, LeaderId = profiles[0].Id, CreatedAt = DateTimeOffset.UtcNow };
                foreach (var profile in profiles) team.Members.Add(new TeamMember { TeamId = team.Id, StudentId = profile.Id, SemesterId = run.SemesterId, JoinedAt = DateTimeOffset.UtcNow });
                db.Teams.Add(team);
            }
        }
        await db.SaveChangesAsync(ct);
        foreach (var topicId in assignments.Select(x => x.Key))
        {
            var topic = await db.Topics.FirstAsync(x => x.Id == topicId, ct);
            topic.CurrentTeams = await db.Teams.CountAsync(x => x.TopicId == topicId, ct);
        }
        run.IsPublished = true;
        var publishedAt = DateTimeOffset.UtcNow;
        foreach (var assignment in run.Assignments)
        {
            var topic = await db.Topics.FirstAsync(x => x.Id == assignment.TopicId, ct);
            db.AppNotifications.Add(new AppNotification { Id = Guid.NewGuid(), UserId = assignment.StudentId, SemesterId = run.SemesterId, Title = "Đã có kết quả ghép đề tài", Body = $"Bạn được ghép với đề tài: {topic.Title}.", Link = "/Student/MatchingResults", CreatedAt = publishedAt });
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task ValidatePublishCapacityAsync(MatchingRun run, CancellationToken ct)
    {
        var topicIds = run.Assignments.Select(item => item.TopicId).Distinct().ToArray();
        var topics = await db.Topics.Where(item => topicIds.Contains(item.Id) && item.SemesterId == run.SemesterId)
            .ToDictionaryAsync(item => item.Id, ct);
        if (topics.Count != topicIds.Length)
            throw new InvalidOperationException("Có đề tài trong bản chạy không còn thuộc đợt này. Hãy tạo phương án mới.");

        var teams = await db.Teams.Include(team => team.Members)
            .Where(team => team.SemesterId == run.SemesterId).ToListAsync(ct);
        var teamByStudent = teams.SelectMany(team => team.Members.Select(member => (member.StudentId, Team: team)))
            .ToDictionary(item => item.StudentId, item => item.Team);
        var assigned = run.Assignments.ToDictionary(item => item.StudentId, item => item.TopicId);
        var topicOwners = await db.Topics.AsNoTracking().Where(topic => topic.SemesterId == run.SemesterId)
            .Select(topic => new { topic.Id, topic.LecturerId, topic.Title, topic.Lecturer.FullName, SupervisorCapacity = topic.Lecturer.LecturerProfile == null ? null : topic.Lecturer.LecturerProfile.SupervisorCapacity })
            .ToDictionaryAsync(topic => topic.Id, ct);
        var semesterCapacityOverrides = await db.SemesterLecturerCapacities.AsNoTracking()
            .Where(item => item.SemesterId == run.SemesterId)
            .ToDictionaryAsync(item => item.LecturerId, item => (int?)item.AdvisorCapacity, ct);
        var supervisedStudents = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var team in teams.Where(team => team.TopicId.HasValue && topicOwners.ContainsKey(team.TopicId.Value)))
        {
            var lecturerId = topicOwners[team.TopicId!.Value].LecturerId;
            if (!supervisedStudents.TryGetValue(lecturerId, out var ids)) supervisedStudents[lecturerId] = ids = [];
            ids.UnionWith(team.Members.Select(member => member.StudentId));
        }
        foreach (var assignment in run.Assignments)
        {
            if (!topicOwners.TryGetValue(assignment.TopicId, out var owner)) continue;
            if (!supervisedStudents.TryGetValue(owner.LecturerId, out var ids)) supervisedStudents[owner.LecturerId] = ids = [];
            ids.Add(assignment.StudentId);
        }
        foreach (var (lecturerId, studentIds) in supervisedStudents)
        {
            var ownedTopic = topicOwners.Values.First(topic => topic.LecturerId == lecturerId);
            var advisorCapacity = semesterCapacityOverrides.GetValueOrDefault(lecturerId) ?? ownedTopic.SupervisorCapacity;
            if (advisorCapacity.HasValue && studentIds.Count > advisorCapacity.Value)
                throw new InvalidOperationException($"Giảng viên {ownedTopic.FullName} vượt hạn mức {advisorCapacity} sinh viên trong đợt này. Hãy điều chỉnh phân công trước khi công bố.");
        }

        foreach (var team in teams)
        {
            var membersInRun = team.Members.Where(member => assigned.ContainsKey(member.StudentId)).ToList();
            if (membersInRun.Count == 0) continue;

            if (team.TopicId is Guid currentTopicId)
            {
                if (membersInRun.Any(member => assigned[member.StudentId] != currentTopicId))
                    throw new InvalidOperationException($"Nhóm {team.Name} đã có đề tài khác với bản ghép. Hãy làm mới phương án trước khi công bố.");
                continue;
            }

            if (membersInRun.Count != team.Members.Count
                || membersInRun.Select(member => assigned[member.StudentId]).Distinct().Count() != 1)
                throw new InvalidOperationException($"Các thành viên nhóm {team.Name} chưa được ghép cùng một đề tài. Hãy ghép đủ cả nhóm trước khi công bố.");

            var targetTopic = topics[assigned[membersInRun[0].StudentId]];
            if (team.Members.Count > targetTopic.MaxMembersPerTeam)
                throw new InvalidOperationException($"Nhóm {team.Name} vượt số thành viên tối đa của đề tài {targetTopic.Title}.");
            if (targetTopic.Status != TopicStatus.Open)
                throw new InvalidOperationException($"Đề tài {targetTopic.Title} đã đóng đăng ký. Hãy chọn đề tài khác trước khi công bố.");
        }

        foreach (var group in run.Assignments.GroupBy(item => item.TopicId))
        {
            var topicId = group.Key;
            var assignments = group.ToList();
            var topic = topics[topicId];
            if (topic.Status != TopicStatus.Open
                && assignments.Any(assignment => !teamByStudent.TryGetValue(assignment.StudentId, out var team) || team.TopicId != topicId))
                throw new InvalidOperationException($"Đề tài {topic.Title} đã đóng đăng ký. Hãy chọn đề tài khác trước khi công bố.");

            var existingTeams = teams.Count(team => team.TopicId == topicId);
            var assignedExistingTeams = teams.Count(team => team.TopicId is null && team.Members.Count > 0
                && team.Members.All(member => assigned.TryGetValue(member.StudentId, out var assignedTopic) && assignedTopic == topicId));
            var newStudentCount = assignments.Count(assignment => !teamByStudent.ContainsKey(assignment.StudentId));
            var maxMembers = Math.Max(1, topic.MaxMembersPerTeam);
            var newStudentTeams = (newStudentCount + maxMembers - 1) / maxMembers;
            if (existingTeams + assignedExistingTeams + newStudentTeams > topic.MaxTeams)
                throw new InvalidOperationException($"Đề tài {topic.Title} không còn đủ số nhóm. Điều chỉnh phương án rồi thử công bố lại.");
        }
    }

    public async Task RefreshSummaryAsync(Guid runId, CancellationToken ct)
    {
        var run = await db.MatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct)
            ?? throw new InvalidOperationException("Matching run not found.");
        var semester = await db.Semesters.FirstAsync(x => x.Id == run.SemesterId, ct);
        var roster = await GetEligibleRosterIdsAsync(semester, ct);
        var students = (await users.GetUsersInRoleAsync("Student")).Where(x => x.IsActive && roster.Contains(x.Id)
            && (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa) && (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits)
            && (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department)
            && (semester.AllowsGroups() || string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major)).ToList();
        var topics = await db.Topics.Where(x => x.SemesterId == run.SemesterId && x.Status == TopicStatus.Open).ToListAsync(ct);
        var topicIds = topics.Select(x => x.Id).ToHashSet();
        var savedPreferences = await db.TopicPreferences.Where(x => x.SemesterId == run.SemesterId && topicIds.Contains(x.TopicId)).ToListAsync(ct);
        var preferences = students.ToDictionary(s => s.Id, s => savedPreferences.Where(p => p.StudentId == s.Id).OrderBy(p => p.Rank).Select(p => p.TopicId).ToList());
        var advisorRanks = await db.AdvisorStudentPreferences.Where(x => x.SemesterId == run.SemesterId).ToDictionaryAsync(x => (x.LecturerId, x.StudentId), x => x.Rank, ct);
        var assignments = run.Assignments.Where(x => students.Any(s => s.Id == x.StudentId)).GroupBy(x => x.StudentId).ToDictionary(x => x.Key, x => x.Last().TopicId);
        var ranks = assignments.Where(x => preferences[x.Key].Contains(x.Value)).Select(x => preferences[x.Key].IndexOf(x.Value) + 1).ToList();
        var locked = run.Assignments.Where(x => x.IsLocked).Select(x => x.StudentId).ToHashSet();
        var capacities = topics.ToDictionary(x => x.Id, x => x.MaxTeams * x.MaxMembersPerTeam);
        var registrationOrder = BuildRegistrationPriority(students, savedPreferences);
        var blockingPairs = CountBlockingPairs(students, topics, preferences, capacities, assignments, advisorRanks,
            JsonSerializer.Deserialize<MatchingCriteria>(run.ParametersJson) ?? new MatchingCriteria(), registrationOrder, locked);
        run.Summary = $"Đã xếp {assignments.Count}/{students.Count}; giữ {locked.Count} cặp khóa; chưa ghép {students.Count - assignments.Count}; nguyện vọng 1: {(students.Count == 0 ? 0 : ranks.Count(x => x == 1) * 100m / students.Count):0.0}%; nguyện vọng 1–3: {(students.Count == 0 ? 0 : ranks.Count(x => x <= 3) * 100m / students.Count):0.0}%; cặp bất ổn: {blockingPairs}; thứ hạng trung bình {(ranks.Count == 0 ? "—" : ranks.Average().ToString("0.0"))}.";
        await db.SaveChangesAsync(ct);
    }

    private static Dictionary<Guid, Guid> SerialByGpa(List<AppUser> students, IReadOnlyCollection<Topic> topics, Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var result = new Dictionary<Guid, Guid>();
        var topicMap = topics.ToDictionary(x => x.Id);
        var candidates = students.OrderByDescending(student =>
        {
            var preferredTopics = preferences[student.Id].Select(id => topicMap[id]).ToList();
            var skillFit = preferredTopics.Count == 0 ? 0m : preferredTopics.Max(topic => SkillFit(student.Skills, topic));
            return WeightedStudentPriority(student, criteria, registrationOrder.GetValueOrDefault(student.Id), skillFit);
        }).ThenBy(x => x.UserName, StringComparer.Ordinal).ToList();
        foreach (var student in candidates)
        foreach (var topicId in preferences[student.Id].OrderByDescending(id => TopicUtility(student, topicMap[id], preferences[student.Id], id, null, criteria, registrationOrder)).ThenBy(id => preferences[student.Id].IndexOf(id)))
            if (seats[topicId] > 0) { result[student.Id] = topicId; seats[topicId]--; break; }
        return result;
    }

    private static Dictionary<Guid, Guid> DeferredAcceptance(List<AppUser> students, List<Topic> topics, Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats, IReadOnlyDictionary<(Guid LecturerId, Guid StudentId), int> advisorRanks, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var priority = students.ToDictionary(x => x.Id, x => (User: x, Name: x.UserName ?? ""));
        var lecturerByTopic = topics.ToDictionary(x => x.Id, x => x.LecturerId);
        var cursor = students.ToDictionary(x => x.Id, _ => 0);
        var held = topics.ToDictionary(x => x.Id, _ => new List<Guid>());
        var pending = new Queue<Guid>(students.Select(x => x.Id));
        while (pending.TryDequeue(out var studentId))
        {
            var list = preferences[studentId];
            if (cursor[studentId] >= list.Count) continue;
            var topicId = list[cursor[studentId]++];
            var candidates = held[topicId].Append(studentId)
                .OrderByDescending(x => TopicUtility(priority[x].User, topics.First(t => t.Id == topicId), preferences[x], topicId,
                    advisorRanks.GetValueOrDefault((lecturerByTopic[topicId], x), int.MaxValue) is var rank && rank != int.MaxValue ? rank : null,
                    criteria, registrationOrder))
                .ThenBy(x => priority[x].Name, StringComparer.Ordinal).ToList();
            held[topicId] = candidates.Take(seats[topicId]).ToList();
            foreach (var rejected in candidates.Skip(seats[topicId])) pending.Enqueue(rejected);
        }
        return held.SelectMany(x => x.Value.Select(student => (student, topic: x.Key))).ToDictionary(x => x.student, x => x.topic);
    }

    private static Dictionary<Guid, Guid> DeferredAcceptanceTopics(List<AppUser> students, List<Topic> topics,
        Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats,
        IReadOnlyDictionary<(Guid LecturerId, Guid StudentId), int> advisorRanks,
        MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var studentById = students.ToDictionary(student => student.Id);
        var topicById = topics.ToDictionary(topic => topic.Id);
        var advisorByTopic = topics.ToDictionary(topic => topic.Id, topic => topic.LecturerId);
        var topicPreferenceRanks = topics.ToDictionary(topic => topic.Id, topic =>
            students.Where(student => preferences[student.Id].Contains(topic.Id))
                .OrderByDescending(student => TopicUtility(student, topic, preferences[student.Id], topic.Id,
                    advisorRanks.TryGetValue((topic.LecturerId, student.Id), out var rank) ? rank : null,
                    criteria, registrationOrder))
                .ThenBy(student => student.UserName, StringComparer.Ordinal)
                .Select(student => student.Id)
                .ToList());
        var nextCandidate = topics.ToDictionary(topic => topic.Id, _ => 0);
        var heldByTopic = topics.ToDictionary(topic => topic.Id, _ => new List<Guid>());
        var assigned = new Dictionary<Guid, Guid>();
        var pendingTopics = new Queue<Guid>(topics.Where(topic => seats.GetValueOrDefault(topic.Id) > 0).Select(topic => topic.Id));
        var queued = pendingTopics.ToHashSet();

        while (pendingTopics.TryDequeue(out var topicId))
        {
            queued.Remove(topicId);
            var capacity = seats.GetValueOrDefault(topicId);
            var candidates = topicPreferenceRanks[topicId];
            while (heldByTopic[topicId].Count < capacity && nextCandidate[topicId] < candidates.Count)
            {
                var studentId = candidates[nextCandidate[topicId]++];
                if (!assigned.TryGetValue(studentId, out var currentTopicId))
                {
                    assigned[studentId] = topicId;
                    heldByTopic[topicId].Add(studentId);
                    continue;
                }

                var studentPreferences = preferences[studentId];
                var currentRank = studentPreferences.IndexOf(currentTopicId);
                var proposedRank = studentPreferences.IndexOf(topicId);
                if (proposedRank < 0 || currentRank >= 0 && proposedRank >= currentRank) continue;

                heldByTopic[currentTopicId].Remove(studentId);
                assigned[studentId] = topicId;
                heldByTopic[topicId].Add(studentId);
                if (heldByTopic[currentTopicId].Count < seats.GetValueOrDefault(currentTopicId)
                    && nextCandidate[currentTopicId] < topicPreferenceRanks[currentTopicId].Count
                    && queued.Add(currentTopicId))
                    pendingTopics.Enqueue(currentTopicId);
            }
        }

        return assigned;
    }

    private static Dictionary<Guid, Guid> HungarianByPreference(List<AppUser> students, List<Topic> topics, Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats, IReadOnlyDictionary<(Guid LecturerId, Guid StudentId), int> advisorRanks, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var slots = topics.SelectMany(topic => Enumerable.Repeat(topic.Id, seats[topic.Id])).ToList();
        var columns = Math.Max(students.Count, slots.Count);
        var costs = new long[students.Count, columns];
        var lecturerByTopic = topics.ToDictionary(x => x.Id, x => x.LecturerId);
        for (var row = 0; row < students.Count; row++)
        {
            var ranked = preferences[students[row].Id].Select((topicId, index) => (topicId, rank: index + 1)).ToDictionary(x => x.topicId, x => x.rank);
            for (var col = 0; col < slots.Count; col++)
            {
                if (!ranked.TryGetValue(slots[col], out var rank)) { costs[row, col] = 1_000_000L; continue; }
                var advisorRank = advisorRanks.GetValueOrDefault((lecturerByTopic[slots[col]], students[row].Id), int.MaxValue);
                int? advisorPreference = advisorRank == int.MaxValue ? null : advisorRank;
                var utility = TopicUtility(students[row], topics.First(x => x.Id == slots[col]), preferences[students[row].Id], slots[col], advisorPreference, criteria, registrationOrder);
                costs[row, col] = -(long)decimal.Round(utility * 1_000_000m, 0);
            }
            for (var col = slots.Count; col < columns; col++) costs[row, col] = 0;
        }

        // Rectangular Hungarian algorithm for minimum cost, with one dummy column per unassigned student.
        var u = new long[students.Count + 1]; var v = new long[columns + 1];
        var p = new int[columns + 1]; var way = new int[columns + 1];
        for (var i = 1; i <= students.Count; i++)
        {
            p[0] = i; var j0 = 0; var minv = Enumerable.Repeat(long.MaxValue / 4, columns + 1).ToArray(); var used = new bool[columns + 1];
            do
            {
                used[j0] = true; var i0 = p[j0]; long delta = long.MaxValue / 4; var j1 = 0;
                for (var j = 1; j <= columns; j++) if (!used[j])
                {
                    var cur = costs[i0 - 1, j - 1] - u[i0] - v[j];
                    if (cur < minv[j]) { minv[j] = cur; way[j] = j0; }
                    if (minv[j] < delta) { delta = minv[j]; j1 = j; }
                }
                for (var j = 0; j <= columns; j++) if (used[j]) { u[p[j]] += delta; v[j] -= delta; } else minv[j] -= delta;
                j0 = j1;
            } while (p[j0] != 0);
            do { var j1 = way[j0]; p[j0] = p[j1]; j0 = j1; } while (j0 != 0);
        }
        var result = new Dictionary<Guid, Guid>();
        for (var col = 1; col <= columns; col++)
        {
            var row = p[col] - 1;
                if (row >= 0 && col <= slots.Count && costs[row, col - 1] < 0) result[students[row].Id] = slots[col - 1];
        }
        return result;
    }

    private static IReadOnlyDictionary<Guid, decimal> BuildRegistrationPriority(IReadOnlyCollection<AppUser> students, IReadOnlyCollection<TopicPreference> preferences)
    {
        var registered = preferences.GroupBy(x => x.StudentId).ToDictionary(x => x.Key, x => x.Min(p => p.UpdatedAt));
        var ordered = students.Where(x => registered.ContainsKey(x.Id)).OrderBy(x => registered[x.Id]).ThenBy(x => x.UserName, StringComparer.Ordinal).ToList();
        if (ordered.Count <= 1) return ordered.ToDictionary(x => x.Id, _ => 1m);
        return ordered.Select((student, index) => (student.Id, Score: 1m - index / (decimal)(ordered.Count - 1)))
            .ToDictionary(x => x.Id, x => x.Score);
    }

    private static decimal WeightedStudentPriority(AppUser student, MatchingCriteria criteria, decimal registrationPriority, decimal skillFit)
    {
        var priorityWeight = criteria.GpaWeight + criteria.RegistrationTimeWeight + criteria.SkillFitWeight;
        if (priorityWeight == 0) return 0;
            return ((student.GPA ?? 0m) / 4m * criteria.GpaWeight + registrationPriority * criteria.RegistrationTimeWeight + skillFit * criteria.SkillFitWeight) / priorityWeight;
    }

    private static decimal TopicUtility(AppUser student, Topic topic, IReadOnlyList<Guid> preferences, Guid topicId, int? lecturerRank, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationPriority)
    {
        var rankIndex = preferences.ToList().IndexOf(topicId);
        var studentPreference = rankIndex < 0 ? 0m : 1m - rankIndex / (decimal)Math.Max(1, preferences.Count);
        var lecturerPreference = lecturerRank is > 0 ? 1m / lecturerRank.Value : 0m;
        var gpa = Math.Clamp((student.GPA ?? 0m) / 4m, 0m, 1m);
        var time = registrationPriority.GetValueOrDefault(student.Id);
        var skill = SkillFit(student.Skills, topic);
        return (studentPreference * criteria.StudentPreferenceWeight
            + lecturerPreference * criteria.LecturerPreferenceWeight
            + gpa * criteria.GpaWeight
            + time * criteria.RegistrationTimeWeight
            + skill * criteria.SkillFitWeight) / 100m;
    }

    private static decimal SkillFit(string skills, Topic topic)
    {
        var required = SplitTerms($"{topic.Field} {topic.Technologies} {topic.KnowledgeRequirements} {topic.Title}");
        if (required.Count == 0) return 0;
        var owned = SplitTerms(skills);
        return owned.Count == 0 ? 0 : required.Count(owned.Contains) / (decimal)required.Count;
    }

    private static HashSet<string> SplitTerms(string value) => value
        .Split([' ', ',', ';', '/', '-', '\\', '.', ':', '(', ')', '[', ']', '+', '#'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => x.Length >= 2).Select(x => x.ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static int CountBlockingPairs(IReadOnlyCollection<AppUser> students, IReadOnlyCollection<Topic> topics,
        IReadOnlyDictionary<Guid, List<Guid>> preferences, IReadOnlyDictionary<Guid, int> capacities,
        IReadOnlyDictionary<Guid, Guid> assigned, IReadOnlyDictionary<(Guid LecturerId, Guid StudentId), int> advisorRanks,
        MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder, IReadOnlySet<Guid> lockedStudents)
    {
        var byTopic = assigned.GroupBy(x => x.Value).ToDictionary(x => x.Key, x => x.Select(a => a.Key).ToList());
        var studentById = students.ToDictionary(x => x.Id);
        var topicById = topics.ToDictionary(x => x.Id);
        var lecturerByTopic = topics.ToDictionary(x => x.Id, x => x.LecturerId);
        var blocking = 0;
        foreach (var student in students)
        {
            if (lockedStudents.Contains(student.Id)) continue;
            var currentRank = assigned.TryGetValue(student.Id, out var currentTopic) && preferences[student.Id].Contains(currentTopic)
                ? preferences[student.Id].IndexOf(currentTopic) + 1 : int.MaxValue;
            var betterChoices = currentRank == int.MaxValue ? preferences[student.Id] : preferences[student.Id].Take(currentRank - 1);
            foreach (var topicId in betterChoices)
            {
                var held = byTopic.GetValueOrDefault(topicId, []);
                if (held.Count < capacities[topicId]) { blocking++; continue; }
                if (held.Count == 0) continue;
                var lecturerId = lecturerByTopic[topicId];
                var candidateRank = advisorRanks.GetValueOrDefault((lecturerId, student.Id), int.MaxValue);
                int? candidateAdvisorRank = candidateRank == int.MaxValue ? null : candidateRank;
                var candidateUtility = TopicUtility(student, topicById[topicId], preferences[student.Id], topicId,
                    candidateAdvisorRank, criteria, registrationOrder);
                var worstHeld = held.Select(studentId =>
                {
                    var heldRank = advisorRanks.GetValueOrDefault((lecturerId, studentId), int.MaxValue);
                    int? heldAdvisorRank = heldRank == int.MaxValue ? null : heldRank;
                    return (StudentId: studentId, Utility: TopicUtility(studentById[studentId], topicById[topicId],
                        preferences[studentId], topicId, heldAdvisorRank, criteria, registrationOrder));
                }).OrderBy(x => x.Utility)
                    .ThenByDescending(x => studentById[x.StudentId].UserName, StringComparer.Ordinal)
                    .First();
                if (candidateUtility > worstHeld.Utility ||
                    candidateUtility == worstHeld.Utility && string.Compare(student.UserName ?? "", studentById[worstHeld.StudentId].UserName ?? "", StringComparison.Ordinal) < 0)
                    blocking++;
            }
        }
        return blocking;
    }

    private async Task<string> ComputeInputFingerprintAsync(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == semesterId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy đợt đồ án.");
        var rosterIds = (await GetEligibleRosterIdsAsync(semester, ct)).OrderBy(x => x).ToList();
        var allStudents = await users.GetUsersInRoleAsync("Student");
        var eligibleStudents = allStudents.Where(x => x.IsActive && rosterIds.Contains(x.Id)
            && (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa)
            && (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits)
            && (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department)
            && (semester.AllowsGroups() || string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major))
            .OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.UserName, x.IsActive, x.Department, x.Major, x.GPA, x.CompletedCredits, x.Skills })
            .ToList();
        var topics = await db.Topics.AsNoTracking().Where(x => x.SemesterId == semesterId).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Title, x.Field, x.Technologies, x.KnowledgeRequirements, x.LecturerId, x.MaxTeams, x.MaxMembersPerTeam, x.Status })
            .ToListAsync(ct);
        var lecturerIds = topics.Select(topic => topic.LecturerId).Distinct().ToList();
        var lecturerCapacities = await db.Users.AsNoTracking().Where(user => lecturerIds.Contains(user.Id)).OrderBy(user => user.Id)
            .Select(user => new { user.Id, SupervisorCapacity = user.LecturerProfile == null ? null : user.LecturerProfile.SupervisorCapacity }).ToListAsync(ct);
        var topicPreferences = await db.TopicPreferences.AsNoTracking().Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.StudentId).ThenBy(x => x.Rank).ThenBy(x => x.TopicId)
            .Select(x => new { x.StudentId, x.TopicId, x.Rank, x.UpdatedAt }).ToListAsync(ct);
        var advisorPreferences = await db.AdvisorStudentPreferences.AsNoTracking().Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.LecturerId).ThenBy(x => x.Rank).ThenBy(x => x.StudentId)
            .Select(x => new { x.LecturerId, x.StudentId, x.Rank }).ToListAsync(ct);
        var teams = await db.Teams.AsNoTracking().Include(x => x.Members).Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.Id).ToListAsync(ct);
        var snapshot = new
        {
            Semester = new { semester.Id, semester.Kind, semester.AcademicPeriodId, semester.AcademicCourseId, semester.AcademicCohortId, semester.IsActive, semester.IsArchived, semester.RegistrationOpensAt, semester.RegistrationClosesAt, semester.Department, semester.Major, semester.MinimumGpa, semester.MinimumCredits },
            Roster = rosterIds,
            Students = eligibleStudents,
            Topics = topics,
            LecturerCapacities = lecturerCapacities,
            TopicPreferences = topicPreferences,
            AdvisorPreferences = advisorPreferences,
            Teams = teams.Select(team => new { team.Id, team.Name, team.TopicId, team.CreatedAt, MemberIds = team.Members.Select(member => member.StudentId).OrderBy(id => id).ToList() }).ToList()
        };
        var json = JsonSerializer.Serialize(snapshot);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private async Task<HashSet<Guid>> GetEligibleRosterIdsAsync(Semester semester, CancellationToken ct)
    {
        var rosterIds = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semester.Id)
            .Select(item => item.StudentId).ToHashSetAsync(ct);
        if (semester.AllowsGroups() || !semester.AcademicCohortId.HasValue || rosterIds.Count == 0) return rosterIds;
        var classIds = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive
                && item.ParentId == semester.AcademicCohortId.Value)
            .Select(item => item.Id).ToListAsync(ct);
        return await db.StudentProfiles.AsNoTracking().Where(profile => rosterIds.Contains(profile.UserId)
                && profile.AcademicClassId.HasValue && classIds.Contains(profile.AcademicClassId.Value))
            .Select(profile => profile.UserId).ToHashSetAsync(ct);
    }

    private static void NormalizeTeamAssignments(IReadOnlyCollection<Team> teams,
        IReadOnlyCollection<Team> registeredTeams, IReadOnlyCollection<AppUser> students,
        IReadOnlyCollection<Topic> topics, IReadOnlyDictionary<Guid, List<Guid>> preferences,
        IReadOnlyDictionary<Guid, int> capacities, IReadOnlyDictionary<Guid, int> currentTeamCounts,
        IDictionary<Guid, Guid> assigned, IReadOnlySet<Guid> eligibleIds,
        IReadOnlyDictionary<Guid, Guid> locked)
    {
        var maxPreferenceCount = topics.Count + 1;
        var allTeamMemberIds = registeredTeams.Concat(teams).SelectMany(team => team.Members.Select(member => member.StudentId)).ToHashSet();
        foreach (var team in teams.OrderBy(x => x.CreatedAt))
        {
            var members = team.Members.Select(x => x.StudentId).ToList();
            if (members.Count == 0) continue;
            if (members.Any(x => !eligibleIds.Contains(x)))
            {
                if (members.Any(locked.ContainsKey))
                    throw new InvalidOperationException($"Nhóm {team.Name} có thành viên không đủ điều kiện trong khi đã khóa phân công.");
                foreach (var member in members) assigned.Remove(member);
                continue;
            }
            var fixedTopics = members.Where(locked.ContainsKey).Select(x => locked[x]).Distinct().ToList();
            if (fixedTopics.Count > 1) throw new InvalidOperationException($"Nhóm {team.Name} có các cặp khóa khác đề tài; hãy mở khóa trước khi chạy lại.");
            var matched = members.Where(assigned.ContainsKey).ToList();
            if (matched.Count == 0) continue;
            var candidates = topics.Select(topic =>
            {
                var currentTopicCount = assigned.Count(x => x.Value == topic.Id);
                var teamAlreadyHere = members.Count(x => assigned.TryGetValue(x, out var assignedTopic) && assignedTopic == topic.Id);
                var projected = currentTopicCount - teamAlreadyHere + members.Count;
                var rankCost = members.Sum(studentId => preferences[studentId].IndexOf(topic.Id) is var index && index >= 0 ? index + 1 : maxPreferenceCount + 1);
                var teamSlots = PlannedTeamSlots(topic.Id, Math.Max(1, topic.MaxMembersPerTeam), teams,
                    allTeamMemberIds, currentTeamCounts, assigned, members);
                return (TopicId: topic.Id, Projected: projected, TeamSlots: teamSlots, RankCost: rankCost);
            }).Where(x => x.Projected <= capacities.GetValueOrDefault(x.TopicId)
                && x.TeamSlots <= topics.First(topic => topic.Id == x.TopicId).MaxTeams
                && (fixedTopics.Count == 0 || x.TopicId == fixedTopics[0]))
                .OrderBy(x => x.RankCost).ThenBy(x => x.TopicId).ToList();
            if (candidates.Count == 0)
            {
                if (members.Any(locked.ContainsKey))
                    throw new InvalidOperationException($"Các cặp đã khóa của nhóm {team.Name} vượt số nhóm còn lại. Hãy mở khóa và chạy lại.");
                foreach (var member in members) assigned.Remove(member);
                continue;
            }
            foreach (var member in members) assigned[member] = candidates[0].TopicId;
        }
    }

    private static int PlannedTeamSlots(Guid topicId, int maxMembersPerTeam,
        IReadOnlyCollection<Team> unassignedTeams,
        IReadOnlySet<Guid> allTeamMemberIds, IReadOnlyDictionary<Guid, int> currentTeamCounts,
        IDictionary<Guid, Guid> assigned, IReadOnlyCollection<Guid> candidateMembers)
    {
        var groupTeams = unassignedTeams.Count(team => team.Members.Count > 0
            && team.Members.All(member => candidateMembers.Contains(member.StudentId)
                || assigned.TryGetValue(member.StudentId, out var assignedTopic) && assignedTopic == topicId));
        var individualCount = assigned.Count(pair => pair.Value == topicId && !allTeamMemberIds.Contains(pair.Key)
            && !candidateMembers.Contains(pair.Key))
            + candidateMembers.Count(studentId => !allTeamMemberIds.Contains(studentId));
        var individualTeams = (individualCount + maxMembersPerTeam - 1) / maxMembersPerTeam;
        return currentTeamCounts.GetValueOrDefault(topicId) + groupTeams + individualTeams;
    }
}
