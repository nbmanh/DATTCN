namespace ProjectHub.Web.ViewModels;

public sealed record CalendarEventListItem(
    string Title,
    string Location,
    string Description,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Source);
