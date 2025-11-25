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
    public class FormAssignmentDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FormAssignmentDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Main dashboard for Form Assignments
        // Main dashboard for Form Assignments
        public async Task<IActionResult> Index()
        {
            // --- Phase 1: Standard Dashboard Stats (Cards) ---
            var hrCodesWithAssignments = await _context.FormAssignments
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();
            var totalEmployees = allEmployees.Count();
            var totalEmployeesWithAssignments = hrCodesWithAssignments.Count();

            // --- Phase 2: Group Validation Logic ---
            var allAssignments = await _context.FormAssignments
                .Include(fa => fa.Employee)
                .Include(fa => fa.Kpi)
                .AsNoTracking()
                .ToListAsync();

            // THIS IS THE CORRECTED LOGIC
            // We now group by each unique Employee to check their total score.
            var formValidationResults = allAssignments
                .Where(fa => fa.Employee != null)
                .GroupBy(fa => fa.EmployeeHrCode) // Group by the employee
                .Select(g => {
                    var competencyCount = g.Count(a => a.QuestionId.HasValue);
                    var kpiScore = g.Where(a => a.KpiId.HasValue && a.Kpi != null).Sum(a => a.Kpi.MaxOutStanding);
                    var totalScore = (int)((competencyCount * 5) + kpiScore);

                    // Get the employee details from the first assignment in the group
                    var employee = g.FirstOrDefault()?.Employee;

                    return new
                    {
                        Department = employee?.Department,
                        IsValid = totalScore == 90
                    };
                })
                .Where(r => r.Department != null)
                .ToList();


            // --- Phase 3: Prepare Data for the View ---
            var departments = allEmployees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .ToList();

            var departmentStats = new List<FormAssignmentDepartmentStat>();
            foreach (var dept in departments)
            {
                var deptEmployeeHrCodes = allEmployees
                    .Where(e => e.Department == dept)
                    .Select(e => e.HrCode)
                    .ToList();

                var deptEmployeesWithAssignmentsCount = hrCodesWithAssignments
                    .Count(hr => deptEmployeeHrCodes.Contains(hr));

                departmentStats.Add(new FormAssignmentDepartmentStat
                {
                    DepartmentName = dept,
                    TotalEmployees = deptEmployeeHrCodes.Count(),
                    EmployeesWithAssignments = deptEmployeesWithAssignmentsCount,
                    EmployeesWithoutAssignments = deptEmployeeHrCodes.Count() - deptEmployeesWithAssignmentsCount,
                    ValidGroupsCount = formValidationResults.Count(r => r.Department == dept && r.IsValid),
                    InvalidGroupsCount = formValidationResults.Count(r => r.Department == dept && !r.IsValid)
                });
            }

            var viewModel = new FormAssignmentCompanyDashboardViewModel
            {
                TotalUniqueFormsAssigned = await _context.FormAssignments.Select(fa => fa.FormIdentifier).Distinct().CountAsync(),
                TotalAssignmentEntries = await _context.FormAssignments.CountAsync(),
                TotalEmployeesWithAssignments = totalEmployeesWithAssignments,
                TotalEmployeesWithoutAssignments = totalEmployees - totalEmployeesWithAssignments,
                DepartmentStats = departmentStats.OrderBy(ds => ds.DepartmentName).ToList(),

                TotalValidForms = formValidationResults.Count(r => r.IsValid),
                TotalInvalidForms = formValidationResults.Count(r => !r.IsValid)
            };

            return View(viewModel);
        }



        // Action to show a page with details of valid groups in a department
        public async Task<IActionResult> DepartmentValidGroups(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            var allAssignments = await _context.FormAssignments
                .Include(fa => fa.Employee)
                .Include(fa => fa.Kpi)
                .AsNoTracking()
                .Where(fa => fa.Employee.Department == departmentName)
                .ToListAsync();

            var validGroups = allAssignments
                .GroupBy(fa => new { fa.Employee.Title, fa.Employee.Level })
                .Select(g => {
                    var competencyCount = g.Count(a => a.QuestionId.HasValue);
                    var kpiScore = g.Where(a => a.KpiId.HasValue && a.Kpi != null).Sum(a => a.Kpi.MaxOutStanding);
                    var totalScore = (competencyCount * 5) + kpiScore;
                    var employees = g.Select(fa => fa.Employee).Distinct().Select(e => new AssignmentEmployeeInfo { HrCode = e.HrCode, FullName = e.FullName }).ToList();

                    return new { Group = g, TotalScore = totalScore, Employees = employees };
                })
                .Where(x => x.TotalScore == 90)
                .Select(x => new ValidGroupDetail
                {
                    Title = x.Group.Key.Title,
                    Level = x.Group.Key.Level,
                    TotalScore = x.TotalScore,
                    Employees = x.Employees
                })
                .ToList();

            var viewModel = new DepartmentValidGroupsViewModel
            {
                DepartmentName = departmentName,
                ValidGroups = validGroups
            };

            return View(viewModel); // We will create this view next
        }


        // Action to download an Excel sheet of invalid groups in a department
        public async Task<IActionResult> DownloadDepartmentInvalidGroups(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            var allAssignments = await _context.FormAssignments
                .Include(fa => fa.Employee)
                .Include(fa => fa.Kpi)
                .AsNoTracking()
                .Where(fa => fa.Employee.Department == departmentName)
                .ToListAsync();

            // Corrected logic: Group by EmployeeHrCode
            var invalidForms = allAssignments
                .GroupBy(fa => fa.EmployeeHrCode)
                .Select(g => {
                    var competencyCount = g.Count(a => a.QuestionId.HasValue);
                    var kpiScore = g.Where(a => a.KpiId.HasValue && a.Kpi != null).Sum(a => a.Kpi.MaxOutStanding);
                    var competencyScore = competencyCount * 5;
                    var totalScore = competencyScore + kpiScore;
                    var employee = g.First().Employee;

                    return new
                    {
                        Employee = employee,
                        CompetencyScore = competencyScore,
                        KpiScore = kpiScore,
                        TotalScore = totalScore
                    };
                })
                .Where(x => x.TotalScore != 90)
                .ToList();

            // --- Generate Excel File ---
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Invalid Forms");

                // Headers
                worksheet.Cells[1, 1].Value = "Department";
                worksheet.Cells[1, 2].Value = "Employee HR Code";
                worksheet.Cells[1, 3].Value = "Employee Name";
                worksheet.Cells[1, 4].Value = "Title";
                worksheet.Cells[1, 5].Value = "Level";
                worksheet.Cells[1, 6].Value = "Calculated Competency Score";
                worksheet.Cells[1, 7].Value = "Calculated KPI Score";
                worksheet.Cells[1, 8].Value = "Incorrect Total (Should be 90)";
                worksheet.Cells[1, 1, 1, 8].Style.Font.Bold = true;

                // Data
                for (int i = 0; i < invalidForms.Count; i++)
                {
                    var form = invalidForms[i];
                    int row = i + 2;
                    worksheet.Cells[row, 1].Value = departmentName;
                    worksheet.Cells[row, 2].Value = form.Employee.HrCode;
                    worksheet.Cells[row, 3].Value = form.Employee.FullName;
                    worksheet.Cells[row, 4].Value = form.Employee.Title;
                    worksheet.Cells[row, 5].Value = form.Employee.Level;
                    worksheet.Cells[row, 6].Value = form.CompetencyScore;
                    worksheet.Cells[row, 7].Value = form.KpiScore;
                    worksheet.Cells[row, 8].Value = form.TotalScore;
                }

                worksheet.Cells.AutoFitColumns();
                var fileName = $"{departmentName.Replace(" ", "_")}_Invalid_Assignment_Forms.xlsx";
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }
        #region Download Actions

        // Action to download a list of all employees WITH form assignments
        public async Task<IActionResult> DownloadAllWithAssignments()
        {
            var hrCodesWithAssignments = await _context.FormAssignments
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => hrCodesWithAssignments.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees With Assignments");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_With_Assignments.xlsx");
        }


        // Action to download a list of ALL employees in a specific department
        public async Task<IActionResult> DownloadDepartmentTotalEmployees(string departmentName)
        {
            var employees = await _context.Employees
                .Where(e => e.Department == departmentName)
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_All_Employees.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"All Employees - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
        // Action to download a list of all employees WITHOUT form assignments
        public async Task<IActionResult> DownloadAllWithoutAssignments()
        {
            var hrCodesWithAssignments = await _context.FormAssignments
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => !hrCodesWithAssignments.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileBytes = GenerateEmployeeListExcel(employees, "Employees Without Assignments");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "All_Employees_Without_Assignments.xlsx");
        }

        // Action to download a list of employees WITH assignments for a specific department
        public async Task<IActionResult> DownloadDepartmentWithAssignments(string departmentName)
        {
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            var deptHrCodesWithAssignments = await _context.FormAssignments
                .Where(fa => deptEmployeeHrCodes.Contains(fa.EmployeeHrCode))
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && deptHrCodesWithAssignments.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_With_Assignments.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees With Assignments - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        // Action to download a list of employees WITHOUT assignments for a specific department
        public async Task<IActionResult> DownloadDepartmentWithoutAssignments(string departmentName)
        {
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            var deptHrCodesWithAssignments = await _context.FormAssignments
               .Where(fa => deptEmployeeHrCodes.Contains(fa.EmployeeHrCode))
               .Select(fa => fa.EmployeeHrCode)
               .Distinct()
               .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.Department == departmentName && !deptHrCodesWithAssignments.Contains(e.HrCode))
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var fileName = $"{departmentName.Replace(" ", "_")}_Employees_Without_Assignments.xlsx";
            var fileBytes = GenerateEmployeeListExcel(employees, $"Employees Without Assignments - {departmentName}");
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        #endregion

        #region Department and Employee Details

        // Action to show detailed stats for a specific department's assignments
        public async Task<IActionResult> Department(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            var totalEmployees = deptEmployeeHrCodes.Count;

            var employeesWithAssignments = await _context.FormAssignments
                .Where(fa => deptEmployeeHrCodes.Contains(fa.EmployeeHrCode))
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .CountAsync();

            var uniqueFormsAssigned = await _context.FormAssignments
                .Where(fa => deptEmployeeHrCodes.Contains(fa.EmployeeHrCode))
                .Select(fa => fa.FormIdentifier)
                .Distinct()
                .CountAsync();

            var units = await _context.Employees
                .Where(e => e.Department == departmentName && !string.IsNullOrEmpty(e.Unit))
                .Select(e => e.Unit)
                .Distinct()
                .ToListAsync();

            var unitStats = new List<FormAssignmentUnitStatViewModel>();
            foreach (var unit in units)
            {
                var unitHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName && e.Unit == unit)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var unitEmployeesCount = unitHrCodes.Count;

                var unitEmployeesWithAssignments = await _context.FormAssignments
                    .Where(fa => unitHrCodes.Contains(fa.EmployeeHrCode))
                    .Select(fa => fa.EmployeeHrCode)
                    .Distinct()
                    .CountAsync();

                unitStats.Add(new FormAssignmentUnitStatViewModel
                {
                    UnitName = unit,
                    TotalEmployees = unitEmployeesCount,
                    EmployeesWithAssignments = unitEmployeesWithAssignments,
                    EmployeesWithoutAssignments = unitEmployeesCount - unitEmployeesWithAssignments
                });
            }

            var employeesWithAssignmentsDetails = await _context.FormAssignments
                .Where(fa => deptEmployeeHrCodes.Contains(fa.EmployeeHrCode))
                .GroupBy(fa => new { fa.EmployeeHrCode, fa.Employee.FullName, fa.Employee.Title, fa.Employee.Level, fa.Employee.Unit })
                .Select(g => new FormAssignmentEmployeeInfoViewModel
                {
                    HrCode = g.Key.EmployeeHrCode,
                    FullName = g.Key.FullName,
                    Title = g.Key.Title,
                    Level = g.Key.Level,
                    AssignmentsCount = g.Count(),
                    Unit = g.Key.Unit
                })
                .ToListAsync();

            var viewModel = new FormAssignmentDepartmentDetailViewModel
            {
                DepartmentName = departmentName,
                TotalEmployees = totalEmployees,
                EmployeesWithAssignments = employeesWithAssignments,
                EmployeesWithoutAssignments = totalEmployees - employeesWithAssignments,
                UniqueFormsAssignedCount = uniqueFormsAssigned,
                UnitStats = unitStats,
                Employees = employeesWithAssignmentsDetails
            };

            return View(viewModel);
        }

        // Action to download an employee's specific assignment details
        public async Task<IActionResult> DownloadEmployeeAssignments(int hrCode)
        {
            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);
            if (employee == null)
            {
                return NotFound();
            }

            var assignments = await _context.FormAssignments
                .Include(fa => fa.Question)
                .Include(fa => fa.Kpi)
                .Where(fa => fa.EmployeeHrCode == hrCode)
                .OrderBy(fa => fa.FormIdentifier)
                .ThenBy(fa => fa.KpiId)
                .ThenBy(fa => fa.QuestionId)
                .ToListAsync();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Employee Assignments");

                // Employee Details Header
                worksheet.Cells[1, 1].Value = "Employee Details";
                worksheet.Cells[1, 1].Style.Font.Bold = true;
                worksheet.Cells[1, 1].Style.Font.Size = 14;

                worksheet.Cells[2, 1].Value = "Name";
                worksheet.Cells[2, 2].Value = employee.FullName;
                worksheet.Cells[3, 1].Value = "HR Code";
                worksheet.Cells[3, 2].Value = employee.HrCode;
                worksheet.Cells[4, 1].Value = "Title";
                worksheet.Cells[4, 2].Value = employee.Title;
                worksheet.Cells[5, 1].Value = "Department";
                worksheet.Cells[5, 2].Value = employee.Department;
                worksheet.Cells[2, 1, 5, 1].Style.Font.Bold = true;

                // Assignments Header
                worksheet.Cells[7, 1].Value = "Form ID";
                worksheet.Cells[7, 2].Value = "Type";
                worksheet.Cells[7, 3].Value = "ID";
                worksheet.Cells[7, 4].Value = "Definition / Text";
                worksheet.Cells[7, 1, 7, 4].Style.Font.Bold = true;

                var row = 8;
                foreach (var assignment in assignments)
                {
                    worksheet.Cells[row, 1].Value = assignment.FormIdentifier;
                    if (assignment.KpiId.HasValue)
                    {
                        worksheet.Cells[row, 2].Value = "KPI";
                        worksheet.Cells[row, 3].Value = assignment.KpiId;
                        worksheet.Cells[row, 4].Value = assignment.Kpi?.Kbis;
                    }
                    else if (assignment.QuestionId.HasValue)
                    {
                        worksheet.Cells[row, 2].Value = "Question";
                        worksheet.Cells[row, 3].Value = assignment.QuestionId;
                        worksheet.Cells[row, 4].Value = assignment.Question?.Definition;
                    }
                    row++;
                }

                worksheet.Cells.AutoFitColumns();

                var fileName = $"{employee.FullName.Replace(" ", "_")}_Assignments.xlsx";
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

        // Helper class for the new reports
        private class GroupStat
        {
            public string Department { get; set; }
            public string Title { get; set; }
            public string Level { get; set; }
            public int EmployeeCount { get; set; }
            public int CompetencyScore { get; set; }
            public int KpiScore { get; set; }
            public int TotalScore { get; set; }
        }

        private async Task<List<GroupStat>> GetGroupStats()
        {
            var allAssignments = await _context.FormAssignments
                .Include(fa => fa.Employee)
                .Include(fa => fa.Kpi)
                .AsNoTracking()
                .ToListAsync();

            // Group by the actual role to get a template score
            return allAssignments
                .Where(fa => fa.Employee != null)
                .GroupBy(fa => new { fa.Employee.Department, fa.Employee.Title, fa.Employee.Level })
                .Select(g => {
                    var employeesInGroup = g.Select(fa => fa.EmployeeHrCode).Distinct().Count();

                    // Calculate score for a single employee template within the group
                    var competencyCount = g.Count(a => a.QuestionId.HasValue) / employeesInGroup;
                    var kpiScore = g.Where(a => a.KpiId.HasValue && a.Kpi != null).Sum(a => a.Kpi.MaxOutStanding) / employeesInGroup;
                    var competencyScore = competencyCount * 5;
                    var totalScore = competencyScore + kpiScore;

                    return new GroupStat
                    {
                        Department = g.Key.Department,
                        Title = g.Key.Title,
                        Level = g.Key.Level,
                        EmployeeCount = employeesInGroup,
                        CompetencyScore = competencyScore,
                        KpiScore = kpiScore,
                        TotalScore = totalScore
                    };
                }).ToList();
        }

        public async Task<IActionResult> DownloadAllValidFormsReport()
        {
            var allGroupStats = await GetGroupStats();
            var validGroups = allGroupStats.Where(g => g.TotalScore == 90).ToList();
            return GenerateGroupReportExcel(validGroups, "Valid_Forms_Report.xlsx", "Valid Forms Report");
        }

        public async Task<IActionResult> DownloadAllInvalidFormsReport()
        {
            var allGroupStats = await GetGroupStats();
            var invalidGroups = allGroupStats.Where(g => g.TotalScore != 90).ToList();
            return GenerateGroupReportExcel(invalidGroups, "Invalid_Forms_Report.xlsx", "Invalid Forms Report");
        }

        private FileResult GenerateGroupReportExcel(List<GroupStat> groups, string fileName, string sheetName)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add(sheetName);

                // Headers
                worksheet.Cells[1, 1].Value = "Department";
                worksheet.Cells[1, 2].Value = "Title";
                worksheet.Cells[1, 3].Value = "Level";
                worksheet.Cells[1, 4].Value = "Employee Count";
                worksheet.Cells[1, 5].Value = "Total Competency Score (All Employees)";
                worksheet.Cells[1, 6].Value = "Total KPI Score (All Employees)";
                worksheet.Cells[1, 1, 1, 6].Style.Font.Bold = true;

                // Data
                for (int i = 0; i < groups.Count; i++)
                {
                    var group = groups[i];
                    int row = i + 2;
                    worksheet.Cells[row, 1].Value = group.Department;
                    worksheet.Cells[row, 2].Value = group.Title;
                    worksheet.Cells[row, 3].Value = group.Level;
                    worksheet.Cells[row, 4].Value = group.EmployeeCount;
                    worksheet.Cells[row, 5].Value = group.CompetencyScore * group.EmployeeCount;
                    worksheet.Cells[row, 6].Value = group.KpiScore * group.EmployeeCount;
                }

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        #endregion
    }

    #region Form Assignment View Models

    // ViewModel for the main Form Assignment dashboard
    public class FormAssignmentCompanyDashboardViewModel
    {
        public int TotalUniqueFormsAssigned { get; set; }
        public int TotalAssignmentEntries { get; set; }
        public int TotalEmployeesWithAssignments { get; set; }
        public int TotalEmployeesWithoutAssignments { get; set; }
        public List<FormAssignmentDepartmentStat> DepartmentStats { get; set; }

        public int TotalValidForms { get; set; }
        public int TotalInvalidForms { get; set; }
    }

    public class FormAssignmentDepartmentStat
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithAssignments { get; set; }
        public int EmployeesWithoutAssignments { get; set; }

        public int ValidGroupsCount { get; set; }
        public int InvalidGroupsCount { get; set; }
    }

    // ViewModel for the Form Assignment department details view
    public class FormAssignmentDepartmentDetailViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithAssignments { get; set; }
        public int EmployeesWithoutAssignments { get; set; }
        public int UniqueFormsAssignedCount { get; set; }
        public List<FormAssignmentUnitStatViewModel> UnitStats { get; set; }
        public List<FormAssignmentEmployeeInfoViewModel> Employees { get; set; }
    }

    public class FormAssignmentUnitStatViewModel
    {
        public string UnitName { get; set; }
        public int TotalEmployees { get; set; }
        public int EmployeesWithAssignments { get; set; }
        public int EmployeesWithoutAssignments { get; set; }
    }

    public class FormAssignmentEmployeeInfoViewModel
    {
        public int HrCode { get; set; }
        public string FullName { get; set; }
        public string Title { get; set; }
        public string Level { get; set; }
        public int AssignmentsCount { get; set; }
        public string Unit { get; set; }
    }
    public class DepartmentValidGroupsViewModel
    {
        public string DepartmentName { get; set; }
        public List<ValidGroupDetail> ValidGroups { get; set; }
    }

    public class ValidGroupDetail
    {
        public string Title { get; set; }
        public string Level { get; set; }
        public int TotalScore { get; set; }
        public List<AssignmentEmployeeInfo> Employees { get; set; }
    }

    public class AssignmentEmployeeInfo
    {
        public int HrCode { get; set; }
        public string FullName { get; set; }
    }
    #endregion
}