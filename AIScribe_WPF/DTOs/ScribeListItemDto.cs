using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace AIScribe_WPF.DTO
{
    public class ScribeListItemDto
    {
        public Guid ScribeId { get; set; }
        public string? PatientName { get; set; }
        public string? RecordingDate { get; set; }
        public string? RecordingTime { get; set; }
        public string? Status { get; set; }

        public string RecordedAt
        {
            get
            {
                return $"{RecordingDate} {RecordingTime}";
            }
        }
    }
}
