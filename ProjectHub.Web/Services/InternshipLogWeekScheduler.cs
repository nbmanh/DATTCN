using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public static class InternshipLogWeekScheduler
{
    public static IReadOnlyList<InternshipLogWeek> CreateMissingWeeks(
        InternshipPlacement placement,
        IReadOnlyCollection<int> existingWeeks)
    {
        if (placement.StartsAt is not DateTimeOffset startsAt || placement.EndsAt is not DateTimeOffset endsAt)
            return [];

        var start = DateOnly.FromDateTime(startsAt.Date);
        var end = DateOnly.FromDateTime(endsAt.Date);
        if (end < start) return [];

        var count = Math.Min(52, (end.DayNumber - start.DayNumber + 7) / 7);
        var result = new List<InternshipLogWeek>();
        for (var week = 1; week <= count; week++)
        {
            if (existingWeeks.Contains(week)) continue;
            var weekStart = start.AddDays((week - 1) * 7);
            var weekEnd = weekStart.AddDays(6) > end ? end : weekStart.AddDays(6);
            result.Add(new InternshipLogWeek
            {
                Id = Guid.NewGuid(), PlacementId = placement.Id, WeekNumber = week,
                StartsOn = weekStart, EndsOn = weekEnd
            });
        }
        return result;
    }
}
