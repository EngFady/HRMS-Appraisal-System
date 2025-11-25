using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class KpiQuestionFormsDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public KpiQuestionFormsDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Main dashboard action for KPI Forms
        public async Task<IActionResult> Index()
        {
            // Get all employee HR codes
            var allEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToListAsync();

            // Get all employee HR codes that have at least one KPI form
            var hrCodesWithKpiForms = await _context.KpiForms
                .Where(kf => kf.EmployeeHrCode.HasValue)
                .Select(kf => kf.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var totalEmployeesWithForms = hrCodesWithKpiForms.Count();
            var totalEmployees = allEmployeeHrCodes.Count();

            // Prepare data for the department summary table
            var departments = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .ToListAsync();

            var departmentStats = new List<KpiDepartmentStat>();
            foreach (var dept in departments)
            {
                var deptEmployees = await _context.Employees
                    .Where(e => e.Department == dept)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var deptEmployeesWithFormsCount = await _context.KpiForms
                    .Where(kf => kf.DepartmentName == dept && kf.EmployeeHrCode.HasValue)
                    .Select(kf => kf.EmployeeHrCode.Value)
                    .Distinct()
                    .CountAsync();

                departmentStats.Add(new KpiDepartmentStat
                {
                    DepartmentName = dept,
                    TotalEmployees = deptEmployees.Count(),
                    EmployeesWithForms = deptEmployeesWithFormsCount,
                    EmployeesWithoutForms = deptEmployees.Count() - deptEmployeesWithFormsCount
                });
            }

            var viewModel = new KpiCompanyDashboardViewModel
            {
                // Card 1: Total unique KPIs used in forms
                TotalUniqueKpis = await _context.KpiForms
                    .Select(kf => kf.KpiId)
                    .Distinct()
                    .CountAsync(),

                // Card 2: Total KPI entries (total kpi form records)
                TotalKpiEntries = await _context.KpiForms.CountAsync(),

                // Card 3 & 4: Company-wide employee stats for KPI forms
                TotalEmployeesWithForms = totalEmployeesWithForms,
                TotalEmployeesWithoutForms = totalEmployees - totalEmployeesWithForms,

                // Table Data
                DepartmentStats = departmentStats
            };

            return View(viewModel);
        }

        #region Download Actions

        // Action to download a list of all employees WITH KPI forms
        public async Task<IActionResult> DownloadAllWithForms()
        {
            var hrCodesWithForms = await _context.KpiForms
                .Where(kf => kf.EmployeeHrCode.HasValue)
                .Select(kf => kf.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => hrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees With KPI Forms");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_With_KPI_Forms.xlsx");
        }

        // Action to download a list of all employees WITHOUT KPI forms
        public async Task<IActionResult> DownloadAllWithoutForms()
        {
            var hrCodesWithForms = await _context.KpiForms
                .Where(kf => kf.EmployeeHrCode.HasValue)
                .Select(kf => kf.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => !hrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees Without KPI Forms");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_Without_KPI_Forms.xlsx");
        }

        // Action to download a list of employees WITH KPI forms for a specific department
        public async Task<IActionResult> DownloadDepartmentWithForms(string departmentName)
        {
            var deptHrCodesWithForms = await _context.KpiForms
                .Where(kf => kf.DepartmentName == departmentName && kf.EmployeeHrCode.HasValue)
                .Select(kf => kf.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && deptHrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_With_KPI_Forms.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees With KPI Forms - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // Action to download a list of employees WITHOUT KPI forms for a specific department
        public async Task<IActionResult> DownloadDepartmentWithoutForms(string departmentName)
        {
            var deptHrCodesWithForms = await _context.KpiForms
               .Where(kf => kf.DepartmentName == departmentName && kf.EmployeeHrCode.HasValue)
               .Select(kf => kf.EmployeeHrCode.Value)
               .Distinct()
               .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && !deptHrCodesWithForms.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_Without_KPI_Forms.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees Without KPI Forms - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        #endregion

        #region Department and Employee Details

        // Action to show detailed stats for a specific department
        public async Task<IActionResult> Department(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            var totalEmployees = await _context.Employees
                .Where(e => e.Department == departmentName)
                .CountAsync();

            var employeesWithForms = await _context.KpiForms
                .Where(kf => kf.DepartmentName == departmentName && kf.EmployeeHrCode.HasValue)
                .Select(kf => kf.EmployeeHrCode.Value)
                .Distinct()
                .CountAsync();

            var uniqueKpis = await _context.KpiForms
                .Where(kf => kf.DepartmentName == departmentName)
                .Select(kf => kf.KpiId)
                .Distinct()
                .CountAsync();

            var units = await _context.Employees
                .Where(e => e.Department == departmentName && !string.IsNullOrEmpty(e.Unit))
                .Select(e => e.Unit)
                .Distinct()
                .ToListAsync();

            var unitStats = new List<KpiUnitStatViewModel>();
            foreach (var unit in units)
            {
                var unitEmployeesCount = await _context.Employees
                    .Where(e => e.Department == departmentName && e.Unit == unit)
                    .CountAsync();

                var unitHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName && e.Unit == unit)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var unitEmployeesWithForms = await _context.KpiForms
                    .Where(kf => kf.EmployeeHrCode.HasValue && unitHrCodes.Contains(kf.EmployeeHrCode.Value))
                    .Select(kf => kf.EmployeeHrCode.Value)
                    .Distinct()
                    .CountAsync();

                unitStats.Add(new KpiUnitStatViewModel
                {
                    UnitName = unit,
                    TotalEmployees = unitEmployeesCount,
                    EmployeesWithForms = unitEmployeesWithForms,
                    EmployeesWithoutForms = unitEmployeesCount - unitEmployeesWithForms
                });
            }

            var employeesWithFormsDetails = await _context.KpiForms
                .Where(kf => kf.DepartmentName == departmentName && kf.EmployeeHrCode.HasValue)
                .GroupBy(kf => new { kf.EmployeeHrCode, kf.Employee.FullName, kf.Employee.Title, kf.Employee.Level, kf.Employee.Unit })
                .Select(g => new KpiEmployeeFormInfoViewModel
                {
                    HrCode = g.Key.EmployeeHrCode.Value,
                    FullName = g.Key.FullName,
                    Title = g.Key.Title,
                    Level = g.Key.Level,
                    KpisCount = g.Count(),
                    Unit = g.Key.Unit
                })
                .ToListAsync();

            var viewModel = new KpiDepartmentDetailViewModel
            {
                DepartmentName = departmentName,
                TotalEmployees = totalEmployees,
                EmployeesWithForms = employeesWithForms,
                EmployeesWithoutForms = totalEmployees - employeesWithForms,
                UniqueKpisCount = uniqueKpis,
                UnitStats = unitStats,
                Employees = employeesWithFormsDetails
            };

            return View(viewModel);
        }

        // Action to download an employee's specific KPI form details
        public async Task<IActionResult> DownloadEmployeeKpiForm(int hrCode)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);
            if (employee == null)
            {
                return NotFound();
            }

            var kpiForms = await _context.KpiForms
                .Include(kf => kf.Kpi) // Include the related KPI data
                .Where(kf => kf.EmployeeHrCode == hrCode)
                .OrderBy(kf => kf.KpiId)
                .ToListAsync();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Employee KPIs");

                // Header section for Employee Details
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
                worksheet.Cells[2, 1, 7, 1].Style.Font.Bold = true;

                // Header for KPI data
                worksheet.Cells[9, 1].Value = "KPI ID";
                worksheet.Cells[9, 2].Value = "KPI Definition (KBIS)";
                worksheet.Cells[9, 3].Value = "Section";
                worksheet.Cells[9, 1, 9, 3].Style.Font.Bold = true;

                var row = 10;
                foreach (var form in kpiForms)
                {
                    worksheet.Cells[row, 1].Value = form.KpiId;
                    worksheet.Cells[row, 2].Value = form.Kpi?.Kbis; // Get definition from related Kpi object
                    worksheet.Cells[row, 3].Value = form.Section;
                    row++;
                }

                worksheet.Cells.AutoFitColumns();

                var fileName = $"{employee.FullName.Replace(" ", "_")}_KPIs.xlsx";
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        #endregion

        #region Helper Methods

        // Reusable helper method to generate an Excel file from a list of employees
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

    #region KPI View Models

    // ViewModel for the main KPI dashboard (Index.cshtml)
    public class KpiCompanyDashboardViewModel
    {
        public int TotalUniqueKpis { get; set; }
        public int TotalKpiEntries { get; set; }
        public int TotalEmployeesWithForms { get; set; }
        public int TotalEmployeesWithoutForms { get; set; }
        public List<KpiDepartmentStat> DepartmentStats { get; set; }
    }

    public class KpiDepartmentStat
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
    }

    // ViewModel for the KPI department details view (Department.cshtml)
    public class KpiDepartmentDetailViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
        public int UniqueKpisCount { get; set; }
        public List<KpiUnitStatViewModel> UnitStats { get; set; }
        public List<KpiEmployeeFormInfoViewModel> Employees { get; set; }
    }

    public class KpiUnitStatViewModel
    {
        public string UnitName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithForms { get; set; }
        public int EmployeesWithoutForms { get; set; }
    }

    public class KpiEmployeeFormInfoViewModel
    {
        public int HrCode { get; set; }
        public string FullName { get; set; }
        public string Title { get; set; }
        public string Level { get; set; }
        public int KpisCount { get; set; }
        public string Unit { get; set; }
    }

    #endregion
}
