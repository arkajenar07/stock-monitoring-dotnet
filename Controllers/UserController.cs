using Microsoft.AspNetCore.Mvc;
using StockMonitoring.Data;
using StockMonitoring.Models;

namespace StockMonitoring.Controllers
{
    public class UserController : Controller
    {
        private readonly StockDbContext _context;
        // GET: UserController
        public UserController(StockDbContext context)
        {
            _context = context;
        }
        public ActionResult Index()
        {
            var users = _context.Users.ToList();
            return View(users);
        }

    }
}
