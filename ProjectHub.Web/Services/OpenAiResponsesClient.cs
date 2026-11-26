using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ProjectHub.Web.Services;

public sealed class OpenAiResponsesClient(HttpClient http, IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> CreateAsync(object input, string instructions, int maxOutputTokens,
        object? format, CancellationToken cancellationToken)
    {
        var apiKey = configuration["Ai:OpenAi:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Chưa cấu hình dịch vụ AI. Quản trị viên cần thêm khóa API OpenAI trong User Secrets.");

        var baseUrl = configuration["Ai:OpenAi:BaseUrl"] ?? "https://api.openai.com/v1/";
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Địa chỉ dịch vụ AI phải là HTTPS hợp lệ.");

        var payload = new Dictionary<string, object?>
        {
            ["model"] = configuration["Ai:OpenAi:Model"] ?? "gpt-4.1-mini",
            ["instructions"] = instructions,
            ["input"] = input,
            ["max_output_tokens"] = Math.Clamp(maxOutputTokens, 64, 2000)
        };
        if (format is not null) payload["text"] = new { format };

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "responses"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            throw new InvalidOperationException(status switch
            {
                401 or 403 => "Dịch vụ AI từ chối khóa API. Kiểm tra khóa và quyền sử dụng model.",
                429 => "Dịch vụ AI đang hết hạn mức hoặc quá tải. Thử lại sau.",
                >= 500 => "Dịch vụ AI đang gặp sự cố. Thử lại sau.",
                _ => $"Dịch vụ AI trả về lỗi ({status}). Kiểm tra cấu hình rồi thử lại."
            });
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
        if (document.RootElement.TryGetProperty("output", out var output))
            foreach (var item in output.EnumerateArray())
                if (item.TryGetProperty("content", out var content))
                    foreach (var part in content.EnumerateArray())
                        if (part.TryGetProperty("type", out var type) && type.GetString() == "output_text"
                            && part.TryGetProperty("text", out var text))
                            return text.GetString()?.Trim() ?? "";
        throw new InvalidOperationException("AI chưa trả về nội dung đọc được. Thử lại sau.");
    }
}
