using System.ComponentModel.DataAnnotations;

namespace ProjectHub.Web.ViewModels;

public sealed class AssistantChatRequest
{
    [Required, MinLength(1), MaxLength(8)]
    public List<AssistantChatTurn> Messages { get; set; } = [];
}

public sealed class AssistantChatTurn
{
    [Required, RegularExpression("^(user|assistant)$")]
    public string Role { get; set; } = "";

    [Required, StringLength(1600, MinimumLength = 1)]
    public string Content { get; set; } = "";
}
