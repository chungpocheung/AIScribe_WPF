using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AIScribe_WPF.DTOs
{
    public class CreateRelatedScribeDto
    {
        public Guid ScribeId { get; set; }
        public Guid LinkedScribeId { get; set; }
        public string? RelationshipType { get; set; }
        public double? RelevanceScore { get; set; }
        public string? CreatedBy { get; set; }
    }
}
