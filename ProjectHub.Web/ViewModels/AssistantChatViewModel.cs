using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class AssistantChatRequest
{
    [Required, MinLength(1), MaxLength(10)]
    public List<AssistantChatTurn> Messages { get; set; } = [];
}

public sealed class AssistantChatTurn
{
    [Required, RegularExpression("^(user|assistant)$")]
    public string Role { get; set; } = "";

    [Required, StringLength(2000, MinimumLength = 1)]
    public string Content { get; set; } = "";
}

public sealed class SuggestTopicsRequest
{
    [StringLength(400)]
    public string? AdditionalRequest { get; set; }
}

public sealed class ExplainTopicRequest
{
    [Required]
    public Guid TopicId { get; set; }
}
