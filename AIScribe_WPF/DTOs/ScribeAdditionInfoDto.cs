using System.Text.Json.Serialization;

namespace AIScribe_WPF.DTOs
{
    public class ScribeAdditionInfoDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("infoType")]
        public string? InfoType { get; set; }

        [JsonPropertyName("fileName")]
        public string? FileName { get; set; }

        [JsonPropertyName("uploadDate")]
        public string? UploadDate { get; set; }

        [JsonPropertyName("uploadTime")]
        public string? UploadTime { get; set; }
    }
}
