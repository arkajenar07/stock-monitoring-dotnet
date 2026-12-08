using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockMonitoring.Models;
using StockMonitoring.Data;
using System.Globalization;
using System.Text;
using System.IO;
using System.Threading.Tasks;

namespace StockMonitoring.Controllers
{
    public class ProductionPlanController : Controller
    {
        private readonly StockDbContext _context;

        public ProductionPlanController(StockDbContext context)
        {
            _context = context;
        }

        // GET: ProductionPlan
        public async Task<IActionResult> Index(int? week, int? year)
        {
            // Default to current week/year if not provided
            int currentYear = year ?? DateTime.Now.Year;
            int currentWeek = week ?? ISOWeek.GetWeekOfYear(DateTime.Now);

            // Pass to view for the filter inputs
            ViewData["CurrentYear"] = currentYear;
            ViewData["CurrentWeek"] = currentWeek;

            var productionPlans = await _context.ProductionPlans
                .Where(p => p.Week == currentWeek && p.Year == currentYear)
                .ToListAsync();

            return View(productionPlans);
        }

        public IActionResult DownloadTemplate()
        {
            var csvContent = "ProductCode,Quantity,ProductionLocation,ProductionDate,Notes,Week,Year";
            var bytes = Encoding.UTF8.GetBytes(csvContent);
            return File(bytes, "text/csv", "ProductionPlan_Template.csv");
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
                        if (values.Length >= 7)
                        {
                            // clean quotes if present (common in Excel exports)
                            string Clean(string val) => val?.Trim().Trim('"').Trim();

                            // Use TryParse for safety
                            int.TryParse(Clean(values[1]), out int quantity);
                            DateOnly.TryParse(Clean(values[3]), out DateOnly productionDate);
                            int.TryParse(Clean(values[5]), out int week);
                            int.TryParse(Clean(values[6]), out int year);
                            string productCode = Clean(values[0]);
                            string location = Clean(values[2]);

                            var existingPlan = await _context.ProductionPlans
                                .FirstOrDefaultAsync(p => p.ProductCode == productCode && 
                                                          p.ProductionLocation == location && 
                                                          p.ProductionDate == productionDate &&
                                                          p.Week == week && 
                                                          p.Year == year);

                            if (existingPlan != null)
                            {
                                existingPlan.Quantity = quantity;
                                existingPlan.Notes = Clean(values[4]);
                                _context.ProductionPlans.Update(existingPlan);
                            }
                            else
                            {
                                var plan = new ProductionPlan
                                {
                                    ProductCode = productCode,
                                    Quantity = quantity,
                                    ProductionLocation = location,
                                    ProductionDate = productionDate,
                                    Notes = Clean(values[4]),
                                    Week = week,
                                    Year = year
                                };
                                _context.ProductionPlans.Add(plan);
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
