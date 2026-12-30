using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class TopicFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn khóa/lớp môn.")]
    [Display(Name = "Khóa / lớp môn")]
    public Guid SemesterId { get; set; }

    public Guid? CourseClassId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên đề tài.")]
    [Display(Name = "Tên đề tài")]
    [StringLength(250)]
    public string Title { get; set; } = "";

    [Display(Name = "Mô tả")]
    public string Description { get; set; } = "";
    public string Objectives { get; set; } = "";
    public string KnowledgeRequirements { get; set; } = "";
    public string Technologies { get; set; } = "";
    public string Field { get; set; } = "";
    public string ReviewNote { get; set; } = "";
    public bool HasReference { get; set; }

    [Range(1, 20, ErrorMessage = "Số nhóm tối đa từ 1 đến 20.")]
    [Display(Name = "Số nhóm tối đa")]
    public int MaxTeams { get; set; } = 2;

    [Range(1, 15, ErrorMessage = "Sĩ số nhóm tối thiểu từ 1 đến 15.")]
    [Display(Name = "Sĩ số nhóm tối thiểu")]
    public int MinMembersPerTeam { get; set; } = 1;

    [Range(1, 15, ErrorMessage = "Sĩ số nhóm từ 1 đến 15.")]
    [Display(Name = "Sĩ số nhóm tối đa")]
    public int MaxMembersPerTeam { get; set; } = 3;

    [Display(Name = "Hình thức sĩ số nhóm")]
    public bool IsTeamSizeFixed { get; set; } = false;
}

public sealed record TopicListItem(
    Guid Id,
    string Title,
    string LecturerName,
    string SemesterName,
    int CurrentTeams,
    int MaxTeams,
    TopicStatus Status,
    string ReviewNote = "",
    bool HasReference = false,
    Guid LecturerId = default,
    bool IsStudentProposed = false,
    bool CanAssignSupervisor = false,
    IReadOnlyList<TopicSupervisorOption>? SupervisorOptions = null,
    bool IsSemesterWritable = false,
    bool HasProposalDocument = false,
    bool IsTeamSizeFixed = false,
    int MaxMembersPerTeam = 3,
    string ProposedByStudentName = "",
    string ProposedByStudentCode = "",
    string AssignedTeamName = "",
    Guid? ProposedByStudentId = null,
    IReadOnlyList<TopicTeamRecipient>? AssignedTeams = null,
    string Description = "",
    string Objectives = "",
    string KnowledgeRequirements = "",
    string Technologies = "",
    string Field = "",
    string CourseClassName = "");

public sealed record TopicTeamRecipient(string Name, string Code, string Classes, int MemberCount, IReadOnlyList<string> Members);

public sealed record TopicSupervisorOption(Guid Id, string Name);
public sealed record StudentProposalListItem(Guid Id, string Title, string SemesterName, string LecturerName, TopicStatus Status, string ReviewNote, bool CanEdit, bool HasDocument = false);
public sealed record StudentTopicsPageViewModel(IReadOnlyList<Topic> OpenTopics, IReadOnlyList<StudentProposalListItem> MyProposals,
    int TopicPage = 1, int TopicPageCount = 1, int ProposalPage = 1, int ProposalPageCount = 1);

public sealed record StudentTopicSemesterState(bool CanRegister, Guid? RegisteredTopicId);
