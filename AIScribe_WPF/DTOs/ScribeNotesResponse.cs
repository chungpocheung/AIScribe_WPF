using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace AIScribe_WPF.DTOs
{
    public class ScribeNotesResponse
    {
        [JsonPropertyName("scribeId")]
        public Guid ScribeId { get; set; }

        [JsonPropertyName("notes")]
        public string Notes { get; set; }
    }
}
