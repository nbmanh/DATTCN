using System.Security.Cryptography;

namespace ProjectHub.Web.Services;

public sealed class MockPlagiarismService : IPlagiarismService
{
    public async Task<PlagiarismCheckResult> CheckAsync(Stream document, CancellationToken cancellationToken)
    {
        var hash = await SHA256.HashDataAsync(document, cancellationToken);
        var value = (hash[0] * 256 + hash[1]) % 7501;
        return new PlagiarismCheckResult(value / 100m, "Mô phỏng", DateTimeOffset.UtcNow);
    }
}
