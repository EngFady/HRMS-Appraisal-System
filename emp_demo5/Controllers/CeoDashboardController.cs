using ClosedXML.Excel;
using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class CeoDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CeoDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        // MODIFIED: Added company parameter
        public async Task<IActionResult> Index(string department = null, string company = null)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null || !currentUser.IsAdmin)
            {
                TempData["ErrorMessage"] = "Access denied. This dashboard is only available to administrators.";
                return RedirectToAction("Index", "Home");
            }

            // MODIFIED: Pass filters to the view model
            var viewModel = new CeoDashboardViewModel
            {
                SelectedDepartment = department,
                SelectedCompany = company
            };


            if (string.IsNullOrEmpty(department))
            {
                // Company-level dashboard
                await PopulateCompanyLevelData(viewModel, company); // MODIFIED
            }
            else
            {
                // Department-level dashboard
                await PopulateDepartmentLevelData(viewModel, department, company); // MODIFIED
            }

            return View(viewModel);
        }

        // MODIFIED: Added company parameter
        private async Task PopulateCompanyLevelData(CeoDashboardViewModel viewModel, string company = null)
        {
            viewModel.IsCompanyLevel = true;

            // MODIFIED: 1. Build base employee query with company filter
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }

            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Get all completed evaluations (NOW FILTERED)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // MODIFIED
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            // Calculate company statistics (now filtered)
            await CalculateCompanyStatistics(viewModel, latestEvaluations);

            // Get department breakdown (now filtered)
            await PopulateDepartmentBreakdown(viewModel, latestEvaluations, company); // MODIFIED

            // Get department salary breakdown (now filtered)
            await PopulateDepartmentSalaryBreakdown(viewModel, company); // MODIFIED

            // MODIFIED: 3. Use the filtered employeeQuery for departments list
            viewModel.AllDepartments = await employeeQuery
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            // Get salary data (now filtered)
            await PopulateSalaryData(viewModel, null, company); // MODIFIED
        }

        // MODIFIED: Added company parameter
        private async Task PopulateDepartmentLevelData(CeoDashboardViewModel viewModel, string department, string company = null)
        {
            viewModel.IsCompanyLevel = false;
            viewModel.SelectedDepartment = department;

            // MODIFIED: 1. Get employees in the department AND filter by company
            var departmentEmployeesQuery = _context.Employees
                .Where(e => e.Department == department);

            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                departmentEmployeesQuery = departmentEmployeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var departmentEmployees = await departmentEmployeesQuery.ToListAsync();
            var employeeHrCodes = departmentEmployees.Select(e => e.HrCode).ToList();

            // MODIFIED: 2. Get completed evaluations for this department (already filtered by employeeHrCodes)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            // Calculate department statistics (now filtered)
            await CalculateDepartmentStatistics(viewModel, latestEvaluations, departmentEmployees);

            // Get salary data for department (now filtered)
            await PopulateSalaryData(viewModel, department, company); // MODIFIED
        }

        private async Task CalculateCompanyStatistics(CeoDashboardViewModel viewModel, List<Evaluation> evaluations)
        {
            var employeeScores = await CalculateEmployeeScores(evaluations);

            // Overall statistics
            viewModel.TotalEmployeesEvaluated = employeeScores.Count;
            viewModel.AverageCompanyScore = employeeScores.Any()
                ? Math.Round(employeeScores.Average(e => e.TotalScore), 2)
                : 0;

            // Promotions and Salary Adjustments
            var uniqueSubmissions = evaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            viewModel.TotalPromotionsApproved = uniqueSubmissions
                .Count(e => e.PromotionStatus == 1);

            viewModel.TotalPromotionsRejected = uniqueSubmissions
                .Count(e => e.PromotionStatus == 2);

            viewModel.TotalSalaryAdjustmentsApproved = uniqueSubmissions
                .Count(e => e.SalaryAdjustmentStatus == 1);

            viewModel.TotalSalaryAdjustmentsRejected = uniqueSubmissions
                .Count(e => e.SalaryAdjustmentStatus == 2);

            // Performance distribution
            viewModel.PerformanceDistribution = new Dictionary<string, int>
            {
               // ["Outstanding"] = employeeScores.Count(e => e.PerformanceRank == "Outstanding"),
                ["Excellent"] = employeeScores.Count(e => e.PerformanceRank == "Excellent"), 
                ["Very Good"] = employeeScores.Count(e => e.PerformanceRank == "Very Good"),
                ["Good"] = employeeScores.Count(e => e.PerformanceRank == "Good"),
                ["Acceptable"] = employeeScores.Count(e => e.PerformanceRank == "Acceptable"),
                ["Unacceptable"] = employeeScores.Count(e => e.PerformanceRank == "Unacceptable")
            };

            //Top performers
            viewModel.TopPerformers = employeeScores
                .OrderByDescending(e => e.TotalScore)
                .Take(10)
                .ToList();

            // Lowest performers
            viewModel.LowestPerformers = employeeScores
                .OrderBy(e => e.TotalScore) // OrderBy ascending
                .Take(10)
                .ToList();

            // Employee Count by Rating (New Chart)

        }

        private async Task CalculateDepartmentStatistics(CeoDashboardViewModel viewModel,
            List<Evaluation> evaluations, List<Employee> employees)
        {
            var employeeScores = await CalculateEmployeeScores(evaluations);

            viewModel.TotalEmployeesEvaluated = employeeScores.Count;
            viewModel.AverageCompanyScore = employeeScores.Any()
                ? Math.Round(employeeScores.Average(e => e.TotalScore), 2)
                : 0;

            var uniqueSubmissions = evaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            viewModel.TotalPromotionsApproved = uniqueSubmissions
                .Count(e => e.PromotionStatus == 1);

            viewModel.TotalPromotionsRejected = uniqueSubmissions
                .Count(e => e.PromotionStatus == 2);

            viewModel.TotalSalaryAdjustmentsApproved = uniqueSubmissions
                .Count(e => e.SalaryAdjustmentStatus == 1);

            viewModel.TotalSalaryAdjustmentsRejected = uniqueSubmissions
                .Count(e => e.SalaryAdjustmentStatus == 2);

            viewModel.PerformanceDistribution = new Dictionary<string, int>
            {
                //["Outstanding"] = employeeScores.Count(e => e.PerformanceRank == "Outstanding"),
                ["Excellent"] = employeeScores.Count(e => e.PerformanceRank == "Excellent"), // <-- MODIFIED
                ["Very Good"] = employeeScores.Count(e => e.PerformanceRank == "Very Good"),
                ["Good"] = employeeScores.Count(e => e.PerformanceRank == "Good"),
                ["Acceptable"] = employeeScores.Count(e => e.PerformanceRank == "Acceptable"),
                ["Unacceptable"] = employeeScores.Count(e => e.PerformanceRank == "Unacceptable")
            };


            //افضل 10 في امس 

            viewModel.TopPerformers = employeeScores
                .OrderByDescending(e => e.TotalScore)
                .Take(10)
                .ToList();
            viewModel.LowestPerformers = employeeScores
                .OrderBy(e => e.TotalScore) // OrderBy ascending
                .Take(10)
                .ToList();

            // Employee Count by Rating (New Chart)

        }

        // MODIFIED: Added company parameter
        private async Task PopulateDepartmentBreakdown(CeoDashboardViewModel viewModel,
            List<Evaluation> evaluations, string company = null)
        {
            // MODIFIED: 1. Filter employees by company
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }
            var allEmployees = await employeesQuery.ToListAsync();

            // MODIFIED: 2. This query is now also filtered by company
            var departments = allEmployees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToList();

            viewModel.DepartmentBreakdown = new List<CeoDepartmentSummary>();

            // MODIFIED: 3. The rest of this method is fine, as 'allEmployees' and 'evaluations'
            // are now correctly pre-filtered.
            foreach (var dept in departments)
            {
                var deptEmployees = allEmployees.Where(e => e.Department == dept).ToList();
                var deptEmployeeHrCodes = deptEmployees.Select(e => e.HrCode).ToList();

                var deptEvaluations = evaluations
                    .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode))
                    .ToList();

                var deptScores = await CalculateEmployeeScores(deptEvaluations);

                var deptSubmissions = deptEvaluations
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .ToList();

                viewModel.DepartmentBreakdown.Add(new CeoDepartmentSummary
                {
                    DepartmentName = dept,
                    TotalEmployees = deptEmployees.Count,
                    EmployeesEvaluated = deptScores.Count,
                    AverageScore = deptScores.Any()
                        ? Math.Round(deptScores.Average(e => e.TotalScore), 2)
                        : 0,
                    PromotionsApproved = deptSubmissions.Count(e => e.PromotionStatus == 1),
                    PromotionsRejected = deptSubmissions.Count(e => e.PromotionStatus == 2),
                    SalaryAdjustmentsApproved = deptSubmissions.Count(e => e.SalaryAdjustmentStatus == 1),
                    SalaryAdjustmentsRejected = deptSubmissions.Count(e => e.SalaryAdjustmentStatus == 2)
                });
            }
        }

        // MODIFIED: Added company parameter
        // MODIFIED: Added company parameter
        private async Task PopulateSalaryData(CeoDashboardViewModel viewModel, string department, string company = null)
        {
            // Get all latest salary uploads (NOW INCLUDES ALLOWANCE)
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync(); // Keep as List to modify

            // MODIFIED: Build employees query with all filters
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // Get completed evaluations (now filtered by employeeHrCodes)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var employeeScores = await CalculateEmployeeScores(latestEvaluations);

            viewModel.SalaryDetails = new List<CeoEmployeeSalaryDetail>();

            // === START: MODIFIED VARIABLE INITIALIZATION ===
            decimal totalSalaryIncrease = 0; // This will now be the sum of TotalIncreaseAmount

            decimal totalPerformanceIncrease = 0;
            decimal totalSalaryAdjustment = 0;
            decimal totalPromotionIncrease = 0;
            decimal currentScopedPayroll = 0; // This will now be Base + Allowance

            decimal totalBaseSalaryBefore = 0;
            decimal totalAllowanceBefore = 0;
            decimal totalNewSalaryAfter = 0;
            decimal totalNewAllowanceAfter = 0;
            // === END: MODIFIED VARIABLE INITIALIZATION ===

            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                // --- MODIFIED: Use 0 if no salary record, but continue processing ---
                decimal baseSalary = salary?.Salary ?? 0;
                decimal allowance = salary?.Allowance ?? 0;
                decimal currentTotalPackage = baseSalary + allowance;

                // === START: MODIFIED ACCUMULATORS ===
                currentScopedPayroll += currentTotalPackage;
                totalBaseSalaryBefore += baseSalary;
                totalAllowanceBefore += allowance;
                // === END: MODIFIED ACCUMULATORS ===

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);
                // --- MODIFIED: Handle employees with no score ---
                if (scoreInfo == null)
                {
                    // Add employee with 0 increase if they have salary but no score
                    if (salary != null)
                    {
                        viewModel.SalaryDetails.Add(new CeoEmployeeSalaryDetail
                        {
                            HrCode = employee.HrCode,
                            FullName = employee.FullName,
                            Department = employee.Department,
                            Unit = employee.Unit,
                            Title = employee.Title,
                            Level = employee.Level,
                            BaseSalary = baseSalary,
                            Allowance = allowance,
                            PerformanceScore = 0,
                            PerformanceRank = "N/A",
                            NewSalary = baseSalary, // No change
                            NewAllowance = allowance, // No change
                            PromotionTo = "N/A"
                        });

                        // === START: MODIFIED ACCUMULATORS (NO SCORE) ===
                        totalNewSalaryAfter += baseSalary;
                        totalNewAllowanceAfter += allowance;
                        // === END: MODIFIED ACCUMULATORS (NO SCORE) ===
                    }
                    continue; // Skip employees with no salary and no score
                }


                var evaluation = latestEvaluations
                    .Where(e => e.EmployeeHrCode == employee.HrCode)
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .FirstOrDefault();

                // --- START OF NEW CALCULATION LOGIC ---

                // 1. Calculate individual rates
                decimal salaryAdjustmentRate = 0;
                if (evaluation?.SalaryAdjustmentStatus == 1)
                {
                    salaryAdjustmentRate = (int)evaluation.SalaryAdjustment;
                }

                decimal performanceIncreaseRate = CalculatePerformanceIncreaseRate(scoreInfo.TotalScore);

                decimal promotionIncreaseRate = 0;
                if (evaluation?.PromotionStatus == 1) // If promotion is approved
                {
                    var eligibleLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "Junior","Supervisory", "Managerial", "Director", "Senior", "Team Leader"
                    };
                    if (!string.IsNullOrEmpty(employee.Level) && eligibleLevels.Contains(employee.Level))
                    {
                        promotionIncreaseRate = 15m; // 15%
                    }
                }

                // 2. Calculate individual amounts (based on BaseSalary only, for display)
                decimal salaryAdjustmentAmount = baseSalary * (salaryAdjustmentRate / 100);
                decimal performanceIncreaseAmount = baseSalary * (performanceIncreaseRate / 100);
                decimal promotionIncreaseAmount = baseSalary * (promotionIncreaseRate / 100);

                // 3. Calculate Total Rate
                decimal totalIncreaseRate = salaryAdjustmentRate + performanceIncreaseRate + promotionIncreaseRate;

                // 4. Calculate Total Increase Amount (based on Total Package)
                decimal totalIncreaseAmount = currentTotalPackage * (totalIncreaseRate / 100);

                // 5. Calculate New Salary and New Allowance
                decimal newSalary = baseSalary + (baseSalary * (totalIncreaseRate / 100));
                decimal newAllowance = allowance + (allowance * (totalIncreaseRate / 100));

                // 6. Get Promotion To
                string promotionTo = (evaluation?.PromotionStatus == 1) ? GetNextPromotionLevel(employee.Level) : "N/A";

                // 7. Accumulate totals
                totalSalaryIncrease += totalIncreaseAmount;
                totalPerformanceIncrease += performanceIncreaseAmount; // Still based on base salary
                totalSalaryAdjustment += salaryAdjustmentAmount; // Still based on base salary
                totalPromotionIncrease += promotionIncreaseAmount; // Still based on base salary

                // === START: MODIFIED ACCUMULATORS (WITH SCORE) ===
                totalNewSalaryAfter += newSalary;
                totalNewAllowanceAfter += newAllowance;
                // === END: MODIFIED ACCUMULATORS (WITH SCORE) ===

                // 8. Add to ViewModel
                viewModel.SalaryDetails.Add(new CeoEmployeeSalaryDetail
                {
                    HrCode = employee.HrCode,
                    FullName = employee.FullName,
                    Department = employee.Department,
                    Unit = employee.Unit,
                    Title = employee.Title,
                    Level = employee.Level,
                    BaseSalary = baseSalary,
                    Allowance = allowance,
                    SalaryAdjustmentRate = salaryAdjustmentRate,
                    SalaryAdjustmentAmount = salaryAdjustmentAmount,
                    PerformanceScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    PerformanceIncreaseRate = performanceIncreaseRate,
                    PerformanceIncreaseAmount = performanceIncreaseAmount,
                    PromotionIncreaseRate = promotionIncreaseRate,
                    PromotionIncreaseAmount = promotionIncreaseAmount,
                    TotalIncreaseRate = totalIncreaseRate,
                    TotalIncreaseAmount = totalIncreaseAmount,
                    NewSalary = newSalary,
                    NewAllowance = newAllowance,
                    PromotionApproved = evaluation?.PromotionStatus == 1,
                    PromotionRecommendedBy = evaluation?.PromotionRecommendedByName,
                    PromotionTo = promotionTo
                });


            }

            viewModel.TotalSalaryIncreaseAmount = totalSalaryIncrease;
            viewModel.AllLevels = viewModel.SalaryDetails
                .Select(s => s.Level)
                .Where(l => !string.IsNullOrEmpty(l))
                .Distinct()
                .OrderBy(l => l)
                .ToList();

            // These totals are now based on BaseSalary only, which might be what's desired for the cards.
            // The "Total Increase" on the main table is the more accurate (Package-based) number.
            viewModel.TotalPerformanceIncreaseAmount = totalPerformanceIncrease;
            viewModel.TotalSalaryAdjustmentAmount = totalSalaryAdjustment;
            viewModel.TotalPromotionIncreaseAmount = totalPromotionIncrease; // <-- Make sure this is added to your VM
            viewModel.ProjectedAnnualPayroll = currentScopedPayroll + totalSalaryIncrease; // Current Package + Total Increase Amount

            // === START: MODIFIED VIEWMODEL ASSIGNMENT ===
            viewModel.TotalBaseSalaryBefore = totalBaseSalaryBefore;
            viewModel.TotalAllowanceBefore = totalAllowanceBefore;
            viewModel.TotalSalaryBefore = currentScopedPayroll; // This is (Base + Allowance)
            viewModel.TotalNewSalaryAfter = totalNewSalaryAfter;
            viewModel.TotalNewAllowanceAfter = totalNewAllowanceAfter;
            // === END: MODIFIED VIEWMODEL ASSIGNMENT ===

            // Sort by total score descending
            viewModel.SalaryDetails = viewModel.SalaryDetails
                .OrderByDescending(s => s.PerformanceScore)
                .ToList();
        }

        private async Task<List<CeoEmployeeScoreInfo>> CalculateEmployeeScores(List<Evaluation> evaluations)
        {
            var result = new List<CeoEmployeeScoreInfo>();

            var submissionGroups = evaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .ToList();

            foreach (var group in submissionGroups)
            {
                var firstEval = group.First();
                var employee = await _context.Employees.AsNoTracking()
                    .FirstOrDefaultAsync(e => e.HrCode == firstEval.EmployeeHrCode);

                if (employee == null) continue;

                var competencyScore = group
                    .Where(e => e.ItemType == "Competency")
                    .Sum(e => e.Rating ?? 0);

                var kpiScore = group
                    .Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1)
                    .Sum(e => e.ActualScore ?? 0);

                var adherenceScore = group
                    .Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1)
                    .Sum(e => e.ActualScore ?? 0);

                var totalScore = competencyScore + kpiScore + adherenceScore;

                result.Add(new CeoEmployeeScoreInfo
                {
                    HrCode = employee.HrCode,
                    FullName = employee.FullName,
                    Department = employee.Department,
                    Unit = employee.Unit,
                    Title = employee.Title,
                    Level = employee.Level,
                    CompetencyScore = competencyScore,
                    KpiScore = kpiScore,
                    AdherenceScore = adherenceScore,
                    TotalScore = totalScore,
                    PerformanceRank = GetCustomPerformanceRating(totalScore)
                });
            }

            return result;
        }


        //private string GetPerformanceRank(int score)
        //{
        //    if (score >= 90) return "Outstanding";
        //    if (score >= 80) return "Very Good";
        //    if (score >= 70) return "Good";
        //    if (score >= 50) return "Acceptable";
        //    return "Unacceptable";
        //}

        private decimal CalculatePerformanceIncreaseRate(int score)
        {
            // MODIFICATION 3: Updated with new score ranges and percentage rates
            // Based on user's new rates:
            // Outstanding (91-100): 20%
            // Very Good (86-90): 17%
            // Good (76-85): 14%
            // Acceptable (66-75): 10%
            // Unacceptable (0-65): 0%

            if (score >= 90.50m) return 20m; // Excellent
            if (score >= 85.50m) return 17m; // Very Good
            if (score >= 75.50m) return 14m; // Good
            if (score >= 65.50m) return 10m; // Acceptable
            return 0m;
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportSalaryReport(string department = null, string company = null)
        {
            var viewModel = new CeoDashboardViewModel();
            await PopulateSalaryData(viewModel, department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Salary Report");

                // --- NEW HEADERS ---
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Employee Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Unit";
                worksheet.Cell(1, 5).Value = "Title";
                worksheet.Cell(1, 6).Value = "Net Salary";
                worksheet.Cell(1, 7).Value = "Allowance";
                worksheet.Cell(1, 8).Value = "Performance Level";
                worksheet.Cell(1, 9).Value = "Salary Increase %";
                worksheet.Cell(1, 10).Value = "Adjustment %";
                worksheet.Cell(1, 11).Value = "Promotion Increase %";
                worksheet.Cell(1, 12).Value = "Total Increase";
                worksheet.Cell(1, 13).Value = "New Net Salary";
                worksheet.Cell(1, 14).Value = "New Allowance";
                worksheet.Cell(1, 15).Value = "Promotion To";
                // Old columns for reference (some removed, some renamed)
                // "Base Salary", "Adj. %", "Adj. Amount", "Perf. Score", "Perf. Rank", "Perf. Inc. Rate %", "Perf. Amount"
                // "Promo. %", "Promo. Amount", "Total %", "Total Increase", "New Salary", "Promotion", "Recommended By"

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;
                headerRow.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Data
                int row = 2;
                foreach (var detail in viewModel.SalaryDetails)
                {
                    worksheet.Cell(row, 1).Value = detail.HrCode;
                    worksheet.Cell(row, 2).Value = detail.FullName;
                    worksheet.Cell(row, 3).Value = detail.Department;
                    worksheet.Cell(row, 4).Value = detail.Unit;
                    worksheet.Cell(row, 5).Value = detail.Title;
                    worksheet.Cell(row, 6).Value = detail.BaseSalary;
                    worksheet.Cell(row, 7).Value = detail.Allowance;
                    worksheet.Cell(row, 8).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 9).Value = detail.PerformanceIncreaseRate;
                    worksheet.Cell(row, 10).Value = detail.SalaryAdjustmentRate;
                    worksheet.Cell(row, 11).Value = detail.PromotionIncreaseRate;
                    worksheet.Cell(row, 12).Value = detail.TotalIncreaseAmount;
                    worksheet.Cell(row, 13).Value = detail.NewSalary;
                    worksheet.Cell(row, 14).Value = detail.NewAllowance;
                    worksheet.Cell(row, 15).Value = detail.PromotionTo;

                    // Format currency columns
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 12).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 13).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 14).Style.NumberFormat.Format = "#,##0.00";

                    // Format percentage columns
                    worksheet.Cell(row, 9).Style.NumberFormat.Format = "0.00%";
                    worksheet.Cell(row, 10).Style.NumberFormat.Format = "0.00%";
                    worksheet.Cell(row, 11).Style.NumberFormat.Format = "0.00%";

                    // Manually convert % rates for Excel (e.g., 15 -> 0.15)
                    worksheet.Cell(row, 9).Value = detail.PerformanceIncreaseRate / 100;
                    worksheet.Cell(row, 10).Value = detail.SalaryAdjustmentRate / 100;
                    worksheet.Cell(row, 11).Value = detail.PromotionIncreaseRate / 100;


                    row++;
                }

                // Add summary row
                row++;
                worksheet.Cell(row, 11).Value = "TOTAL"; // Align with "Total Increase"
                worksheet.Cell(row, 11).Style.Font.Bold = true;
                worksheet.Cell(row, 12).Value = viewModel.TotalSalaryIncreaseAmount; // Sum of TotalIncreaseAmount
                worksheet.Cell(row, 12).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 12).Style.Font.Bold = true;

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Salary_Report.xlsx"
                        : $"{department}_Salary_Report.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // In: CeoDashboardController.cs
        // Add this new action inside the CeoDashboardController class.

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetEvaluatedEmployeeDetails(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations by target employees
            IQueryable<Evaluation> completedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var completedEvaluations = await completedEvaluationsQuery.ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var evaluatedEmployeeHrCodes = latestEvaluations
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToList();

            // MODIFIED: 3. Get all evaluated employees (This is now correctly filtered from above)
            var evaluatedEmployees = await _context.Employees
                .Where(e => evaluatedEmployeeHrCodes.Contains(e.HrCode))
                .ToListAsync(); //

            // 4. Get all managers in one efficient query
            var managerHrCodes = evaluatedEmployees.Select(e => e.SubUnitManagerHrCode)
                .Union(evaluatedEmployees.Select(e => e.UnitManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.DepartmentManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.TopLevelManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.SecondTopLevelManagerHrCode))
                .Where(code => code.HasValue)
                .Select(code => code.Value)
                .Distinct()
                .ToList();

            var managers = await _context.Employees
                .Where(e => managerHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(m => m.HrCode, m => m.FullName);

            // Helper function to get manager name from the dictionary
            string GetManagerName(int? hrCode)
            {
                if (!hrCode.HasValue) return "No Founded Manager";
                return managers.TryGetValue(hrCode.Value, out var name) ? name : "No Founded Manager";
            }

            // 5. Build the final view model list
            var result = evaluatedEmployees
                .Select(emp => new CeoEvaluatedEmployeeInfo
                {
                    HrCode = emp.HrCode,
                    FullName = emp.FullName,
                    SubUnitManager = GetManagerName(emp.SubUnitManagerHrCode),
                    UnitManager = GetManagerName(emp.UnitManagerHrCode),
                    DepartmentManager = GetManagerName(emp.DepartmentManagerHrCode),
                    TopLevelManager = GetManagerName(emp.TopLevelManagerHrCode),
                    SecondTopLevelManager = GetManagerName(emp.SecondTopLevelManagerHrCode)
                })
                .OrderBy(e => e.FullName)
                .ToList();

            return Json(result);
        }

        // Add this new action inside your CeoDashboardController.cs

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportEvaluatedEmployeeDetails(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations by target employees
            IQueryable<Evaluation> completedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var completedEvaluations = await completedEvaluationsQuery.ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();


            var evaluatedEmployeeHrCodes = latestEvaluations
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToList();

            // MODIFIED: 3. Get all evaluated employees (filtered)
            var evaluatedEmployees = await _context.Employees
                .Where(e => evaluatedEmployeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 4. Get all managers in one efficient query
            var managerHrCodes = evaluatedEmployees.Select(e => e.SubUnitManagerHrCode)
                .Union(evaluatedEmployees.Select(e => e.UnitManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.DepartmentManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.TopLevelManagerHrCode))
                .Union(evaluatedEmployees.Select(e => e.SecondTopLevelManagerHrCode))
                .Where(code => code.HasValue)
                .Select(code => code.Value)
                .Distinct()
                .ToList();

            var managers = await _context.Employees
                .Where(e => managerHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(m => m.HrCode, m => m.FullName);

            // Helper function to get manager name
            string GetManagerName(int? hrCode)
            {
                if (!hrCode.HasValue) return "No Manager Found";
                return managers.TryGetValue(hrCode.Value, out var name) ? name : "No Manager Found";
            }

            // 5. Build the final view model list
            var result = evaluatedEmployees
                .Select(emp => new CeoEvaluatedEmployeeInfo
                {
                    HrCode = emp.HrCode,
                    FullName = emp.FullName,
                    SubUnitManager = GetManagerName(emp.SubUnitManagerHrCode),
                    UnitManager = GetManagerName(emp.UnitManagerHrCode),
                    DepartmentManager = GetManagerName(emp.DepartmentManagerHrCode),
                    TopLevelManager = GetManagerName(emp.TopLevelManagerHrCode),
                    SecondTopLevelManager = GetManagerName(emp.SecondTopLevelManagerHrCode)
                })
                .OrderBy(e => e.FullName)
                .ToList();

            // 6. Create the Excel file
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Evaluated Employees");

                // Headers
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Sub-Unit Manager";
                worksheet.Cell(1, 4).Value = "Unit Manager";
                worksheet.Cell(1, 5).Value = "Department Manager";
                worksheet.Cell(1, 6).Value = "Top Level Manager";
                worksheet.Cell(1, 7).Value = "2nd Top Level Manager";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in result)
                {
                    worksheet.Cell(row, 1).Value = detail.HrCode;
                    worksheet.Cell(row, 2).Value = detail.FullName;
                    worksheet.Cell(row, 3).Value = detail.SubUnitManager;
                    worksheet.Cell(row, 4).Value = detail.UnitManager;
                    worksheet.Cell(row, 5).Value = detail.DepartmentManager;
                    worksheet.Cell(row, 6).Value = detail.TopLevelManager;
                    worksheet.Cell(row, 7).Value = detail.SecondTopLevelManager;
                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Evaluated_Employees.xlsx"
                        : $"{department}_Evaluated_Employees.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // In: CeoDashboardController.cs
        // Add these two new methods inside the class.

        // MODIFIED: Added company parameter
        private async Task<List<CeoApprovedPromotionInfo>> GetApprovedPromotionData(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations
            IQueryable<Evaluation> approvedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && e.PromotionStatus == 1
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var approvedEvaluations = await approvedEvaluationsQuery.ToListAsync();

            // 3. Get unique submission IDs
            var submissionIds = approvedEvaluations
                .Select(e => e.SubmissionIdentifier)
                .Distinct()
                .ToList();

            if (!submissionIds.Any())
            {
                return new List<CeoApprovedPromotionInfo>();
            }

            // 4. Get the first record for each submission (to get recommender/approver)
            var firstRecords = approvedEvaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            // 5. Get all evaluation items to calculate scores
            var allEvaluationItems = await _context.Evaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 6. Calculate scores
            var employeeScores = await CalculateEmployeeScores(allEvaluationItems); //

            // 7. Get Approver names
            var approverHrCodes = firstRecords
                .Where(r => r.PromotionDecisionBy.HasValue) //
                .Select(r => r.PromotionDecisionBy.Value)
                .Distinct()
                .ToList();

            var approverNames = await _context.Employees //
                .Where(e => approverHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            // 8. Build the final list
            var result = new List<CeoApprovedPromotionInfo>();
            foreach (var scoreInfo in employeeScores)
            {
                var promotionRecord = firstRecords.FirstOrDefault(r => r.EmployeeHrCode == scoreInfo.HrCode);
                if (promotionRecord == null) continue;

                string approvedByName = "No Manager Found";
                if (promotionRecord.PromotionDecisionBy.HasValue)
                {
                    approverNames.TryGetValue(promotionRecord.PromotionDecisionBy.Value, out approvedByName);
                }

                result.Add(new CeoApprovedPromotionInfo
                {
                    FullName = scoreInfo.FullName,
                    TotalScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    RecommendedBy = promotionRecord.PromotionRecommendedByName ?? "No Manager Found", //
                    ApprovedBy = approvedByName ?? "No Manager Found"
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetApprovedPromotionDetails(string department = null, string company = null)
        {
            var data = await GetApprovedPromotionData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportApprovedPromotionDetails(string department = null, string company = null)
        {
            var data = await GetApprovedPromotionData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Approved Promotions");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Recommended By";
                worksheet.Cell(1, 3).Value = "Approved By";
                worksheet.Cell(1, 4).Value = "Total Score";
                worksheet.Cell(1, 5).Value = "Rank";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.RecommendedBy;
                    worksheet.Cell(row, 3).Value = detail.ApprovedBy;
                    worksheet.Cell(row, 4).Value = detail.TotalScore;
                    worksheet.Cell(row, 5).Value = detail.PerformanceRank;
                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Approved_Promotions.xlsx"
                        : $"{department}_Approved_Promotions.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // MODIFIED: Added company parameter
        private async Task<List<CeoApprovedSalaryAdjustmentInfo>> GetApprovedSalaryAdjustmentData(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations
            IQueryable<Evaluation> approvedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && e.SalaryAdjustmentStatus == 1
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var approvedEvaluations = await approvedEvaluationsQuery.ToListAsync();

            // 3. Get unique submission IDs
            var submissionIds = approvedEvaluations
                .Select(e => e.SubmissionIdentifier)
                .Distinct()
                .ToList();

            if (!submissionIds.Any())
            {
                return new List<CeoApprovedSalaryAdjustmentInfo>();
            }

            // 4. Get the first record for each submission
            var firstRecords = approvedEvaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            // 5. Get all evaluation items to calculate scores
            var allEvaluationItems = await _context.Evaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 6. Calculate scores
            var employeeScores = await CalculateEmployeeScores(allEvaluationItems);

            // 7. Get Approver names
            var approverHrCodes = firstRecords
                .Where(r => r.SalaryAdjustmentDecisionBy.HasValue)
                .Select(r => r.SalaryAdjustmentDecisionBy.Value)
                .Distinct()
                .ToList();

            var approverNames = await _context.Employees
                .Where(e => approverHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            // 8. Get latest salaries
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToDictionaryAsync(s => s.HrCode, s => s.Salary);

            // 9. Build the final list
            var result = new List<CeoApprovedSalaryAdjustmentInfo>();
            foreach (var scoreInfo in employeeScores)
            {
                var adjustmentRecord = firstRecords.FirstOrDefault(r => r.EmployeeHrCode == scoreInfo.HrCode);
                if (adjustmentRecord == null) continue;

                string approvedByName = "No Manager Found";
                if (adjustmentRecord.SalaryAdjustmentDecisionBy.HasValue)
                {
                    approverNames.TryGetValue(adjustmentRecord.SalaryAdjustmentDecisionBy.Value, out approvedByName);
                }

                // Get base salary
                latestSalaries.TryGetValue(scoreInfo.HrCode, out decimal baseSalary);

                // Calculate adjustment amount
                decimal adjustmentPercentage = (int)adjustmentRecord.SalaryAdjustment;
                decimal adjustmentAmount = baseSalary * (adjustmentPercentage / 100);
                decimal newSalary = baseSalary + adjustmentAmount;

                result.Add(new CeoApprovedSalaryAdjustmentInfo
                {
                    FullName = scoreInfo.FullName,
                    TotalScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    RecommendedBy = adjustmentRecord.SalaryAdjustementRecommendByName ?? "No Manager Found",
                    ApprovedBy = approvedByName ?? "No Manager Found",
                    AdjustmentPercentage = adjustmentPercentage,
                    AdjustmentAmount = adjustmentAmount,
                    BaseSalary = baseSalary,
                    NewSalary = newSalary
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetApprovedSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetApprovedSalaryAdjustmentData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportApprovedSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetApprovedSalaryAdjustmentData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Approved Salary Adjustments");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Recommended By";
                worksheet.Cell(1, 3).Value = "Approved By";
                worksheet.Cell(1, 4).Value = "Total Score";
                worksheet.Cell(1, 5).Value = "Rank";
                worksheet.Cell(1, 6).Value = "Base Salary";
                worksheet.Cell(1, 7).Value = "Adjustment %";
                worksheet.Cell(1, 8).Value = "Adjustment Amount";
                worksheet.Cell(1, 9).Value = "New Salary";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.RecommendedBy;
                    worksheet.Cell(row, 3).Value = detail.ApprovedBy;
                    worksheet.Cell(row, 4).Value = detail.TotalScore;
                    worksheet.Cell(row, 5).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 6).Value = detail.BaseSalary;
                    worksheet.Cell(row, 7).Value = detail.AdjustmentPercentage;
                    worksheet.Cell(row, 8).Value = detail.AdjustmentAmount;
                    worksheet.Cell(row, 9).Value = detail.NewSalary;

                    // Format currency columns
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 9).Style.NumberFormat.Format = "#,##0.00";

                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Approved_Salary_Adjustments.xlsx"
                        : $"{department}_Approved_Salary_Adjustments.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // MODIFIED: Added company parameter
        private async Task<List<CeoRejectedPromotionInfo>> GetRejectedPromotionData(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations
            IQueryable<Evaluation> rejectedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && e.PromotionStatus == 2 // 2 = Rejected
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var rejectedEvaluations = await rejectedEvaluationsQuery.ToListAsync();

            // 3. Get unique submission IDs
            var submissionIds = rejectedEvaluations
                .Select(e => e.SubmissionIdentifier)
                .Distinct()
                .ToList();

            if (!submissionIds.Any())
            {
                return new List<CeoRejectedPromotionInfo>();
            }

            // 4. Get the first record for each submission (to get recommender/rejecter)
            var firstRecords = rejectedEvaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            // 5. Get all evaluation items to calculate scores
            var allEvaluationItems = await _context.Evaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 6. Calculate scores
            var employeeScores = await CalculateEmployeeScores(allEvaluationItems);

            // 7. Get Rejecter names
            var rejecterHrCodes = firstRecords
                .Where(r => r.PromotionDecisionBy.HasValue)
                .Select(r => r.PromotionDecisionBy.Value)
                .Distinct()
                .ToList();

            var rejecterNames = await _context.Employees
                .Where(e => rejecterHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            // 8. Build the final list
            var result = new List<CeoRejectedPromotionInfo>();
            foreach (var scoreInfo in employeeScores)
            {
                var rejectionRecord = firstRecords.FirstOrDefault(r => r.EmployeeHrCode == scoreInfo.HrCode);
                if (rejectionRecord == null) continue;

                string rejectedByName = "No Manager Found";
                if (rejectionRecord.PromotionDecisionBy.HasValue)
                {
                    rejecterNames.TryGetValue(rejectionRecord.PromotionDecisionBy.Value, out rejectedByName);
                }

                result.Add(new CeoRejectedPromotionInfo
                {
                    FullName = scoreInfo.FullName,
                    TotalScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    RecommendedBy = rejectionRecord.PromotionRecommendedByName ?? "No Manager Found",
                    RejectedBy = rejectedByName ?? "No Manager Found",
                    RejectionReason = rejectionRecord.PromotionRejectionReason ?? "No reason provided",
                    RejectionDate = rejectionRecord.PromotionDecisionDate
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetRejectedPromotionDetails(string department = null, string company = null)
        {
            var data = await GetRejectedPromotionData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportRejectedPromotionDetails(string department = null, string company = null)
        {
            var data = await GetRejectedPromotionData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Rejected Promotions");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Recommended By";
                worksheet.Cell(1, 3).Value = "Rejected By";
                worksheet.Cell(1, 4).Value = "Total Score";
                worksheet.Cell(1, 5).Value = "Rank";
                worksheet.Cell(1, 6).Value = "Rejection Reason";
                worksheet.Cell(1, 7).Value = "Rejection Date";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.RecommendedBy;
                    worksheet.Cell(row, 3).Value = detail.RejectedBy;
                    worksheet.Cell(row, 4).Value = detail.TotalScore;
                    worksheet.Cell(row, 5).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 6).Value = detail.RejectionReason;
                    worksheet.Cell(row, 7).Value = detail.RejectionDate?.ToString("yyyy-MM-dd") ?? "N/A";

                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Rejected_Promotions.xlsx"
                        : $"{department}_Rejected_Promotions.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // MODIFIED: Added company parameter
        private async Task<List<CeoRejectedSalaryAdjustmentInfo>> GetRejectedSalaryAdjustmentData(string department = null, string company = null)
        {
            // MODIFIED: 1. Build base employee query
            var employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var targetEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // MODIFIED: 2. Filter evaluations
            IQueryable<Evaluation> rejectedEvaluationsQuery = _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                       && e.SalaryAdjustmentStatus == 2 // 2 = Rejected
                       && targetEmployeeHrCodes.Contains(e.EmployeeHrCode)); // MODIFIED

            var rejectedEvaluations = await rejectedEvaluationsQuery.ToListAsync();

            // 3. Get unique submission IDs
            var submissionIds = rejectedEvaluations
                .Select(e => e.SubmissionIdentifier)
                .Distinct()
                .ToList();

            if (!submissionIds.Any())
            {
                return new List<CeoRejectedSalaryAdjustmentInfo>();
            }

            // 4. Get the first record for each submission (to get recommender/rejecter)
            var firstRecords = rejectedEvaluations
                .GroupBy(e => e.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            // 5. Get all evaluation items to calculate scores
            var allEvaluationItems = await _context.Evaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 6. Calculate scores
            var employeeScores = await CalculateEmployeeScores(allEvaluationItems);

            // 7. Get Rejecter names
            var rejecterHrCodes = firstRecords
                .Where(r => r.SalaryAdjustmentDecisionBy.HasValue)
                .Select(r => r.SalaryAdjustmentDecisionBy.Value)
                .Distinct()
                .ToList();

            var rejecterNames = await _context.Employees
                .Where(e => rejecterHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            // 8. Get latest salaries
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToDictionaryAsync(s => s.HrCode, s => s.Salary);

            // 9. Build the final list
            var result = new List<CeoRejectedSalaryAdjustmentInfo>();
            foreach (var scoreInfo in employeeScores)
            {
                var rejectionRecord = firstRecords.FirstOrDefault(r => r.EmployeeHrCode == scoreInfo.HrCode);
                if (rejectionRecord == null) continue;

                string rejectedByName = "No Manager Found";
                if (rejectionRecord.SalaryAdjustmentDecisionBy.HasValue)
                {
                    rejecterNames.TryGetValue(rejectionRecord.SalaryAdjustmentDecisionBy.Value, out rejectedByName);
                }

                // Get base salary and calculate requested amount
                latestSalaries.TryGetValue(scoreInfo.HrCode, out decimal baseSalary);
                decimal adjustmentPercentage = (int)rejectionRecord.SalaryAdjustment;
                decimal requestedAmount = baseSalary * (adjustmentPercentage / 100);

                result.Add(new CeoRejectedSalaryAdjustmentInfo
                {
                    FullName = scoreInfo.FullName,
                    TotalScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    RecommendedBy = rejectionRecord.SalaryAdjustementRecommendByName ?? "No Manager Found",
                    RejectedBy = rejectedByName ?? "No Manager Found",
                    RejectionReason = rejectionRecord.SalaryAdjustmentRejectionReason ?? "No reason provided",
                    RejectionDate = rejectionRecord.SalaryAdjustmentDecisionDate,
                    RequestedAdjustmentPercentage = adjustmentPercentage,
                    BaseSalary = baseSalary,
                    RequestedAdjustmentAmount = requestedAmount
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetRejectedSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetRejectedSalaryAdjustmentData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportRejectedSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetRejectedSalaryAdjustmentData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Rejected Salary Adjustments");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Recommended By";
                worksheet.Cell(1, 3).Value = "Rejected By";
                worksheet.Cell(1, 4).Value = "Total Score";
                worksheet.Cell(1, 5).Value = "Rank";
                worksheet.Cell(1, 6).Value = "Base Salary";
                worksheet.Cell(1, 7).Value = "Requested Adj. %";
                worksheet.Cell(1, 8).Value = "Requested Adj. Amount";
                worksheet.Cell(1, 9).Value = "Rejection Reason";
                worksheet.Cell(1, 10).Value = "Rejection Date";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.RecommendedBy;
                    worksheet.Cell(row, 3).Value = detail.RejectedBy;
                    worksheet.Cell(row, 4).Value = detail.TotalScore;
                    worksheet.Cell(row, 5).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 6).Value = detail.BaseSalary;
                    worksheet.Cell(row, 7).Value = detail.RequestedAdjustmentPercentage;
                    worksheet.Cell(row, 8).Value = detail.RequestedAdjustmentAmount;
                    worksheet.Cell(row, 9).Value = detail.RejectionReason;
                    worksheet.Cell(row, 10).Value = detail.RejectionDate?.ToString("yyyy-MM-dd") ?? "N/A";

                    // Format currency columns
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";

                    row++;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Rejected_Salary_Adjustments.xlsx"
                        : $"{department}_Rejected_Salary_Adjustments.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // Add these methods to CeoDashboardController.cs

        // MODIFIED: Added company parameter
        private async Task<List<CeoYearlyIncreasingInfo>> GetYearlyIncreasingData(string department = null, string company = null)
        {
            // Get all latest salary uploads
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync();

            // MODIFIED: Build employees query with all filters
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // Get completed evaluations (now filtered)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var employeeScores = await CalculateEmployeeScores(latestEvaluations);

            var result = new List<CeoYearlyIncreasingInfo>();

            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                if (salary == null) continue;

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);
                if (scoreInfo == null) continue;

                // Calculate yearly increase based on performance (max 20%)
                decimal performanceIncreaseRate = CalculatePerformanceIncreaseRate(scoreInfo.TotalScore);
                decimal performanceIncreaseAmount = salary.Salary * (performanceIncreaseRate / 100);

                result.Add(new CeoYearlyIncreasingInfo
                {
                    FullName = employee.FullName,
                    TotalScore = scoreInfo.TotalScore,
                    PerformanceRank = scoreInfo.PerformanceRank,
                    PerformanceIncreaseRate = performanceIncreaseRate,
                    PerformanceIncreaseAmount = performanceIncreaseAmount
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetYearlyIncreasingDetails(string department = null, string company = null)
        {
            var data = await GetYearlyIncreasingData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportYearlyIncreasingDetails(string department = null, string company = null)
        {
            var data = await GetYearlyIncreasingData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Yearly Performance Increases");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Total Score";
                worksheet.Cell(1, 3).Value = "Performance Rank";
                worksheet.Cell(1, 4).Value = "Increase Rate %";
                worksheet.Cell(1, 5).Value = "Increase Amount";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.TotalScore;
                    worksheet.Cell(row, 3).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 4).Value = detail.PerformanceIncreaseRate;
                    worksheet.Cell(row, 5).Value = detail.PerformanceIncreaseAmount;

                    // Format currency column
                    worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";

                    row++;
                }

                // Add total row
                var totalAmount = data.Sum(d => d.PerformanceIncreaseAmount);
                worksheet.Cell(row, 1).Value = "TOTAL";
                worksheet.Cell(row, 1).Style.Font.Bold = true;
                worksheet.Cell(row, 5).Value = totalAmount;
                worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 5).Style.Font.Bold = true;

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Yearly_Performance_Increases.xlsx"
                        : $"{department}_Yearly_Performance_Increases.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // Add these methods to CeoDashboardController.cs

        // MODIFIED: Added company parameter
        private async Task<List<CeoSalaryAdjustmentInfo>> GetSalaryAdjustmentData(string department = null, string company = null)
        {
            // Get all latest salary uploads
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync();

            // MODIFIED: Build employees query with all filters
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // Get completed evaluations (now filtered)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var employeeScores = await CalculateEmployeeScores(latestEvaluations);

            var result = new List<CeoSalaryAdjustmentInfo>();

            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                if (salary == null) continue;

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);
                if (scoreInfo == null) continue;

                var evaluation = latestEvaluations
                    .Where(e => e.EmployeeHrCode == employee.HrCode)
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .FirstOrDefault();

                // Only include employees with approved salary adjustments
                if (evaluation?.SalaryAdjustmentStatus == 1 && evaluation.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                {
                    decimal salaryAdjustmentRate = (int)evaluation.SalaryAdjustment;
                    decimal salaryAdjustmentAmount = salary.Salary * (salaryAdjustmentRate / 100);

                    result.Add(new CeoSalaryAdjustmentInfo
                    {
                        FullName = employee.FullName,
                        TotalScore = scoreInfo.TotalScore,
                        PerformanceRank = scoreInfo.PerformanceRank,
                        SalaryAdjustmentRate = salaryAdjustmentRate,
                        SalaryAdjustmentAmount = salaryAdjustmentAmount,
                        BaseSalary = salary.Salary,
                        RecommendedBy = evaluation.SalaryAdjustementRecommendByName ?? "N/A"
                    });
                }
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetSalaryAdjustmentData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportSalaryAdjustmentDetails(string department = null, string company = null)
        {
            var data = await GetSalaryAdjustmentData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Salary Adjustments");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Total Score";
                worksheet.Cell(1, 3).Value = "Performance Rank";
                worksheet.Cell(1, 4).Value = "Base Salary";
                worksheet.Cell(1, 5).Value = "Adjustment Rate %";
                worksheet.Cell(1, 6).Value = "Adjustment Amount";
                worksheet.Cell(1, 7).Value = "Recommended By";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.TotalScore;
                    worksheet.Cell(row, 3).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 4).Value = detail.BaseSalary;
                    worksheet.Cell(row, 5).Value = detail.SalaryAdjustmentRate;
                    worksheet.Cell(row, 6).Value = detail.SalaryAdjustmentAmount;
                    worksheet.Cell(row, 7).Value = detail.RecommendedBy;

                    // Format currency columns
                    worksheet.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";

                    row++;
                }

                // Add total row
                var totalAmount = data.Sum(d => d.SalaryAdjustmentAmount);
                worksheet.Cell(row, 1).Value = "TOTAL";
                worksheet.Cell(row, 1).Style.Font.Bold = true;
                worksheet.Cell(row, 6).Value = totalAmount;
                worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 6).Style.Font.Bold = true;

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Salary_Adjustments.xlsx"
                        : $"{department}_Salary_Adjustments.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // Add these methods to CeoDashboardController.cs

        // MODIFIED: Added company parameter
        // MODIFIED: Added company parameter
        private async Task<List<CeoProjectedPayrollInfo>> GetProjectedPayrollData(string department = null, string company = null)
        {
            // Get all latest salary uploads
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync();

            // MODIFIED: Build employees query with all filters
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // Get completed evaluations (now filtered)
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var employeeScores = await CalculateEmployeeScores(latestEvaluations);

            var result = new List<CeoProjectedPayrollInfo>();

            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                decimal baseSalary = salary?.Salary ?? 0;
                decimal allowance = salary?.Allowance ?? 0;
                decimal currentTotalPackage = baseSalary + allowance;

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);

                var evaluation = latestEvaluations
                    .Where(e => e.EmployeeHrCode == employee.HrCode)
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .FirstOrDefault();

                // --- RECALCULATE BASED ON NEW LOGIC ---
                decimal salaryAdjustmentRate = 0;
                if (evaluation?.SalaryAdjustmentStatus == 1)
                {
                    salaryAdjustmentRate = (int)evaluation.SalaryAdjustment;
                }

                decimal performanceIncreaseRate = (scoreInfo != null) ? CalculatePerformanceIncreaseRate(scoreInfo.TotalScore) : 0;

                decimal promotionIncreaseRate = 0;
                if (evaluation?.PromotionStatus == 1) // If promotion is approved
                {
                    var eligibleLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "Supervisory", "Managerial", "Director", "Senior", "Team Leader"
                    };
                    if (!string.IsNullOrEmpty(employee.Level) && eligibleLevels.Contains(employee.Level))
                    {
                        promotionIncreaseRate = 15m; // 15%
                    }
                }

                // Individual amounts (based on BaseSalary)
                decimal salaryAdjustmentAmount = baseSalary * (salaryAdjustmentRate / 100);
                decimal performanceIncreaseAmount = baseSalary * (performanceIncreaseRate / 100);
                decimal promotionIncreaseAmount = baseSalary * (promotionIncreaseRate / 100);

                // Total Rate
                decimal totalIncreaseRate = salaryAdjustmentRate + performanceIncreaseRate + promotionIncreaseRate;

                // Total Increase Amount (based on Total Package)
                decimal totalIncreaseAmount = currentTotalPackage * (totalIncreaseRate / 100);

                // New Salary and New Allowance
                decimal newSalary = baseSalary + (baseSalary * (totalIncreaseRate / 100));
                decimal newAllowance = allowance + (allowance * (totalIncreaseRate / 100));

                // Promotion To
                string promotionTo = (evaluation?.PromotionStatus == 1) ? GetNextPromotionLevel(employee.Level) : "N/A";

                result.Add(new CeoProjectedPayrollInfo
                {
                    FullName = employee.FullName,
                    Department = employee.Department,
                    Title = employee.Title,
                    BaseSalary = baseSalary,
                    Allowance = allowance, // <-- ADDED
                    SalaryAdjustmentAmount = salaryAdjustmentAmount,
                    PerformanceIncreaseAmount = performanceIncreaseAmount,
                    PromotionIncreaseAmount = promotionIncreaseAmount,
                    TotalIncreaseAmount = totalIncreaseAmount, // <-- UPDATED CALC
                    NewSalary = newSalary, // <-- UPDATED CALC
                    NewAllowance = newAllowance, // <-- ADDED
                    TotalScore = scoreInfo?.TotalScore ?? 0,
                    PerformanceRank = scoreInfo?.PerformanceRank ?? "N/A",
                    PromotionTo = promotionTo // <-- ADDED
                });
            }

            return result.OrderByDescending(r => r.TotalScore).ToList();
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<JsonResult> GetProjectedPayrollDetails(string department = null, string company = null)
        {
            var data = await GetProjectedPayrollData(department, company); // MODIFIED
            return Json(data);
        }

        [HttpGet]
        // MODIFIED: Added company parameter
        public async Task<IActionResult> ExportProjectedPayrollDetails(string department = null, string company = null)
        {
            var data = await GetProjectedPayrollData(department, company); // MODIFIED

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Projected Annual Payroll");

                // Headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "Department";
                worksheet.Cell(1, 3).Value = "Title";
                worksheet.Cell(1, 4).Value = "Base Salary";
                worksheet.Cell(1, 5).Value = "Allowance"; // <-- ADDED
                worksheet.Cell(1, 6).Value = "Salary Adjustment (Amount)";
                worksheet.Cell(1, 7).Value = "Yearly Increase (Amount)";
                worksheet.Cell(1, 8).Value = "Promotion Increase (Amount)";
                worksheet.Cell(1, 9).Value = "Total Increase";
                worksheet.Cell(1, 10).Value = "New Salary";
                worksheet.Cell(1, 11).Value = "New Allowance"; // <-- ADDED
                worksheet.Cell(1, 12).Value = "Total Score";
                worksheet.Cell(1, 13).Value = "Performance Rank";
                worksheet.Cell(1, 14).Value = "Promotion To"; // <-- ADDED

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightBlue;

                // Data
                int row = 2;
                foreach (var detail in data)
                {
                    worksheet.Cell(row, 1).Value = detail.FullName;
                    worksheet.Cell(row, 2).Value = detail.Department;
                    worksheet.Cell(row, 3).Value = detail.Title;
                    worksheet.Cell(row, 4).Value = detail.BaseSalary;
                    worksheet.Cell(row, 5).Value = detail.Allowance; // <-- ADDED
                    worksheet.Cell(row, 6).Value = detail.SalaryAdjustmentAmount;
                    worksheet.Cell(row, 7).Value = detail.PerformanceIncreaseAmount;
                    worksheet.Cell(row, 8).Value = detail.PromotionIncreaseAmount;
                    worksheet.Cell(row, 9).Value = detail.TotalIncreaseAmount;
                    worksheet.Cell(row, 10).Value = detail.NewSalary;
                    worksheet.Cell(row, 11).Value = detail.NewAllowance; // <-- ADDED
                    worksheet.Cell(row, 12).Value = detail.TotalScore;
                    worksheet.Cell(row, 13).Value = detail.PerformanceRank;
                    worksheet.Cell(row, 14).Value = detail.PromotionTo; // <-- ADDED

                    // Format currency columns
                    worksheet.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00"; // <-- ADDED
                    worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 9).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 10).Style.NumberFormat.Format = "#,##0.00";
                    worksheet.Cell(row, 11).Style.NumberFormat.Format = "#,##0.00"; // <-- ADDED

                    row++;
                }

                // Add total row
                var totalBase = data.Sum(d => d.BaseSalary);
                var totalAllowance = data.Sum(d => d.Allowance); // <-- ADDED
                var totalAdjustment = data.Sum(d => d.SalaryAdjustmentAmount);
                var totalPerformance = data.Sum(d => d.PerformanceIncreaseAmount);
                var totalPromotion = data.Sum(d => d.PromotionIncreaseAmount);
                var totalIncrease = data.Sum(d => d.TotalIncreaseAmount);
                var totalNewSalary = data.Sum(d => d.NewSalary);
                var totalNewAllowance = data.Sum(d => d.NewAllowance); // <-- ADDED

                worksheet.Cell(row, 1).Value = "TOTAL";
                worksheet.Cell(row, 1).Style.Font.Bold = true;

                worksheet.Cell(row, 4).Value = totalBase;
                worksheet.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 4).Style.Font.Bold = true;

                worksheet.Cell(row, 5).Value = totalAllowance; // <-- ADDED
                worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 5).Style.Font.Bold = true;

                worksheet.Cell(row, 6).Value = totalAdjustment;
                worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 6).Style.Font.Bold = true;

                worksheet.Cell(row, 7).Value = totalPerformance;
                worksheet.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 7).Style.Font.Bold = true;

                worksheet.Cell(row, 8).Value = totalPromotion;
                worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 8).Style.Font.Bold = true;

                worksheet.Cell(row, 9).Value = totalIncrease;
                worksheet.Cell(row, 9).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 9).Style.Font.Bold = true;

                worksheet.Cell(row, 10).Value = totalNewSalary;
                worksheet.Cell(row, 10).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 10).Style.Font.Bold = true;

                worksheet.Cell(row, 11).Value = totalNewAllowance; // <-- ADDED
                worksheet.Cell(row, 11).Style.NumberFormat.Format = "#,##0.00";
                worksheet.Cell(row, 11).Style.Font.Bold = true;

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var fileName = string.IsNullOrEmpty(department)
                        ? "Company_Projected_Annual_Payroll.xlsx"
                        : $"{department}_Projected_Annual_Payroll.xlsx";
                    return File(stream.ToArray(),
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
            }
        }

        // ADD THIS NEW METHOD
        private string GetCustomPerformanceRating(int score)
        {
            // Based on user's new ranges:
            // Excellent: 90.50 - 100
            // Very Good: 85.50 - 90
            // Good: 75.50 - 85
            // Acceptable: 65.50 - 75
            // Unacceptable: 0 - 65
            //
            // Interpreting for integer scores:
            if (score >= 90.50m) return "Excellent";  // 90.50+
            if (score >= 85.50m) return "Very Good";  // 85.50 - 90.49
            if (score >= 75.50m) return "Good";       // 75.50 - 85.49
            if (score >= 65.50m) return "Acceptable"; // 65.50 - 75.49
            return "Unacceptable";               // 0-65
        }

        // MODIFIED: Added company parameter
        private async Task PopulateDepartmentSalaryBreakdown(CeoDashboardViewModel viewModel, string company = null)
        {
            // MODIFIED: Pass company filter to GetProjectedPayrollData
            var allProjectedPayrollData = await GetProjectedPayrollData(null, company);

            viewModel.DepartmentSalaryBreakdown = allProjectedPayrollData
                .Where(p => !string.IsNullOrEmpty(p.Department)) // Exclude employees with no department
                .GroupBy(p => p.Department)
                .Select(g => new CeoDepartmentSalarySummary
                {
                    DepartmentName = g.Key,
                    TotalProjectedSalary = g.Sum(p => p.NewSalary)
                })
                .OrderByDescending(d => d.TotalProjectedSalary) // Order by highest salary
                .ToList();
        }

        //[HttpGet]
        //// MODIFIED: Added company parameter
        //public async Task<JsonResult> GetAverageSalaryByLevel(string department = null, string company = null)
        //{
        //    // Get all latest salary uploads
        //    var latestSalaries = await _context.SalaryUploads
        //        .GroupBy(s => s.HrCode)
        //        .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
        //        .ToListAsync();

        //    // MODIFIED: Build employees query with all filters
        //    var employeesQuery = _context.Employees.AsQueryable();
        //    if (!string.IsNullOrEmpty(department))
        //    {
        //        employeesQuery = employeesQuery.Where(e => e.Department == department);
        //    }
        //    if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
        //    {
        //        employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
        //    }

        //    var employees = await employeesQuery.ToListAsync();
        //    var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

        //    // Get completed evaluations (now filtered)
        //    var completedEvaluations = await _context.Evaluations
        //        .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
        //            && employeeHrCodes.Contains(e.EmployeeHrCode))
        //        .ToListAsync();

        //    var submissionIds = completedEvaluations
        //        .GroupBy(e => e.EmployeeHrCode)
        //        .Select(g => g.OrderByDescending(e => e.EvaluationDate)
        //            .Select(e => e.SubmissionIdentifier)
        //            .FirstOrDefault())
        //        .ToList();

        //    var latestEvaluations = completedEvaluations
        //        .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
        //        .ToList();

        //    var employeeScores = await CalculateEmployeeScores(latestEvaluations);

        //    // Calculate new salary for each employee
        //    var employeeSalaries = new Dictionary<int, decimal>();

        //    foreach (var employee in employees)
        //    {
        //        var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
        //        if (salary == null) continue;

        //        var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);

        //        var evaluation = latestEvaluations
        //            .Where(e => e.EmployeeHrCode == employee.HrCode)
        //            .GroupBy(e => e.SubmissionIdentifier)
        //            .Select(g => g.First())
        //            .FirstOrDefault();

        //        // Calculate salary adjustment from approved requests
        //        decimal salaryAdjustmentAmount = 0;
        //        if (evaluation?.SalaryAdjustmentStatus == 1)
        //        {
        //            decimal salaryAdjustmentRate = (int)evaluation.SalaryAdjustment;
        //            salaryAdjustmentAmount = salary.Salary * (salaryAdjustmentRate / 100);
        //        }

        //        // Calculate yearly increase based on performance
        //        decimal performanceIncreaseRate = scoreInfo != null ? CalculatePerformanceIncreaseRate(scoreInfo.TotalScore) : 0;
        //        decimal performanceIncreaseAmount = salary.Salary * (performanceIncreaseRate / 100);

        //        // Total new salary
        //        decimal newSalary = salary.Salary + salaryAdjustmentAmount + performanceIncreaseAmount;
        //        employeeSalaries[employee.HrCode] = newSalary;
        //    }

        //    // Group by level and calculate average
        //    var result = employees
        //        .Where(e => employeeSalaries.ContainsKey(e.HrCode) && !string.IsNullOrEmpty(e.Level))
        //        .GroupBy(e => e.Level)
        //        .Select(g => new
        //        {
        //            Level = g.Key,
        //            AverageSalary = g.Average(e => employeeSalaries[e.HrCode]),
        //            EmployeeCount = g.Count()
        //        })
        //        .OrderByDescending(x => x.AverageSalary)
        //        .ToList();

        //    return Json(result);
        //}

        [HttpGet]
        public async Task<JsonResult> GetDepartmentsForSalaryChart()
        {
            
            var departments = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            return Json(departments);
        }

        // ADD THIS NEW PRIVATE HELPER METHOD
        private async Task<List<CeoEmployeeSalaryPlotPoint>> GetEmployeeSalaryPlotData(string department = null, string level = null, string company = null)
        {
            // 1. Get Salaries
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync();

            // 2. Build Employee Query
            var employeesQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }
            if (!string.IsNullOrEmpty(level)) // <-- NEW FILTER
            {
                employeesQuery = employeesQuery.Where(e => e.Level == level);
            }
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeesQuery = employeesQuery.Where(e => e.CompanyName == companyEnum);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // 3. Get Evaluations
            var completedEvaluations = await _context.Evaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed
                    && employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var submissionIds = completedEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate)
                    .Select(e => e.SubmissionIdentifier)
                    .FirstOrDefault())
                .ToList();

            var latestEvaluations = completedEvaluations
                .Where(e => submissionIds.Contains(e.SubmissionIdentifier))
                .ToList();

            var employeeScores = await CalculateEmployeeScores(latestEvaluations);

            // 4. Build result
            var result = new List<CeoEmployeeSalaryPlotPoint>();
            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                if (salary == null) continue;

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);
                var evaluation = latestEvaluations
                    .Where(e => e.EmployeeHrCode == employee.HrCode)
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .FirstOrDefault();

                // Calculate new salary (copying logic from GetProjectedPayrollData)
                decimal salaryAdjustmentAmount = 0;
                if (evaluation?.SalaryAdjustmentStatus == 1)
                {
                    decimal salaryAdjustmentRate = (int)evaluation.SalaryAdjustment;
                    salaryAdjustmentAmount = salary.Salary * (salaryAdjustmentRate / 100);
                }

                decimal performanceIncreaseRate = scoreInfo != null ? CalculatePerformanceIncreaseRate(scoreInfo.TotalScore) : 0;
                decimal performanceIncreaseAmount = salary.Salary * (performanceIncreaseRate / 100);

                // Re-using the promotion logic from your GetProjectedPayrollData method
                decimal promotionIncreaseAmount = 0;
                if (evaluation?.PromotionStatus == 1)
                {
                    var eligibleLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "Senior", "Team Leader", "Supervisor", "Senior Supervisor",
                        "Deputy Manager", "Manager", "Senior Manager", "Supervisory", "Director" 
                        // Added levels from your original logic to be safe
                    };

                    if (!string.IsNullOrEmpty(employee.Level) && eligibleLevels.Contains(employee.Level))
                    {
                        promotionIncreaseAmount = salary.Salary * (15m / 100);
                    }
                }

                decimal newSalary = salary.Salary + salaryAdjustmentAmount + performanceIncreaseAmount + promotionIncreaseAmount;

                result.Add(new CeoEmployeeSalaryPlotPoint
                {
                    HrCode = employee.HrCode,
                    FullName = employee.FullName,
                    NewSalary = newSalary
                });
            }

            return result.OrderBy(r => r.HrCode).ToList();
        }

        // ADD THIS NEW ACTION
        [HttpGet]
        public async Task<JsonResult> GetEmployeeSalariesForPlot(string department = null, string level = null, string company = null)
        {
            var data = await GetEmployeeSalaryPlotData(department, level, company);
            return Json(data);
        }

        // ADD THIS NEW ACTION
        [HttpGet]
        public async Task<JsonResult> GetLevelsForSalaryChart()
        {
            var levels = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Level))
                .Select(e => e.Level)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            // This will return the levels you listed (Supervisory, Managerial, etc.)
            // as long as they exist in your Employee data.
            return Json(levels);
        }

        // In: CeoDashboardController.cs
        // ADD THIS ENTIRE HELPER METHOD

        private string GetNextPromotionLevel(string currentLevel)
        {
            if (string.IsNullOrWhiteSpace(currentLevel)) return "N/A";

            // This switch maps a current level to the *next* level
            switch (currentLevel.ToLower().Trim())
            {
                case "junior": return "Senior";
                case "senior": return "Team Leader";
                case "team leader": return "Supervisory";
                case "supervisory":
                case "act as supervisory": return "Senior Supervisory";
                case "senior supervisory": return "Managerial";
                case "managerial": return "Senior Managerial";
                case "senior managerial": return "Director";
                case "director": return "Top Level";

                // Add any other levels you have
                // default: return "N/A"; // If no match, no promotion title
                default: return currentLevel; // Or return the same level if no mapping exists
            }
        }
    }
}