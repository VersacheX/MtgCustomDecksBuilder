using System;
using System.Collections.Generic;

namespace Persistence.Schema
{
    public partial class BulkDataErrorLog
    {
        public int BulkDataErrorLogPk { get; set; }
        public DateTime LoggedAtUtc { get; set; }
        public string ExceptionType { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string? StackTrace { get; set; }
        public string? InnerException { get; set; }
        public int? StateIndex { get; set; }
        public string ErrorSource { get; set; } = null!;
    }
}
