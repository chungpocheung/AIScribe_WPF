using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AIScribe_WPF.Helpers
{
    public static class AppSession
    {
        public static string JwtToken { get; set; } = "";
        public static Guid DoctorId { get; set; }
    }
}
