using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class CompetencyFormDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CompetencyFormDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Updated Index action for the new main dashboard
        public async Task<IActionResult> Index()
        {
            // Get all employee HR codes and those who have forms
            var allEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToListAsync();
            var hrCodesWithForms = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            // Calculate company-wide stats for the new cards
            var totalEmployeesWithForms = hrCodesWithForms.Count();
            var totalEmployees = allEmployeeHrCodes.Count();

            // Prepare data for the department summary table
            var departments = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .ToListAsync();

            var departmentStats = new List<DepartmentStat>();
            foreach (var dept in departments)
            {
                var deptEmployees = await _context.Employees
                    .Where(e => e.Department == dept)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var deptEmployeesWithFormsCount = await _context.Forms
                    .Where(f => f.DepartmentName == dept && f.EmployeeHrCode.HasValue)
                    .Select(f => f.EmployeeHrCode.Value)
                    .Distinct()
                    .CountAsync();

                departmentStats.Add(new DepartmentStat
                {
                    DepartmentName = dept,
                    TotalEmployees = deptEmployees.Count(),
                    EmployeesWithForms = deptEmployeesWithFormsCount,
                    EmployeesWithoutForms = deptEmployees.Count() - deptEmployeesWithFormsCount
                });
            }

            var viewModel = new CompanyDashboardViewModel
            {
                // Card 1: Unique Competencies
                TotalUniqueCompetencies = await _context.Forms
                    .Where(f => !string.IsNullOrEmpty(f.Competency))
                    .Select(f => f.Competency)
                    .Distinct()
                    .CountAsync(),

                // Card 2: Total Questions Used (total form entries)
                TotalQuestionsUsed = await _context.Forms.CountAsync(),

                // Card 3 & 4: Company-wide employee form stats
                TotalEmployeesWithForms = totalEmployeesWithForms,
                TotalEmployeesWithoutForms = totalEmployees - totalEmployeesWithForms,

                // Table Data
                DepartmentStats = departmentStats
            };

            return View(viewModel);
        }

        #region Download Actions

        // Action for Card 4: Download list of ALL employees with forms
        public async Task<IActionResult> DownloadAllWithForms()
        {
            var hrCodesWithForms = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => hrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees With Forms");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_With_Forms.xlsx");
        }

        // Action for Card 3: Download list of ALL employees without forms
        public async Task<IActionResult> DownloadAllWithoutForms()
        {
            var hrCodesWithForms = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => !hrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees Without Forms");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_Without_Forms.xlsx");
        }

        // Action for Table: Download list of employees WITH forms for a specific department
        public async Task<IActionResult> DownloadDepartmentWithForms(string departmentName)
        {
            var deptHrCodesWithForms = await _context.Forms
                .Where(f => f.DepartmentName == departmentName && f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && deptHrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_With_Forms.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees With Forms - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // Action for Table: Download list of employees WITHOUT forms for a specific department
        public async Task<IActionResult> DownloadDepartmentWithoutForms(string departmentName)
        {
            var deptHrCodesWithForms = await _context.Forms
               .Where(f => f.DepartmentName == departmentName && f.EmployeeHrCode.HasValue)
               .Select(f => f.EmployeeHrCode.Value)
               .Distinct()
               .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && !deptHrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_Without_Forms.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees Without Forms - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        #endregion

        #region Existing Actions

        // This existing action remains unchanged
        public async Task<IActionResult> Department(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            // Department stats
            var totalEmployees = await _context.Employees
                .Where(e => e.Department == departmentName)
                .CountAsync();

            var employeesWithForms = await _context.Forms
                .Where(f => f.DepartmentName == departmentName && f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .CountAsync();

            // Unique competencies in department
            var uniqueCompetencies = await _context.Forms
                .Where(f => f.DepartmentName == departmentName && !string.IsNullOrEmpty(f.Competency))
                .Select(f => f.Competency)
                .Distinct()
                .CountAsync();

            // Units in department
            var units = await _context.Employees
                .Where(e => e.Department == departmentName && !string.IsNullOrEmpty(e.Unit))
                .Select(e => e.Unit)
                .Distinct()
                .ToListAsync();

            var unitStats = new List<UnitStatViewModel>();
            foreach (var unit in units)
            {
                var unitEmployees = await _context.Employees
                    .Where(e => e.Department == departmentName && e.Unit == unit)
                    .CountAsync();

                var unitHrCode = await _context.Employees
                    .Where(e => e.Department == departmentName && e.Unit == unit)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var unitEmployeesWithForms = await _context.Forms
                    .Where(f => f.DepartmentName == departmentName && f.EmployeeHrCode.HasValue && unitHrCode.Contains(f.EmployeeHrCode.Value))
                    .Select(f => f.EmployeeHrCode.Value)
                    .Distinct()
                    .CountAsync();

                unitStats.Add(new UnitStatViewModel
                {
                    UnitName = unit,
                    TotalEmployees = unitEmployees,
                    EmployeesWithForms = unitEmployeesWithForms,
                    EmployeesWithoutForms = unitEmployees - unitEmployeesWithForms
                });
            }

            var employeesWithFormsDetails = await _context.Forms
                .Where(f => f.DepartmentName == departmentName && f.EmployeeHrCode.HasValue)
                .GroupBy(f => new { f.EmployeeHrCode, f.Employee.FullName, f.Employee.Title, f.Employee.Level, f.Employee.Unit })
                .Select(g => new EmployeeFormInfoViewModel
                {
                    HrCode = g.Key.EmployeeHrCode.Value,
                    FullName = g.Key.FullName,
                    Title = g.Key.Title,
                    Level = g.Key.Level,
                    CompetenciesCount = g.Count(),
                    Unit = g.Key.Unit
                })
                .ToListAsync();

            var viewModel = new DepartmentDetailViewModel
            {
                DepartmentName = departmentName,
                TotalEmployees = totalEmployees,
                EmployeesWithForms = employeesWithForms,
                EmployeesWithoutForms = totalEmployees - employeesWithForms,
                UniqueCompetenciesCount = uniqueCompetencies,
                UnitStats = unitStats,
                Employees = employeesWithFormsDetails
            };

            return View(viewModel);
        }

        // This existing action remains unchanged
        public async Task<IActionResult> DownloadEmployeeForm(int hrCode)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);
            if (employee == null)
            {
                return NotFound();
            }

            var forms = await _context.Forms
                .Include(f => f.Question)
                .Where(f => f.EmployeeHrCode == hrCode)
                .OrderBy(f => f.Competency)
                .ThenBy(f => f.Section)
                .ToListAsync();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Employee Competencies");

                // Header
                worksheet.Cells[1, 1].Value = "Employee Details";
                worksheet.Cells[1, 1].Style.Font.Bold = true;
                worksheet.Cells[1, 1].Style.Font.Size = 14;

                worksheet.Cells[2, 1].Value = "Name";
                worksheet.Cells[2, 2].Value = employee.FullName;
                worksheet.Cells[3, 1].Value = "HR Code";
                worksheet.Cells[3, 2].Value = employee.HrCode;
                worksheet.Cells[4, 1].Value = "Title";
                worksheet.Cells[4, 2].Value = employee.Title;
                worksheet.Cells[5, 1].Value = "Level";
                worksheet.Cells[5, 2].Value = employee.Level;
                worksheet.Cells[6, 1].Value = "Department";
                worksheet.Cells[6, 2].Value = employee.Department;
                worksheet.Cells[7, 1].Value = "Unit";
                worksheet.Cells[7, 2].Value = employee.Unit;

                // Competency data
                worksheet.Cells[9, 1].Value = "Competency";
                worksheet.Cells[9, 2].Value = "Section";
                worksheet.Cells[9, 3].Value = "Question";
                worksheet.Cells[9, 4].Value = "Score";
                worksheet.Cells[9, 1, 9, 4].Style.Font.Bold = true;

                var row = 10;
                foreach (var form in forms)
                {
                    worksheet.Cells[row, 1].Value = form.Competency;
                    worksheet.Cells[row, 2].Value = form.Section;
                    worksheet.Cells[row, 3].Value = form.Question?.Definition;
                    worksheet.Cells[row, 4].Value = form.Score;
                    row++;
                }

                worksheet.Cells[1, 1, 7, 2].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();

                var fileName = $"{employee.FullName.Replace(" ", "_")}_Competencies.xlsx";
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        #endregion

        #region Helper Methods

        // Helper method to generate a simple employee list in Excel
        private byte[] GenerateEmployeeListExcel(List<Employee> employees, string sheetTitle)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add(sheetTitle);

                // Header
                worksheet.Cells[1, 1].Value = "HR Code";
                worksheet.Cells[1, 2].Value = "Full Name";
                worksheet.Cells[1, 3].Value = "Title";
                worksheet.Cells[1, 4].Value = "Level";
                worksheet.Cells[1, 5].Value = "Department";
                worksheet.Cells[1, 6].Value = "Unit";
                worksheet.Cells[1, 1, 1, 6].Style.Font.Bold = true;

                // Data
                var row = 2;
                foreach (var emp in employees)
                {
                    worksheet.Cells[row, 1].Value = emp.HrCode;
                    worksheet.Cells[row, 2].Value = emp.FullName;
                    worksheet.Cells[row, 3].Value = emp.Title;
                    worksheet.Cells[row, 4].Value = emp.Level;
                    worksheet.Cells[row, 5].Value = emp.Department;
                    worksheet.Cells[row, 6].Value = emp.Unit;
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                return package.GetAsByteArray();
            }
        }

        #endregion
    }

    #region View Models

    // New ViewModel for the main dashboard (Index.cshtml)
    public class CompanyDashboardViewModel
    {
        public int TotalUniqueCompetencies { get; set; }
        public int TotalQuestionsUsed { get; set; }
        public int TotalEmployeesWithForms { get; set; }
        public int TotalEmployeesWithoutForms { get; set; }
        public List<DepartmentStat> DepartmentStats { get; set; }
    }

    public class DepartmentStat
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
    }

    // Unchanged ViewModels from the original file
    public class DepartmentDashboardViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
        public int FormsCount { get; set; }
    }

    public class DepartmentDetailViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
        public int UniqueCompetenciesCount { get; set; }
        public List<UnitStatViewModel> UnitStats { get; set; }
        public List<EmployeeFormInfoViewModel> Employees { get; set; }
    }

    public class UnitStatViewModel
    {
        public string UnitName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
    }

    public class EmployeeFormInfoViewModel
    {
        public int HrCode { get; set; }
        public string FullName { get; set; }
        public string Title { get; set; }
        public string Level { get; set; }
        public int CompetenciesCount { get; set; }
        public string Unit { get; set; }
    }

    #endregion
}