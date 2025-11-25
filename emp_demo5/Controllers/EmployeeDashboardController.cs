using Microsoft.AspNetCore.Mvc;
using emp_demo5.Models;
using emp_demo5.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace emp_demo5.Controllers
{
    public class EmployeeDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EmployeeDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.TotalEmployees = await _context.Employees.CountAsync();

            // 2️⃣ عدد الموظفين لكل Department
            ViewBag.ByDepartment = await _context.Employees
                .GroupBy(e => e.Department)
                .Select(g => new { Department = g.Key, Count = g.Count() })
                .ToListAsync();

            // 3️⃣ عدد الموظفين لكل Level
            ViewBag.ByLevel = await _context.Employees
                .GroupBy(e => e.Level)
                .Select(g => new { Level = g.Key, Count = g.Count() })
                .ToListAsync();

            // 4️⃣ عدد الموظفين حسب سنة التعيين
            ViewBag.ByYear = await _context.Employees
                .GroupBy(e => e.StartingDate.Year)
                .Select(g => new { Year = g.Key, Count = g.Count() })
                .OrderBy(g => g.Year)
                .ToListAsync();

            return View();
        }
    }
}
