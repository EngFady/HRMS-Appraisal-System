// ManagersDashboardController.cs - FIXED VERSION
using ClosedXML.Excel;
using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims;

using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.IO.Font.Constants;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class ManagersDashboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ManagersDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string department = null)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var viewModel = new ManagersDashboardViewModel();
            viewModel.IsUserAdmin = currentUser.IsAdmin;

            var currentEmployee = await _context.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

            if (currentEmployee == null) return Forbid();

            ViewBag.IsDepartmentManager = await IsDepartmentManager(currentEmployee);
            ViewBag.IsTopLevelManager = await IsTopLevelManager(currentEmployee);
            ViewBag.IsSecondTopLevelManager = await IsSecondTopLevelManager(currentEmployee);

            // === FIXED: Calculate promotion manager status and pending count ===
            var promoManagerRecord = await _context.Employees
                    .FirstOrDefaultAsync(e => e.AdjustmentPromotionManagerHrCode == currentUserHrCode
                                           || e.SecondAdjustmentPromotionManagerHrCode == currentUserHrCode);

            bool isPromotionManager = (promoManagerRecord != null);
            ViewBag.IsPromotionManager = isPromotionManager;

            int pendingPromotionCount = 0;

            int rejectedPromotionCount = 0;
            int rejectedSalaryAdjustmentCount = 0;
            if (currentUser.IsAdmin || isPromotionManager)
            {
                // CRITICAL FIX: Only count PENDING requests with active approver assigned to current user
                var promotionQuery = from eval in _context.Evaluations
                                     join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                     where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                           && eval.RecommendToPromote == 1
                                           && eval.PromotionStatus == 0 // MUST be Pending (0)
                                           && eval.PromotionApproverHrCode != null // MUST have an active approver
                                                                                   // Only show if current user is the active approver
                                           && (eval.PromotionApproverHrCode == currentUserHrCode || currentUser.IsAdmin)
                                     select new { eval, emp };

                pendingPromotionCount = await promotionQuery
                    .Select(x => x.eval.SubmissionIdentifier)
                    .Distinct()
                    .CountAsync();
            }

            ViewBag.PendingPromotionCount = pendingPromotionCount;

            // FIXED: Same logic for salary adjustments
            int pendingSalaryAdjustmentCount = 0;
            if (currentUser.IsAdmin || isPromotionManager)
            {
                var salaryAdjustmentQuery = from eval in _context.Evaluations
                                            join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                            where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                                  && eval.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                                                  && eval.SalaryAdjustmentStatus == 0 // MUST be Pending (0)
                                                  && eval.SalaryAdjustmentApproverHrCode != null // MUST have an active approver
                                                                                                 // Only show if current user is the active approver
                                                  && (eval.SalaryAdjustmentApproverHrCode == currentUserHrCode || currentUser.IsAdmin)
                                            select new { eval, emp };

                pendingSalaryAdjustmentCount = await salaryAdjustmentQuery
                    .Select(x => x.eval.SubmissionIdentifier)
                    .Distinct()
                    .CountAsync();
            }

            var rejectedPromotionQuery = from eval in _context.Evaluations
                                         join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                         where eval.PromotionStatus == 2
                                         select new { eval, emp };

            // Count rejected salary adjustments
            var rejectedSalaryQuery = from eval in _context.Evaluations
                                      join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                      where eval.SalaryAdjustmentStatus == 2
                                      select new { eval, emp };

            var acceptedPromotionQuery = from eval in _context.Evaluations
                                         join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                         where eval.PromotionStatus == 1 // 1 for Approved
                                         select new { eval, emp };

            // Count accepted salary adjustments
            var acceptedSalaryQuery = from eval in _context.Evaluations
                                      join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                      where eval.SalaryAdjustmentStatus == 1 // 1 for Approved
                                      select new { eval, emp };

            if (!currentUser.IsAdmin)
            {
                // --- START: MODIFIED LOGIC ---
                // Non-admins see rejections if they are in the employee's chain OR they made the decision
                rejectedPromotionQuery = rejectedPromotionQuery.Where(x =>
                    x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                    x.emp.UnitManagerHrCode == currentUserHrCode ||
                    x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                    x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                    x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                //x.eval.PromotionDecisionBy == currentUserHrCode);

                rejectedSalaryQuery = rejectedSalaryQuery.Where(x =>
                    x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                    x.emp.UnitManagerHrCode == currentUserHrCode ||
                    x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                    x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                    x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                //x.eval.SalaryAdjustmentDecisionBy == currentUserHrCode);
                // --- END: MODIFIED LOGIC ---


                // --- ADDED: Filter for accepted requests for non-admins ---
                acceptedPromotionQuery = acceptedPromotionQuery.Where(x =>
                    x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                    x.emp.UnitManagerHrCode == currentUserHrCode ||
                    x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                    x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                    x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);

                acceptedSalaryQuery = acceptedSalaryQuery.Where(x =>
                    x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                    x.emp.UnitManagerHrCode == currentUserHrCode ||
                    x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                    x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                    x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
            }

            rejectedPromotionCount = await rejectedPromotionQuery
                .Select(x => x.eval.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            int acceptedPromotionCount = await acceptedPromotionQuery
                .Select(x => x.eval.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            rejectedSalaryAdjustmentCount = await rejectedSalaryQuery
                .Select(x => x.eval.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            int acceptedSalaryAdjustmentCount = await acceptedSalaryQuery
                .Select(x => x.eval.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            ViewBag.PendingSalaryAdjustmentCount = pendingSalaryAdjustmentCount;

            ViewBag.RejectedPromotionCount = rejectedPromotionCount;
            ViewBag.RejectedSalaryAdjustmentCount = rejectedSalaryAdjustmentCount;

            ViewBag.AcceptedPromotionCount = acceptedPromotionCount;
            ViewBag.AcceptedSalaryAdjustmentCount = acceptedSalaryAdjustmentCount;

            await PopulateDepartmentsDropdown(viewModel, currentUser, currentEmployee);

            string selectedDepartment = await DetermineSelectedDepartment(department, currentUser, currentEmployee);
            string selectedUnit = await DetermineSelectedUnit(currentUser, currentEmployee);

            viewModel.CurrentDepartment = selectedDepartment;



            var (pendingPromotionsCount, pendingPromotionsList) = await GetPendingPromotionsData(currentEmployee, selectedDepartment);
            var (pendingAdjustmentsCount, pendingAdjustmentsList) = await GetPendingSalaryAdjustmentsData(currentEmployee, selectedDepartment);

            // Assign the correct counts to the view model
            viewModel.PendingPromotionsCount = pendingPromotionsCount;
            viewModel.PendingSalaryAdjustmentsCount = pendingAdjustmentsCount;
            //viewModel.PendingPromotions = pendingPromotionsList; // These were already commented out
            //viewModel.PendingSalaryAdjustments = pendingAdjustmentsList; // These were already commented out
            //viewModel.PendingPromotions = pendingPromotions;
            //viewModel.PendingSalaryAdjustments = pendingAdjustments;

            if (!string.IsNullOrEmpty(selectedDepartment))
            {
                await PopulateDashboardData(viewModel, selectedDepartment, selectedUnit, currentUser, currentEmployee);
            }

            return View(viewModel);
        }


        private async Task PopulateDepartmentsDropdown(ManagersDashboardViewModel viewModel, User currentUser, Employee currentEmployee)
        {
            if (currentUser.IsAdmin)
            {
                // Admins see all departments
                var allDepartments = await _context.Employees
                    .Where(e => !string.IsNullOrEmpty(e.Department))
                    .Select(e => e.Department)
                    .Distinct()
                    .OrderBy(d => d)
                    .ToListAsync();

                viewModel.AvailableDepartments = allDepartments.Select(d => new SelectListItem
                {
                    Value = d,
                    Text = d
                }).ToList();
            }

            else if (await IsTopLevelManager(currentEmployee) || await IsSecondTopLevelManager(currentEmployee)) // ADDED CHECK
            {
                // Top-level managers see only the departments they are responsible for.
                // Find all departments linked to employees where the current user is the top-level OR second top-level manager.
                var managedDepartments = await _context.Employees
                    .Where(e => (e.TopLevelManagerHrCode == currentEmployee.HrCode || e.SecondTopLevelManagerHrCode == currentEmployee.HrCode) // ADDED CHECK
                                && !string.IsNullOrEmpty(e.Department))
                    .Select(e => e.Department)
                    .Distinct()
                    .OrderBy(d => d)
                    .ToListAsync();

                viewModel.AvailableDepartments = managedDepartments.Select(d => new SelectListItem
                {
                    Value = d,
                    Text = d
                }).ToList();
            }
            else if (await IsDepartmentManager(currentEmployee))
            {
                // Department managers see only their department
                viewModel.AvailableDepartments = new List<SelectListItem>
                {
                    new SelectListItem
                    {
                        Value = currentEmployee.Department,
                        Text = currentEmployee.Department,
                        Selected = true
                    }
                };
                viewModel.ShouldDisableDepartmentDropdown = true;
            }
            // Unit and sub-unit managers don't see department dropdown - they only see their unit data
        }

        private async Task<string> DetermineSelectedDepartment(string requestedDepartment, User currentUser, Employee currentEmployee)
        {
            if (!string.IsNullOrEmpty(requestedDepartment))
                return requestedDepartment;

            if (currentUser.IsAdmin || await IsTopLevelManager(currentEmployee) || await IsSecondTopLevelManager(currentEmployee))
                return null; // Let them choose from dropdown

            if (await IsDepartmentManager(currentEmployee))
                return currentEmployee.Department;

            if (await IsUnitManager(currentEmployee) || await IsSubUnitManager(currentEmployee))
                return currentEmployee.Department;

            return null;
        }

        private async Task<string> DetermineSelectedUnit(User currentUser, Employee currentEmployee)
        {
            if (await IsUnitManager(currentEmployee))
                return currentEmployee.Unit;

            if (await IsSubUnitManager(currentEmployee))
            {
                // For sub-unit manager, get their unit from their employee record
                return currentEmployee.Unit;
            }

            return null;
        }
        // adding the new changes here 
        private async Task PopulateDashboardData(ManagersDashboardViewModel viewModel, string department, string unit, User currentUser, Employee currentEmployee)
        {
            // Query for the "Pending Appraisals" card, now including Drafts
            var pendingQuery = from eval in _context.Evaluations
                               join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                               // Updated WHERE clause to include both InProgress and Draft statuses
                               where (eval.WorkflowStatus == (int)WorkflowStatus.InProgress || eval.WorkflowStatus == (int)WorkflowStatus.Draft)
                                     && emp.Department == department
                               select new
                               {
                                   Evaluation = eval,
                                   Employee = emp
                               };

            // Apply hierarchical filters for managers
            if (!currentUser.IsAdmin)
            {
                if (await IsTopLevelManager(currentEmployee) || await IsDepartmentManager(currentEmployee) || await IsSecondTopLevelManager(currentEmployee))
                {
                    // No extra filter needed for these roles
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    pendingQuery = pendingQuery.Where(x => x.Employee.UnitManagerHrCode == currentUser.HRCode);
                }
                else if (await IsSubUnitManager(currentEmployee))
                {
                    pendingQuery = pendingQuery.Where(x => x.Employee.SubUnitManagerHrCode == currentUser.HRCode);
                }
                else
                {
                    pendingQuery = pendingQuery.Where(x => false);
                }
            }

            // Execute the query to get the final pending count
            var pendingCount = await pendingQuery
                .Select(x => x.Evaluation.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            viewModel.PendingAppraisalsCount = pendingCount;


            //var currentManagerPendingQuery = from eval in _context.Evaluations
            var currentManagerPendingQuery = from eval in _context.Evaluations
                                             join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                             where eval.WorkflowStatus == (int)WorkflowStatus.InProgress  // FIXED: Only InProgress, exclude Draft
                                                   && emp.Department == department
                                             select new
                                             {
                                                 Evaluation = eval,
                                                 Employee = emp
                                             };

            // Apply hierarchical filters based on user role
            if (!currentUser.IsAdmin)
            {
                // For non-admin users, only show evaluations where they are the current approver
                currentManagerPendingQuery = currentManagerPendingQuery.Where(x => x.Evaluation.CurrentApproverHrCode == currentUser.HRCode);

                if (await IsTopLevelManager(currentEmployee) || await IsDepartmentManager(currentEmployee) || await IsSecondTopLevelManager(currentEmployee))
                {
                    // No extra filter needed (already filtered by CurrentApproverHrCode above)
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    currentManagerPendingQuery = currentManagerPendingQuery.Where(x => x.Employee.UnitManagerHrCode == currentUser.HRCode);
                }
                else if (await IsSubUnitManager(currentEmployee))
                {
                    currentManagerPendingQuery = currentManagerPendingQuery.Where(x => x.Employee.SubUnitManagerHrCode == currentUser.HRCode);
                }
                else
                {
                    currentManagerPendingQuery = currentManagerPendingQuery.Where(x => false);
                }
            }
            // else: For admins, show ALL InProgress evaluations in the department

            var currentManagerPendingCount = await currentManagerPendingQuery
                .Select(x => x.Evaluation.SubmissionIdentifier)
                .Distinct()
                .CountAsync();

            viewModel.PendingApprovalRequestsCount = currentManagerPendingCount;



            // Get employees based on access level
            var employeesQuery = _context.Employees.Where(e => e.Department == department);

            if (await IsUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.UnitManagerHrCode == currentEmployee.HrCode);
            }
            else if (await IsSubUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.SubUnitManagerHrCode == currentEmployee.HrCode);
            }

            var departmentEmployees = await employeesQuery.ToListAsync();
            var employeeHrCodes = departmentEmployees.Select(e => e.HrCode).ToList();

            // Get all evaluations for these employees
            var allEvaluations = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            // --- Logic for Unhandled Employees Card ---
            var formHrCodes = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue && employeeHrCodes.Contains(f.EmployeeHrCode.Value))
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var kpiFormHrCodes = await _context.KpiForms
                .Where(k => k.EmployeeHrCode.HasValue && employeeHrCodes.Contains(k.EmployeeHrCode.Value))
                .Select(k => k.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var assignmentHrCodes = await _context.FormAssignments
                .Where(a => employeeHrCodes.Contains(a.EmployeeHrCode))
                .Select(a => a.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            var employeesWithAnyForm = formHrCodes.Union(kpiFormHrCodes).Union(assignmentHrCodes).ToList();

            var employeesWithAnyEvaluation = allEvaluations
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToList();

            var unhandledHrCodes = employeesWithAnyForm.Except(employeesWithAnyEvaluation).ToList();

            // --- End of Unhandled Logic ---

            // Group evaluations in memory to find the latest one for each employee
            var latestEvaluations = allEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .Where(e => e != null)
                .ToList();

            var completedHrCodes = latestEvaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed)
                .Select(e => e.EmployeeHrCode)
                .ToList();

            var confirmedHrCodes = latestEvaluations
                .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed && e.IsConfirmed == 1)
                .Select(e => e.EmployeeHrCode)
                .ToList();

            // Populate card data
            viewModel.DepartmentEmployeesCount = departmentEmployees.Count;
            viewModel.UnhandledEmployeesCount = unhandledHrCodes.Count;
            viewModel.SubmittedEmployeesCount = completedHrCodes.Count;
            viewModel.ConfirmedEmployeesCount = confirmedHrCodes.Count;
            viewModel.NotConfirmedEmployeesCount = viewModel.SubmittedEmployeesCount - viewModel.ConfirmedEmployeesCount;

            // --- START: CENTRAL SCORE CALCULATION ---
            // Get the submission IDs for the latest *completed* evaluations
            var submissionIdentifiers = await _context.Evaluations
                .Where(e => completedHrCodes.Contains(e.EmployeeHrCode) && e.WorkflowStatus == (int)WorkflowStatus.Completed)
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).Select(e => e.SubmissionIdentifier).FirstOrDefault())
                .Distinct()
                .ToListAsync();

            // Get all items associated with these submissions
            var allEvaluationItems = await _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            var employeeScores = new List<EmployeeScoreInfoManagerDashboard>(); // <-- Use original class name
            foreach (var employee in departmentEmployees.Where(e => completedHrCodes.Contains(e.HrCode)))
            {
                var empSubmissionId = submissionIdentifiers.FirstOrDefault(id =>
                    allEvaluationItems.Any(item => item.SubmissionIdentifier == id && item.EmployeeHrCode == employee.HrCode));

                if (empSubmissionId == Guid.Empty) continue;

                var employeeEvaluationItems = allEvaluationItems.Where(e => e.SubmissionIdentifier == empSubmissionId).ToList();
                if (!employeeEvaluationItems.Any()) continue;

                var latestEval = employeeEvaluationItems.First();

                var competencyScore = employeeEvaluationItems.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0);
                var kpiScore = employeeEvaluationItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0);
                var adherenceScore = employeeEvaluationItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0);

                employeeScores.Add(new EmployeeScoreInfoManagerDashboard // <-- Use original class name
                {
                    HrCode = employee.HrCode,
                    FullName = employee.FullName,
                    Unit = employee.Unit,
                    KpiScore = kpiScore,
                    CompetencyScore = competencyScore,
                    AdherenceScore = adherenceScore,
                    TotalScore = competencyScore + kpiScore + adherenceScore,
                    IsRecommendedForPromotion = latestEval?.RecommendToPromote == 1,
                    NextPromotion = GetNextPromotionLevel(employee.Level)
                });
            }
            // --- END: CENTRAL SCORE CALCULATION ---

            // Populate charts and tables data
            await PopulateChartsData(viewModel, departmentEmployees, completedHrCodes, confirmedHrCodes, employeeScores);
            await PopulateTablesData(viewModel, departmentEmployees, latestEvaluations, employeeScores);
        }

        private async Task PopulateChartsData(ManagersDashboardViewModel viewModel, List<Employee> employees,
            List<int> submittedHrCodes, List<int> confirmedHrCodes, List<EmployeeScoreInfoManagerDashboard> employeeScores) // <-- 5 ARGUMENTS
        {
            // Donut chart - Submitted vs Not Submitted
            viewModel.SubmittedDonutChart = new DonutChartViewModel
            {
                Labels = new List<string> { "Submitted", "Not Submitted" },
                Data = new List<int> { viewModel.SubmittedEmployeesCount, viewModel.DepartmentEmployeesCount - viewModel.SubmittedEmployeesCount }
            };

            // Pie chart - Confirmed vs Not Confirmed
            viewModel.ConfirmedPieChart = new PieChartViewModel
            {
                Labels = new List<string> { "Confirmed", "Not Confirmed" },
                Data = new List<int> { viewModel.ConfirmedEmployeesCount, viewModel.NotConfirmedEmployeesCount }
            };

            // Bar chart - Employees by Unit
            var unitsData = employees
                .Where(e => !string.IsNullOrEmpty(e.Unit))
                .GroupBy(e => e.Unit)
                .Select(g => new { Unit = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToList();

            viewModel.UnitBarChart = new BarChartViewModel
            {
                Labels = unitsData.Select(x => x.Unit).ToList(),
                Data = unitsData.Select(x => x.Count).ToList()
            };

            // Top 10 employees visualization - Use the pre-calculated list
            viewModel.TopEmployees = employeeScores
                .OrderByDescending(e => e.TotalScore)
                .Take(10)
                .ToList();
        }

        private async Task PopulateTablesData(ManagersDashboardViewModel viewModel, List<Employee> employees, List<Evaluation> evaluations, List<EmployeeScoreInfoManagerDashboard> employeeScores) // <-- Use original class name
        {
            // Get the HR codes from the list of employees for the selected department
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            // Populate the Units table by grouping the employees list by their unit
            // --- THIS LOGIC IS NOW FIXED TO CALCULATE AverageScore ---
            viewModel.UnitsTable = employees
                .Where(e => !string.IsNullOrEmpty(e.Unit))
                .GroupBy(e => e.Unit)
                .Select(g => {
                    var scoresForUnit = employeeScores.Where(es => es.Unit == g.Key);
                    double avgScore = scoresForUnit.Any() ? scoresForUnit.Average(es => es.TotalScore) : 0;
                    return new UnitTableInfo
                    {
                        UnitName = g.Key,
                        EmployeeCount = g.Count(),
                        AverageScore = avgScore
                    };
                })
                .OrderBy(u => u.UnitName)
                .ToList();

            // --- ADD THIS TO POPULATE THE NEW TABLE ---
            viewModel.UnitScoresTable = employeeScores
                .OrderBy(e => e.Unit)
                .ThenByDescending(e => e.TotalScore)
                .ToList();

            // Populate the Employees table directly from the employees list
            viewModel.EmployeesTable = employees
                .Select(e => new EmployeeTableInfo
                {
                    HrCode = e.HrCode,
                    FullName = e.FullName,
                    Department = e.Department,
                    Unit = e.Unit,
                    Title = e.Title,
                    Level = e.Level
                })
                .OrderBy(e => e.FullName)
                .ToList();

            // Fetch and populate the Last Year Appraisals table from the database
            var priorAppraisals = await _context.PiriorAppresials
                .Where(p => employeeHrCodes.Contains(p.HrCode))
                .ToListAsync();

            viewModel.PriorAppraisalsTable = priorAppraisals
                .Select(p => new PriorAppraisalTableInfo
                {
                    HrCode = p.HrCode,
                    FirstYear = p.FirstYear,
                    SecondYear = p.SecondYear,
                    ThirdYear = p.ThirdYear,
                    FourthYear = p.FourthYear,
                    FifthYear = p.FifthYear
                })
                .ToList();

            // Fetch and populate the Bio Data table from the database
            var bioData = await _context.BioData
                .Where(b => employeeHrCodes.Contains(b.HrCode))
                .ToListAsync();

            viewModel.BioDataTable = bioData
                .Select(b => new BioDataTableInfo
                {
                    HrCode = b.HrCode,
                    WorkingFromHome = b.WorkingFromHome,
                    WorkingFromOffice = b.WorkingFromOffice,
                    SickLeave = b.SickLeave,
                    AnnualCasualLeave = b.AnnualCasualLeave,
                    Other = b.Other
                })
                .ToList();
        }

        // Helper methods to determine manager type - FIXED: Use numeric comparisons
        private async Task<bool> IsTopLevelManager(Employee employee)
        {
            var result = await _context.Employees
                .Where(e => e.TopLevelManagerHrCode == employee.HrCode)
                .FirstOrDefaultAsync();
            return result != null;
        }

        private async Task<bool> IsDepartmentManager(Employee employee)
        {
            var result = await _context.Employees
                .Where(e => e.DepartmentManagerHrCode == employee.HrCode)
                .FirstOrDefaultAsync();
            return result != null;
        }

        private async Task<bool> IsUnitManager(Employee employee)
        {
            var result = await _context.Employees
                .Where(e => e.UnitManagerHrCode == employee.HrCode)
                .FirstOrDefaultAsync();
            return result != null;
        }

        private async Task<bool> IsSubUnitManager(Employee employee)
        {
            var result = await _context.Employees
                .Where(e => e.SubUnitManagerHrCode == employee.HrCode)
                .FirstOrDefaultAsync();
            return result != null;
        }

        private string GetNextPromotionLevel(string currentLevel)
        {
            if (string.IsNullOrWhiteSpace(currentLevel)) return "N/A";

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
                default: return "N/A";
            }
        }

        // Download methods
        public async Task<IActionResult> DownloadSubmittedEmployees(string department)
        {
            return await DownloadEmployeesByStatus(department, 1, null, "Submitted");
        }

        //public async Task<IActionResult> DownloadNotSubmittedEmployees(string department)
        //{
        //    return await DownloadEmployeesByStatus(department, 0, null, "NotSubmitted");
        //}

        public async Task<IActionResult> DownloadConfirmedEmployees(string department)
        {
            return await DownloadEmployeesByStatus(department, 1, 1, "Confirmed");
        }

        public async Task<IActionResult> DownloadNotConfirmedEmployees(string department)
        {
            return await DownloadEmployeesByStatus(department, 1, 0, "NotConfirmed");
        }

        private async Task<IActionResult> DownloadEmployeesByStatus(string department, int? isSubmitted, int? isConfirmed, string status)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();

            var employeesQuery = _context.Employees.Where(e => e.Department == department);

            if (await IsUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.UnitManagerHrCode == currentEmployee.HrCode);
            }
            else if (await IsSubUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.SubUnitManagerHrCode == currentEmployee.HrCode);
            }

            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();

            var allEvaluations = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();

            var latestEvaluations = allEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .Where(e => e != null)
                .ToList();

            IEnumerable<Employee> filteredEmployees;

            if (isSubmitted.HasValue)
            {
                if (isConfirmed.HasValue)
                {
                    if (isConfirmed.Value == 1)
                    {
                        var confirmedHrCodes = latestEvaluations
                            .Where(e => e.IsSubmitted == 1 && e.IsConfirmed == 1)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => confirmedHrCodes.Contains(e.HrCode));
                    }
                    else
                    {
                        var notConfirmedHrCodes = latestEvaluations
                            .Where(e => e.IsSubmitted == 1 && e.IsConfirmed == 0)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => notConfirmedHrCodes.Contains(e.HrCode));
                    }
                }
                else
                {
                    if (isSubmitted.Value == 1)
                    {
                        var completedHrCodes = latestEvaluations
                            .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => completedHrCodes.Contains(e.HrCode));
                    }
                    else
                    {
                        filteredEmployees = new List<Employee>();
                    }
                }
            }
            else
            {
                filteredEmployees = employees;
            }

            return CreateExcelFile($"{status}_Employees_{department}", filteredEmployees.ToList());
        }

        private FileResult CreateExcelFile(string fileName, List<Employee> employees)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Employees");

                // Add headers
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Email";
                worksheet.Cell(1, 4).Value = "Department";
                worksheet.Cell(1, 5).Value = "Unit";
                worksheet.Cell(1, 6).Value = "Title";
                worksheet.Cell(1, 7).Value = "Level";

                // Add data
                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    int row = i + 2;
                    worksheet.Cell(row, 1).Value = employee.HrCode;
                    worksheet.Cell(row, 2).Value = employee.FullName;
                    worksheet.Cell(row, 3).Value = employee.Email;
                    worksheet.Cell(row, 4).Value = employee.Department;
                    worksheet.Cell(row, 5).Value = employee.Unit;
                    worksheet.Cell(row, 6).Value = employee.Title;
                    worksheet.Cell(row, 7).Value = employee.Level;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }



        // ADD THE NEW ACTION FOR THE DOWNLOAD BUTTON
        public async Task<IActionResult> DownloadPendingAppraisals()
        {
            // 1. Get the current logged-in user
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();
            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();

            // 2. Base query to get all pending appraisals with employee and approver info
            var pendingEvaluationsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          join approver in _context.Employees on eval.CurrentApproverHrCode equals approver.HrCode
                                          // Update the WHERE clause here as well
                                          where eval.WorkflowStatus == (int)WorkflowStatus.InProgress || eval.WorkflowStatus == (int)WorkflowStatus.Draft
                                          select new
                                          {
                                              Evaluation = eval,
                                              Employee = emp,
                                              Approver = approver
                                          };
            // 3. Apply filters based on the user's role
            if (!currentUser.IsAdmin)
            {
                if (await IsTopLevelManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.TopLevelManagerHrCode == currentUserHrCode);
                }
                else if (await IsDepartmentManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.DepartmentManagerHrCode == currentUserHrCode);
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.UnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsSubUnitManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.SubUnitManagerHrCode == currentUserHrCode);
                }
                else
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => false);
                }
            }
            var results = await pendingEvaluationsQuery.ToListAsync();
            var distinctPendingList = results
                .GroupBy(r => r.Evaluation.SubmissionIdentifier)
                .Select(g => g.First())
                .Select(r => new PendingAppraisalInfo
                {
                    EmployeeHrCode = r.Employee.HrCode,
                    EmployeeFullName = r.Employee.FullName,
                    Department = r.Employee.Department,
                    EmployeeUnit = r.Employee.Unit,
                    PendingWithManagerName = r.Approver.FullName
                })
                .ToList();
            return CreatePendingAppraisalsExcelFile("Pending_Appraisals", distinctPendingList);
        }
        private FileResult CreatePendingAppraisalsExcelFile(string fileName, List<PendingAppraisalInfo> data)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Pending Appraisals");

                worksheet.Cell(1, 1).Value = "Employee HR Code";
                worksheet.Cell(1, 2).Value = "Employee Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Unit";
                worksheet.Cell(1, 5).Value = "Pending With Manager";
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;
                for (int i = 0; i < data.Count; i++)
                {
                    var item = data[i];
                    int row = i + 2;
                    worksheet.Cell(row, 1).Value = item.EmployeeHrCode;
                    worksheet.Cell(row, 2).Value = item.EmployeeFullName;
                    worksheet.Cell(row, 3).Value = item.Department;
                    worksheet.Cell(row, 4).Value = item.EmployeeUnit;
                    worksheet.Cell(row, 5).Value = item.PendingWithManagerName;
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }
        [HttpGet] // Make sure it has [HttpGet] if it doesn't already
        public async Task<IActionResult> DownloadUnhandledEmployees(string department)
        {
            // Logic copied from ViewUnhandledEmployees
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();
            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();
            var employeesQuery = _context.Employees.Where(e => e.Department == department);
            if (await IsUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.UnitManagerHrCode == currentEmployee.HrCode);
            }
            else if (await IsSubUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.SubUnitManagerHrCode == currentEmployee.HrCode);
            }
            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();
            var formHrCodes = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue && employeeHrCodes.Contains(f.EmployeeHrCode.Value))
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();
            var kpiFormHrCodes = await _context.KpiForms
                .Where(k => k.EmployeeHrCode.HasValue && employeeHrCodes.Contains(k.EmployeeHrCode.Value))
                .Select(k => k.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();
            var assignmentHrCodes = await _context.FormAssignments
                .Where(a => employeeHrCodes.Contains(a.EmployeeHrCode))
                .Select(a => a.EmployeeHrCode)
                .Distinct()
                .ToListAsync();
            var employeesWithAnyForm = formHrCodes.Union(kpiFormHrCodes).Union(assignmentHrCodes).ToList();
            var employeesWithAnyEvaluation = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode))
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToListAsync();
            var unhandledHrCodes = employeesWithAnyForm.Except(employeesWithAnyEvaluation).ToList();
            var filteredEmployees = employees.Where(e => unhandledHrCodes.Contains(e.HrCode)).ToList();

            // --- Logic to Get Manager Names ---
            var managerHrCodes = filteredEmployees
                .Select(e => e.SubUnitManagerHrCode)
                .Union(filteredEmployees.Select(e => e.UnitManagerHrCode))
                .Union(filteredEmployees.Select(e => e.DepartmentManagerHrCode))
                .Union(filteredEmployees.Select(e => e.TopLevelManagerHrCode))
                .Where(hrCode => hrCode.HasValue)
                .Select(hrCode => hrCode.Value)
                .Distinct()
                .ToList();

            var managers = await _context.Employees
                .Where(e => managerHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            var employeeTableInfoList = filteredEmployees.Select(e =>
            {
                string managerName = "N/A";
                if (e.SubUnitManagerHrCode.HasValue && managers.TryGetValue(e.SubUnitManagerHrCode.Value, out var subUnitManagerName))
                    managerName = subUnitManagerName;
                else if (e.UnitManagerHrCode.HasValue && managers.TryGetValue(e.UnitManagerHrCode.Value, out var unitManagerName))
                    managerName = unitManagerName;
                else if (e.DepartmentManagerHrCode.HasValue && managers.TryGetValue(e.DepartmentManagerHrCode.Value, out var deptManagerName))
                    managerName = deptManagerName;
                else if (e.TopLevelManagerHrCode.HasValue && managers.TryGetValue(e.TopLevelManagerHrCode.Value, out var topManagerName))
                    managerName = topManagerName;

                return new EmployeeTableInfo
                {
                    HrCode = e.HrCode,
                    FullName = e.FullName,
                    Department = e.Department,
                    Unit = e.Unit,
                    Title = e.Title,
                    Level = e.Level,
                    DirectManagerName = managerName
                };
            }).ToList();

            // --- Call the new Excel helper ---
            return CreateEmployeeStatusExcelFile($"Unhandled_Employees_{department}", employeeTableInfoList);
        }

        // Add these methods to ManagersDashboardController.cs

        // Add these methods to ManagersDashboardController.cs

        private async Task<bool> IsSecondTopLevelManager(Employee employee)
        {
            // Oracle-compatible: Check if any employee has this user as SecondTopLevelManager
            var count = await _context.Employees
                .Where(e => e.SecondTopLevelManagerHrCode == employee.HrCode)
                .CountAsync();
            return count > 0; // Returns bool from count check
        }

        [HttpGet]
        public async Task<IActionResult> ApprovalRequests()
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();

            // Check if user is Department Manager, Top-Level Manager, OR Second Top-Level Manager
            bool isDepartmentManager = await IsDepartmentManager(currentEmployee);
            bool isTopLevelManager = await IsTopLevelManager(currentEmployee);
            bool isSecondTopLevelManager = await IsSecondTopLevelManager(currentEmployee); // NEW CHECK

            if (!currentUser.IsAdmin && !isDepartmentManager && !isTopLevelManager && !isSecondTopLevelManager)
            {
                TempData["ErrorMessage"] = "You don't have permission to access approval requests.";
                return RedirectToAction("Index");
            }

            var viewModel = new ApprovalRequestsViewModel
            {
                IsUserAdmin = currentUser.IsAdmin,
                IsDepartmentManager = isDepartmentManager,
                IsTopLevelManager = isTopLevelManager
                // You can add IsSecondTopLevelManager to your ViewModel if needed
            };

            // FIXED: Build query based on user role - ORACLE COMPATIBLE
            var pendingEvaluationsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          where eval.WorkflowStatus == (int)WorkflowStatus.InProgress // Oracle: using int comparison
                                          select new { Evaluation = eval, Employee = emp };

            // Apply filters based on role
            if (!currentUser.IsAdmin)
            {
                // For non-admin users, only show evaluations where they are the current approver
                pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Evaluation.CurrentApproverHrCode == currentUserHrCode);
            }
            // else: Admins see ALL pending evaluations (no filter)

            var pendingEvaluations = await pendingEvaluationsQuery.ToListAsync();

            // Group by submission identifier to get unique evaluations
            var groupedEvaluations = pendingEvaluations
                .GroupBy(x => x.Evaluation.SubmissionIdentifier)
                .Select(g => g.First())
                .ToList();

            foreach (var item in groupedEvaluations)
            {
                var evaluationItems = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == item.Evaluation.SubmissionIdentifier)
                    .ToListAsync();

                // Calculate scores
                int competencyScore = evaluationItems.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                int kpiScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);
                int adherenceScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1).Sum(e => e.ActualScore ?? 0);

                // Get evaluator info
                var evaluator = await _context.Employees.AsNoTracking()
                    .FirstOrDefaultAsync(e => e.HrCode == item.Evaluation.EvaluatorHrCode);

                // Get current approver info
                var currentApprover = await _context.Employees.AsNoTracking()
                    .FirstOrDefaultAsync(e => e.HrCode == item.Evaluation.CurrentApproverHrCode);

                viewModel.PendingApprovals.Add(new ApprovalRequestInfo
                {
                    SubmissionIdentifier = item.Evaluation.SubmissionIdentifier,
                    EmployeeHrCode = item.Employee.HrCode,
                    EmployeeFullName = item.Employee.FullName,
                    Department = item.Employee.Department,
                    Unit = item.Employee.Unit,
                    Title = item.Employee.Title,
                    Level = item.Employee.Level,
                    CompetencyScore = competencyScore,
                    KpiScore = kpiScore,
                    AdherenceScore = adherenceScore,
                    TotalScore = competencyScore + kpiScore + adherenceScore,
                    EvaluatorName = evaluator?.FullName ?? "Unknown",
                    EvaluationDate = item.Evaluation.EvaluationDate,
                    RecommendToPromote = item.Evaluation.RecommendToPromote,
                    SalaryAdjustment = item.Evaluation.SalaryAdjustment
                });
            }

            return View(viewModel);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessApprovals(List<Guid> approvedIds, List<Guid> rollbackIds, List<Guid> cancelPromotionIds, List<Guid> cancelSalaryIds)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            // Counters for all possible actions
            int approvedCount = 0;
            int rolledBackCount = 0;
            int canceledPromotionCount = 0;
            int canceledSalaryCount = 0;

            // --- 1. PROCESS CANCELLATIONS FIRST ---
            // This ensures that if a manager checks "Approve" AND "Cancel" by mistake,
            // the cancellation happens first, and the subsequent approval logic
            // will see that the recommendation is gone.

            // Handle Promotion Cancellations
            if (cancelPromotionIds != null && cancelPromotionIds.Any())
            {
                // Find all evaluation records matching the submission IDs
                // AND ensure the current user is the approver (for security)
                var evalsToCancelPromo = await _context.Evaluations
                    .Where(e => cancelPromotionIds.Contains(e.SubmissionIdentifier)
                                && e.CurrentApproverHrCode == currentUserHrCode)
                    .ToListAsync();

                foreach (var eval in evalsToCancelPromo)
                {
                    eval.RecommendToPromote = 0; // Set to 0 (false)
                    eval.PromotionJustification = (eval.PromotionJustification ?? "") +
                        $"\n[Promotion canceled by manager ({currentUserHrCode}) on {DateTime.UtcNow:yyyy-MM-dd}]";
                }

                // We count distinct submissions that were successfully targeted
                canceledPromotionCount = evalsToCancelPromo.Select(e => e.SubmissionIdentifier).Distinct().Count();
            }

            // Handle Salary Cancellations
            if (cancelSalaryIds != null && cancelSalaryIds.Any())
            {
                var evalsToCancelSalary = await _context.Evaluations
                    .Where(e => cancelSalaryIds.Contains(e.SubmissionIdentifier)
                                && e.CurrentApproverHrCode == currentUserHrCode)
                    .ToListAsync();

                foreach (var eval in evalsToCancelSalary)
                {
                    eval.SalaryAdjustment = SalaryAdjustmentOption.Nothing; // Set to 0 (Nothing)
                    eval.PromotionJustification = (eval.PromotionJustification ?? "") +
                        $"\n[Salary adjustment canceled by manager ({currentUserHrCode}) on {DateTime.UtcNow:yyyy-MM-dd}]";
                }

                canceledSalaryCount = evalsToCancelSalary.Select(e => e.SubmissionIdentifier).Distinct().Count();
            }


            // --- 2. PROCESS APPROVALS ---
            if (approvedIds != null && approvedIds.Any())
            {
                foreach (var submissionId in approvedIds)
                {
                    var evaluations = await _context.Evaluations
                        .Where(e => e.SubmissionIdentifier == submissionId && e.CurrentApproverHrCode == currentUserHrCode)
                        .ToListAsync();

                    if (evaluations.Any())
                    {
                        var firstRecord = evaluations.First();
                        var employee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);

                        if (employee != null)
                        {
                            // Build approval chain including SecondTopLevelManager
                            var approvalChain = new List<int>();
                            if (employee.SubUnitManagerHrCode.HasValue)
                                approvalChain.Add(employee.SubUnitManagerHrCode.Value);
                            if (employee.UnitManagerHrCode.HasValue)
                                approvalChain.Add(employee.UnitManagerHrCode.Value);
                            if (employee.DepartmentManagerHrCode.HasValue)
                                approvalChain.Add(employee.DepartmentManagerHrCode.Value);
                            if (employee.TopLevelManagerHrCode.HasValue)
                                approvalChain.Add(employee.TopLevelManagerHrCode.Value);
                            if (employee.SecondTopLevelManagerHrCode.HasValue) // ADDED
                                approvalChain.Add(employee.SecondTopLevelManagerHrCode.Value);

                            // Remove duplicates while preserving order
                            approvalChain = approvalChain.Distinct().ToList();
                            int currentIndex = approvalChain.IndexOf(currentUserHrCode);

                            foreach (var evaluation in evaluations)
                            {
                                if (currentIndex != -1 && currentIndex < approvalChain.Count - 1)
                                {
                                    // Forward to next manager in chain
                                    evaluation.CurrentApproverHrCode = approvalChain[currentIndex + 1];
                                    evaluation.WorkflowStatus = (int)WorkflowStatus.InProgress;
                                }
                                else
                                {
                                    // No more managers - mark as completed
                                    evaluation.WorkflowStatus = (int)WorkflowStatus.Completed;
                                    evaluation.IsSubmitted = 1; // Oracle: 1 for true

                                    // Set promotion approver IF it's still recommended
                                    // (The cancellation logic above would have set RecommendToPromote = 0)
                                    if (evaluation.RecommendToPromote == 1)
                                    {
                                        if (employee.AdjustmentPromotionManagerHrCode.HasValue)
                                        {
                                            evaluation.PromotionApproverHrCode = employee.AdjustmentPromotionManagerHrCode.Value;
                                            if (employee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                            {
                                                evaluation.SecondPromotionApproverHrCode = employee.SecondAdjustmentPromotionManagerHrCode.Value;
                                            }
                                            evaluation.PromotionStatus = 0; // 0 for pending
                                        }
                                        else
                                        {
                                            evaluation.PromotionStatus = 1; // 1 = Auto-Approved
                                            evaluation.PromotionDecisionDate = DateTime.UtcNow;
                                            evaluation.PromotionApproverHrCode = null;
                                            evaluation.SecondPromotionApproverHrCode = null;
                                            evaluation.PromotionDecisionBy = currentUserHrCode;
                                        }
                                    }

                                    // Set salary adjustment approver IF it's still recommended
                                    if (evaluation.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                                    {
                                        if (employee.AdjustmentPromotionManagerHrCode.HasValue)
                                        {
                                            evaluation.SalaryAdjustmentApproverHrCode = employee.AdjustmentPromotionManagerHrCode.Value;
                                            if (employee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                            {
                                                evaluation.SecondSalaryAdjustmentApproverHrCode = employee.SecondAdjustmentPromotionManagerHrCode.Value;
                                            }
                                            evaluation.SalaryAdjustmentStatus = 0; // 0 for pending
                                        }
                                        else
                                        {
                                            evaluation.SalaryAdjustmentStatus = 1; // 1 = Auto-Approved
                                            evaluation.SalaryAdjustmentDecisionDate = DateTime.UtcNow;
                                            evaluation.SalaryAdjustmentApproverHrCode = null;
                                            evaluation.SecondSalaryAdjustmentApproverHrCode = null;
                                            evaluation.SalaryAdjustmentDecisionBy = currentUserHrCode;
                                        }
                                    }
                                }
                                evaluation.EvaluationDate = DateTime.UtcNow;
                            }
                            approvedCount++;
                        }
                    }
                }
            }

            // --- 3. PROCESS ROLLBACKS ---
            if (rollbackIds != null && rollbackIds.Any())
            {
                foreach (var submissionId in rollbackIds)
                {
                    var evaluations = await _context.Evaluations
                        .Where(e => e.SubmissionIdentifier == submissionId && e.CurrentApproverHrCode == currentUserHrCode)
                        .ToListAsync();

                    if (evaluations.Any())
                    {
                        var firstRecord = evaluations.First();
                        var employee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);

                        if (employee != null)
                        {
                            var approvalChain = new List<int>();
                            if (employee.SubUnitManagerHrCode.HasValue)
                                approvalChain.Add(employee.SubUnitManagerHrCode.Value);
                            if (employee.UnitManagerHrCode.HasValue)
                                approvalChain.Add(employee.UnitManagerHrCode.Value);
                            if (employee.DepartmentManagerHrCode.HasValue)
                                approvalChain.Add(employee.DepartmentManagerHrCode.Value);
                            if (employee.TopLevelManagerHrCode.HasValue)
                                approvalChain.Add(employee.TopLevelManagerHrCode.Value);
                            if (employee.SecondTopLevelManagerHrCode.HasValue)
                                approvalChain.Add(employee.SecondTopLevelManagerHrCode.Value);

                            approvalChain = approvalChain.Distinct().ToList();
                            int currentIndex = approvalChain.IndexOf(currentUserHrCode);

                            if (currentIndex > 0) // Can't rollback if you are the first approver
                            {
                                int previousApproverHrCode = approvalChain[currentIndex - 1];
                                foreach (var evaluation in evaluations)
                                {
                                    evaluation.CurrentApproverHrCode = previousApproverHrCode;
                                    evaluation.WorkflowStatus = (int)WorkflowStatus.InProgress;
                                    evaluation.IsSubmitted = 0; // Oracle: 0 for false
                                    evaluation.EvaluationDate = DateTime.UtcNow;
                                }
                                rolledBackCount++;
                            }
                        }
                    }
                }
            }

            // --- 4. SAVE AND SET FEEDBACK MESSAGE ---
            await _context.SaveChangesAsync();

            var messageParts = new List<string>();
            if (approvedCount > 0) messageParts.Add($"Successfully processed {approvedCount} approvals");
            if (rolledBackCount > 0) messageParts.Add($"processed {rolledBackCount} rollbacks");
            if (canceledPromotionCount > 0) messageParts.Add($"canceled {canceledPromotionCount} promotions");
            if (canceledSalaryCount > 0) messageParts.Add($"canceled {canceledSalaryCount} salary adjustments");

            if (messageParts.Any())
            {
                TempData["SuccessMessage"] = string.Join(", ", messageParts) + ".";
            }
            else
            {
                TempData["InfoMessage"] = "No actions were selected or processed.";
            }

            return RedirectToAction("ApprovalRequests");
        }


        [HttpGet]
        public async Task<IActionResult> DownloadEvaluationReport(Guid submissionIdentifier)
        {
            var evaluations = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();

            if (!evaluations.Any())
                return NotFound();

            var firstRecord = evaluations.First();
            var employee = await _context.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);

            if (employee == null)
                return NotFound();

            // Create PDF in memory
            using (var stream = new MemoryStream())
            {
                // Initialize PDF writer and document
                var writer = new PdfWriter(stream);
                var pdf = new PdfDocument(writer);
                var document = new Document(pdf);

                // Set up fonts
                var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
                var normalFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

                // Add Title
                var title = new Paragraph("Employee Performance Evaluation Report")
                    .SetFont(boldFont)
                    .SetFontSize(18)
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginBottom(20);
                document.Add(title);

                // Employee Information Section
                var employeeSection = new Paragraph("Employee Information")
                    .SetFont(boldFont)
                    .SetFontSize(14)
                    .SetMarginTop(10)
                    .SetMarginBottom(10);
                document.Add(employeeSection);

                // Create employee info table
                var employeeTable = new Table(2).UseAllAvailableWidth();
                employeeTable.SetMarginBottom(15);

                AddEmployeeInfoRow(employeeTable, "HR Code:", employee.HrCode.ToString(), normalFont, boldFont);
                AddEmployeeInfoRow(employeeTable, "Name:", employee.FullName, normalFont, boldFont);
                AddEmployeeInfoRow(employeeTable, "Department:", employee.Department, normalFont, boldFont);
                AddEmployeeInfoRow(employeeTable, "Unit:", employee.Unit, normalFont, boldFont);
                AddEmployeeInfoRow(employeeTable, "Title:", employee.Title, normalFont, boldFont);
                AddEmployeeInfoRow(employeeTable, "Level:", employee.Level, normalFont, boldFont);

                document.Add(employeeTable);

                // Evaluation Details Section
                var evaluationSection = new Paragraph("Evaluation Details")
                    .SetFont(boldFont)
                    .SetFontSize(14)
                    .SetMarginTop(20)
                    .SetMarginBottom(10);
                document.Add(evaluationSection);

                // Create evaluation items table
                var detailsTable = new Table(new float[] { 2, 4, 2, 4 }).UseAllAvailableWidth();
                detailsTable.SetMarginBottom(15);

                // Add table headers
                AddTableHeader(detailsTable, "Type", boldFont);
                AddTableHeader(detailsTable, "Item", boldFont);
                AddTableHeader(detailsTable, "Score/Rating", boldFont);
                AddTableHeader(detailsTable, "Comment", boldFont);

                // Add evaluation rows
                foreach (var evaluation in evaluations)
                {
                    string itemText = "N/A";
                    string scoreText = "";

                    if (evaluation.ItemType == "Competency")
                    {
                        var competency = await _context.FormAssignments
                            .Include(fa => fa.Question)
                            .FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);

                        itemText = competency?.Question?.Definition ?? "N/A";
                        scoreText = (evaluation.Rating ?? 0).ToString();
                    }
                    else if (evaluation.ItemType == "KPI")
                    {
                        // Check if this is the adherence score (OriginalRecordId = -1)
                        if (evaluation.OriginalRecordId == -1)
                        {
                            // Get adherence definition and actual score
                            var adherenceDefinition = await _context.Adherences.AsNoTracking().FirstOrDefaultAsync();
                            var adherenceScoreRecord = await _context.AdherenceScores.AsNoTracking()
                                .FirstOrDefaultAsync(s => s.EmployeeHrCode == employee.HrCode);

                            itemText = adherenceDefinition?.QuestionText ?? "Adherence Score";
                            scoreText = (adherenceScoreRecord?.Score ?? 0).ToString();
                        }
                        else
                        {
                            // Regular KPI
                            var kpi = await _context.FormAssignments
                                .Include(fa => fa.Kpi)
                                .FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);

                            itemText = kpi?.Kpi?.Kbis ?? "N/A";
                            scoreText = (evaluation.ActualScore ?? 0).ToString();
                        }
                    }

                    detailsTable.AddCell(new Cell().Add(new Paragraph(evaluation.ItemType).SetFont(normalFont).SetFontSize(10)));
                    detailsTable.AddCell(new Cell().Add(new Paragraph(itemText).SetFont(normalFont).SetFontSize(10)));
                    detailsTable.AddCell(new Cell().Add(new Paragraph(scoreText).SetFont(normalFont).SetFontSize(10)));
                    detailsTable.AddCell(new Cell().Add(new Paragraph(evaluation.Comment ?? "").SetFont(normalFont).SetFontSize(10)));
                }

                document.Add(detailsTable);

                // Summary Section
                var summarySection = new Paragraph("Summary")
                    .SetFont(boldFont)
                    .SetFontSize(14)
                    .SetMarginTop(20)
                    .SetMarginBottom(10);
                document.Add(summarySection);

                // Calculate scores
                int competencyScore = evaluations.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                int kpiScore = evaluations.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);

                // Get adherence score from AdherenceScores table
                int adherenceScore = 0;
                var adherenceRecord = await _context.AdherenceScores.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.EmployeeHrCode == employee.HrCode);
                if (adherenceRecord != null)
                {
                    adherenceScore = adherenceRecord.Score;
                }

                int totalScore = competencyScore + kpiScore + adherenceScore;

                // Create summary table
                var summaryTable = new Table(2).UseAllAvailableWidth();
                summaryTable.SetMarginBottom(15);

                AddSummaryRow(summaryTable, "Competency Score:", competencyScore.ToString(), normalFont, boldFont);
                AddSummaryRow(summaryTable, "KPI Score:", kpiScore.ToString(), normalFont, boldFont);
                AddSummaryRow(summaryTable, "Adherence Score:", adherenceScore.ToString(), normalFont, boldFont);

                // Highlighted total row
                var totalLabelCell = new Cell().Add(new Paragraph("Total Score:").SetFont(boldFont).SetFontSize(11))
                    .SetBackgroundColor(ColorConstants.LIGHT_GRAY)
                    .SetPadding(8);
                var totalValueCell = new Cell().Add(new Paragraph(totalScore.ToString()).SetFont(boldFont).SetFontSize(11))
                    .SetBackgroundColor(ColorConstants.LIGHT_GRAY)
                    .SetPadding(8);
                summaryTable.AddCell(totalLabelCell);
                summaryTable.AddCell(totalValueCell);

                document.Add(summaryTable);

                // Recommendations Section (if exists)
                if (!string.IsNullOrEmpty(firstRecord.PromotionRecommendedByName))
                {
                    var recommendationSection = new Paragraph("Recommendation")
                        .SetFont(boldFont)
                        .SetFontSize(14)
                        .SetMarginTop(20)
                        .SetMarginBottom(10);
                    document.Add(recommendationSection);

                    var recTable = new Table(2).UseAllAvailableWidth();

                    AddSummaryRow(recTable, "Recommendation:", "Promote", normalFont, boldFont);
                    AddSummaryRow(recTable, "Justification:", firstRecord.PromotionJustification ?? "", normalFont, boldFont);
                    AddSummaryRow(recTable, "Recommended By:", firstRecord.PromotionRecommendedByName, normalFont, boldFont);

                    document.Add(recTable);
                }
                else if (!string.IsNullOrEmpty(firstRecord.SalaryAdjustementRecommendByName))
                {
                    var recommendationSection = new Paragraph("Recommendation")
                        .SetFont(boldFont)
                        .SetFontSize(14)
                        .SetMarginTop(20)
                        .SetMarginBottom(10);
                    document.Add(recommendationSection);

                    var recTable = new Table(2).UseAllAvailableWidth();

                    AddSummaryRow(recTable, "Recommendation:", "Salary Adjustment", normalFont, boldFont);
                    AddSummaryRow(recTable, "Justification:", firstRecord.PromotionJustification ?? "", normalFont, boldFont);
                    AddSummaryRow(recTable, "Recommended By:", firstRecord.SalaryAdjustementRecommendByName, normalFont, boldFont);

                    document.Add(recTable);
                }

                // Additional Summary Fields
                if (!string.IsNullOrEmpty(firstRecord.PlansAchieved) ||
                    !string.IsNullOrEmpty(firstRecord.PlansImprovement) ||
                    !string.IsNullOrEmpty(firstRecord.Recommomendations))
                {
                    var additionalSection = new Paragraph("Additional Details")
                        .SetFont(boldFont)
                        .SetFontSize(14)
                        .SetMarginTop(20)
                        .SetMarginBottom(10);
                    document.Add(additionalSection);

                    var additionalTable = new Table(2).UseAllAvailableWidth();

                    if (!string.IsNullOrEmpty(firstRecord.PlansAchieved))
                        AddSummaryRow(additionalTable, "Plans Achieved:", firstRecord.PlansAchieved, normalFont, boldFont);

                    if (!string.IsNullOrEmpty(firstRecord.PlansImprovement))
                        AddSummaryRow(additionalTable, "Plans for Improvement:", firstRecord.PlansImprovement, normalFont, boldFont);

                    if (!string.IsNullOrEmpty(firstRecord.Recommomendations))
                        AddSummaryRow(additionalTable, "Recommendations/Courses:", firstRecord.Recommomendations, normalFont, boldFont);

                    document.Add(additionalTable);
                }

                // Add footer with generation date
                var footer = new Paragraph($"Report generated on: {DateTime.Now:yyyy-MM-dd HH:mm}")
                    .SetFont(normalFont)
                    .SetFontSize(9)
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginTop(30)
                    .SetFontColor(ColorConstants.GRAY);
                document.Add(footer);

                // Close document
                document.Close();

                // Return PDF file
                return File(stream.ToArray(),
                    "application/pdf",
                    $"Evaluation_{employee.FullName}_{DateTime.Now:yyyyMMdd}.pdf");
            }
        }

        // Helper methods for PDF generation
        private void AddEmployeeInfoRow(Table table, string label, string value, PdfFont normalFont, PdfFont boldFont)
        {
            table.AddCell(new Cell().Add(new Paragraph(label).SetFont(boldFont).SetFontSize(10)).SetPadding(5));
            table.AddCell(new Cell().Add(new Paragraph(value ?? "N/A").SetFont(normalFont).SetFontSize(10)).SetPadding(5));
        }

        private void AddTableHeader(Table table, string headerText, PdfFont boldFont)
        {
            var headerCell = new Cell()
                .Add(new Paragraph(headerText).SetFont(boldFont).SetFontSize(11))
                .SetBackgroundColor(ColorConstants.LIGHT_GRAY)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetPadding(8);
            table.AddHeaderCell(headerCell);
        }

        private void AddSummaryRow(Table table, string label, string value, PdfFont normalFont, PdfFont boldFont)
        {
            table.AddCell(new Cell().Add(new Paragraph(label).SetFont(boldFont).SetFontSize(10)).SetPadding(8));
            table.AddCell(new Cell().Add(new Paragraph(value ?? "N/A").SetFont(normalFont).SetFontSize(10)).SetPadding(8));
        }
        // GET: /ManagersDashboard/PromotionRequests
        // GET: /ManagersDashboard/PromotionRequests
        [HttpGet]
        public async Task<IActionResult> PromotionRequests()
        {
            var currentUserHrCode = GetCurrentManagerHrCode();
            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null) return Forbid();

            var promoManagerRecord = await _context.Employees
                .FirstOrDefaultAsync(e => e.AdjustmentPromotionManagerHrCode == currentUserHrCode
                                       || e.SecondAdjustmentPromotionManagerHrCode == currentUserHrCode);

            bool isPromotionManager = (promoManagerRecord != null);

            if (!currentUser.IsAdmin && !isPromotionManager)
            {
                TempData["ErrorMessage"] = "You don't have permission to access promotion requests.";
                return RedirectToAction("Index");
            }

            // CRITICAL FIX: Only show PENDING requests assigned to current approver
            var pendingPromotionsQuery = from eval in _context.Evaluations
                                         join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                         where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                               && eval.RecommendToPromote == 1
                                               && eval.PromotionStatus == 0 // MUST be Pending (0)
                                               && eval.PromotionApproverHrCode != null // MUST have an active approver
                                                                                       // FIXED: Only show if current user is the active approver
                                               && (eval.PromotionApproverHrCode == currentUserHrCode || currentUser.IsAdmin)
                                         select new { eval, emp };

            var pendingPromotions = await pendingPromotionsQuery
                .GroupBy(x => x.eval.SubmissionIdentifier)
                .Select(g => g.First())
                .ToListAsync();

            var viewModel = new PromotionRequestsViewModel();

            foreach (var item in pendingPromotions)
            {
                var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == item.emp.HrCode);
                var evaluator = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == item.eval.EvaluatorHrCode);
                var promotionRecommender = await _context.Employees
                .FirstOrDefaultAsync(e => e.HrCode == item.eval.PromotionRecommendedByHrCode);

                var evaluationItems = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == item.eval.SubmissionIdentifier)
                    .ToListAsync();

                var competencyScore = evaluationItems.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                var kpiScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);
                var adherenceScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1).Sum(e => e.ActualScore ?? 0);

                string firstApproverName = null;
                DateTime? firstApprovalDate = null;

                // Check if a first approval has already happened
                // This is true if DecisionBy is set, but Status is still Pending (0)
                if (item.eval.PromotionDecisionBy.HasValue && item.eval.PromotionStatus == 0)
                {
                    var firstApprover = await _context.Employees
                        .AsNoTracking()
                        .FirstOrDefaultAsync(e => e.HrCode == item.eval.PromotionDecisionBy.Value);

                    if (firstApprover != null)
                    {
                        firstApproverName = firstApprover.FullName;
                        firstApprovalDate = item.eval.PromotionDecisionDate; // Use the date set by the first approver
                    }
                }

                if (employee != null)
                {
                    viewModel.PromotionRequests.Add(new PromotionRequestInfo
                    {
                        SubmissionIdentifier = item.eval.SubmissionIdentifier,
                        EmployeeHrCode = employee.HrCode,
                        EmployeeFullName = employee.FullName,
                        Department = employee.Department,
                        Unit = employee.Unit,
                        Title = employee.Title,
                        CurrentLevel = employee.Level,
                        ProposedLevel = GetNextPromotionLevel(employee.Level),
                        PromotionJustification = item.eval.PromotionJustification ?? "No justification provided.",

                        // Promotion Recommender Information
                        PromotionRecommendedByHrCode = item.eval.PromotionRecommendedByHrCode,
                        PromotionRecommendedByName = item.eval.PromotionRecommendedByName ?? evaluator?.FullName ?? "N/A",
                        PromotionRecommendedDate = item.eval.PromotionRecommendedDate,

                        // Original Evaluator Information
                        EvaluatorName = evaluator?.FullName ?? "N/A",
                        EvaluationDate = item.eval.EvaluationDate,

                        CompetencyScore = competencyScore,
                        KpiScore = kpiScore,
                        AdherenceScore = adherenceScore,
                        TotalScore = competencyScore + kpiScore + adherenceScore,

                        // Keep the existing logic for First Approver
                        FirstApproverName = firstApproverName,
                        FirstApprovalDate = firstApprovalDate
                    });
                }
            }

            return View(viewModel);
        }



        // Helper method to get current user's HR Code
        private int GetCurrentManagerHrCode()
        {
            // Example implementation. Adjust this to your actual authentication logic.
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));
        }

        // POST: /ManagersDashboard/ProcessPromotions
        // POST: /ManagersDashboard/ProcessPromotions
        // POST: /ManagersDashboard/ProcessPromotions 3
        //phase 4
        // phase 5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessPromotions(Guid[] approvedIds, Dictionary<Guid, string> rejectionReasons)
        {
            var managerHrCode = GetCurrentManagerHrCode();
            int approvals = 0;
            int rejections = 0;

            // Process Approvals
            if (approvedIds != null)
            {
                foreach (var submissionId in approvedIds)
                {
                    var evaluationsToUpdate = await _context.Evaluations
                        .Where(e => e.SubmissionIdentifier == submissionId)
                        .ToListAsync();

                    var firstEval = evaluationsToUpdate.FirstOrDefault();
                    if (firstEval != null)
                    {
                        // --- START OF FIX ---
                        // We only check if the *evaluation record itself* still has a 
                        // second approver waiting.
                        bool isMovingToSecondApprover = firstEval.SecondPromotionApproverHrCode.HasValue;

                        int? nextApproverHrCode = null;
                        if (isMovingToSecondApprover)
                        {
                            nextApproverHrCode = firstEval.SecondPromotionApproverHrCode.Value;
                        }
                        // --- END OF FIX ---

                        foreach (var eval in evaluationsToUpdate)
                        {
                            if (isMovingToSecondApprover)
                            {
                                // This is the FIRST approver's action.
                                // Move the request to the second approver.
                                eval.PromotionApproverHrCode = nextApproverHrCode.Value;
                                eval.SecondPromotionApproverHrCode = null; // Clear to indicate we've moved to final stage
                                eval.PromotionStatus = 0; // Still pending

                                eval.PromotionDecisionBy = managerHrCode;
                                eval.PromotionDecisionDate = DateTime.Now;
                            }
                            else
                            {
                                // This is the FINAL approver's action.
                                // (Because firstEval.SecondPromotionApproverHrCode was null)
                                eval.PromotionStatus = 1; // Approved
                                eval.PromotionDecisionDate = DateTime.Now;
                                eval.PromotionDecisionBy = managerHrCode;
                                eval.PromotionRejectionReason = null;
                                eval.PromotionApproverHrCode = null; // CRITICAL: Clear since completed
                            }
                        }
                    }
                    approvals++;
                }
            }

            // Process Rejections (This logic was correct)
            if (rejectionReasons != null)
            {
                foreach (var reason in rejectionReasons)
                {
                    if (!string.IsNullOrWhiteSpace(reason.Value))
                    {
                        var submissionId = reason.Key;
                        var evaluationsToUpdate = await _context.Evaluations
                            .Where(e => e.SubmissionIdentifier == submissionId)
                            .ToListAsync();

                        foreach (var eval in evaluationsToUpdate)
                        {
                            // Clear promotion recommendation
                            eval.RecommendToPromote = 0;
                            eval.PromotionJustification = null;

                            // Set rejection details
                            eval.PromotionStatus = 2; // Rejected
                            eval.PromotionDecisionDate = DateTime.Now;
                            eval.PromotionDecisionBy = managerHrCode;
                            eval.PromotionRejectionReason = reason.Value;
                            eval.PromotionApproverHrCode = null; // Clear since completed
                            eval.SecondPromotionApproverHrCode = null; // Clear second approver
                        }
                        rejections++;
                    }
                }
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Successfully processed {approvals} approval(s) and {rejections} rejection(s).";
            return RedirectToAction(nameof(PromotionRequests));
        }



        // GET: /ManagersDashboard/SalaryAdjustmentRequests
        [HttpGet]
        public async Task<IActionResult> SalaryAdjustmentRequests()
        {
            var currentUserHrCode = GetCurrentManagerHrCode();
            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null) return Forbid();

            var adjustmentManagerRecord = await _context.Employees
                .FirstOrDefaultAsync(e => e.AdjustmentPromotionManagerHrCode == currentUserHrCode
                                       || e.SecondAdjustmentPromotionManagerHrCode == currentUserHrCode);

            bool isAdjustmentManager = (adjustmentManagerRecord != null);

            if (!currentUser.IsAdmin && !isAdjustmentManager)
            {
                TempData["ErrorMessage"] = "You don't have permission to access salary adjustment requests.";
                return RedirectToAction("Index");
            }

            // CRITICAL FIX: Only show PENDING requests assigned to current approver
            var pendingAdjustmentsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                                && eval.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                                                && eval.SalaryAdjustmentStatus == 0 // MUST be Pending (0)
                                                && eval.SalaryAdjustmentApproverHrCode != null // MUST have an active approver
                                                                                               // FIXED: Only show if current user is the active approver
                                                && (eval.SalaryAdjustmentApproverHrCode == currentUserHrCode || currentUser.IsAdmin)
                                          select new { eval, emp };

            var pendingAdjustments = await pendingAdjustmentsQuery
                .GroupBy(x => x.eval.SubmissionIdentifier)
                .Select(g => g.First())
                .ToListAsync();

            var viewModel = new SalaryAdjustmentRequestsViewModel();

            foreach (var item in pendingAdjustments)
            {
                var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == item.emp.HrCode);
                var evaluator = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == item.eval.EvaluatorHrCode);

                var evaluationItems = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == item.eval.SubmissionIdentifier)
                    .ToListAsync();

                var competencyScore = evaluationItems.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                var kpiScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);
                var adherenceScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1).Sum(e => e.ActualScore ?? 0);

                string firstApproverName = null;
                DateTime? firstApprovalDate = null;

                // Check if a first approval has already happened
                if (item.eval.SalaryAdjustmentDecisionBy.HasValue && item.eval.SalaryAdjustmentStatus == 0)
                {
                    var firstApprover = await _context.Employees
                        .AsNoTracking()
                        .FirstOrDefaultAsync(e => e.HrCode == item.eval.SalaryAdjustmentDecisionBy.Value);

                    if (firstApprover != null)
                    {
                        firstApproverName = firstApprover.FullName;
                        firstApprovalDate = item.eval.SalaryAdjustmentDecisionDate;
                    }
                }

                if (employee != null)
                {
                    viewModel.SalaryAdjustmentRequests.Add(new SalaryAdjustmentRequestInfo
                    {
                        SubmissionIdentifier = item.eval.SubmissionIdentifier,
                        EmployeeHrCode = employee.HrCode,
                        EmployeeFullName = employee.FullName,
                        Department = employee.Department,
                        Unit = employee.Unit,
                        Title = employee.Title,
                        CurrentLevel = employee.Level,
                        RequestedAdjustment = item.eval.SalaryAdjustment,
                        AdjustmentJustification = item.eval.PromotionJustification ?? "No justification provided.", // Using the justification field as per your logic

                        // --- CORRECTED RECOMMENDER INFORMATION ---
                        SalaryAdjustementRecommendByHrCode = item.eval.SalaryAdjustementRecommendByHrCode,
                        SalaryAdjustementRecommendByName = item.eval.SalaryAdjustementRecommendByName ?? evaluator?.FullName ?? "N/A", // Use the stored recommender name, fallback to evaluator
                        SalaryAdjustementRecommendedDate = item.eval.SalaryAdjustementRecommendedDate,

                        // --- ORIGINAL EVALUATOR INFORMATION ---
                        EvaluatorName = evaluator?.FullName ?? "N/A",
                        EvaluationDate = item.eval.EvaluationDate,

                        // --- EXISTING SCORE & APPROVER INFO ---
                        CompetencyScore = competencyScore,
                        KpiScore = kpiScore,
                        AdherenceScore = adherenceScore,
                        TotalScore = competencyScore + kpiScore + adherenceScore,
                        FirstApproverName = firstApproverName,
                        FirstApprovalDate = firstApprovalDate
                    });
                }
            }

            return View(viewModel);
        }



        // POST: /ManagersDashboard/ProcessSalaryAdjustments
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessSalaryAdjustments(Guid[] approvedIds, Dictionary<Guid, string> rejectionReasons)
        {
            var managerHrCode = GetCurrentManagerHrCode();
            int approvals = 0;
            int rejections = 0;

            // Process Approvals
            if (approvedIds != null)
            {
                foreach (var submissionId in approvedIds)
                {
                    var evaluationsToUpdate = await _context.Evaluations
                        .Where(e => e.SubmissionIdentifier == submissionId)
                        .ToListAsync();

                    var firstEval = evaluationsToUpdate.FirstOrDefault();
                    if (firstEval != null)
                    {
                        // --- START OF FIX ---
                        // We only check if the *evaluation record itself* still has a 
                        // second approver waiting.
                        bool isMovingToSecondApprover = firstEval.SecondSalaryAdjustmentApproverHrCode.HasValue;


                        int? nextApproverHrCode = null;
                        if (isMovingToSecondApprover)
                        {
                            nextApproverHrCode = firstEval.SecondSalaryAdjustmentApproverHrCode.Value;
                        }
                        // --- END OF FIX ---

                        foreach (var eval in evaluationsToUpdate)
                        {
                            if (isMovingToSecondApprover)
                            {
                                // This is the FIRST approver's action.
                                // Move the request to the second approver.
                                eval.SalaryAdjustmentApproverHrCode = nextApproverHrCode.Value;
                                eval.SecondSalaryAdjustmentApproverHrCode = null;
                                eval.SalaryAdjustmentStatus = 0; // Still pending

                                eval.SalaryAdjustmentDecisionBy = managerHrCode;
                                eval.SalaryAdjustmentDecisionDate = DateTime.Now; 
                            }
                            else
                            {
                                // This is the FINAL approver's action.
                                // (Because firstEval.SecondSalaryAdjustmentApproverHrCode was null)
                                eval.SalaryAdjustmentStatus = 1; // Approved
                                eval.SalaryAdjustmentDecisionDate = DateTime.Now;
                                eval.SalaryAdjustmentDecisionBy = managerHrCode;
                                eval.SalaryAdjustmentRejectionReason = null;
                                eval.SalaryAdjustmentApproverHrCode = null; // CRITICAL: Clear since completed
                            }
                        }
                    }
                    approvals++;
                }
            }

            // Process Rejections (This logic was correct)
            if (rejectionReasons != null)
            {
                foreach (var reason in rejectionReasons)
                {
                    if (!string.IsNullOrWhiteSpace(reason.Value))
                    {
                        var submissionId = reason.Key;
                        var evaluationsToUpdate = await _context.Evaluations
                            .Where(e => e.SubmissionIdentifier == submissionId)
                            .ToListAsync();

                        foreach (var eval in evaluationsToUpdate)
                        {
                            eval.SalaryAdjustment = SalaryAdjustmentOption.Nothing;
                            eval.SalaryAdjustmentStatus = 2; // Rejected
                            eval.SalaryAdjustmentDecisionDate = DateTime.Now;
                            eval.SalaryAdjustmentDecisionBy = managerHrCode;
                            eval.SalaryAdjustmentRejectionReason = reason.Value;
                            eval.SalaryAdjustmentApproverHrCode = null;
                            eval.SecondSalaryAdjustmentApproverHrCode = null;
                        }
                        rejections++;
                    }
                }
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Successfully processed {approvals} approval(s) and {rejections} rejection(s).";
            return RedirectToAction(nameof(SalaryAdjustmentRequests));
        }



        [HttpGet]
        public async Task<IActionResult> RejectedPromotions()
        {
            // 2 = PromotionStatus.Rejected
            return await GetRejectedRequestsView(2, null);
        }

        [HttpGet]
        public async Task<IActionResult> RejectedSalaryAdjustments()
        {
            // 2 = SalaryAdjustmentStatus.Rejected
            return await GetRejectedRequestsView(null, 2);
        }

        // In ManagersDashboardController.cs

        private async Task<IActionResult> GetRejectedRequestsView(int? promotionStatus, int? salaryStatus)
        {
            var results = await GetRejectedRequestsAsync(promotionStatus, salaryStatus);

            var viewModel = new RejectedRequestsViewModel
            {
                PageTitle = promotionStatus.HasValue ? "Rejected Promotion Requests" : "Rejected Salary Adjustment Requests",
                RejectedRequests = results
            };

            return View("RejectedRequests", viewModel);
        }



        // ADD THESE 5 NEW METHODS TO ManagersDashboardController.cs

        [HttpGet]
        public async Task<IActionResult> ViewUnhandledEmployees(string department)
        {
            // Logic copied from DownloadUnhandledEmployees
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();
            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();
            var employeesQuery = _context.Employees.Where(e => e.Department == department);
            if (await IsUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.UnitManagerHrCode == currentEmployee.HrCode);
            }
            else if (await IsSubUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.SubUnitManagerHrCode == currentEmployee.HrCode);
            }
            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();
            var formHrCodes = await _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue && employeeHrCodes.Contains(f.EmployeeHrCode.Value))
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();
            var kpiFormHrCodes = await _context.KpiForms
                .Where(k => k.EmployeeHrCode.HasValue && employeeHrCodes.Contains(k.EmployeeHrCode.Value))
                .Select(k => k.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();
            var assignmentHrCodes = await _context.FormAssignments
                .Where(a => employeeHrCodes.Contains(a.EmployeeHrCode))
                .Select(a => a.EmployeeHrCode)
                .Distinct()
                .ToListAsync();
            var employeesWithAnyForm = formHrCodes.Union(kpiFormHrCodes).Union(assignmentHrCodes).ToList();
            var employeesWithAnyEvaluation = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode))
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToListAsync();
            var unhandledHrCodes = employeesWithAnyForm.Except(employeesWithAnyEvaluation).ToList();
            var filteredEmployees = employees.Where(e => unhandledHrCodes.Contains(e.HrCode)).ToList();

            // --- START: NEW LOGIC TO GET MANAGER NAMES ---

            // 1. Get all unique manager HR codes from the filtered employee list
            var managerHrCodes = filteredEmployees
                .Select(e => e.SubUnitManagerHrCode)
                .Union(filteredEmployees.Select(e => e.UnitManagerHrCode))
                .Union(filteredEmployees.Select(e => e.DepartmentManagerHrCode))
                .Union(filteredEmployees.Select(e => e.TopLevelManagerHrCode))
                .Where(hrCode => hrCode.HasValue)
                .Select(hrCode => hrCode.Value)
                .Distinct()
                .ToList();

            // 2. Fetch all managers in a single database query
            var managers = await _context.Employees
                .Where(e => managerHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            // 3. Map to ViewModel and find the manager name
            var employeeTableInfoList = filteredEmployees.Select(e =>
            {
                string managerName = "N/A"; // Default

                // Find the first manager in the chain
                if (e.SubUnitManagerHrCode.HasValue && managers.TryGetValue(e.SubUnitManagerHrCode.Value, out var subUnitManagerName))
                {
                    managerName = subUnitManagerName;
                }
                else if (e.UnitManagerHrCode.HasValue && managers.TryGetValue(e.UnitManagerHrCode.Value, out var unitManagerName))
                {
                    managerName = unitManagerName;
                }
                else if (e.DepartmentManagerHrCode.HasValue && managers.TryGetValue(e.DepartmentManagerHrCode.Value, out var deptManagerName))
                {
                    managerName = deptManagerName;
                }
                else if (e.TopLevelManagerHrCode.HasValue && managers.TryGetValue(e.TopLevelManagerHrCode.Value, out var topManagerName))
                {
                    managerName = topManagerName;
                }

                return new EmployeeTableInfo
                {
                    HrCode = e.HrCode,
                    FullName = e.FullName,
                    Department = e.Department,
                    Unit = e.Unit,
                    Title = e.Title,
                    Level = e.Level,
                    DirectManagerName = managerName // Assign the found manager name
                };
            }).ToList();

            // --- END: NEW LOGIC ---

            // Map to ViewModel
            var viewModel = new EmployeeStatusViewModel
            {
                PageTitle = "Unhandled Employees",
                Employees = employeeTableInfoList // Use the new list
            };
            return View("EmployeeStatusList", viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ViewPendingAppraisals()
        {
            // Logic copied from DownloadPendingAppraisals
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();
            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();
            var pendingEvaluationsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          join approver in _context.Employees on eval.CurrentApproverHrCode equals approver.HrCode
                                          where eval.WorkflowStatus == (int)WorkflowStatus.InProgress || eval.WorkflowStatus == (int)WorkflowStatus.Draft
                                          select new
                                          {
                                              Evaluation = eval,
                                              Employee = emp,
                                              Approver = approver
                                          };
            if (!currentUser.IsAdmin)
            {
                if (await IsTopLevelManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.TopLevelManagerHrCode == currentUserHrCode);
                }
                else if (await IsDepartmentManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.DepartmentManagerHrCode == currentUserHrCode);
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.UnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsSubUnitManager(currentEmployee))
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => x.Employee.SubUnitManagerHrCode == currentUserHrCode);
                }
                else
                {
                    pendingEvaluationsQuery = pendingEvaluationsQuery.Where(x => false);
                }
            }
            var results = await pendingEvaluationsQuery.ToListAsync();
            var distinctPendingList = results
                .GroupBy(r => r.Evaluation.SubmissionIdentifier)
                .Select(g => g.First())
                .Select(r => new PendingAppraisalInfo
                {
                    EmployeeHrCode = r.Employee.HrCode,
                    EmployeeFullName = r.Employee.FullName,
                    Department = r.Employee.Department,
                    EmployeeUnit = r.Employee.Unit,
                    PendingWithManagerName = r.Approver.FullName
                })
                .ToList();

            // Create ViewModel
            var viewModel = new PendingAppraisalsViewModel
            {
                PendingAppraisals = distinctPendingList
            };
            return View("PendingAppraisalsList", viewModel);
        }

        // This is a new helper method to get employee lists
        // Logic is copied from your existing DownloadEmployeesByStatus method
        private async Task<List<Employee>> GetEmployeesByStatus(string department, int? isSubmitted, int? isConfirmed)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return new List<Employee>();
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return new List<Employee>();
            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return new List<Employee>();
            var employeesQuery = _context.Employees.Where(e => e.Department == department);
            if (await IsUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.UnitManagerHrCode == currentEmployee.HrCode);
            }
            else if (await IsSubUnitManager(currentEmployee))
            {
                employeesQuery = employeesQuery.Where(e => e.SubUnitManagerHrCode == currentEmployee.HrCode);
            }
            var employees = await employeesQuery.ToListAsync();
            var employeeHrCodes = employees.Select(e => e.HrCode).ToList();
            var allEvaluations = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode))
                .ToListAsync();
            var latestEvaluations = allEvaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .Where(e => e != null)
                .ToList();
            IEnumerable<Employee> filteredEmployees;
            if (isSubmitted.HasValue)
            {
                if (isConfirmed.HasValue)
                {
                    if (isConfirmed.Value == 1)
                    {
                        var confirmedHrCodes = latestEvaluations
                            .Where(e => e.IsSubmitted == 1 && e.IsConfirmed == 1)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => confirmedHrCodes.Contains(e.HrCode));
                    }
                    else
                    {
                        var notConfirmedHrCodes = latestEvaluations
                            .Where(e => e.IsSubmitted == 1 && e.IsConfirmed == 0)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => notConfirmedHrCodes.Contains(e.HrCode));
                    }
                }
                else
                {
                    if (isSubmitted.Value == 1)
                    {
                        var completedHrCodes = latestEvaluations
                            .Where(e => e.WorkflowStatus == (int)WorkflowStatus.Completed)
                            .Select(e => e.EmployeeHrCode)
                            .ToList();
                        filteredEmployees = employees.Where(e => completedHrCodes.Contains(e.HrCode));
                    }
                    else
                    {
                        filteredEmployees = new List<Employee>();
                    }
                }
            }
            else
            {
                filteredEmployees = employees;
            }
            return filteredEmployees.ToList();
        }


        [HttpGet]
        public async Task<IActionResult> ViewSubmittedEmployees(string department)
        {
            // 1. Get the list of employees matching the status
            var filteredEmployees = await GetEmployeesByStatus(department, 1, null);
            var employeeHrCodes = filteredEmployees.Select(e => e.HrCode).ToList();

            // 2. Get the latest completed evaluation submission IDs for these employees
            var latestEvalSubmissionIds = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode) && e.WorkflowStatus == (int)WorkflowStatus.Completed)
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).Select(e => e.SubmissionIdentifier).FirstOrDefault())
                .ToListAsync();

            // 3. Get all evaluation items for these submissions
            var allEvaluationItems = await _context.Evaluations
                .Where(e => latestEvalSubmissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 4. Group items by HrCode for easy score lookup
            var scoresByHrCode = allEvaluationItems
                .GroupBy(e => e.EmployeeHrCode)
                .ToDictionary(
                    g => g.Key, // EmployeeHrCode
                    g => new // Anonymous object to hold scores
                    {
                        CompetencyScore = g.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0),
                        KpiScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0),
                        AdherenceScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0)
                    }
                );

            // 5. Map to ViewModel
            var viewModel = new EmployeeStatusViewModel
            {
                PageTitle = "Submitted Employees",
                Employees = filteredEmployees.Select(e =>
                {
                    int competency = 0;
                    int kpi = 0;
                    int adherence = 0;

                    if (scoresByHrCode.TryGetValue(e.HrCode, out var scores))
                    {
                        competency = scores.CompetencyScore;
                        kpi = scores.KpiScore;
                        adherence = scores.AdherenceScore;
                    }

                    return new EmployeeTableInfo
                    {
                        HrCode = e.HrCode,
                        FullName = e.FullName,
                        Department = e.Department,
                        Unit = e.Unit,
                        Title = e.Title,
                        Level = e.Level,
                        CompetencyScore = competency,
                        KpiScore = kpi,
                        AdherenceScore = adherence,
                        TotalScore = competency + kpi + adherence
                    };
                }).ToList()
            };

            return View("EmployeeStatusList", viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ViewConfirmedEmployees(string department)
        {
            // 1. Get the list of employees matching the status
            var filteredEmployees = await GetEmployeesByStatus(department, 1, 1);
            var employeeHrCodes = filteredEmployees.Select(e => e.HrCode).ToList();

            // 2. Get the latest completed evaluation submission IDs for these employees
            var latestEvalSubmissionIds = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode) && e.WorkflowStatus == (int)WorkflowStatus.Completed)
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).Select(e => e.SubmissionIdentifier).FirstOrDefault())
                .ToListAsync();

            // 3. Get all evaluation items for these submissions
            var allEvaluationItems = await _context.Evaluations
                .Where(e => latestEvalSubmissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 4. Group items by HrCode for easy score lookup
            var scoresByHrCode = allEvaluationItems
                .GroupBy(e => e.EmployeeHrCode)
                .ToDictionary(
                    g => g.Key, // EmployeeHrCode
                    g => new // Anonymous object to hold scores
                    {
                        CompetencyScore = g.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0),
                        KpiScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0),
                        AdherenceScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0)
                    }
                );

            // 5. Map to ViewModel
            var viewModel = new EmployeeStatusViewModel
            {
                PageTitle = "Confirmed Employees",
                Employees = filteredEmployees.Select(e =>
                {
                    int competency = 0;
                    int kpi = 0;
                    int adherence = 0;

                    if (scoresByHrCode.TryGetValue(e.HrCode, out var scores))
                    {
                        competency = scores.CompetencyScore;
                        kpi = scores.KpiScore;
                        adherence = scores.AdherenceScore;
                    }

                    return new EmployeeTableInfo
                    {
                        HrCode = e.HrCode,
                        FullName = e.FullName,
                        Department = e.Department,
                        Unit = e.Unit,
                        Title = e.Title,
                        Level = e.Level,
                        CompetencyScore = competency,
                        KpiScore = kpi,
                        AdherenceScore = adherence,
                        TotalScore = competency + kpi + adherence
                    };
                }).ToList()
            };

            return View("EmployeeStatusList", viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ViewNotConfirmedEmployees(string department)
        {
            // 1. Get the list of employees matching the status
            var filteredEmployees = await GetEmployeesByStatus(department, 1, 0);
            var employeeHrCodes = filteredEmployees.Select(e => e.HrCode).ToList();

            // 2. Get the latest completed evaluation submission IDs for these employees
            var latestEvalSubmissionIds = await _context.Evaluations
                .Where(e => employeeHrCodes.Contains(e.EmployeeHrCode) && e.WorkflowStatus == (int)WorkflowStatus.Completed)
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).Select(e => e.SubmissionIdentifier).FirstOrDefault())
                .ToListAsync();

            // 3. Get all evaluation items for these submissions
            var allEvaluationItems = await _context.Evaluations
                .Where(e => latestEvalSubmissionIds.Contains(e.SubmissionIdentifier))
                .ToListAsync();

            // 4. Group items by HrCode for easy score lookup
            var scoresByHrCode = allEvaluationItems
                .GroupBy(e => e.EmployeeHrCode)
                .ToDictionary(
                    g => g.Key, // EmployeeHrCode
                    g => new // Anonymous object to hold scores
                    {
                        CompetencyScore = g.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0),
                        KpiScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0),
                        AdherenceScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0)
                    }
                );

            // 5. Map to ViewModel
            var viewModel = new EmployeeStatusViewModel
            {
                PageTitle = "Not Confirmed Employees",
                Employees = filteredEmployees.Select(e =>
                {
                    int competency = 0;
                    int kpi = 0;
                    int adherence = 0;

                    if (scoresByHrCode.TryGetValue(e.HrCode, out var scores))
                    {
                        competency = scores.CompetencyScore;
                        kpi = scores.KpiScore;
                        adherence = scores.AdherenceScore;
                    }

                    return new EmployeeTableInfo
                    {
                        HrCode = e.HrCode,
                        FullName = e.FullName,
                        Department = e.Department,
                        Unit = e.Unit,
                        Title = e.Title,
                        Level = e.Level,
                        CompetencyScore = competency,
                        KpiScore = kpi,
                        AdherenceScore = adherence,
                        TotalScore = competency + kpi + adherence
                    };
                }).ToList()
            };
            
            return View("EmployeeStatusList", viewModel);
        }


        private FileResult CreateEmployeeStatusExcelFile(string fileName, List<EmployeeTableInfo> employees)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Employees");

                // Add headers to match the view
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "HR Code";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Unit";
                worksheet.Cell(1, 5).Value = "Title";
                worksheet.Cell(1, 6).Value = "Level";
                worksheet.Cell(1, 7).Value = "Direct Manager";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

                // Add data
                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    int row = i + 2;
                    worksheet.Cell(row, 1).Value = employee.FullName;
                    worksheet.Cell(row, 2).Value = employee.HrCode;
                    worksheet.Cell(row, 3).Value = employee.Department;
                    worksheet.Cell(row, 4).Value = employee.Unit;
                    worksheet.Cell(row, 5).Value = employee.Title;
                    worksheet.Cell(row, 6).Value = employee.Level;
                    worksheet.Cell(row, 7).Value = employee.DirectManagerName;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }


        private FileResult CreateRejectedRequestsExcelFile(string fileName, List<RejectedRequestInfo> data)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Rejected Requests");

                // Add headers
                worksheet.Cell(1, 1).Value = "Employee Name";
                worksheet.Cell(1, 2).Value = "HR Code";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Unit";
                worksheet.Cell(1, 5).Value = "Title";
                worksheet.Cell(1, 6).Value = "Rejected By";
                worksheet.Cell(1, 7).Value = "Rejection Date";
                worksheet.Cell(1, 8).Value = "Rejection Reason";

                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

                // Add data
                for (int i = 0; i < data.Count; i++)
                {
                    var item = data[i];
                    int row = i + 2;
                    worksheet.Cell(row, 1).Value = item.EmployeeFullName;
                    worksheet.Cell(row, 2).Value = item.EmployeeHrCode;
                    worksheet.Cell(row, 3).Value = item.Department;
                    worksheet.Cell(row, 4).Value = item.Unit;
                    worksheet.Cell(row, 5).Value = item.Title;
                    worksheet.Cell(row, 6).Value = item.RejectedByManagerName;
                    worksheet.Cell(row, 7).Value = item.RejectionDate;
                    worksheet.Cell(row, 8).Value = item.RejectionReason;

                    // Format date cell
                    worksheet.Cell(row, 7).Style.DateFormat.Format = "yyyy-MM-dd";
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        private async Task<List<RejectedRequestInfo>> GetRejectedRequestsAsync(int? promotionStatus, int? salaryStatus)
        {
            var currentUserHrCode = GetCurrentManagerHrCode();
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return new List<RejectedRequestInfo>();

            var query = from eval in _context.Evaluations
                        join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                        select new { eval, emp };

            if (promotionStatus.HasValue)
            {
                query = query.Where(x => x.eval.PromotionStatus == promotionStatus.Value);
                if (!currentUser.IsAdmin)
                {
                    query = query.Where(x =>
                        x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                        x.emp.UnitManagerHrCode == currentUserHrCode ||
                        x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                        x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                        x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                }
            }
            else if (salaryStatus.HasValue)
            {
                query = query.Where(x => x.eval.SalaryAdjustmentStatus == salaryStatus.Value);
                if (!currentUser.IsAdmin)
                {
                    query = query.Where(x =>
                        x.emp.SubUnitManagerHrCode == currentUserHrCode ||
                        x.emp.UnitManagerHrCode == currentUserHrCode ||
                        x.emp.DepartmentManagerHrCode == currentUserHrCode ||
                        x.emp.TopLevelManagerHrCode == currentUserHrCode ||
                        x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                }
            }
            else
            {
                return new List<RejectedRequestInfo>();
            }

            var rejectedEvals = await query
                .GroupBy(x => x.eval.SubmissionIdentifier)
                .Select(g => g.First())
                .ToListAsync();

            var results = new List<RejectedRequestInfo>();

            foreach (var item in rejectedEvals)
            {
                var employee = item.emp;
                var managerHrCode = promotionStatus.HasValue ? item.eval.PromotionDecisionBy : item.eval.SalaryAdjustmentDecisionBy;
                var manager = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == managerHrCode);

                results.Add(new RejectedRequestInfo
                {
                    SubmissionIdentifier = item.eval.SubmissionIdentifier,
                    EmployeeHrCode = employee?.HrCode ?? 0,
                    EmployeeFullName = employee?.FullName ?? "Unknown",
                    Department = employee?.Department ?? "N/A",
                    Unit = employee?.Unit ?? "N/A",
                    Title = employee?.Title ?? "N/A",
                    RejectedByManagerName = manager?.FullName ?? "Unknown",
                    RejectionDate = promotionStatus.HasValue ? item.eval.PromotionDecisionDate : item.eval.SalaryAdjustmentDecisionDate,
                    RejectionReason = promotionStatus.HasValue ? item.eval.PromotionRejectionReason : item.eval.SalaryAdjustmentRejectionReason,
                    RequestType = promotionStatus.HasValue ? "Promotion" : "Salary"
                });
            }

            return results;
        }


        [HttpGet]
        public async Task<IActionResult> DownloadRejectedPromotions()
        {
            var data = await GetRejectedRequestsAsync(2, null);
            return CreateRejectedRequestsExcelFile("Rejected_Promotions", data);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadRejectedSalaryAdjustments()
        {
            var data = await GetRejectedRequestsAsync(null, 2);
            return CreateRejectedRequestsExcelFile("Rejected_Salary_Adjustments", data);
        }



        private async Task<(int count, List<PendingPromotionDetail> items)> GetPendingPromotionsData(Employee currentEmployee, string department)
        {
            var pendingPromotions = new List<PendingPromotionDetail>();

            // Base query for promotions in progress
            var promotionQuery = from eval in _context.Evaluations
                                 join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                 where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                       && eval.RecommendToPromote == 1
                                       && eval.PromotionStatus == 0 // Pending
                                       && emp.Department == department
                                 select new { eval, emp };

            // Apply hierarchical filters based on user role
            var currentUserHrCode = currentEmployee.HrCode;
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null || !currentUser.IsAdmin)
            {
                if (await IsSubUnitManager(currentEmployee))
                {
                    promotionQuery = promotionQuery.Where(x => x.emp.SubUnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    promotionQuery = promotionQuery.Where(x => x.emp.UnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsDepartmentManager(currentEmployee))
                {
                    promotionQuery = promotionQuery.Where(x => x.emp.DepartmentManagerHrCode == currentUserHrCode);
                }
                else if (await IsTopLevelManager(currentEmployee))
                {
                    promotionQuery = promotionQuery.Where(x => x.emp.TopLevelManagerHrCode == currentUserHrCode);
                }
                else if (await IsSecondTopLevelManager(currentEmployee))
                {
                    promotionQuery = promotionQuery.Where(x => x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                }
                else
                {
                    // If not any type of manager, return empty
                    return (0, pendingPromotions);
                }
            }

            var promotionResults = await promotionQuery
                .GroupBy(x => x.eval.SubmissionIdentifier)
                .Select(g => g.First())
                .ToListAsync();

            // Get approver names
            var approverHrCodes = promotionResults
                .Where(x => x.eval.PromotionApproverHrCode.HasValue)
                .Select(x => x.eval.PromotionApproverHrCode.Value)
                .Distinct()
                .ToList();

            var approvers = await _context.Employees
                .Where(e => approverHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            foreach (var item in promotionResults)
            {
                // Get all evaluation items for this submission to calculate scores
                var evaluationItems = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == item.eval.SubmissionIdentifier)
                    .ToListAsync();

                // Calculate scores
                var competencyScore = evaluationItems.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                var kpiScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);
                var adherenceScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1).Sum(e => e.ActualScore ?? 0);
                var totalScore = competencyScore + kpiScore + adherenceScore;

                string approverName = "Pending Assignment";
                if (item.eval.PromotionApproverHrCode.HasValue &&
                    approvers.TryGetValue(item.eval.PromotionApproverHrCode.Value, out var name))
                {
                    approverName = name;
                }

                // Get recommender name
                string recommenderName = item.eval.PromotionRecommendedByName ?? "N/A";
                if (item.eval.PromotionRecommendedByHrCode.HasValue)
                {
                    var recommender = await _context.Employees
                        .FirstOrDefaultAsync(e => e.HrCode == item.eval.PromotionRecommendedByHrCode.Value);
                    if (recommender != null)
                    {
                        recommenderName = recommender.FullName;
                    }
                }

                pendingPromotions.Add(new PendingPromotionDetail
                {
                    SubmissionIdentifier = item.eval.SubmissionIdentifier,
                    EmployeeHrCode = item.emp.HrCode,
                    EmployeeFullName = item.emp.FullName,
                    CurrentLevel = item.emp.Level,
                    NextLevel = GetNextPromotionLevel(item.emp.Level),
                    CurrentApprover = approverName,
                    Department = item.emp.Department,
                    Unit = item.emp.Unit,
                    CompetencyScore = competencyScore,
                    KpiScore = kpiScore,
                    AdherenceScore = adherenceScore,
                    TotalScore = totalScore,
                    PromotionJustification = item.eval.PromotionJustification ?? "No justification provided",
                    RecommendationDate = item.eval.PromotionRecommendedDate,
                    RecommendedBy = recommenderName
                });
            }

            return (pendingPromotions.Count, pendingPromotions);
        }

        private async Task<(int count, List<PendingSalaryAdjustmentDetail> items)> GetPendingSalaryAdjustmentsData(Employee currentEmployee, string department)
        {
            var pendingAdjustments = new List<PendingSalaryAdjustmentDetail>();

            // Base query for salary adjustments in progress
            var adjustmentQuery = from eval in _context.Evaluations
                                  join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                  where eval.WorkflowStatus == (int)WorkflowStatus.Completed
                                        && eval.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                                        && eval.SalaryAdjustmentStatus == 0 // Pending
                                        && emp.Department == department
                                  select new { eval, emp };

            // Apply hierarchical filters based on user role
            var currentUserHrCode = currentEmployee.HrCode;
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null || !currentUser.IsAdmin)
            {
                if (await IsSubUnitManager(currentEmployee))
                {
                    adjustmentQuery = adjustmentQuery.Where(x => x.emp.SubUnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsUnitManager(currentEmployee))
                {
                    adjustmentQuery = adjustmentQuery.Where(x => x.emp.UnitManagerHrCode == currentUserHrCode);
                }
                else if (await IsDepartmentManager(currentEmployee))
                {
                    adjustmentQuery = adjustmentQuery.Where(x => x.emp.DepartmentManagerHrCode == currentUserHrCode);
                }
                else if (await IsTopLevelManager(currentEmployee))
                {
                    adjustmentQuery = adjustmentQuery.Where(x => x.emp.TopLevelManagerHrCode == currentUserHrCode);
                }
                else if (await IsSecondTopLevelManager(currentEmployee))
                {
                    adjustmentQuery = adjustmentQuery.Where(x => x.emp.SecondTopLevelManagerHrCode == currentUserHrCode);
                }
                else
                {
                    // If not any type of manager, return empty
                    return (0, pendingAdjustments);
                }
            }

            var adjustmentResults = await adjustmentQuery
                .GroupBy(x => x.eval.SubmissionIdentifier)
                .Select(g => g.First())
                .ToListAsync();

            // Get approver names
            var approverHrCodes = adjustmentResults
                .Where(x => x.eval.SalaryAdjustmentApproverHrCode.HasValue)
                .Select(x => x.eval.SalaryAdjustmentApproverHrCode.Value)
                .Distinct()
                .ToList();

            var approvers = await _context.Employees
                .Where(e => approverHrCodes.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            foreach (var item in adjustmentResults)
            {
                // Get all evaluation items for this submission to calculate scores
                var evaluationItems = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == item.eval.SubmissionIdentifier)
                    .ToListAsync();

                // Calculate scores
                var competencyScore = evaluationItems.Where(e => e.ItemType == "Competency").Sum(e => e.Rating ?? 0);
                var kpiScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId != -1).Sum(e => e.ActualScore ?? 0);
                var adherenceScore = evaluationItems.Where(e => e.ItemType == "KPI" && e.OriginalRecordId == -1).Sum(e => e.ActualScore ?? 0);
                var totalScore = competencyScore + kpiScore + adherenceScore;

                string approverName = "Pending Assignment";
                if (item.eval.SalaryAdjustmentApproverHrCode.HasValue &&
                    approvers.TryGetValue(item.eval.SalaryAdjustmentApproverHrCode.Value, out var name))
                {
                    approverName = name;
                }

                // Get recommender name
                string recommenderName = item.eval.SalaryAdjustementRecommendByName ?? "N/A";
                if (item.eval.SalaryAdjustementRecommendByHrCode.HasValue)
                {
                    var recommender = await _context.Employees
                        .FirstOrDefaultAsync(e => e.HrCode == item.eval.SalaryAdjustementRecommendByHrCode.Value);
                    if (recommender != null)
                    {
                        recommenderName = recommender.FullName;
                    }
                }

                pendingAdjustments.Add(new PendingSalaryAdjustmentDetail
                {
                    SubmissionIdentifier = item.eval.SubmissionIdentifier,
                    EmployeeHrCode = item.emp.HrCode,
                    EmployeeFullName = item.emp.FullName,
                    CurrentLevel = item.emp.Level,
                    RequestedAdjustment = item.eval.SalaryAdjustment,
                    CurrentApprover = approverName,
                    Department = item.emp.Department,
                    Unit = item.emp.Unit,
                    CompetencyScore = competencyScore,
                    KpiScore = kpiScore,
                    AdherenceScore = adherenceScore,
                    TotalScore = totalScore,
                    AdjustmentJustification = item.eval.PromotionJustification ?? "No justification provided",
                    RecommendationDate = item.eval.SalaryAdjustementRecommendedDate,
                    RecommendedBy = recommenderName
                });
            }

            return (pendingAdjustments.Count, pendingAdjustments);
        }


        [HttpGet]
        public async Task<IActionResult> ViewPendingPromotions(string department)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();

            var (count, pendingPromotions) = await GetPendingPromotionsData(currentEmployee, department);

            var viewModel = new PendingPromotionsViewModel
            {
                PendingPromotions = pendingPromotions // This should work now
            };

            return View("PendingPromotionsList", viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ViewPendingSalaryAdjustments(string department)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var currentEmployee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);
            if (currentEmployee == null) return Forbid();

            var (count, pendingAdjustments) = await GetPendingSalaryAdjustmentsData(currentEmployee, department);

            var viewModel = new PendingSalaryAdjustmentsViewModel
            {
                PendingSalaryAdjustments = pendingAdjustments // This should work now
            };
            
            return View("PendingSalaryAdjustmentsList", viewModel);
        }


        [HttpGet]
        public async Task<IActionResult> AcceptedPromotions()
        {
            return await GetAcceptedRequestsView(1, null);
        }

        [HttpGet]
        public async Task<IActionResult> AcceptedSalaryAdjustments()
        {
            return await GetAcceptedRequestsView(null, 1);
        }

        private async Task<IActionResult> GetAcceptedRequestsView(int? promotionStatus, int? salaryStatus)
        {
            var results = await GetRejectedRequestsAsync(promotionStatus, salaryStatus);

            var viewModel = new RejectedRequestsViewModel
            {
                PageTitle = promotionStatus.HasValue ? "Accepted Promotion Requests" : "Accepted Salary Adjustment Requests",
                RejectedRequests = results
            };

           
            return View("AcceptedRequests", viewModel);
        }


        [HttpGet]
        public async Task<IActionResult> DownloadAcceptedPromotions()
        {
            var data = await GetRejectedRequestsAsync(1, null); 
            return CreateRejectedRequestsExcelFile("Accepted_Promotions", data);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadAcceptedSalaryAdjustments()
        {
            var data = await GetRejectedRequestsAsync(null, 1); 
            return CreateRejectedRequestsExcelFile("Accepted_Salary_Adjustments", data);
        }
    }
}