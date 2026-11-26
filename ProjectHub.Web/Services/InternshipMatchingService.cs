using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class InternshipMatchingService(AppDbContext db, UserManager<AppUser> users)
{
    private static readonly ApplicationStatus[] ActiveStatuses =
        [ApplicationStatus.Pending, ApplicationStatus.Interview, ApplicationStatus.Accepted];

    public async Task<InternshipMatchingRun> PreviewAsync(Guid semesterId, MatchingStrategy strategy, Guid runById, Guid? baseRunId, MatchingCriteria criteria, CancellationToken ct)
    {
        var weights = new[] { criteria.StudentPreferenceWeight, criteria.LecturerPreferenceWeight, criteria.GpaWeight, criteria.RegistrationTimeWeight, criteria.SkillFitWeight };
        if (weights.Any(weight => weight is < 0 or > 100) || criteria.TotalWeight != 100)
            throw new InvalidOperationException("Tổng tỷ trọng tiêu chí ghép phải bằng 100%.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == semesterId && x.Kind == SemesterKind.Internship, ct)
            ?? throw new InvalidOperationException("Không tìm thấy đợt thực tập.");
        if (semester.IsArchived || !semester.IsActive)
            throw new InvalidOperationException("Đợt đã khóa hoặc lưu trữ, không thể chạy ghép mới.");

        var opportunities = await db.InternshipOpportunities
            .Where(x => x.SemesterId == semesterId && x.IsApproved && x.IsOpen && x.Company.IsApproved && x.Company.IsActive)
            .OrderBy(x => x.Title).ToListAsync(ct);
        if (opportunities.Count == 0)
            throw new InvalidOperationException("Đợt này chưa có vị trí thực tập đã duyệt và đang mở.");

        var students = await EligibleStudentsAsync(semester, ct);
        if (students.Count == 0)
            throw new InvalidOperationException("Đợt này chưa có sinh viên đủ điều kiện trong danh sách.");

        var applications = await db.InternshipApplications.AsNoTracking()
            .Where(x => x.Opportunity.SemesterId == semesterId && ActiveStatuses.Contains(x.Status))
            .OrderBy(x => x.PreferenceRank).ThenBy(x => x.AppliedAt).ToListAsync(ct);
        var placements = await db.InternshipPlacements.AsNoTracking()
            .Where(x => x.SemesterId == semesterId && x.Status != InternshipPlacementStatus.Rejected)
            .ToListAsync(ct);

        var openIds = opportunities.Select(x => x.Id).ToHashSet();
        var eligibleIds = students.Select(x => x.Id).ToHashSet();
        var preferences = students.ToDictionary(student => student.Id, student => applications
            .Where(app => app.StudentId == student.Id && openIds.Contains(app.OpportunityId))
            .OrderBy(app => app.PreferenceRank).ThenBy(app => app.AppliedAt)
            .Select(app => app.OpportunityId).Distinct().ToList());
        var companyRanks = BuildCompanyRanks(opportunities, applications, students);
        var registrationOrder = BuildRegistrationPriority(students, applications);

        var locked = new Dictionary<Guid, Guid>();
        foreach (var placement in placements.Where(x => x.OpportunityId.HasValue && eligibleIds.Contains(x.StudentId) && openIds.Contains(x.OpportunityId.Value)))
            locked[placement.StudentId] = placement.OpportunityId!.Value;
        foreach (var accepted in applications.Where(x => x.Status == ApplicationStatus.Accepted && eligibleIds.Contains(x.StudentId) && openIds.Contains(x.OpportunityId)))
            locked.TryAdd(accepted.StudentId, accepted.OpportunityId);

        var usedSeats = placements.Where(x => x.OpportunityId.HasValue).GroupBy(x => x.OpportunityId!.Value)
            .ToDictionary(x => x.Key, x => x.Select(item => item.StudentId).Distinct().Count());
        var seats = opportunities.ToDictionary(x => x.Id, x => Math.Max(0, x.Capacity - usedSeats.GetValueOrDefault(x.Id)));
        var metricCapacities = opportunities.ToDictionary(x => x.Id, x => x.Capacity);

        if (baseRunId is Guid sourceId)
        {
            var source = await db.InternshipMatchingRuns.Include(x => x.Assignments)
                .FirstOrDefaultAsync(x => x.Id == sourceId && x.SemesterId == semesterId && !x.IsPublished, ct)
                ?? throw new InvalidOperationException("Chỉ có thể tiếp tục một bản chạy thử chưa công bố trong cùng đợt.");
            foreach (var pair in source.Assignments.Where(x => x.IsLocked))
            {
                if (!eligibleIds.Contains(pair.StudentId))
                    throw new InvalidOperationException("Một cặp đã khóa không còn sinh viên đủ điều kiện.");
                if (locked.TryGetValue(pair.StudentId, out var existing) && existing != pair.OpportunityId)
                    throw new InvalidOperationException("Một cặp đã khóa xung đột với hồ sơ thực tập hiện có.");
                if (!openIds.Contains(pair.OpportunityId))
                    throw new InvalidOperationException("Một cặp đã khóa không còn vị trí mở hợp lệ.");
                if (locked.ContainsKey(pair.StudentId)) continue;
                locked[pair.StudentId] = pair.OpportunityId;
                seats[pair.OpportunityId]--;
                if (seats[pair.OpportunityId] < 0)
                    throw new InvalidOperationException("Các cặp đã khóa vượt quá chỉ tiêu của vị trí.");
            }
        }

        var remainingStudents = students.Where(x => !locked.ContainsKey(x.Id)).ToList();
        var remainingSeats = new Dictionary<Guid, int>(seats);
        var computed = strategy switch
        {
            MatchingStrategy.GaleShapleyStudentProposing => DeferredAcceptanceStudents(remainingStudents, opportunities, preferences, remainingSeats, companyRanks, criteria, registrationOrder),
            MatchingStrategy.GaleShapleyTopicProposing => DeferredAcceptanceCompanies(remainingStudents, opportunities, preferences, remainingSeats, companyRanks, criteria, registrationOrder),
            MatchingStrategy.SerialDictatorshipByGpa => SerialByGpa(remainingStudents, opportunities, preferences, remainingSeats, criteria, registrationOrder),
            MatchingStrategy.HungarianMaximumPreference => HungarianByPreference(remainingStudents, opportunities, preferences, remainingSeats, companyRanks, criteria, registrationOrder),
            _ => throw new InvalidOperationException("Thuật toán ghép không được hỗ trợ.")
        };

        var assigned = new Dictionary<Guid, Guid>(locked);
        foreach (var pair in computed) assigned[pair.Key] = pair.Value;

        var ranked = assigned.Where(pair => preferences[pair.Key].Contains(pair.Value)).Select(pair => preferences[pair.Key].IndexOf(pair.Value) + 1).ToList();
        var firstChoiceRate = students.Count == 0 ? 0 : ranked.Count(x => x == 1) * 100m / students.Count;
        var topThreeRate = students.Count == 0 ? 0 : ranked.Count(x => x <= 3) * 100m / students.Count;
        var blockingPairs = CountBlockingPairs(students, opportunities, preferences, metricCapacities, assigned, companyRanks, criteria, registrationOrder, locked.Keys.ToHashSet());
        var parameters = JsonNode.Parse(JsonSerializer.Serialize(criteria))!.AsObject();
        parameters["InputFingerprint"] = await ComputeInputFingerprintAsync(semesterId, ct);
        var run = new InternshipMatchingRun
        {
            Id = Guid.NewGuid(), SemesterId = semesterId, RunById = runById, Strategy = strategy,
            ParametersJson = parameters.ToJsonString(), CreatedAt = DateTimeOffset.UtcNow,
            Summary = $"Đã xếp {assigned.Count}/{students.Count}; giữ {locked.Count} cặp đã khóa; chưa ghép {students.Count - assigned.Count}; nguyện vọng 1: {firstChoiceRate:0.0}%; nguyện vọng 1–3: {topThreeRate:0.0}%; cặp bất ổn: {blockingPairs}; thứ hạng trung bình {(ranked.Count == 0 ? "—" : ranked.Average().ToString("0.0"))}."
        };
        foreach (var (studentId, opportunityId) in assigned)
        {
            var rank = preferences[studentId].IndexOf(opportunityId) + 1;
            run.Assignments.Add(new InternshipMatchingAssignment
            {
                Id = Guid.NewGuid(), MatchingRunId = run.Id, StudentId = studentId, OpportunityId = opportunityId,
                PreferenceRank = rank > 0 ? rank : null, IsLocked = locked.ContainsKey(studentId)
            });
        }
        db.InternshipMatchingRuns.Add(run);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return run;
    }

    public async Task PublishAsync(Guid runId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var run = await db.InternshipMatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy lần chạy ghép thực tập.");
        if (run.IsPublished) throw new InvalidOperationException("Lần chạy này đã được công bố.");
        var semester = await db.Semesters.FirstOrDefaultAsync(x => x.Id == run.SemesterId && x.Kind == SemesterKind.Internship, ct)
            ?? throw new InvalidOperationException("Không tìm thấy đợt thực tập.");
        if (semester.IsArchived || !semester.IsActive)
            throw new InvalidOperationException("Đợt đã khóa hoặc lưu trữ, không thể công bố phân công mới.");
        if (DateTimeOffset.UtcNow < semester.RegistrationClosesAt)
            throw new InvalidOperationException("Đợt vẫn đang nhận ứng tuyển. Chỉ công bố sau khi đăng ký đóng.");
        var savedParameters = JsonNode.Parse(run.ParametersJson)?.AsObject();
        var expectedFingerprint = savedParameters?["InputFingerprint"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(expectedFingerprint))
            throw new InvalidOperationException("Bản chạy thử cũ chưa lưu dữ liệu đầu vào. Hãy tạo bản chạy mới trước khi công bố.");
        var currentFingerprint = await ComputeInputFingerprintAsync(run.SemesterId, ct);
        if (!string.Equals(expectedFingerprint, currentFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException("Hồ sơ ứng tuyển, vị trí hoặc phân công đã đổi sau lần chạy này. Hãy tạo và rà soát bản chạy mới.");

        await ValidateCapacityAsync(run, ct);

        var opportunityIds = run.Assignments.Select(x => x.OpportunityId).Distinct().ToArray();
        var opportunities = await db.InternshipOpportunities.Include(x => x.Company)
            .Where(x => opportunityIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var existing = await db.InternshipPlacements
            .Where(x => x.SemesterId == run.SemesterId && x.Status != InternshipPlacementStatus.Rejected)
            .ToListAsync(ct);
        var existingByStudent = existing.ToDictionary(x => x.StudentId);
        var now = DateTimeOffset.UtcNow;
        foreach (var assignment in run.Assignments)
        {
            if (!opportunities.TryGetValue(assignment.OpportunityId, out var opportunity))
                throw new InvalidOperationException("Có vị trí trong bản chạy không còn thuộc đợt này.");
            if (existingByStudent.TryGetValue(assignment.StudentId, out var placement))
            {
                if (placement.OpportunityId != assignment.OpportunityId)
                    throw new InvalidOperationException($"{placement.StudentId} đã có hồ sơ thực tập khác. Hãy điều chỉnh bản ghép trước khi công bố.");
                continue;
            }

            var created = new InternshipPlacement
            {
                Id = Guid.NewGuid(), SemesterId = run.SemesterId, StudentId = assignment.StudentId,
                CompanyId = opportunity.CompanyId, OpportunityId = opportunity.Id, IsApproved = false,
                Status = InternshipPlacementStatus.Pending, StartsAt = opportunity.StartsAt, EndsAt = opportunity.EndsAt
            };
            created.Events.Add(new InternshipPlacementEvent
            {
                Id = Guid.NewGuid(), ActorId = run.RunById, FromStatus = null, ToStatus = InternshipPlacementStatus.Pending,
                Action = "Công bố kết quả ghép thực tập", Note = $"Vị trí {opportunity.Title}.", CreatedAt = now
            });
            db.InternshipPlacements.Add(created);
            db.AppNotifications.Add(new AppNotification
            {
                Id = Guid.NewGuid(), UserId = assignment.StudentId, SemesterId = run.SemesterId,
                Title = "Đã có kết quả ghép thực tập",
                Body = $"Bạn được phân vào vị trí {opportunity.Title} tại {opportunity.Company.Name}. Khoa sẽ xét duyệt và phân công giảng viên.",
                Link = "/Student/Internships", CreatedAt = now
            });
        }

        run.IsPublished = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RefreshSummaryAsync(Guid runId, CancellationToken ct)
    {
        var run = await db.InternshipMatchingRuns.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == runId, ct)
            ?? throw new InvalidOperationException("Không tìm thấy lần chạy ghép thực tập.");
        var semester = await db.Semesters.FirstAsync(x => x.Id == run.SemesterId, ct);
        var students = await EligibleStudentsAsync(semester, ct);
        var ranked = run.Assignments.Where(x => x.PreferenceRank.HasValue).Select(x => x.PreferenceRank!.Value).ToList();
        var firstChoiceRate = students.Count == 0 ? 0 : ranked.Count(x => x == 1) * 100m / students.Count;
        var topThreeRate = students.Count == 0 ? 0 : ranked.Count(x => x <= 3) * 100m / students.Count;
        run.Summary = $"Đã xếp {run.Assignments.Count}/{students.Count}; giữ {run.Assignments.Count(x => x.IsLocked)} cặp đã khóa; chưa ghép {Math.Max(0, students.Count - run.Assignments.Count)}; nguyện vọng 1: {firstChoiceRate:0.0}%; nguyện vọng 1–3: {topThreeRate:0.0}%; thứ hạng trung bình {(ranked.Count == 0 ? "—" : ranked.Average().ToString("0.0"))}.";
        await db.SaveChangesAsync(ct);
    }

    private async Task ValidateCapacityAsync(InternshipMatchingRun run, CancellationToken ct)
    {
        var opportunityIds = run.Assignments.Select(x => x.OpportunityId).Distinct().ToArray();
        var opportunities = await db.InternshipOpportunities
            .Where(x => opportunityIds.Contains(x.Id) && x.SemesterId == run.SemesterId && x.IsApproved)
            .ToDictionaryAsync(x => x.Id, ct);
        if (opportunities.Count != opportunityIds.Length)
            throw new InvalidOperationException("Có vị trí trong bản chạy không còn mở hoặc đã bị gỡ. Hãy tạo phương án mới.");
        var existing = await db.InternshipPlacements
            .Where(x => x.SemesterId == run.SemesterId && x.Status != InternshipPlacementStatus.Rejected)
            .Select(x => new { x.StudentId, x.OpportunityId }).ToListAsync(ct);
        foreach (var group in run.Assignments.GroupBy(x => x.OpportunityId))
        {
            var opportunity = opportunities[group.Key];
            var existingCount = existing.Count(x => x.OpportunityId == group.Key);
            var extra = group.Count(item => existing.All(x => x.StudentId != item.StudentId));
            if (existingCount + extra > opportunity.Capacity)
                throw new InvalidOperationException($"Vị trí {opportunity.Title} vượt chỉ tiêu {opportunity.Capacity} sinh viên.");
        }
    }

    private async Task<List<AppUser>> EligibleStudentsAsync(Semester semester, CancellationToken ct)
    {
        var roster = await GetEligibleRosterIdsAsync(semester, ct);
        var students = (await users.GetUsersInRoleAsync("Student")).Where(x => x.IsActive && roster.Contains(x.Id)
            && (!semester.MinimumGpa.HasValue || x.GPA >= semester.MinimumGpa)
            && (!semester.MinimumCredits.HasValue || x.CompletedCredits >= semester.MinimumCredits)
            && (string.IsNullOrWhiteSpace(semester.Department) || x.Department == semester.Department)
            && (string.IsNullOrWhiteSpace(semester.Major) || x.Major == semester.Major))
            .OrderByDescending(x => x.GPA ?? 0).ThenBy(x => x.UserName).ToList();
        return students;
    }

    private static Dictionary<Guid, List<Guid>> BuildCompanyRanks(IReadOnlyCollection<InternshipOpportunity> opportunities,
        IReadOnlyCollection<InternshipApplication> applications, IReadOnlyCollection<AppUser> students)
    {
        var byId = students.ToDictionary(x => x.Id);
        return opportunities.ToDictionary(opportunity => opportunity.Id, opportunity => applications
            .Where(app => app.OpportunityId == opportunity.Id && byId.ContainsKey(app.StudentId))
            .OrderBy(app => app.Status switch
            {
                ApplicationStatus.Accepted => 0,
                ApplicationStatus.Interview => 1,
                _ => 2
            })
            .ThenByDescending(app => byId[app.StudentId].GPA ?? 0)
            .ThenBy(app => app.AppliedAt)
            .ThenBy(app => byId[app.StudentId].UserName, StringComparer.Ordinal)
            .Select(app => app.StudentId).Distinct().ToList());
    }

    private static IReadOnlyDictionary<Guid, decimal> BuildRegistrationPriority(IReadOnlyCollection<AppUser> students, IReadOnlyCollection<InternshipApplication> applications)
    {
        var registered = applications.GroupBy(x => x.StudentId).ToDictionary(x => x.Key, x => x.Min(p => p.AppliedAt));
        var ordered = students.Where(x => registered.ContainsKey(x.Id)).OrderBy(x => registered[x.Id]).ThenBy(x => x.UserName, StringComparer.Ordinal).ToList();
        if (ordered.Count <= 1) return ordered.ToDictionary(x => x.Id, _ => 1m);
        return ordered.Select((student, index) => (student.Id, Score: 1m - index / (decimal)(ordered.Count - 1)))
            .ToDictionary(x => x.Id, x => x.Score);
    }

    private static Dictionary<Guid, Guid> DeferredAcceptanceStudents(List<AppUser> students, List<InternshipOpportunity> opportunities,
        Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats,
        IReadOnlyDictionary<Guid, List<Guid>> companyRanks, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var next = students.ToDictionary(x => x.Id, _ => 0);
        var held = opportunities.ToDictionary(x => x.Id, _ => new List<Guid>());
        var queue = new Queue<Guid>(students.Select(x => x.Id));
        while (queue.Count > 0)
        {
            var studentId = queue.Dequeue();
            var ranked = preferences[studentId];
            while (next[studentId] < ranked.Count)
            {
                var opportunityId = ranked[next[studentId]++];
                if (seats.GetValueOrDefault(opportunityId) <= 0) continue;
                held[opportunityId].Add(studentId);
                if (held[opportunityId].Count <= seats[opportunityId]) break;
                var worst = held[opportunityId]
                    .OrderBy(id => CompanyUtility(id, opportunityId, students, opportunities, preferences, companyRanks, criteria, registrationOrder))
                    .ThenByDescending(id => students.First(s => s.Id == id).UserName, StringComparer.Ordinal)
                    .First();
                held[opportunityId].Remove(worst);
                if (worst != studentId) { queue.Enqueue(worst); break; }
            }
        }
        return held.SelectMany(pair => pair.Value.Select(studentId => (studentId, pair.Key))).ToDictionary(x => x.studentId, x => x.Key);
    }

    private static Dictionary<Guid, Guid> DeferredAcceptanceCompanies(List<AppUser> students, List<InternshipOpportunity> opportunities,
        Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats,
        IReadOnlyDictionary<Guid, List<Guid>> companyRanks, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var nextCandidate = opportunities.ToDictionary(x => x.Id, _ => 0);
        var heldByStudent = new Dictionary<Guid, Guid>();
        var pending = new Queue<Guid>(opportunities.Where(x => seats.GetValueOrDefault(x.Id) > 0).Select(x => x.Id));
        var queued = pending.ToHashSet();
        while (pending.Count > 0)
        {
            var opportunityId = pending.Dequeue();
            queued.Remove(opportunityId);
            var rankedStudents = companyRanks.GetValueOrDefault(opportunityId, []);
            var heldCount = heldByStudent.Count(pair => pair.Value == opportunityId);
            while (heldCount < seats.GetValueOrDefault(opportunityId) && nextCandidate[opportunityId] < rankedStudents.Count)
            {
                var studentId = rankedStudents[nextCandidate[opportunityId]++];
                if (!preferences.TryGetValue(studentId, out var studentPrefs) || !studentPrefs.Contains(opportunityId))
                    continue;
                if (!heldByStudent.TryGetValue(studentId, out var current))
                {
                    heldByStudent[studentId] = opportunityId;
                    heldCount++;
                    continue;
                }
                var currentRank = studentPrefs.IndexOf(current);
                var proposedRank = studentPrefs.IndexOf(opportunityId);
                if (proposedRank < 0 || currentRank >= 0 && proposedRank >= currentRank) continue;
                heldByStudent[studentId] = opportunityId;
                heldCount++;
                if (seats.GetValueOrDefault(current) > 0 && nextCandidate[current] < companyRanks.GetValueOrDefault(current, []).Count
                    && queued.Add(current))
                    pending.Enqueue(current);
            }
        }
        return heldByStudent;
    }

    private static Dictionary<Guid, Guid> SerialByGpa(List<AppUser> students, List<InternshipOpportunity> opportunities,
        Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats, MatchingCriteria criteria,
        IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var assigned = new Dictionary<Guid, Guid>();
        foreach (var student in students.OrderByDescending(x => WeightedPriority(x, criteria, registrationOrder, SkillFit(x.Skills, opportunities.FirstOrDefault())))
            .ThenBy(x => x.UserName, StringComparer.Ordinal))
        {
            foreach (var opportunityId in preferences[student.Id])
            {
                if (seats.GetValueOrDefault(opportunityId) <= 0) continue;
                assigned[student.Id] = opportunityId;
                seats[opportunityId]--;
                break;
            }
        }
        return assigned;
    }

    private static Dictionary<Guid, Guid> HungarianByPreference(List<AppUser> students, List<InternshipOpportunity> opportunities,
        Dictionary<Guid, List<Guid>> preferences, Dictionary<Guid, int> seats,
        IReadOnlyDictionary<Guid, List<Guid>> companyRanks, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var slots = opportunities.SelectMany(item => Enumerable.Repeat(item.Id, seats[item.Id])).ToList();
        var columns = Math.Max(students.Count, slots.Count);
        if (students.Count == 0 || columns == 0) return [];
        var costs = new long[students.Count, columns];
        for (var row = 0; row < students.Count; row++)
        {
            for (var col = 0; col < slots.Count; col++)
            {
                var utility = OpportunityUtility(students[row], opportunities.First(x => x.Id == slots[col]),
                    preferences[students[row].Id], slots[col], companyRanks, criteria, registrationOrder);
                costs[row, col] = utility <= 0 ? 1_000_000L : -(long)decimal.Round(utility * 1_000_000m, 0);
            }
            for (var col = slots.Count; col < columns; col++) costs[row, col] = 0;
        }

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

    private static decimal OpportunityUtility(AppUser student, InternshipOpportunity opportunity, IReadOnlyList<Guid> preferences,
        Guid opportunityId, IReadOnlyDictionary<Guid, List<Guid>> companyRanks, MatchingCriteria criteria,
        IReadOnlyDictionary<Guid, decimal> registrationPriority)
    {
        var rankIndex = preferences.ToList().IndexOf(opportunityId);
        var studentPreference = rankIndex < 0 ? 0m : 1m - rankIndex / (decimal)Math.Max(1, preferences.Count);
        var companyList = companyRanks.GetValueOrDefault(opportunityId, []);
        var companyIndex = companyList.IndexOf(student.Id);
        var companyPreference = companyIndex < 0 ? 0m : 1m - companyIndex / (decimal)Math.Max(1, companyList.Count);
        var gpa = Math.Clamp((student.GPA ?? 0m) / 4m, 0m, 1m);
        var time = registrationPriority.GetValueOrDefault(student.Id);
        var skill = SkillFit(student.Skills, opportunity);
        return (studentPreference * criteria.StudentPreferenceWeight
            + companyPreference * criteria.LecturerPreferenceWeight
            + gpa * criteria.GpaWeight
            + time * criteria.RegistrationTimeWeight
            + skill * criteria.SkillFitWeight) / 100m;
    }

    private static decimal CompanyUtility(Guid studentId, Guid opportunityId, List<AppUser> students, List<InternshipOpportunity> opportunities,
        Dictionary<Guid, List<Guid>> preferences, IReadOnlyDictionary<Guid, List<Guid>> companyRanks, MatchingCriteria criteria,
        IReadOnlyDictionary<Guid, decimal> registrationOrder)
    {
        var student = students.First(x => x.Id == studentId);
        return OpportunityUtility(student, opportunities.First(x => x.Id == opportunityId), preferences[studentId], opportunityId, companyRanks, criteria, registrationOrder);
    }

    private static decimal WeightedPriority(AppUser student, MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationPriority, decimal skillFit)
    {
        var priorityWeight = criteria.GpaWeight + criteria.RegistrationTimeWeight + criteria.SkillFitWeight;
        if (priorityWeight == 0) return 0;
        return ((student.GPA ?? 0m) / 4m * criteria.GpaWeight + registrationPriority.GetValueOrDefault(student.Id) * criteria.RegistrationTimeWeight + skillFit * criteria.SkillFitWeight) / priorityWeight;
    }

    private static decimal SkillFit(string skills, InternshipOpportunity? opportunity)
    {
        if (opportunity is null) return 0;
        var required = SplitTerms($"{opportunity.Title} {opportunity.Requirements} {opportunity.Description} {opportunity.Location}");
        if (required.Count == 0) return 0;
        var owned = SplitTerms(skills);
        return owned.Count == 0 ? 0 : required.Count(owned.Contains) / (decimal)required.Count;
    }

    private static HashSet<string> SplitTerms(string value) => value
        .Split([' ', ',', ';', '/', '-', '\\', '.', ':', '(', ')', '[', ']', '+', '#'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => x.Length >= 2).Select(x => x.ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static int CountBlockingPairs(IReadOnlyCollection<AppUser> students, IReadOnlyCollection<InternshipOpportunity> opportunities,
        IReadOnlyDictionary<Guid, List<Guid>> preferences, IReadOnlyDictionary<Guid, int> capacities,
        IReadOnlyDictionary<Guid, Guid> assigned, IReadOnlyDictionary<Guid, List<Guid>> companyRanks,
        MatchingCriteria criteria, IReadOnlyDictionary<Guid, decimal> registrationOrder, IReadOnlySet<Guid> lockedStudents)
    {
        var byOpportunity = assigned.GroupBy(x => x.Value).ToDictionary(x => x.Key, x => x.Select(a => a.Key).ToList());
        var studentById = students.ToDictionary(x => x.Id);
        var opportunityById = opportunities.ToDictionary(x => x.Id);
        var blocking = 0;
        foreach (var student in students)
        {
            if (lockedStudents.Contains(student.Id)) continue;
            var currentRank = assigned.TryGetValue(student.Id, out var current) && preferences[student.Id].Contains(current)
                ? preferences[student.Id].IndexOf(current) + 1 : int.MaxValue;
            var betterChoices = currentRank == int.MaxValue ? preferences[student.Id] : preferences[student.Id].Take(currentRank - 1);
            foreach (var opportunityId in betterChoices)
            {
                var held = byOpportunity.GetValueOrDefault(opportunityId, []);
                if (held.Count < capacities[opportunityId]) { blocking++; continue; }
                if (held.Count == 0) continue;
                var candidateUtility = OpportunityUtility(student, opportunityById[opportunityId], preferences[student.Id], opportunityId, companyRanks, criteria, registrationOrder);
                var worstHeld = held.Select(studentId => (
                    StudentId: studentId,
                    Utility: OpportunityUtility(studentById[studentId], opportunityById[opportunityId], preferences[studentId], opportunityId, companyRanks, criteria, registrationOrder)
                )).OrderBy(x => x.Utility).ThenByDescending(x => studentById[x.StudentId].UserName, StringComparer.Ordinal).First();
                if (candidateUtility > worstHeld.Utility ||
                    candidateUtility == worstHeld.Utility && string.Compare(student.UserName ?? "", studentById[worstHeld.StudentId].UserName ?? "", StringComparison.Ordinal) < 0)
                    blocking++;
            }
        }
        return blocking;
    }

    private async Task<string> ComputeInputFingerprintAsync(Guid semesterId, CancellationToken ct)
    {
        var semester = await db.Semesters.AsNoTracking().FirstAsync(x => x.Id == semesterId, ct);
        var rosterIds = (await GetEligibleRosterIdsAsync(semester, ct)).OrderBy(x => x).ToList();
        var opportunities = await db.InternshipOpportunities.AsNoTracking()
            .Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Title, x.Capacity, x.IsApproved, x.IsOpen, x.Requirements, x.Description })
            .ToListAsync(ct);
        var applications = await db.InternshipApplications.AsNoTracking()
            .Where(x => x.Opportunity.SemesterId == semesterId)
            .OrderBy(x => x.StudentId).ThenBy(x => x.PreferenceRank).ThenBy(x => x.OpportunityId)
            .Select(x => new { x.StudentId, x.OpportunityId, x.Status, x.PreferenceRank, x.AppliedAt }).ToListAsync(ct);
        var placements = await db.InternshipPlacements.AsNoTracking()
            .Where(x => x.SemesterId == semesterId)
            .OrderBy(x => x.StudentId)
            .Select(x => new { x.StudentId, x.OpportunityId, x.Status }).ToListAsync(ct);
        var snapshot = new
        {
            Semester = new { semester.Id, semester.AcademicPeriodId, semester.AcademicCourseId, semester.AcademicCohortId, semester.IsActive, semester.IsArchived, semester.RegistrationOpensAt, semester.RegistrationClosesAt, semester.Department, semester.Major, semester.MinimumGpa, semester.MinimumCredits },
            Roster = rosterIds,
            Opportunities = opportunities,
            Applications = applications,
            Placements = placements
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot))));
    }

    private async Task<HashSet<Guid>> GetEligibleRosterIdsAsync(Semester semester, CancellationToken ct)
    {
        var rosterIds = await db.SemesterStudentRecords.AsNoTracking().Where(item => item.SemesterId == semester.Id)
            .Select(item => item.StudentId).ToHashSetAsync(ct);
        if (!semester.AcademicCohortId.HasValue || rosterIds.Count == 0) return rosterIds;
        var classIds = await db.AcademicCatalogEntries.AsNoTracking()
            .Where(item => item.Kind == AcademicCatalogKind.AdministrativeClass && item.IsActive
                && item.ParentId == semester.AcademicCohortId.Value)
            .Select(item => item.Id).ToListAsync(ct);
        return await db.StudentProfiles.AsNoTracking().Where(profile => rosterIds.Contains(profile.UserId)
                && profile.AcademicClassId.HasValue && classIds.Contains(profile.AcademicClassId.Value))
            .Select(profile => profile.UserId).ToHashSetAsync(ct);
    }
}
