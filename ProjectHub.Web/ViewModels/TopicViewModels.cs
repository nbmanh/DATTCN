using System.ComponentModel.DataAnnotations;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed class TopicFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn khóa/lớp môn.")]
    [Display(Name = "Khóa / lớp môn")]
    public Guid SemesterId { get; set; }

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
    public int MaxTeams { get; set; } = 3;

    [Range(1, 3, ErrorMessage = "Sĩ số nhóm từ 1 đến 3.")]
    [Display(Name = "Sĩ số nhóm tối đa")]
    public int MaxMembersPerTeam { get; set; } = 3;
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
    bool HasProposalDocument = false);

public sealed record TopicSupervisorOption(Guid Id, string Name);
public sealed record StudentProposalListItem(Guid Id, string Title, string SemesterName, string LecturerName, TopicStatus Status, string ReviewNote, bool CanEdit, bool HasDocument = false);
public sealed record StudentTopicsPageViewModel(IReadOnlyList<Topic> OpenTopics, IReadOnlyList<StudentProposalListItem> MyProposals,
    int TopicPage = 1, int TopicPageCount = 1, int ProposalPage = 1, int ProposalPageCount = 1);

public sealed record StudentTopicSemesterState(bool CanRegister, Guid? RegisteredTopicId);
