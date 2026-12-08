using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockMonitoring.Models;
using StockMonitoring.Data;
using System.Globalization;
using System.Text;
using System.IO;
using System.Threading.Tasks;
using System.Globalization;

namespace StockMonitoring.Controllers
{
    public class SupplyPlanController : Controller
    {
        private readonly StockDbContext _context;

        public SupplyPlanController(StockDbContext context)
        {
            _context = context;
        }

        // GET: SupplyPlan
        public async Task<IActionResult> Index(int? week, int? year)
        {
            // Default to current week/year if not provided
            int currentYear = year ?? DateTime.Now.Year;
            int currentWeek = week ?? ISOWeek.GetWeekOfYear(DateTime.Now);

            // Pass to view for the filter inputs
            ViewData["CurrentYear"] = currentYear;
            ViewData["CurrentWeek"] = currentWeek;

            var supplyPlans = await _context.SupplyPlans
                .Where(s => s.Week == currentWeek && s.Year == currentYear)
                .ToListAsync();

            return View(supplyPlans);
        }

        public IActionResult DownloadTemplate()
        {
            var csvContent = "ProductCode,Quantity,Destination,ProductionLocation,SupplyDate,ArriveDate,Notes,Week,Year";
            var bytes = Encoding.UTF8.GetBytes(csvContent);
            return File(bytes, "text/csv", "SupplyPlan_Template.csv");
        }

        [HttpPost]
        public async Task<IActionResult> Upload(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("File is empty.");

            try
            {
                using (var stream = new StreamReader(file.OpenReadStream()))
                {
                    // Skip header
                    string? headerLine = await stream.ReadLineAsync();
                    
                    while (!stream.EndOfStream)
                    {
                        var line = await stream.ReadLineAsync();
                        if (string.IsNullOrWhiteSpace(line)) continue;

                        // Determine delimiter (Comma, Semicolon, or Tab)
                        char delimiter = ',';
                        if (line.Contains(';') && !line.Contains(',')) delimiter = ';';
                        else if (line.Contains('\t')) delimiter = '\t';

                        var values = line.Split(delimiter);
                        if (values.Length >= 9) // We expect at least 9 columns based on our template
                        {
                            // clean quotes if present (common in Excel exports)
                            string Clean(string val) => val?.Trim().Trim('"').Trim();

                            // Use TryParse for safety
                            int.TryParse(Clean(values[1]), out int quantity);
                            DateOnly.TryParse(Clean(values[4]), out DateOnly supplyDate);
                            DateOnly.TryParse(Clean(values[5]), out DateOnly arriveDate);
                            int.TryParse(Clean(values[7]), out int week);
                            int.TryParse(Clean(values[8]), out int year);
                            string productCode = Clean(values[0]);
                            string productionLocation = Clean(values[3]);

                            var existingPlan = await _context.SupplyPlans
                                .FirstOrDefaultAsync(s => s.ProductCode == productCode && 
                                                          s.ProductionLocation == productionLocation && 
                                                          s.SupplyDate == supplyDate &&
                                                          s.Week == week && 
                                                          s.Year == year);

                            if (existingPlan != null)
                            {
                                existingPlan.Quantity = quantity;
                                existingPlan.Destination = Clean(values[2]);
                                existingPlan.ArriveDate = arriveDate;
                                existingPlan.Notes = Clean(values[6]);
                                _context.SupplyPlans.Update(existingPlan);
                            }
                            else
                            {
                                var plan = new SupplyPlan
                                {
                                    ProductCode = productCode,
                                    Quantity = quantity,
                                    Destination = Clean(values[2]),
                                    ProductionLocation = productionLocation,
                                    SupplyDate = supplyDate,
                                    ArriveDate = arriveDate,
                                    Notes = Clean(values[6]),
                                    Week = week,
                                    Year = year
                                };
                                _context.SupplyPlans.Add(plan);
                            }
                        }
                    }
                    await _context.SaveChangesAsync();
                }
                return Ok(new { message = "Upload successful" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal server error: {ex.Message}");
            }
        }
    }
}
