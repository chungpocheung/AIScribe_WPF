using System.Text.Json.Serialization;

namespace AIScribe_WPF.DTOs
{
    public class ScribePromptListItemDto
    {
        [JsonPropertyName("promptId")]
        public int PromptId { get; set; }

        [JsonPropertyName("promptName")]
        public string? PromptName { get; set; }

        [JsonPropertyName("isCurrentPrompt")]
        public bool IsCurrentPrompt { get; set; }
    }
}
