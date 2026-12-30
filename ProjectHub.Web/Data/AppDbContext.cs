using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<AcademicCatalogEntry> AcademicCatalogEntries => Set<AcademicCatalogEntry>();
    public DbSet<AcademicPeriod> AcademicPeriods => Set<AcademicPeriod>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<SemesterStudentRecord> SemesterStudentRecords => Set<SemesterStudentRecord>();
    public DbSet<CourseClass> CourseClasses => Set<CourseClass>();
    public DbSet<SemesterLecturerCapacity> SemesterLecturerCapacities => Set<SemesterLecturerCapacity>();
    public DbSet<Milestone> Milestones => Set<Milestone>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<SubmissionMakeupPermission> SubmissionMakeupPermissions => Set<SubmissionMakeupPermission>();
    public DbSet<Rubric> Rubrics => Set<Rubric>();
    public DbSet<RubricCriterion> RubricCriteria => Set<RubricCriterion>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<ReviewerAssignment> ReviewerAssignments => Set<ReviewerAssignment>();
    public DbSet<WorkflowRequest> WorkflowRequests => Set<WorkflowRequest>();
    public DbSet<TopicPreference> TopicPreferences => Set<TopicPreference>();
    public DbSet<AdvisorStudentPreference> AdvisorStudentPreferences => Set<AdvisorStudentPreference>();
    public DbSet<MatchingRun> MatchingRuns => Set<MatchingRun>();
    public DbSet<MatchingAssignment> MatchingAssignments => Set<MatchingAssignment>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<InternshipOpportunity> InternshipOpportunities => Set<InternshipOpportunity>();
    public DbSet<InternshipApplication> InternshipApplications => Set<InternshipApplication>();
    public DbSet<InternshipApplicationEvent> InternshipApplicationEvents => Set<InternshipApplicationEvent>();
    public DbSet<InternshipPlacement> InternshipPlacements => Set<InternshipPlacement>();
    public DbSet<InternshipPlacementEvent> InternshipPlacementEvents => Set<InternshipPlacementEvent>();
    public DbSet<InternshipWeeklyPlan> InternshipWeeklyPlans => Set<InternshipWeeklyPlan>();
    public DbSet<InternshipLogWeek> InternshipLogWeeks => Set<InternshipLogWeek>();
    public DbSet<InternshipLog> InternshipLogs => Set<InternshipLog>();
    public DbSet<InternshipReport> InternshipReports => Set<InternshipReport>();
    public DbSet<InternshipRecordComment> InternshipRecordComments => Set<InternshipRecordComment>();
    public DbSet<InternshipEvaluation> InternshipEvaluations => Set<InternshipEvaluation>();
    public DbSet<InternshipEvaluationGrade> InternshipEvaluationGrades => Set<InternshipEvaluationGrade>();
    public DbSet<StudentCompanyFeedback> StudentCompanyFeedbacks => Set<StudentCompanyFeedback>();
    public DbSet<SelfFoundInternshipRequest> SelfFoundInternshipRequests => Set<SelfFoundInternshipRequest>();
    public DbSet<RubricCriterionLevel> RubricCriterionLevels => Set<RubricCriterionLevel>();
    public DbSet<InternshipMatchingRun> InternshipMatchingRuns => Set<InternshipMatchingRun>();
    public DbSet<InternshipMatchingAssignment> InternshipMatchingAssignments => Set<InternshipMatchingAssignment>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<MessageThread> MessageThreads => Set<MessageThread>();
    public DbSet<ThreadMessage> ThreadMessages => Set<ThreadMessage>();
    public DbSet<AppNotification> AppNotifications => Set<AppNotification>();
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();
    public DbSet<SubmissionComment> SubmissionComments => Set<SubmissionComment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<DefenseSession> DefenseSessions => Set<DefenseSession>();
    public DbSet<DefenseCommitteeMember> DefenseCommitteeMembers => Set<DefenseCommitteeMember>();
    public DbSet<GradeAppeal> GradeAppeals => Set<GradeAppeal>();
    public DbSet<GradeAppealEvent> GradeAppealEvents => Set<GradeAppealEvent>();
    public DbSet<ExceptionRequest> ExceptionRequests => Set<ExceptionRequest>();
    public DbSet<ExceptionRequestEvent> ExceptionRequestEvents => Set<ExceptionRequestEvent>();
    public DbSet<GuidanceMeeting> GuidanceMeetings => Set<GuidanceMeeting>();
    public DbSet<GuidanceMeetingEvent> GuidanceMeetingEvents => Set<GuidanceMeetingEvent>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<LecturerProfile> LecturerProfiles => Set<LecturerProfile>();
    public DbSet<BlogPost> BlogPosts => Set<BlogPost>();
    public DbSet<BannerAd> BannerAds => Set<BannerAd>();
    public DbSet<DepartmentContactSetting> ContactSettings => Set<DepartmentContactSetting>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<AppUser>().ToTable("Users");
        model.Entity<AppUser>().Property(x => x.FullName).HasMaxLength(150);
        model.Entity<AppUser>().Property(x => x.Department).HasMaxLength(150);
        model.Entity<AppUser>().Navigation(x => x.StudentProfile).AutoInclude();
        model.Entity<AppUser>().Navigation(x => x.LecturerProfile).AutoInclude();
        model.Entity<StudentProfile>().ToTable("StudentProfiles", table =>
        {
            table.HasCheckConstraint("CK_StudentProfiles_GPA", "[GPA] IS NULL OR ([GPA] >= 0 AND [GPA] <= 4)");
            table.HasCheckConstraint("CK_StudentProfiles_CompletedCredits", "[CompletedCredits] IS NULL OR ([CompletedCredits] >= 0 AND [CompletedCredits] <= 500)");
        });
        model.Entity<StudentProfile>().HasKey(x => x.UserId);
        model.Entity<StudentProfile>().HasIndex(x => x.StudentCode).IsUnique()
            .HasFilter("[StudentCode] IS NOT NULL AND [StudentCode] <> N''");
        model.Entity<StudentProfile>().Property(x => x.StudentCode).HasMaxLength(30);
        model.Entity<StudentProfile>().Property(x => x.Major).HasMaxLength(150);
        model.Entity<StudentProfile>().HasOne(x => x.AcademicClass).WithMany()
            .HasForeignKey(x => x.AcademicClassId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<StudentProfile>().Property(x => x.GPA).HasPrecision(3, 2);
        model.Entity<StudentProfile>().Property(x => x.CvStoredFileName).HasMaxLength(260);
        model.Entity<StudentProfile>().HasOne(x => x.User).WithOne(x => x.StudentProfile)
            .HasForeignKey<StudentProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<LecturerProfile>().ToTable("LecturerProfiles", table =>
            table.HasCheckConstraint("CK_LecturerProfiles_SupervisorCapacity", "[SupervisorCapacity] IS NULL OR ([SupervisorCapacity] >= 0 AND [SupervisorCapacity] <= 100)"));
        model.Entity<LecturerProfile>().HasKey(x => x.UserId);
        model.Entity<LecturerProfile>().HasIndex(x => x.StaffCode).IsUnique()
            .HasFilter("[StaffCode] IS NOT NULL AND [StaffCode] <> N''");
        model.Entity<LecturerProfile>().Property(x => x.StaffCode).HasMaxLength(30);
        model.Entity<LecturerProfile>().HasOne(x => x.User).WithOne(x => x.LecturerProfile)
            .HasForeignKey<LecturerProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<AppRole>().ToTable("Roles");

        model.Entity<Semester>().Property(x => x.Name).HasMaxLength(120);
        model.Entity<Semester>().HasQueryFilter(x => !x.IsDeleted);
        model.Entity<AcademicCatalogEntry>().Property(x => x.Name).HasMaxLength(150);
        model.Entity<AcademicCatalogEntry>().Property(x => x.Code).HasMaxLength(40);
        model.Entity<AcademicCatalogEntry>().HasIndex(x => new { x.Kind, x.Name }).IsUnique()
            .HasFilter("[ParentId] IS NULL");
        model.Entity<AcademicCatalogEntry>().HasIndex(x => new { x.Kind, x.ParentId, x.Name }).IsUnique();
        model.Entity<AcademicCatalogEntry>().HasIndex(x => new { x.Kind, x.ParentId, x.Code }).IsUnique()
            .HasFilter("[Code] IS NOT NULL AND [Code] <> N''");
        model.Entity<AcademicCatalogEntry>().HasOne(x => x.Parent).WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AcademicCatalogEntry>().ToTable(t => t.HasCheckConstraint("CK_AcademicCatalogEntries_Kind", "[Kind] >= 0 AND [Kind] <= 5"));
        model.Entity<Semester>().Property(x => x.AcademicYear).HasMaxLength(20);
        model.Entity<Semester>().Property(x => x.CourseName).HasMaxLength(150).HasDefaultValue("Đồ án chuyên ngành");
        model.Entity<Semester>().Property(x => x.CohortName).HasMaxLength(80).HasDefaultValue("Chưa phân lớp");
        model.Entity<Semester>().Property(x => x.Department).HasMaxLength(150);
        model.Entity<Semester>().Property(x => x.Major).HasMaxLength(150);
        model.Entity<Semester>().HasOne(x => x.AcademicCohort).WithMany()
            .HasForeignKey(x => x.AcademicCohortId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Semester>().HasOne(x => x.AcademicCourse).WithMany()
            .HasForeignKey(x => x.AcademicCourseId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AcademicPeriod>().Property(x => x.AcademicYear).HasMaxLength(20);
        model.Entity<AcademicPeriod>().Property(x => x.Name).HasMaxLength(80);
        model.Entity<AcademicPeriod>().HasIndex(x => new { x.AcademicYear, x.Name }).IsUnique();
        model.Entity<Semester>().HasOne(x => x.AcademicPeriod).WithMany(x => x.Semesters)
            .HasForeignKey(x => x.AcademicPeriodId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Semester>().HasIndex(x => new { x.AcademicYear, x.AcademicCohortId, x.AcademicCourseId, x.Kind });
        model.Entity<Semester>().Property(x => x.MinimumGpa).HasPrecision(3, 2);
        model.Entity<Semester>().Property(x => x.AdvisorGradeWeight).HasPrecision(5, 2);
        model.Entity<Semester>().Property(x => x.ReviewerGradeWeight).HasPrecision(5, 2);
        model.Entity<Semester>().Property(x => x.DefenseGradeWeight).HasPrecision(5, 2);
        model.Entity<Semester>().Property(x => x.InternshipCompanyGradeWeight).HasPrecision(5, 2);
        model.Entity<Semester>().Property(x => x.InternshipFacultyGradeWeight).HasPrecision(5, 2);
        model.Entity<Semester>().Property(x => x.PassingScore).HasPrecision(4, 2);
        model.Entity<Semester>().Property(x => x.InternshipProgressReportDueAt);
        model.Entity<Semester>().Property(x => x.InternshipFinalReportDueAt);
        model.Entity<Semester>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<Semester>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Semesters_RegistrationWindow", "[RegistrationClosesAt] > [RegistrationOpensAt]");
            t.HasCheckConstraint("CK_Semesters_CapstoneGradeWeights", "([AdvisorGradeWeight] IS NULL AND [ReviewerGradeWeight] IS NULL AND [DefenseGradeWeight] IS NULL) OR ([AdvisorGradeWeight] BETWEEN 0 AND 100 AND [ReviewerGradeWeight] BETWEEN 0 AND 100 AND [DefenseGradeWeight] BETWEEN 0 AND 100 AND [AdvisorGradeWeight] + [ReviewerGradeWeight] + [DefenseGradeWeight] = 100)");
            t.HasCheckConstraint("CK_Semesters_InternshipGradeWeights", "([InternshipCompanyGradeWeight] IS NULL AND [InternshipFacultyGradeWeight] IS NULL) OR ([InternshipCompanyGradeWeight] BETWEEN 0 AND 100 AND [InternshipFacultyGradeWeight] BETWEEN 0 AND 100 AND [InternshipCompanyGradeWeight] + [InternshipFacultyGradeWeight] = 100)");
            t.HasCheckConstraint("CK_Semesters_PassingScore", "[PassingScore] IS NULL OR ([PassingScore] >= 0 AND [PassingScore] <= 10)");
        });

        model.Entity<SemesterLecturerCapacity>().HasKey(x => new { x.SemesterId, x.LecturerId });
        model.Entity<SemesterLecturerCapacity>().HasOne<Semester>().WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SemesterLecturerCapacity>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SemesterLecturerCapacity>().ToTable(t => t.HasCheckConstraint("CK_SemesterLecturerCapacities_AdvisorCapacity", "[AdvisorCapacity] >= 0 AND [AdvisorCapacity] <= 500"));

        model.Entity<Topic>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Topic>().HasOne(x => x.Semester).WithMany(x => x.Topics).HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Topic>().HasOne(x => x.CourseClass).WithMany(x => x.Topics).HasForeignKey(x => x.CourseClassId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Topic>().HasIndex(x => new { x.SemesterId, x.Status });
        model.Entity<Topic>().HasIndex(x => new { x.CourseClassId, x.Status });
        model.Entity<Topic>().Property(x => x.Title).HasMaxLength(250);
        model.Entity<Topic>().Property(x => x.Field).HasMaxLength(150);
        model.Entity<Topic>().Property(x => x.ReferenceStoredFileName).HasMaxLength(260);
        model.Entity<Topic>().Property(x => x.ProposalStoredFileName).HasMaxLength(260);
        model.Entity<Topic>().Property(x => x.ProposalOriginalFileName).HasMaxLength(180);
        model.Entity<Topic>().Property(x => x.ReviewNote).HasMaxLength(2000);
        model.Entity<Topic>().Property(x => x.RowVersion).IsRowVersion();
        model.Entity<Topic>().ToTable(t => t.HasCheckConstraint("CK_Topics_Capacity", "[MaxTeams] > 0 AND [CurrentTeams] >= 0 AND [CurrentTeams] <= [MaxTeams]"));

        model.Entity<Team>().HasOne(x => x.Topic).WithMany(x => x.Teams).HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Team>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Team>().HasOne(x => x.Leader).WithMany().HasForeignKey(x => x.LeaderId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Team>().HasIndex(x => new { x.LeaderId, x.SemesterId }).IsUnique();
        model.Entity<Team>().HasIndex(x => x.InviteCode).IsUnique();
        model.Entity<Team>().Property(x => x.Name).HasMaxLength(150);
        model.Entity<Team>().Property(x => x.InviteCode).HasMaxLength(12);
        model.Entity<Team>().ToTable(table => table.HasCheckConstraint("CK_Teams_FormationMode", "[FormationMode] >= 0 AND [FormationMode] <= 3"));

        model.Entity<TeamMember>().HasKey(x => new { x.TeamId, x.StudentId });
        model.Entity<TeamMember>().HasOne(x => x.Team).WithMany(x => x.Members).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<TeamMember>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TeamMember>().HasIndex(x => new { x.StudentId, x.SemesterId }).IsUnique();

        model.Entity<SemesterStudentRecord>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<SemesterStudentRecord>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SemesterStudentRecord>().HasOne(x => x.CourseClass).WithMany(x => x.StudentRecords).HasForeignKey(x => x.CourseClassId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SemesterStudentRecord>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SemesterStudentRecord>().HasIndex(x => new { x.SemesterId, x.StudentId }).IsUnique();
        model.Entity<SemesterStudentRecord>().Property(x => x.Score).HasPrecision(5, 2);
        model.Entity<SemesterStudentRecord>().Property(x => x.Note).HasMaxLength(1000);
        model.Entity<SemesterStudentRecord>().ToTable(t => t.HasCheckConstraint("CK_SemesterStudentRecords_Score", "[Score] IS NULL OR ([Score] >= 0 AND [Score] <= 10)"));

        model.Entity<CourseClass>().HasOne(x => x.Semester).WithMany(x => x.CourseClasses).HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<CourseClass>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<CourseClass>().Property(x => x.Name).HasMaxLength(120);
        model.Entity<CourseClass>().Property(x => x.Code).HasMaxLength(50);
        model.Entity<CourseClass>().Property(x => x.MaxTeamSize).HasDefaultValue(3);
        model.Entity<CourseClass>().HasIndex(x => new { x.SemesterId, x.Name }).IsUnique();

        model.Entity<Milestone>().HasOne(x => x.Semester).WithMany(x => x.Milestones).HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Milestone>().Property(x => x.Title).HasMaxLength(180);
        model.Entity<Milestone>().Property(x => x.ProgressWeight).HasPrecision(5, 2);
        model.Entity<Milestone>().HasIndex(x => new { x.SemesterId, x.SortOrder });

        model.Entity<Submission>().HasOne(x => x.Team).WithMany(x => x.Submissions).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Submission>().HasOne(x => x.Milestone).WithMany(x => x.Submissions).HasForeignKey(x => x.MilestoneId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Submission>().HasOne(x => x.SubmittedBy).WithMany().HasForeignKey(x => x.SubmittedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Submission>().HasOne(x => x.FeedbackBy).WithMany().HasForeignKey(x => x.FeedbackById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Submission>().HasIndex(x => new { x.TeamId, x.MilestoneId, x.VersionNumber }).IsUnique();
        model.Entity<Submission>().Property(x => x.OriginalFileName).HasMaxLength(260);
        model.Entity<Submission>().Property(x => x.StoredFileName).HasMaxLength(260);
        model.Entity<Submission>().Property(x => x.Feedback).HasMaxLength(2000);
        model.Entity<Submission>().Property(x => x.RepositoryUrl).HasMaxLength(1000);
        model.Entity<Submission>().Property(x => x.DriveUrl).HasMaxLength(1000);
        model.Entity<Submission>().Property(x => x.DemoUrl).HasMaxLength(1000);
        model.Entity<Submission>().Property(x => x.ReviewStatus).HasDefaultValue(SubmissionReviewStatus.PendingReview);
        model.Entity<Submission>().Property(x => x.VersionNumber).HasDefaultValue(1);
        model.Entity<Submission>().Property(x => x.SimilarityPercent).HasPrecision(5, 2);
        model.Entity<Submission>().Property(x => x.PlagiarismProvider).HasMaxLength(80);
        model.Entity<Submission>().ToTable(t => t.HasCheckConstraint("CK_Submissions_VersionNumber", "[VersionNumber] > 0"));
        model.Entity<Submission>().ToTable(t => t.HasCheckConstraint("CK_Submissions_SimilarityPercent", "[SimilarityPercent] IS NULL OR ([SimilarityPercent] >= 0 AND [SimilarityPercent] <= 100)"));
        model.Entity<SubmissionMakeupPermission>().HasIndex(x => new { x.MilestoneId, x.StudentId }).IsUnique();
        model.Entity<SubmissionMakeupPermission>().HasOne(x => x.Milestone).WithMany().HasForeignKey(x => x.MilestoneId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<SubmissionMakeupPermission>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SubmissionMakeupPermission>().HasOne(x => x.GrantedBy).WithMany().HasForeignKey(x => x.GrantedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SubmissionMakeupPermission>().Property(x => x.Reason).HasMaxLength(1200);
        model.Entity<SubmissionMakeupPermission>().ToTable(t => t.HasCheckConstraint("CK_SubmissionMakeupPermissions_Window", "[ClosesAt] > [OpensAt]"));

        model.Entity<Rubric>().HasIndex(x => new { x.Name, x.Version }).IsUnique();
        model.Entity<Rubric>().HasIndex(x => new { x.Purpose, x.IsPublished });
        model.Entity<Rubric>().Property(x => x.Name).HasMaxLength(150);
        model.Entity<RubricCriterion>().HasOne(x => x.Rubric).WithMany(x => x.Criteria).HasForeignKey(x => x.RubricId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<RubricCriterion>().Property(x => x.Name).HasMaxLength(180);
        model.Entity<RubricCriterion>().Property(x => x.Description).HasMaxLength(1000);
        model.Entity<RubricCriterion>().Property(x => x.LevelDescriptions).HasMaxLength(2000);
        model.Entity<RubricCriterion>().Property(x => x.WeightPercentage).HasPrecision(5, 2);
        model.Entity<RubricCriterion>().Property(x => x.MaxScore).HasPrecision(5, 2);
        model.Entity<RubricCriterion>().ToTable(t => t.HasCheckConstraint("CK_RubricCriteria_Weight", "[WeightPercentage] > 0 AND [WeightPercentage] <= 100"));
        model.Entity<RubricCriterionLevel>().HasOne(x => x.Criterion).WithMany(x => x.Levels).HasForeignKey(x => x.CriterionId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<RubricCriterionLevel>().Property(x => x.LevelName).HasMaxLength(50);
        model.Entity<RubricCriterionLevel>().Property(x => x.MinScore).HasPrecision(4, 2);
        model.Entity<RubricCriterionLevel>().Property(x => x.MaxScore).HasPrecision(4, 2);
        model.Entity<RubricCriterionLevel>().Property(x => x.Description).HasMaxLength(1000);

        model.Entity<Evaluation>().HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Evaluation>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Evaluation>().HasOne(x => x.Submission).WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Evaluation>().HasOne(x => x.Rubric).WithMany().HasForeignKey(x => x.RubricId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Evaluation>().HasIndex(x => new { x.SubmissionId, x.RubricId, x.Kind, x.LecturerId })
            .IsUnique().HasFilter("[SubmissionId] IS NOT NULL");
        model.Entity<Evaluation>().Property(x => x.TotalScore).HasPrecision(5, 2);

        model.Entity<Grade>().HasOne(x => x.Evaluation).WithMany(x => x.Grades).HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Grade>().HasOne(x => x.Criterion).WithMany().HasForeignKey(x => x.CriterionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Grade>().HasIndex(x => new { x.EvaluationId, x.CriterionId }).IsUnique();
        model.Entity<Grade>().Property(x => x.Score).HasPrecision(5, 2);
        model.Entity<Grade>().ToTable(t => t.HasCheckConstraint("CK_Grades_Score", "[Score] >= 0"));

        model.Entity<ReviewerAssignment>().HasOne(x => x.Team).WithOne(x => x.ReviewerAssignment).HasForeignKey<ReviewerAssignment>(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<ReviewerAssignment>().HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewerAssignment>().HasOne(x => x.AssignedBy).WithMany().HasForeignKey(x => x.AssignedById).OnDelete(DeleteBehavior.Restrict);

        model.Entity<WorkflowRequest>().HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkflowRequest>().HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkflowRequest>().HasOne(x => x.CurrentTopic).WithMany().HasForeignKey(x => x.CurrentTopicId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkflowRequest>().HasOne(x => x.RequestedTopic).WithMany().HasForeignKey(x => x.RequestedTopicId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkflowRequest>().HasOne(x => x.ReviewedBy).WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<WorkflowRequest>().HasIndex(x => new { x.TeamId, x.Status });
        model.Entity<WorkflowRequest>().Property(x => x.Reason).HasMaxLength(1200);
        model.Entity<WorkflowRequest>().Property(x => x.ReviewNote).HasMaxLength(1200);

        model.Entity<TopicPreference>().HasIndex(x => new { x.SemesterId, x.StudentId, x.TopicId }).IsUnique();
        model.Entity<TopicPreference>().HasIndex(x => new { x.SemesterId, x.StudentId, x.Rank }).IsUnique();
        model.Entity<TopicPreference>().HasOne<Topic>().WithMany().HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TopicPreference>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AdvisorStudentPreference>().HasIndex(x => new { x.SemesterId, x.LecturerId, x.StudentId }).IsUnique();
        model.Entity<AdvisorStudentPreference>().HasIndex(x => new { x.SemesterId, x.LecturerId, x.Rank }).IsUnique();
        model.Entity<AdvisorStudentPreference>().HasOne<Semester>().WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AdvisorStudentPreference>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AdvisorStudentPreference>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MatchingRun>().HasMany(x => x.Assignments).WithOne(x => x.MatchingRun).HasForeignKey(x => x.MatchingRunId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<MatchingAssignment>().HasOne(x => x.Topic).WithMany().HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MatchingRun>().Property(x => x.Summary).HasMaxLength(2000);
        model.Entity<MatchingAssignment>().HasIndex(x => new { x.MatchingRunId, x.StudentId }).IsUnique();

        model.Entity<Company>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Company>().Property(x => x.TaxCode).HasMaxLength(30);
        model.Entity<Semester>().Property(x => x.RequiredInternshipWeeks).HasDefaultValue(12);
        model.Entity<Company>().Property(x => x.Industry).HasMaxLength(150);
        model.Entity<Company>().Property(x => x.ContactEmail).HasMaxLength(256);
        model.Entity<InternshipOpportunity>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipOpportunity>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipOpportunity>().Property(x => x.Title).HasMaxLength(220);
        model.Entity<InternshipApplication>().HasOne(x => x.Opportunity).WithMany(x => x.Applications).HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipApplication>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipApplication>().Property(x => x.CvStoredFileName).HasMaxLength(260);
        model.Entity<InternshipApplication>().HasIndex(x => new { x.OpportunityId, x.StudentId }).IsUnique();
        model.Entity<InternshipApplication>().Property(x => x.PreferenceRank).HasDefaultValue(1);
        model.Entity<InternshipApplication>().ToTable(t => t.HasCheckConstraint("CK_InternshipApplications_PreferenceRank", "[PreferenceRank] >= 1 AND [PreferenceRank] <= 50"));
        model.Entity<InternshipMatchingRun>().HasMany(x => x.Assignments).WithOne(x => x.MatchingRun).HasForeignKey(x => x.MatchingRunId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipMatchingRun>().Property(x => x.Summary).HasMaxLength(2000);
        model.Entity<InternshipMatchingAssignment>().HasOne(x => x.Opportunity).WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipMatchingAssignment>().HasIndex(x => new { x.MatchingRunId, x.StudentId }).IsUnique();
        model.Entity<InternshipApplicationEvent>().Property(x => x.Action).HasMaxLength(120);
        model.Entity<InternshipApplicationEvent>().Property(x => x.Note).HasMaxLength(2000);
        model.Entity<InternshipApplicationEvent>().HasIndex(x => new { x.ApplicationId, x.CreatedAt });
        model.Entity<InternshipApplicationEvent>().HasOne(x => x.Application).WithMany(x => x.Events)
            .HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipApplicationEvent>().HasOne(x => x.Actor).WithMany()
            .HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<InternshipPlacement>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacement>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacement>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacement>().HasOne(x => x.Opportunity).WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<InternshipPlacement>().HasOne(x => x.FacultyAdvisor).WithMany().HasForeignKey(x => x.FacultyAdvisorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacement>().HasOne(x => x.CompanyMentor).WithMany().HasForeignKey(x => x.CompanyMentorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacement>().Property(x => x.PositionTitle).HasMaxLength(200);
        model.Entity<InternshipPlacement>().Property(x => x.JobDescription).HasMaxLength(3000);
        model.Entity<InternshipPlacement>().Property(x => x.AcceptanceLetterStoredFileName).HasMaxLength(260);
        model.Entity<InternshipPlacement>().Property(x => x.AcceptanceLetterOriginalFileName).HasMaxLength(260);
        model.Entity<InternshipPlacement>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.AcceptanceConfirmedByCompanyId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipPlacementEvent>().Property(x => x.Action).HasMaxLength(120);
        model.Entity<InternshipPlacementEvent>().Property(x => x.Note).HasMaxLength(2000);
        model.Entity<InternshipPlacementEvent>().HasIndex(x => new { x.PlacementId, x.CreatedAt });
        model.Entity<InternshipPlacementEvent>().HasOne(x => x.Placement).WithMany(x => x.Events)
            .HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipPlacementEvent>().HasOne(x => x.Actor).WithMany()
            .HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);
        model.Entity<InternshipWeeklyPlan>().Property(x => x.Goal).HasMaxLength(300);
        model.Entity<InternshipWeeklyPlan>().Property(x => x.Activities).HasMaxLength(2000);
        model.Entity<InternshipWeeklyPlan>().Property(x => x.ExpectedOutcome).HasMaxLength(1000);
        model.Entity<InternshipWeeklyPlan>().HasIndex(x => new { x.PlacementId, x.WeekNumber }).IsUnique();
        model.Entity<InternshipWeeklyPlan>().ToTable(table => table.HasCheckConstraint(
            "CK_InternshipWeeklyPlans_WeekNumber", "[WeekNumber] >= 1 AND [WeekNumber] <= 52"));
        model.Entity<InternshipWeeklyPlan>().HasOne(x => x.Placement).WithMany(x => x.WeeklyPlans)
            .HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipLogWeek>().HasIndex(x => new { x.PlacementId, x.WeekNumber }).IsUnique();
        model.Entity<InternshipLogWeek>().ToTable(table => table.HasCheckConstraint(
            "CK_InternshipLogWeeks_WeekNumber", "[WeekNumber] >= 1 AND [WeekNumber] <= 52"));
        model.Entity<InternshipLogWeek>().HasOne(x => x.Placement).WithMany(x => x.LogWeeks)
            .HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipPlacement>().HasIndex(x => new { x.SemesterId, x.StudentId }).IsUnique();
        model.Entity<InternshipLog>().HasOne(x => x.Placement).WithMany().HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipLog>().Property(x => x.WorkDescription).HasMaxLength(3000);
        model.Entity<InternshipLog>().Property(x => x.TechnologiesUsed).HasMaxLength(1000);
        model.Entity<InternshipLog>().Property(x => x.EvidenceUrl).HasMaxLength(1000);
        model.Entity<InternshipLog>().Property(x => x.WorkHours).HasPrecision(4, 2);
        model.Entity<InternshipLog>().ToTable(table => table.HasCheckConstraint(
            "CK_InternshipLogs_WorkHours", "[WorkHours] >= 0 AND [WorkHours] <= 24"));
        model.Entity<InternshipReport>().HasOne(x => x.Placement).WithMany().HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipReport>().HasIndex(x => new { x.PlacementId, x.Kind, x.PeriodLabel, x.VersionNumber }).IsUnique();
        model.Entity<InternshipReport>().Property(x => x.PeriodLabel).HasMaxLength(120);
        model.Entity<InternshipReport>().Property(x => x.OriginalFileName).HasMaxLength(260);
        model.Entity<InternshipReport>().Property(x => x.StoredFileName).HasMaxLength(260);
        model.Entity<InternshipReport>().Property(x => x.SlideOriginalFileName).HasMaxLength(260);
        model.Entity<InternshipReport>().Property(x => x.SlideStoredFileName).HasMaxLength(260);
        model.Entity<InternshipReport>().Property(x => x.Feedback).HasMaxLength(2000);
        model.Entity<InternshipReport>().ToTable(t => t.HasCheckConstraint("CK_InternshipReports_VersionNumber", "[VersionNumber] > 0"));
        model.Entity<InternshipRecordComment>().Property(x => x.Body).HasMaxLength(3000);
        model.Entity<InternshipRecordComment>().HasIndex(x => new { x.ReportId, x.CreatedAt });
        model.Entity<InternshipRecordComment>().HasIndex(x => new { x.LogId, x.CreatedAt });
        model.Entity<InternshipRecordComment>().ToTable(table => table.HasCheckConstraint(
            "CK_InternshipRecordComments_OneTarget", "([ReportId] IS NOT NULL AND [LogId] IS NULL) OR ([ReportId] IS NULL AND [LogId] IS NOT NULL)"));
        model.Entity<InternshipRecordComment>().HasOne(x => x.Report).WithMany(x => x.Comments).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipRecordComment>().HasOne(x => x.Log).WithMany(x => x.Comments).HasForeignKey(x => x.LogId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipRecordComment>().HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipEvaluation>().HasOne(x => x.Placement).WithMany().HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipEvaluation>().HasIndex(x => new { x.PlacementId, x.EvaluatorId, x.Kind }).IsUnique();
        model.Entity<InternshipEvaluation>().Property(x => x.Score).HasPrecision(5, 2);
        model.Entity<InternshipEvaluation>().HasOne<Rubric>().WithMany().HasForeignKey(x => x.RubricId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipEvaluation>().HasMany(x => x.Grades).WithOne(x => x.Evaluation).HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<InternshipEvaluationGrade>().HasOne(x => x.Criterion).WithMany().HasForeignKey(x => x.CriterionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InternshipEvaluationGrade>().HasIndex(x => new { x.EvaluationId, x.CriterionId }).IsUnique();
        model.Entity<InternshipEvaluationGrade>().Property(x => x.Score).HasPrecision(5, 2);
        model.Entity<InternshipEvaluationGrade>().Property(x => x.Comment).HasMaxLength(1000);

        model.Entity<StudentCompanyFeedback>().HasOne(x => x.Placement).WithMany().HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<StudentCompanyFeedback>().HasIndex(x => x.PlacementId).IsUnique();
        model.Entity<StudentCompanyFeedback>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_StudentCompanyFeedback_Quality", "[RatingTrainingQuality] >= 1 AND [RatingTrainingQuality] <= 5");
            t.HasCheckConstraint("CK_StudentCompanyFeedback_Env", "[RatingWorkingEnvironment] >= 1 AND [RatingWorkingEnvironment] <= 5");
        });

        model.Entity<SelfFoundInternshipRequest>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SelfFoundInternshipRequest>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SelfFoundInternshipRequest>().Property(x => x.CompanyName).HasMaxLength(250);
        model.Entity<SelfFoundInternshipRequest>().Property(x => x.MentorContactName).HasMaxLength(150);
        model.Entity<SelfFoundInternshipRequest>().Property(x => x.MentorContactPhone).HasMaxLength(20);
        model.Entity<SelfFoundInternshipRequest>().Property(x => x.AcceptanceLetterUrl).HasMaxLength(500);

        model.Entity<Announcement>().Property(x => x.Title).HasMaxLength(220);
        model.Entity<Announcement>().HasIndex(x => x.CreatedAt);
        model.Entity<MessageThread>().Property(x => x.Subject).HasMaxLength(220);
        model.Entity<MessageThread>().HasMany(x => x.Messages).WithOne(x => x.Thread).HasForeignKey(x => x.ThreadId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<ThreadMessage>().HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ThreadMessage>().HasOne<Submission>().WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<AppNotification>().Property(x => x.Title).HasMaxLength(220);
        model.Entity<AppNotification>().HasIndex(x => new { x.UserId, x.ReadAt, x.CreatedAt });
        model.Entity<AppNotification>().HasIndex(x => new { x.EmailSentAt, x.CreatedAt });
        model.Entity<CalendarEvent>().Property(x => x.Title).HasMaxLength(220);
        model.Entity<SubmissionComment>().HasOne(x => x.Submission).WithMany(x => x.Comments).HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<SubmissionComment>().HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<SubmissionComment>().Property(x => x.Body).HasMaxLength(3000);
        model.Entity<AuditLog>().Property(x => x.Action).HasMaxLength(100);
        model.Entity<AuditLog>().Property(x => x.EntityType).HasMaxLength(100);
        model.Entity<AuditLog>().HasIndex(x => x.CreatedAt);
        model.Entity<DefenseSession>().Property(x => x.Room).HasMaxLength(100);
        model.Entity<DefenseSession>().HasIndex(x => x.TeamId).IsUnique();
        model.Entity<DefenseSession>().HasOne<Team>().WithOne(x => x.DefenseSession).HasForeignKey<DefenseSession>(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<DefenseSession>().HasOne<Semester>().WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<DefenseSession>().HasMany(x => x.Committee).WithOne(x => x.DefenseSession).HasForeignKey(x => x.DefenseSessionId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<DefenseCommitteeMember>().HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<DefenseCommitteeMember>().HasIndex(x => new { x.DefenseSessionId, x.LecturerId }).IsUnique();
        model.Entity<GradeAppeal>().Property(x => x.Reason).HasMaxLength(2000);
        model.Entity<GradeAppeal>().Property(x => x.Status).HasMaxLength(50);
        model.Entity<GradeAppeal>().HasIndex(x => new { x.TeamId, x.StudentId, x.SubmittedAt });
        model.Entity<GradeAppeal>().HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GradeAppeal>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GradeAppeal>().HasOne(x => x.Evaluation).WithMany().HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GradeAppeal>().HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GradeAppeal>().HasMany(x => x.Events).WithOne(x => x.GradeAppeal).HasForeignKey(x => x.GradeAppealId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<GradeAppeal>().Property(x => x.RowVersion).IsRowVersion();
        model.Entity<GradeAppeal>().HasIndex(x => new { x.StudentId, x.EvaluationId, x.Status });
        model.Entity<GradeAppealEvent>().HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GradeAppealEvent>().Property(x => x.Action).HasMaxLength(100);
        model.Entity<GradeAppealEvent>().Property(x => x.FromStatus).HasMaxLength(50);
        model.Entity<GradeAppealEvent>().Property(x => x.ToStatus).HasMaxLength(50);
        model.Entity<GradeAppealEvent>().Property(x => x.Note).HasMaxLength(2000);
        model.Entity<GradeAppealEvent>().HasIndex(x => new { x.GradeAppealId, x.CreatedAt });

        model.Entity<ExceptionRequest>().HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasOne(x => x.Placement).WithMany().HasForeignKey(x => x.PlacementId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasOne(x => x.ReviewedBy).WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequest>().HasIndex(x => new { x.SemesterId, x.Status, x.SubmittedAt });
        model.Entity<ExceptionRequest>().HasIndex(x => new { x.StudentId, x.SubmittedAt });
        model.Entity<ExceptionRequest>().HasIndex(x => new { x.AssignedToId, x.Status, x.ResponseDueAt });
        model.Entity<ExceptionRequest>().Property(x => x.DesiredChange).HasMaxLength(1200);
        model.Entity<ExceptionRequest>().Property(x => x.Reason).HasMaxLength(1200);
        model.Entity<ExceptionRequest>().Property(x => x.ReviewNote).HasMaxLength(1200);
        model.Entity<ExceptionRequest>().Property(x => x.RowVersion).IsRowVersion();
        model.Entity<ExceptionRequest>().ToTable(t => t.HasCheckConstraint("CK_ExceptionRequests_ScopeContext", "([Scope] = 0 AND [TeamId] IS NOT NULL AND [PlacementId] IS NULL) OR ([Scope] = 1 AND [PlacementId] IS NOT NULL AND [TeamId] IS NULL)"));
        model.Entity<ExceptionRequestEvent>().HasOne(x => x.ExceptionRequest).WithMany(x => x.Events).HasForeignKey(x => x.ExceptionRequestId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<ExceptionRequestEvent>().HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ExceptionRequestEvent>().Property(x => x.Action).HasMaxLength(80);
        model.Entity<ExceptionRequestEvent>().Property(x => x.Note).HasMaxLength(1200);
        model.Entity<ExceptionRequestEvent>().HasIndex(x => new { x.ExceptionRequestId, x.CreatedAt });

        model.Entity<GuidanceMeeting>().HasOne(x => x.Team).WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GuidanceMeeting>().HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GuidanceMeeting>().HasOne(x => x.ReviewedBy).WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GuidanceMeeting>().HasMany(x => x.Events).WithOne(x => x.GuidanceMeeting).HasForeignKey(x => x.GuidanceMeetingId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<GuidanceMeeting>().Property(x => x.Location).HasMaxLength(220);
        model.Entity<GuidanceMeeting>().Property(x => x.Agenda).HasMaxLength(1500);
        model.Entity<GuidanceMeeting>().Property(x => x.MeetingNotes).HasMaxLength(3000);
        model.Entity<GuidanceMeeting>().Property(x => x.NextSteps).HasMaxLength(1500);
        model.Entity<GuidanceMeeting>().Property(x => x.ReviewNote).HasMaxLength(1200);
        model.Entity<GuidanceMeeting>().Property(x => x.RowVersion).IsRowVersion();
        model.Entity<GuidanceMeeting>().HasIndex(x => new { x.TeamId, x.Status, x.StartsAt });
        model.Entity<GuidanceMeeting>().HasIndex(x => x.TeamId).IsUnique().HasFilter("[Status] >= 0 AND [Status] <= 3");
        model.Entity<GuidanceMeeting>().ToTable(t => t.HasCheckConstraint("CK_GuidanceMeetings_DateRange", "[EndsAt] > [StartsAt]"));
        model.Entity<GuidanceMeetingEvent>().HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<GuidanceMeetingEvent>().Property(x => x.Action).HasMaxLength(100);
        model.Entity<GuidanceMeetingEvent>().Property(x => x.Note).HasMaxLength(3000);
        model.Entity<GuidanceMeetingEvent>().HasIndex(x => new { x.GuidanceMeetingId, x.CreatedAt });
    }
}
