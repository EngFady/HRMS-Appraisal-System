// emp_demo5/Controllers/HomeController.cs

using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;

namespace emp_demo5.Controllers
{

    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            // --- MODIFIED SECTION ---
            // Set default values for the view.
            ViewBag.IsManager = false;
            ViewBag.CompanyName = "AMC"; // Default company name is AMC.

            // Get the HR Code from the logged-in user's claims.
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (int.TryParse(hrCodeClaim, out int hrCode))
            {

                if (hrCode == 10881)
                {
                    ViewBag.ShowSpecialWelcome = true;
                }
                // Find the employee record based on the HR Code.
                var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);

                // If the employee is found, check their department.
                if (employee != null)
                {
                    // If the Department name starts with "SAM", change the company name.
                    if (!string.IsNullOrEmpty(employee.Department) && employee.Department.StartsWith("SAM", StringComparison.OrdinalIgnoreCase))
                    {
                        ViewBag.CompanyName = "SAM";
                    }
                }

                // Check if the current user is listed as a manager for any other employee.
                var isManagerRecord = await _context.Employees
                    .FirstOrDefaultAsync(e =>
                        e.DepartmentManagerHrCode == hrCode ||
                        e.UnitManagerHrCode == hrCode ||
                        e.SubUnitManagerHrCode == hrCode ||
                        e.TopLevelManagerHrCode == hrCode);

                // If a record is found (not null), the user is a manager.
                ViewBag.IsManager = (isManagerRecord != null);
            }

            try
            {
                var setting = await _context.AppSettings
                    .FirstOrDefaultAsync(s => s.Key == "AppraisalDeadline");

                if (setting != null && DateTime.TryParse(setting.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var deadline))
                {
                    ViewBag.AppraisalDeadline = deadline.ToString("yyyy-MM-ddTHH:mm:ss");
                }
                else
                {
                    // Default to 1 month from now if not set
                    ViewBag.AppraisalDeadline = DateTime.Now.AddMonths(1).ToString("yyyy-MM-ddTHH:mm:ss");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading appraisal deadline");
                // Fallback to 1 month from now
                ViewBag.AppraisalDeadline = DateTime.Now.AddMonths(1).ToString("yyyy-MM-ddTHH:mm:ss");
            }
            // --- END OF MODIFIED SECTION ---

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        [AllowAnonymous] // Anyone can see this page
        public IActionResult AppraisalClosed()
        {
            return View();
        }
    }
}
