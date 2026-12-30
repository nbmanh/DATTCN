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


public sealed class UnconfiguredPlagiarismService : IPlagiarismService
{
    public Task<PlagiarismCheckResult> CheckAsync(Stream document, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Dịch vụ kiểm tra đạo văn chính thức chưa được cấu hình cho môi trường Production.");
}
