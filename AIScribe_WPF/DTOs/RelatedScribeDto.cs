using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AIScribe_WPF.DTOs
{
    public class RelatedScribeDto
    {
        public Guid RelatedScribeId { get; set; }
        public Guid ScribeId { get; set; }
        public Guid LinkedScribeId { get; set; }

        public string? PatientName { get; set; }
        public DateTime? RecordedDate { get; set; }

        public string? RelationshipType { get; set; }
        public double? RelevanceScore { get; set; }
        public string? CreatedBy { get; set; }
    }


}
