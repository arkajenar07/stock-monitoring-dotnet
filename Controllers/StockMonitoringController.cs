using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using StockMonitoring.Data;
using StockMonitoring.Models;
using System.Globalization;

namespace StockMonitoring.Controllers
{
    public class StockMonitoringController : Controller
    {
        private readonly StockDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly ILogger<StockMonitoringController> _logger;

        public StockMonitoringController(
            StockDbContext context,
            IMemoryCache cache,
            ILogger<StockMonitoringController> logger)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int? week, int? year, string? productionLocation)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            int currentYear = year ?? DateTime.Now.Year;
            int currentWeek = week ?? ISOWeek.GetWeekOfYear(DateTime.Now);

            ViewData["CurrentYear"] = currentYear;
            ViewData["CurrentWeek"] = currentWeek;
            ViewData["CurrentLocation"] = productionLocation;

            // dropdown locations (tidak di-cache karena ringan)
            var locations = await _context.InventoryStocks
                .Select(i => i.Location)
                .Where(l => l != null)
                .Distinct()
                .ToListAsync();

            ViewData["Locations"] = locations;

            var normalizedLocation = string.IsNullOrWhiteSpace(productionLocation)
                ? "ALL"
                : productionLocation.Trim().ToLowerInvariant();

            string cacheKey = $"StockMonitoring_{currentYear}_{currentWeek}_{normalizedLocation}";

            if (!_cache.TryGetValue(cacheKey, out List<StockMonitoringViewModel>? viewModel))
            {
                viewModel = new List<StockMonitoringViewModel>();

                // ===== QUERY DATABASE =====
                var inventoryQuery = _context.InventoryStocks
                    .Where(i => i.Week == currentWeek && i.Year == currentYear);

                if (!string.IsNullOrWhiteSpace(productionLocation))
                    inventoryQuery = inventoryQuery.Where(i => i.Location == productionLocation);

                var inventory = await inventoryQuery.ToListAsync();

                var productionPlansQuery = _context.ProductionPlans
                    .Where(p => p.Week == currentWeek && p.Year == currentYear);

                var supplyPlansQuery = _context.SupplyPlans
                    .Where(s => s.Week == currentWeek && s.Year == currentYear);

                if (!string.IsNullOrWhiteSpace(productionLocation))
                {
                    productionPlansQuery = productionPlansQuery.Where(p => p.ProductionLocation == productionLocation);
                    supplyPlansQuery = supplyPlansQuery.Where(s => s.ProductionLocation == productionLocation);
                }

                var productionPlans = await productionPlansQuery.ToListAsync();
                var supplyPlans = await supplyPlansQuery.ToListAsync();

                foreach (var item in inventory)
                {
                    var productCode = item.ProductCode ?? "Unknown";

                    var vm = new StockMonitoringViewModel
                    {
                        ProductCode = productCode,
                        ProductionLocation = item.Location
                    };

                    int GetNetChange(string code, string? location, DayOfWeek day)
                    {
                        var prodQty = productionPlans
                            .Where(p => p.ProductCode == code &&
                                        p.ProductionLocation == location &&
                                        p.ProductionDate.HasValue &&
                                        p.ProductionDate.Value.DayOfWeek == day)
                            .Sum(p => p.Quantity ?? 0);

                        var supplyQty = supplyPlans
                            .Where(s => s.ProductCode == code &&
                                        s.ProductionLocation == location &&
                                        s.SupplyDate.HasValue &&
                                        s.SupplyDate.Value.DayOfWeek == day)
                            .Sum(s => s.Quantity ?? 0);

                        return prodQty - supplyQty;
                    }

                    int runningStock = item.TotalStock ?? 0;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Monday);
                    vm.Monday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Tuesday);
                    vm.Tuesday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Wednesday);
                    vm.Wednesday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Thursday);
                    vm.Thursday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Friday);
                    vm.Friday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Saturday);
                    vm.Saturday_Stock = runningStock;

                    runningStock += GetNetChange(productCode, item.Location, DayOfWeek.Sunday);
                    vm.Sunday_Stock = runningStock;

                    viewModel.Add(vm);
                }

                // ===== SAVE TO CACHE =====
                var cacheOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                };

                _cache.Set(cacheKey, viewModel, cacheOptions);
            }
            else
            {
                _logger.LogInformation("CACHE HIT: {key}", cacheKey);
            }

            stopwatch.Stop();
            _logger.LogInformation("Execution Time: {ms} ms", stopwatch.ElapsedMilliseconds);

            return View(viewModel);
        }
    }
}