using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockMonitoring.Data;
using StockMonitoring.Models;
using System.Globalization;
using System.Text;

namespace StockMonitoring.Controllers
{
    public class InventoryStockController : Controller
    {
        private readonly StockDbContext _context;

        public InventoryStockController(StockDbContext context)
        {
            _context = context;
        }

        // GET: InventoryStock
        public async Task<IActionResult> Index(int? week, int? year)
        {
            // Default to current week/year if not provided
            int currentYear = year ?? DateTime.Now.Year;
            int currentWeek = week ?? ISOWeek.GetWeekOfYear(DateTime.Now);

            // Pass to view for the filter inputs
            ViewData["CurrentYear"] = currentYear;
            ViewData["CurrentWeek"] = currentWeek;

            var inventoryStocks = await _context.InventoryStocks
                .Where(i => i.Week == currentWeek && i.Year == currentYear)
                .ToListAsync();

            return View(inventoryStocks);
        }

        public IActionResult DownloadTemplate()
        {
            var csvContent = "ProductCode,TotalStock,Location,Week,Year";
            var bytes = Encoding.UTF8.GetBytes(csvContent);
            return File(bytes, "text/csv", "InventoryStock_Template.csv");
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
                        if (values.Length >= 5)
                        {
                            // clean quotes if present (common in Excel exports)
                            string Clean(string val) => val?.Trim().Trim('"').Trim();

                            // Use TryParse for safety
                            int.TryParse(Clean(values[1]), out int totalStock);
                            int.TryParse(Clean(values[3]), out int week);
                            int.TryParse(Clean(values[4]), out int year);
                            string productCode = Clean(values[0]);
                            string location = Clean(values[2]);

                            var existingStock = await _context.InventoryStocks
                                .FirstOrDefaultAsync(i => i.ProductCode == productCode && 
                                                          i.Location == location && 
                                                          i.Week == week && 
                                                          i.Year == year);

                            if (existingStock != null)
                            {
                                existingStock.TotalStock = totalStock;
                                _context.InventoryStocks.Update(existingStock);
                            }
                            else
                            {
                                var stock = new InventoryStock
                                {
                                    ProductCode = productCode,
                                    TotalStock = totalStock,
                                    Location = location,
                                    Week = week,
                                    Year = year
                                };
                                _context.InventoryStocks.Add(stock);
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
