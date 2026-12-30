using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class CompanyRegistrationViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên doanh nghiệp."), StringLength(200, ErrorMessage = "Tên doanh nghiệp tối đa 200 ký tự.")] public string Name { get; set; } = "";
    [StringLength(30)] public string TaxCode { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập email."), EmailAddress(ErrorMessage = "Email không đúng định dạng.")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu."), StringLength(100, MinimumLength = 10, ErrorMessage = "Mật khẩu cần có từ 10 đến 100 ký tự.")] public string Password { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập tên người liên hệ."), StringLength(150, ErrorMessage = "Tên người liên hệ tối đa 150 ký tự.")] public string ContactName { get; set; } = "";
    [Phone(ErrorMessage = "Số điện thoại không đúng định dạng.")] public string Phone { get; set; } = "";
    public string Industry { get; set; } = "";
    public string Address { get; set; } = "";
}
public sealed class OpportunityFormViewModel
{
    public Guid? Id { get; set; }
    [Required] public Guid SemesterId { get; set; }
    [Required, StringLength(220)] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    public string Requirements { get; set; } = "";
    public string Location { get; set; } = "";
    public string Benefits { get; set; } = "";
    [Range(1, 100)] public int Capacity { get; set; } = 1;
    public DateTimeOffset StartsAt { get; set; } = DateTimeOffset.UtcNow.Date;
    public DateTimeOffset EndsAt { get; set; } = DateTimeOffset.UtcNow.Date.AddMonths(3);
}
public sealed class SelfPlacementViewModel
{
    public Guid? PlacementId { get; set; }
    public bool IsSelfArranged { get; set; }
    [Required] public Guid SemesterId { get; set; }
    [Required, StringLength(200)] public string CompanyName { get; set; } = "";
    [StringLength(150)] public string Industry { get; set; } = "";
    [StringLength(30)] public string CompanyTaxCode { get; set; } = "";
    [StringLength(300)] public string CompanyAddress { get; set; } = "";
    [Required, StringLength(150)] public string ContactName { get; set; } = "";
    [EmailAddress, StringLength(256)] public string ContactEmail { get; set; } = "";
    [Phone, StringLength(20)] public string ContactPhone { get; set; } = "";
    [Required, StringLength(200)] public string PositionTitle { get; set; } = "";
    [Required, StringLength(3000)] public string JobDescription { get; set; } = "";
    [Required, DataType(DataType.Date)] public DateTime StartsAt { get; set; }
    [Required, DataType(DataType.Date)] public DateTime EndsAt { get; set; }
    [StringLength(10000)] public string Plan { get; set; } = "";
    public IFormFile? AcceptanceLetter { get; set; }
}
public sealed class InternshipPlacementViewModel
{
    public Guid Id { get; set; }
    public string Student { get; set; } = "";
    public string StudentCode { get; set; } = "";
    public string Major { get; set; } = "";
    public string Cohort { get; set; } = "";
    public string Period { get; set; } = "";
    public string InternshipType { get; set; } = "";
    public string Company { get; set; } = "";
    public string CompanyMentorName { get; set; } = "";
    public string CompanyMentorEmail { get; set; } = "";
    public string CompanyMentorPhone { get; set; } = "";
    public string Semester { get; set; } = "";
    public string Mentor { get; set; } = "";
    public bool IsApproved { get; set; }
    public string Plan { get; set; } = "";
    public string WeeklyPlanSummary { get; set; } = "";
    public Guid? CompanyEvaluationReportId { get; set; }
    public string? CompanyEvaluationFileName { get; set; }
    public decimal? CompanyScore { get; set; }
    public decimal? FacultyScore { get; set; }
    public decimal? CompanyGradeWeight { get; set; }
    public decimal? FacultyGradeWeight { get; set; }
    public decimal? FinalScore { get; set; }
    public string LatestLog { get; set; } = "";
    public DateOnly? LatestLogDate { get; set; }
    public bool HasOverdueLogWarning => IsApproved && (LatestLogDate == null || LatestLogDate < DateOnly.FromDateTime(DateTime.Today.AddDays(-7)));
}
public sealed class InternshipWeeklyPlanInput
{
    public Guid PlacementId { get; set; }
    public Guid? Id { get; set; }
    [Range(1, 52, ErrorMessage = "Số tuần phải nằm trong khoảng 1–52.")] public int WeekNumber { get; set; }
    [Required(ErrorMessage = "Chọn ngày bắt đầu."), DataType(DataType.Date)] public DateOnly StartsOn { get; set; }
    [Required(ErrorMessage = "Chọn ngày kết thúc."), DataType(DataType.Date)] public DateOnly EndsOn { get; set; }
    [Required(ErrorMessage = "Nhập mục tiêu tuần."), StringLength(300)] public string Goal { get; set; } = "";
    [Required(ErrorMessage = "Nhập công việc dự kiến."), StringLength(2000)] public string Activities { get; set; } = "";
    [Required(ErrorMessage = "Nhập kết quả dự kiến."), StringLength(1000)] public string ExpectedOutcome { get; set; } = "";
}
public sealed record InternshipLogWeekProgress(
    int WeekNumber,
    DateOnly StartsOn,
    DateOnly EndsOn,
    int EntryCount);

public sealed class InternshipLogInput
{
    [Required] public DateOnly WorkDate { get; set; }
    [Range(typeof(decimal), "0.25", "24", ErrorMessage = "Số giờ làm phải từ 0,25 đến 24 giờ.")] public decimal WorkHours { get; set; }
    [Required, StringLength(3000)] public string WorkDescription { get; set; } = "";
    [StringLength(1000)] public string Outcome { get; set; } = "";
    [StringLength(1000)] public string Difficulty { get; set; } = "";
    [StringLength(1000)] public string TechnologiesUsed { get; set; } = "";
    [Url, StringLength(1000)] public string EvidenceUrl { get; set; } = "";
}

public sealed class InternshipReportInput
{
    public Guid PlacementId { get; set; }
    public InternshipReportKind Kind { get; set; }
    [StringLength(120)] public string PeriodLabel { get; set; } = "";
    public IFormFile? File { get; set; }
    public IFormFile? SlideFile { get; set; }
}
