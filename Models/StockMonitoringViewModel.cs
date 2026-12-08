using System;

namespace StockMonitoring.Models
{
    public class StockMonitoringViewModel
    {
        public string? ProductCode { get; set; }
        public string? ProductionLocation { get; set; }
        public int Monday_Stock { get; set; }
        public int Tuesday_Stock { get; set; }
        public int Wednesday_Stock { get; set; }
        public int Thursday_Stock { get; set; }
        public int Friday_Stock { get; set; }
        public int Saturday_Stock { get; set; }
        public int Sunday_Stock { get; set; }
    }
}
