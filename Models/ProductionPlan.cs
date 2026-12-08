using System;
using System.Collections.Generic;

namespace StockMonitoring.Models;

public partial class ProductionPlan
{
    public int Id { get; set; }

    public string? ProductCode { get; set; }

    public int? Quantity { get; set; }

    public string? ProductionLocation { get; set; }

    public DateOnly? ProductionDate { get; set; }

    public string? Notes { get; set; }

    public int? Week { get; set; }

    public int? Year { get; set; }
}
