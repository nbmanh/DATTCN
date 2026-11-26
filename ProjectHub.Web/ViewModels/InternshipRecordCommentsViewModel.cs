using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.ViewModels;

public sealed record InternshipRecordCommentsViewModel(
    IReadOnlyList<InternshipRecordComment> Comments,
    Guid? ReportId,
    Guid? LogId,
    string ReturnUrl);
