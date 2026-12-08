using System;
using System.Collections.Generic;

namespace StockMonitoring.Models;

public partial class InventoryStock
{
    public int Id { get; set; }

    public string? ProductCode { get; set; }

    public int? TotalStock { get; set; }

    public string? Location { get; set; }

    public int? Week { get; set; }

    public int? Year { get; set; }
}
