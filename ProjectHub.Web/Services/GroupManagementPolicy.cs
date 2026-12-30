using System.Globalization;
using System.Text;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Services;

public static class GroupManagementPolicy
{
    public static bool AllowsGroups(this Semester semester)
    {
        if (semester.Kind != SemesterKind.Capstone) return false;

        var normalizedName = RemoveDiacritics(semester.CourseName).ToLowerInvariant();
        return normalizedName.Contains("do an chuyen nganh", StringComparison.Ordinal)
            || normalizedName.Contains("do an thuc tap", StringComparison.Ordinal);
    }

    private static string RemoveDiacritics(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                result.Append(character);
        }
        return result.ToString().Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormC);
    }
}
