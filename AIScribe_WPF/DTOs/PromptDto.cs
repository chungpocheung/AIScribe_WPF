using System.Text.Json.Serialization;

namespace AIScribe_WPF.DTOs
{
    public class PromptDto
    {
        [JsonPropertyName("promptId")]
        public int PromptId { get; set; }

        [JsonPropertyName("promptName")]
        public string? PromptName { get; set; }

        [JsonPropertyName("promptHead")]
        public string? PromptHead { get; set; }

        [JsonPropertyName("promptRole")]
        public string? PromptRole { get; set; }

        [JsonPropertyName("promptyType")]
        public string? PromptyType { get; set; }

        [JsonPropertyName("doctorPromptId")]
        public int DoctorPromptId { get; set; }

        [JsonPropertyName("isStarred")]
        public bool IsStarred { get; set; }

        [JsonPropertyName("defaultPrompt")]
        public bool DefaultPrompt { get; set; }
    }
}
