namespace ProjectHub.Web.Services;

public sealed record PlagiarismCheckResult(decimal SimilarityPercent, string Provider, DateTimeOffset CheckedAt);

public interface IPlagiarismService
{
    Task<PlagiarismCheckResult> CheckAsync(Stream document, CancellationToken cancellationToken);
}
