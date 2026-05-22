using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AIScribe_WPF.DTOs
{
    public class RelatedScribeCandidateDto
    {
        public Guid ScribeId { get; set; }
        public string? PatientName { get; set; }
        public DateOnly? recordingDate { get; set; }
        public string? Status { get; set; }
        public string? NotesPreview { get; set; }
    }
}
