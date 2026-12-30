using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class SemesterFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên học kỳ.")]
    [Display(Name = "Tên học kỳ")]
    [StringLength(120)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập năm học.")]
    [Display(Name = "Năm học")]
    [StringLength(20)]
    public string AcademicYear { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn kỳ học.")]
    [Display(Name = "Kỳ học")]
    public Guid? AcademicPeriodId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên môn.")]
    [Display(Name = "Môn học")]
    [StringLength(150)]
    public string CourseName { get; set; } = "Đồ án chuyên ngành";

    [Required(ErrorMessage = "Vui lòng chọn học phần.")]
    [Display(Name = "Học phần")]
    public Guid? AcademicCourseId { get; set; }

    [Display(Name = "Khóa tuyển sinh")]
    public Guid? AcademicCohortId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập khóa/lớp.")]
    [Display(Name = "Khóa / lớp")]
    [StringLength(80)]
    public string CohortName { get; set; } = "";

    [Display(Name = "Giảng viên phụ trách")]
    public Guid? LecturerId { get; set; }

    [Required]
    [Display(Name = "Mở đăng ký")]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-ddTHH:mm}", ApplyFormatInEditMode = true)]
    public DateTime RegistrationOpensAt { get; set; } = DateTime.Now;

    [Required]
    [Display(Name = "Đóng đăng ký")]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-ddTHH:mm}", ApplyFormatInEditMode = true)]
    public DateTime RegistrationClosesAt { get; set; } = DateTime.Now.AddMonths(2);

    [Display(Name = "Đang mở cho khóa/lớp này")]
    public bool IsActive { get; set; }
    public SemesterKind Kind { get; set; }
    public string Department { get; set; } = "";
    public string Major { get; set; } = "";
    [Range(0, 4)] public decimal? MinimumGpa { get; set; }
    [Range(0, 400)] public int? MinimumCredits { get; set; }
    [Range(1, 52)] public int RequiredInternshipWeeks { get; set; } = 12;
    [Range(0, 100)] public decimal? AdvisorGradeWeight { get; set; }
    [Range(0, 100)] public decimal? ReviewerGradeWeight { get; set; }
    [Range(0, 100)] public decimal? DefenseGradeWeight { get; set; }
    [Range(0, 100)] public decimal? InternshipCompanyGradeWeight { get; set; }
    [Range(0, 100)] public decimal? InternshipFacultyGradeWeight { get; set; }
    [Range(0, 10)] public decimal? PassingScore { get; set; }
    public string Prerequisites { get; set; } = "";
    [Display(Name = "Hạn báo cáo định kỳ")]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-ddTHH:mm}", ApplyFormatInEditMode = true)]
    public DateTime? InternshipProgressReportDueAt { get; set; }
    [Display(Name = "Hạn báo cáo cuối kỳ")]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-ddTHH:mm}", ApplyFormatInEditMode = true)]
    public DateTime? InternshipFinalReportDueAt { get; set; }
}

public sealed record LecturerCapacityRow(
    Guid LecturerId,
    string LecturerName,
    int? SemesterCapacity,
    int? DefaultCapacity,
    int CurrentLoad);

public sealed record SemesterLecturerCapacityPage(
    Guid SemesterId,
    string SemesterName,
    SemesterKind Kind,
    bool IsArchived,
    IReadOnlyList<LecturerCapacityRow> Lecturers);

public sealed record InternshipFinalGradeRow(
    Guid PlacementId,
    Guid SemesterId,
    string SemesterName,
    string AcademicYear,
    string CourseClassName,
    string CourseClassCode,
    string StudentCode,
    string StudentName,
    string CompanyName,
    string OpportunityTitle,
    string? FacultyAdvisorName,
    decimal? CompanyScore,
    decimal? FacultyScore,
    decimal? FinalScore,
    string Status);

public sealed record InternshipFinalGradesPage(
    Guid SemesterId,
    string SemesterName,
    decimal? CompanyWeight,
    decimal? FacultyWeight,
    Guid? CourseClassId,
    IReadOnlyList<InternshipFinalGradeRow> Rows);

public sealed class MilestoneFormViewModel
{
    public Guid? Id { get; set; }
    public Guid SemesterId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên mốc.")]
    [Display(Name = "Tên mốc nộp bài")]
    [StringLength(180)]
    public string Title { get; set; } = "";

    [Display(Name = "Mô tả")]
    public string Description { get; set; } = "";

    [Required]
    [Display(Name = "Hạn nộp")]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-ddTHH:mm}", ApplyFormatInEditMode = true)]
    public DateTime DueAt { get; set; } = DateTime.Now.AddDays(14);

    [Display(Name = "Thứ tự")]
    public int SortOrder { get; set; } = 1;

    [Range(typeof(decimal), "0.01", "100", ErrorMessage = "Trọng số tiến độ phải từ 0,01 đến 100.")]
    [Display(Name = "Trọng số tiến độ (%)")]
    public decimal? ProgressWeight { get; set; }
}
