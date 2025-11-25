using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class EvaluationsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EvaluationsController(ApplicationDbContext context)
        {
            _context = context;
        }






        // start evaluation Get Method Hahahahaha

        public async Task<IActionResult> StartEvaluation(int? managerId, string? department, string? unit, int? employeeHrCode, Guid? submissionIdentifier, int? showOnlyUnitManagers = null)
        {
            var viewModel = new FormReportViewModel();

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null)
            {
                return Forbid();
            }

            viewModel.IsUserAdmin = currentUser.IsAdmin;
            ViewBag.IsAdmin = currentUser.IsAdmin;


            int departmentManagerCount = await _context.Employees
                .CountAsync(e => e.DepartmentManagerHrCode == currentUserHrCode);

            // 2. Use the result to set the property for the "Show Unit Manager" button.
            //    The button should appear if the user is an Admin OR a Department Manager.
            if (currentUser.IsAdmin || departmentManagerCount > 0)
            {
                viewModel.CanShowUnitManagerButton = 1;
            }
            else
            {
                viewModel.CanShowUnitManagerButton = 0;
            }

            // Handle the showOnlyUnitManagers filter - use integer instead of bool for Oracle
            if (showOnlyUnitManagers.HasValue)
            {
                viewModel.ShowOnlyUnitManagers = showOnlyUnitManagers.Value == 1;
            }

            // --- NEW CORRECTED CODE ---
            var topLevelManagerCount = await _context.Employees
                                             .CountAsync(e => e.TopLevelManagerHrCode == currentUser.HRCode);
            viewModel.CanShowDeptMgr = (topLevelManagerCount > 0) ? 1 : 0;



            // --- NEW: Check if we're loading an existing evaluation (draft) ---
            if (submissionIdentifier.HasValue)
            {
                var existingEvaluations = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == submissionIdentifier.Value)
                    .ToListAsync();

                if (existingEvaluations.Any())
                {
                    var firstRecord = existingEvaluations.First();

                    // Check if current user has access to this evaluation
                    bool canAccessEvaluation = currentUser.IsAdmin ||
                                             firstRecord.CurrentApproverHrCode == currentUserHrCode ||
                                             firstRecord.EvaluatorHrCode == currentUserHrCode;

                    if (canAccessEvaluation)
                    {
                        // Check if it's a draft or in-progress
                        if (firstRecord.WorkflowStatus == (int)WorkflowStatus.Draft)
                        {
                            // Load the existing draft evaluation data
                            return await LoadExistingEvaluation(viewModel, submissionIdentifier.Value, currentUserHrCode, currentUser.IsAdmin);
                        }
                        else if (firstRecord.WorkflowStatus == (int)WorkflowStatus.InProgress)
                        {
                            // For in-progress evaluations, redirect to Update page
                            return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = submissionIdentifier.Value });
                        }
                    }
                }
            }

            // --- 1. MANAGER DROPDOWN LOGIC ---
            if (currentUser.IsAdmin)
            {
                if (managerId.HasValue)
                {
                    viewModel.SelectedManagerId = managerId;
                    var selectedManager = await _context.Employees
                        .Where(e => e.HrCode == managerId.Value)
                        .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName })
                        .FirstOrDefaultAsync();
                    if (selectedManager != null) viewModel.Managers.Add(selectedManager);
                }
            }
            else
            {
                managerId = currentUser.HRCode;
                viewModel.SelectedManagerId = currentUser.HRCode;
                var currentManager = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == currentUser.HRCode);
                if (currentManager != null)
                {
                    viewModel.Managers.Add(new SelectListItem { Value = currentManager.HrCode.ToString(), Text = currentManager.FullName, Selected = true });
                }
            }

            // Department and Unit dropdown population logic
            if (currentUser.IsAdmin)
            {
                var allDepartments = await _context.Employees.Where(e => !string.IsNullOrEmpty(e.Department)).Select(e => e.Department).Distinct().OrderBy(d => d).ToListAsync();
                viewModel.Departments = allDepartments.Select(d => new SelectListItem { Value = d, Text = d }).ToList();
            }
            else
            {
                var managedEmployees = _context.Employees
        .Where(e => e.DepartmentManagerHrCode == currentUserHrCode ||
                    e.UnitManagerHrCode == currentUserHrCode ||
                    e.SubUnitManagerHrCode == currentUserHrCode ||
                    e.TopLevelManagerHrCode == currentUserHrCode ||
                    e.SecondTopLevelManagerHrCode == currentUserHrCode
                    )
        .AsNoTracking();

                var managedDepartments = await managedEmployees
                    .Where(e => !string.IsNullOrEmpty(e.Department))
                    .Select(e => e.Department).Distinct().ToListAsync();

                viewModel.Departments = managedDepartments.Select(d => new SelectListItem { Value = d, Text = d }).ToList();

                // Add this to ensure unit managers are included in visible employees
                if (managedDepartments.Count == 1)
                {
                    var singleDepartment = managedDepartments.First();
                    viewModel.SelectedDepartment = singleDepartment;
                    viewModel.ShouldDisableDepartmentDropdown = true;

                    var managedUnits = await managedEmployees
                        .Where(e => e.Department == singleDepartment && !string.IsNullOrEmpty(e.Unit))
                        .Select(e => e.Unit).Distinct().ToListAsync();
                    viewModel.Units = managedUnits.Select(u => new SelectListItem { Value = u, Text = u }).ToList();

                    if (managedUnits.Count == 1)
                    {
                        viewModel.SelectedUnit = managedUnits.First();
                        viewModel.ShouldDisableUnitDropdown = true;
                    }
                }
            }

            // --- 2. HANDLE URL PARAMETERS ---
            if (!string.IsNullOrEmpty(department)) viewModel.SelectedDepartment = department;
            if (!string.IsNullOrEmpty(unit)) viewModel.SelectedUnit = unit;
            if (employeeHrCode.HasValue)
            {
                viewModel.SelectedEmployeeId = employeeHrCode;
                var selectedEmployee = await _context.Employees
                    .Where(e => e.HrCode == employeeHrCode.Value)
                    .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName }).FirstOrDefaultAsync();
                if (selectedEmployee != null) viewModel.Employees.Add(selectedEmployee);
            }

            if (employeeHrCode.HasValue && managerId.HasValue)
            {
                // --- 3. MODIFIED WORKFLOW ROUTING CHECK WITH ADMIN BYPASS ---
                var existingEvaluation = await _context.Evaluations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.EmployeeHrCode == employeeHrCode.Value && e.EvaluationDate.Year == DateTime.UtcNow.Year);

                if (existingEvaluation != null)
                {
                    // NEW: Allow access if user is admin, current approver, OR the original evaluator (for drafts)
                    bool canAccessEvaluation = currentUser.IsAdmin ||
                                              existingEvaluation.CurrentApproverHrCode == currentUserHrCode ||
                                              existingEvaluation.EvaluatorHrCode == currentUserHrCode;

                    if (canAccessEvaluation)
                    {
                        // Check workflow status
                        if (existingEvaluation.WorkflowStatus == (int)WorkflowStatus.Draft)
                        {
                            // For drafts, stay on StartEvaluation page but with existing data
                            // This will be handled by the submissionIdentifier parameter
                            return RedirectToAction("StartEvaluation", new
                            {
                                submissionIdentifier = existingEvaluation.SubmissionIdentifier
                            });
                        }
                        else if (existingEvaluation.WorkflowStatus == (int)WorkflowStatus.InProgress)
                        {
                            // For in-progress evaluations, go to Update page
                            return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = existingEvaluation.SubmissionIdentifier });
                        }
                        else if (existingEvaluation.WorkflowStatus == (int)WorkflowStatus.Completed)
                        {
                            TempData["InfoMessage"] = "This evaluation has been completed and is read-only.";
                            return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = existingEvaluation.SubmissionIdentifier });
                        }
                    }
                    else
                    {
                        var currentOwner = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == existingEvaluation.CurrentApproverHrCode);
                        TempData["ErrorMessage"] = $"An evaluation for this employee is already in progress and is assigned to {currentOwner?.FullName ?? "another manager"}.";
                        return RedirectToAction("StartEvaluation");
                    }
                }

                // --- 4. BUILD NEW EVALUATION FORM (only if no existing evaluation was found) ---
                var employee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == employeeHrCode);
                if (employee != null)
                {
                    //if (employee.Level == "Managerial" || employee.Level == "managerial")
                    //{
                    //    viewModel.ShowAdherenceSection = 0; // hide
                    //    viewModel.ShowKpiScoreSection = 0; // same
                    //}
                    //else
                    //{
                    //    viewModel.ShowAdherenceSection = 1; // هيظهره
                    //    viewModel.ShowKpiScoreSection = 1;  //نفس الحوار
                    //}

                    // Always show sections for all employees, including managers
                    viewModel.ShowAdherenceSection = 1;
                    viewModel.ShowKpiScoreSection = 1;
                    var subUnitManagerName = employee.SubUnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.SubUnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;
                    var unitManagerName = employee.UnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.UnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;
                    var departmentManagerName = employee.DepartmentManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.DepartmentManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;

                    viewModel.EmployeeDetails = new EmployeeInfo
                    {
                        EmployeeCode = employee.HrCode,
                        Name = employee.FullName,
                        StartingDate = employee.StartingDate,
                        Sector = employee.Sector,
                        Department = employee.Department,
                        Unit = employee.Unit,
                        Title = employee.Title,
                        Level = employee.Level,
                        DirectManager = !string.IsNullOrEmpty(subUnitManagerName) ? subUnitManagerName : unitManagerName,
                        DepartmentManager = departmentManagerName
                    };

                    viewModel.BioData = await _context.BioData.AsNoTracking().FirstOrDefaultAsync(b => b.HrCode == employeeHrCode);
                    viewModel.PriorAppraisal = await _context.PiriorAppresials.AsNoTracking().FirstOrDefaultAsync(p => p.HrCode == employeeHrCode);

                    // Load evaluation items (competencies and KPIs)
                    var assignmentCount = await _context.FormAssignments.CountAsync(fa => fa.EmployeeHrCode == employeeHrCode);
                    var hasNewAssignments = assignmentCount > 0;
                    if (hasNewAssignments)
                    {
                        var assignments = await _context.FormAssignments
                            .Include(fa => fa.Question)
                            .Include(fa => fa.Kpi)
                            .Where(fa => fa.EmployeeHrCode == employeeHrCode)
                            .ToListAsync();

                        foreach (var assignment in assignments)
                        {
                            if (assignment.QuestionId.HasValue && assignment.Question != null)
                            {
                                viewModel.EvaluationItems.Add(new CompetencyItemViewModel
                                {
                                    RecordId = assignment.Id,
                                    Competency = assignment.Question.Competency ?? "General",
                                    QuestionText = assignment.Question.Definition,
                                    MaxScore = assignment.MaxScore ?? 5
                                });
                            }
                            else if (assignment.KpiId.HasValue && assignment.Kpi != null)
                            {
                                viewModel.EvaluationItems.Add(new KpiItemViewModel
                                {
                                    RecordId = assignment.Id,
                                    KpiText = assignment.Kpi.Kbis,
                                    MinUnAcceptable = assignment.Kpi.MinUnAcceptable,
                                    MaxUnAcceptable = assignment.Kpi.MaxUnAcceptable,
                                    MinAcceptable = assignment.Kpi.MinAcceptable,
                                    MaxAcceptable = assignment.Kpi.MaxAcceptable,
                                    MinGood = assignment.Kpi.MinGood,
                                    MaxGood = assignment.Kpi.MaxGood,
                                    MinVGood = assignment.Kpi.MinVGood,
                                    MaxVGood = assignment.Kpi.MaxVGood,
                                    MinOutStanding = assignment.Kpi.MinOutStanding,
                                    MaxOutStanding = assignment.Kpi.MaxOutStanding
                                });
                            }
                        }
                    }
                    else
                    {
                        var latestFormId = await _context.Forms.Where(f => f.EmployeeHrCode == employeeHrCode).MaxAsync(f => (int?)f.FormIdentifier);
                        if (latestFormId.HasValue)
                        {
                            var competencyForms = await _context.Forms.Include(f => f.Question).Where(f => f.EmployeeHrCode == employeeHrCode && f.FormIdentifier == latestFormId).ToListAsync();
                            foreach (var form in competencyForms)
                            {
                                viewModel.EvaluationItems.Add(new CompetencyItemViewModel
                                {
                                    RecordId = form.Id,
                                    Competency = form.Question?.Competency ?? "General",
                                    QuestionText = form.Question?.Definition ?? "N/A",
                                    MaxScore = form.Score
                                });
                            }
                        }

                        var latestKpiFormId = await _context.KpiForms.Where(f => f.EmployeeHrCode == employeeHrCode).MaxAsync(f => (int?)f.KpiFormIdentifier);
                        if (latestKpiFormId.HasValue)
                        {
                            var kpiForms = await _context.KpiForms.Where(f => f.EmployeeHrCode == employeeHrCode && f.KpiFormIdentifier == latestKpiFormId).ToListAsync();
                            foreach (var kpiForm in kpiForms)
                            {
                                viewModel.EvaluationItems.Add(new KpiItemViewModel
                                {
                                    RecordId = kpiForm.Id,
                                    KpiText = kpiForm.KpiText,
                                    MinUnAcceptable = kpiForm.MinUnAcceptable,
                                    MaxUnAcceptable = kpiForm.MaxUnAcceptable,
                                    MinAcceptable = kpiForm.MinAcceptable,
                                    MaxAcceptable = kpiForm.MaxAcceptable,
                                    MinGood = kpiForm.MinGood,
                                    MaxGood = kpiForm.MaxGood,
                                    MinVGood = kpiForm.MinVGood,
                                    MaxVGood = kpiForm.MaxVGood,
                                    MinOutStanding = kpiForm.MinOutStanding,
                                    MaxOutStanding = kpiForm.MaxOutStanding
                                });
                            }
                        }
                    }

                    // --- MODIFY THIS BLOCK TO CONDITIONALLY ADD ADHERENCE ---
                    if (viewModel.ShowAdherenceSection == 1) // <-- CHECK FOR 1
                    {
                        var adherenceScore = await _context.AdherenceScores.AsNoTracking().FirstOrDefaultAsync(s => s.EmployeeHrCode == employeeHrCode);
                        var adherenceDefinition = await _context.Adherences.AsNoTracking().FirstOrDefaultAsync();
                        if (adherenceDefinition != null)
                        {
                            viewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
                                RecordId = -1,
                                KpiText = adherenceDefinition.QuestionText,
                                ActualScore = adherenceScore?.Score,
                                Comment = adherenceScore?.Comment ?? "",
                                MinUnAcceptable = adherenceDefinition.MinUnAcceptable,
                                MaxUnAcceptable = adherenceDefinition.MaxUnAcceptable,
                                MinAcceptable = adherenceDefinition.MinAcceptable,
                                MaxAcceptable = adherenceDefinition.MaxAcceptable,
                                MinGood = adherenceDefinition.MinGood,
                                MaxGood = adherenceDefinition.MaxGood,
                                MinVGood = adherenceDefinition.MinVGood,
                                MaxVGood = adherenceDefinition.MaxVGood,
                                MinOutStanding = adherenceDefinition.MinOutStanding,
                                MaxOutStanding = adherenceDefinition.MaxOutStanding
                            });
                        }
                    }
                }
            }

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitEvaluation(FormReportViewModel viewModel, string action = "")
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var isAdmin = currentUser.IsAdmin;

            if (!currentUser.IsAdmin)
            {
                viewModel.SelectedManagerId = currentUser.HRCode;
            }

            // Explicitly read summary data from the form request before validation
            viewModel.RecommendToPromote = Request.Form["RecommendToPromote"].Contains("1") ? 1 : 0;
            viewModel.PromotionJustification = Request.Form["PromotionJustification"].FirstOrDefault();
            viewModel.PlansAchieved = Request.Form["PlansAchieved"].FirstOrDefault();
            viewModel.PlansImprovement = Request.Form["PlansImprovement"].FirstOrDefault();
            viewModel.Recommomendations = Request.Form["Recommomendations"].FirstOrDefault();
            //viewModel.OtherRecommendations = Request.Form["OtherRecommendations"].FirstOrDefault();
            if (Enum.TryParse<SalaryAdjustmentOption>(Request.Form["SalaryAdjustment"].FirstOrDefault(), out var salaryAdjustment))
            {
                viewModel.SalaryAdjustment = salaryAdjustment;
            }

            if (viewModel.RecommendToPromote == 1)
            {
                viewModel.SalaryAdjustment = SalaryAdjustmentOption.Nothing;
            }
            else if (viewModel.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
            {
                viewModel.RecommendToPromote = 0;
            }

            // === NEW: Conditional Validation Logic ===
            // Only validate promotion justification when finalizing and recommendation is checked
            if (action == "finalize" && viewModel.RecommendToPromote == 1 && string.IsNullOrWhiteSpace(viewModel.PromotionJustification))
            {
                ModelState.AddModelError("PromotionJustification", "Promotion justification is required when recommending an employee for promotion.");
            }

            // For draft saves, we can be more lenient with validation
            if (action == "finalize" && !ModelState.IsValid)
            {
                await RepopulateDropdowns(viewModel);
                return View("StartEvaluation", viewModel);
            }

            // =====================================================================
            // === IMPROVED: Find the actual count of items submitted in the form ===
            // =====================================================================
            var reconstructedItems = new List<EvaluationItemViewModel>();

            // Find the maximum index of EvaluationItems in the form data
            int maxIndex = -1;
            foreach (var key in Request.Form.Keys)
            {
                if (key.StartsWith("EvaluationItems[") && key.Contains("]."))
                {
                    var indexStart = key.IndexOf('[') + 1;
                    var indexEnd = key.IndexOf(']');
                    if (indexEnd > indexStart && int.TryParse(key.Substring(indexStart, indexEnd - indexStart), out int index))
                    {
                        maxIndex = Math.Max(maxIndex, index);
                    }
                }
            }

            // Process each item based on the actual form data
            for (int i = 0; i <= maxIndex; i++)
            {
                var itemType = Request.Form[$"EvaluationItems[{i}].ItemType"].FirstOrDefault();
                if (string.IsNullOrEmpty(itemType)) continue;

                if (itemType == "Competency")
                {
                    reconstructedItems.Add(new CompetencyItemViewModel
                    {
                        RecordId = int.Parse(Request.Form[$"EvaluationItems[{i}].RecordId"].FirstOrDefault() ?? "0"),
                        ItemType = "Competency",
                        Rating = GetIntFromForm(i, "Rating"),
                        Comment = Request.Form[$"EvaluationItems[{i}].Comment"].FirstOrDefault()
                    });
                }
                else if (itemType == "KPI")
                {
                    reconstructedItems.Add(new KpiItemViewModel
                    {
                        RecordId = int.Parse(Request.Form[$"EvaluationItems[{i}].RecordId"].FirstOrDefault() ?? "0"),
                        ItemType = "KPI",
                        ActualScore = GetIntFromForm(i, "ActualScore"),
                        Comment = Request.Form[$"EvaluationItems[{i}].Comment"].FirstOrDefault()
                    });
                }
            }
            viewModel.EvaluationItems = reconstructedItems;

            // =====================================================================
            // === NEW: CHECK FOR EXISTING EVALUATION (FOR DRAFT UPDATES) ===
            // =====================================================================
            var submissionIdentifier = viewModel.SubmissionIdentifier ?? Guid.NewGuid();
            var evaluationDate = DateTime.UtcNow;
            var evaluatorHrCode = viewModel.SelectedManagerId.Value;
            var employeeHrCode = viewModel.SelectedEmployeeId.Value;

            // Check if we're updating an existing evaluation
            var existingEvaluations = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();
            if (viewModel.SubmissionIdentifier.HasValue && !existingEvaluations.Any())
            {
                // This might be a draft that's being finalized - check for draft records
                existingEvaluations = await _context.Evaluations
                    .Where(e => e.SubmissionIdentifier == viewModel.SubmissionIdentifier.Value && e.WorkflowStatus == (int)WorkflowStatus.Draft)
                    .ToListAsync();
            }

            if (existingEvaluations.Any())
            {
                // === UPDATE EXISTING EVALUATION ===
                foreach (var existingEval in existingEvaluations)
                {
                    // Update common properties
                    existingEval.EvaluationDate = evaluationDate;
                    existingEval.RecommendToPromote = viewModel.RecommendToPromote;
                    existingEval.PromotionJustification = viewModel.PromotionJustification;
                    if (existingEval.RecommendToPromote == 1)
                    {
                        // 'currentUserHrCode' is already defined at the top of the method.
                        // We just need to get the employee record for the current user.
                        var currentEmployee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                        if (currentEmployee != null)
                        {
                            // Set the promotion recommender info
                            existingEval.PromotionRecommendedByHrCode = currentUserHrCode;
                            existingEval.PromotionRecommendedByName = currentEmployee.FullName;
                            existingEval.PromotionRecommendedDate = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        // Clear promotion recommender if promotion is not recommended
                        existingEval.PromotionRecommendedByHrCode = null;
                        existingEval.PromotionRecommendedByName = null;
                        existingEval.PromotionRecommendedDate = null;
                    }


                    if (existingEval.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                    {
                        // 'currentUserHrCode' is already defined at the top of the method.
                        var currentEmployee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                        if (currentEmployee != null)
                        {
                            // Set the salary adjustment recommender info
                            existingEval.SalaryAdjustementRecommendByHrCode = currentUserHrCode;
                            existingEval.SalaryAdjustementRecommendByName = currentEmployee.FullName;
                            existingEval.SalaryAdjustementRecommendedDate = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        // Clear salary adjustment recommender if no adjustment is selected
                        existingEval.SalaryAdjustementRecommendByHrCode = null;
                        existingEval.SalaryAdjustementRecommendByName = null;
                        existingEval.SalaryAdjustementRecommendedDate = null;
                    }
                    existingEval.PlansAchieved = viewModel.PlansAchieved;
                    existingEval.PlansImprovement = viewModel.PlansImprovement;
                    existingEval.Recommomendations = viewModel.Recommomendations;

                    existingEval.SalaryAdjustment = viewModel.SalaryAdjustment;

                    //existingEval.OtherRecommendations = viewModel.OtherRecommendations;

                    // Update workflow status based on action
                    if (action == "finalize")
                    {
                        //existingEval.IsSubmitted = 1;
                        existingEval.WorkflowStatus = (int)WorkflowStatus.InProgress;

                        // For finalize, find and set the next approver in the chain
                        var employee = await _context.Employees
                            .AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == employeeHrCode);

                        if (employee != null)
                        {
                            var approvalChain = new List<int>();

                            // Build chain in correct hierarchical order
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

                            // Remove duplicates while preserving order
                            approvalChain = approvalChain.Distinct().ToList();
                            int currentIndex = approvalChain.IndexOf(evaluatorHrCode);

                            if (currentIndex != -1 && currentIndex < approvalChain.Count - 1)
                            {
                                // Forward to next manager in chain
                                existingEval.CurrentApproverHrCode = approvalChain[currentIndex + 1];
                                existingEval.IsSubmitted = 0;
                            }
                            else
                            {
                                // No more managers in chain - evaluation is complete
                                existingEval.WorkflowStatus = (int)WorkflowStatus.Completed;
                                existingEval.IsSubmitted = 1;
                            }
                        }
                    }
                    else
                    {
                        // Save as draft
                        existingEval.IsSubmitted = 0;
                        existingEval.WorkflowStatus = (int)WorkflowStatus.Draft;
                        existingEval.CurrentApproverHrCode = evaluatorHrCode; // Stay with current evaluator
                    }

                    // Update item-specific data
                    var matchedItem = viewModel.EvaluationItems.FirstOrDefault(item =>
                        item.RecordId == existingEval.OriginalRecordId && item.ItemType == existingEval.ItemType);

                    if (matchedItem != null)
                    {
                        if (matchedItem is CompetencyItemViewModel competencyItem)
                        {
                            existingEval.Rating = competencyItem.Rating;
                            existingEval.Comment = competencyItem.Comment;
                        }
                        else if (matchedItem is KpiItemViewModel kpiItem)
                        {
                            existingEval.ActualScore = kpiItem.ActualScore;
                            existingEval.Comment = kpiItem.Comment;
                        }
                    }
                }

                _context.Evaluations.UpdateRange(existingEvaluations);
            }
            else
            {
                // === CREATE NEW EVALUATION ===
                var newEvaluations = new List<Evaluation>();

                foreach (var item in viewModel.EvaluationItems)
                {
                    var evaluation = new Evaluation
                    {
                        SubmissionIdentifier = submissionIdentifier,
                        EmployeeHrCode = employeeHrCode,
                        EvaluatorHrCode = evaluatorHrCode,
                        EvaluationDate = evaluationDate,
                        CurrentApproverHrCode = evaluatorHrCode, // Start with current evaluator
                        ItemType = item.ItemType,
                        OriginalRecordId = item.RecordId,
                        RecommendToPromote = viewModel.RecommendToPromote,
                        PromotionJustification = viewModel.PromotionJustification,
                        PlansAchieved = viewModel.PlansAchieved,
                        PlansImprovement = viewModel.PlansImprovement,
                        Recommomendations = viewModel.Recommomendations,
                        //OtherRecommendations = viewModel.OtherRecommendations
                        SalaryAdjustment = viewModel.SalaryAdjustment

                    };
                    if (evaluation.RecommendToPromote == 1)
                    {
                        // 'currentUserHrCode' is already defined at the top of the method.
                        var currentEmployee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                        if (currentEmployee != null)
                        {
                            // Set the promotion recommender info
                            evaluation.PromotionRecommendedByHrCode = currentUserHrCode;
                            evaluation.PromotionRecommendedByName = currentEmployee.FullName;
                            evaluation.PromotionRecommendedDate = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        // Clear promotion recommender if promotion is not recommended
                        evaluation.PromotionRecommendedByHrCode = null;
                        evaluation.PromotionRecommendedByName = null;
                        evaluation.PromotionRecommendedDate = null;
                    }

                    if (evaluation.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                    {
                        // 'currentUserHrCode' is already defined at the top of the method.
                        var currentEmployee = await _context.Employees.AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                        if (currentEmployee != null)
                        {
                            // Set the salary adjustment recommender info
                            evaluation.SalaryAdjustementRecommendByHrCode = currentUserHrCode;
                            evaluation.SalaryAdjustementRecommendByName = currentEmployee.FullName;
                            evaluation.SalaryAdjustementRecommendedDate = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        // Clear salary adjustment recommender if no adjustment is selected
                        evaluation.SalaryAdjustementRecommendByHrCode = null;
                        evaluation.SalaryAdjustementRecommendByName = null;
                        evaluation.SalaryAdjustementRecommendedDate = null;
                    }

                    // Set workflow status based on action
                    if (action == "finalize")
                    {
                        //evaluation.IsSubmitted = 1;
                        evaluation.WorkflowStatus = (int)WorkflowStatus.InProgress;

                        // For finalize, find the next approver in the chain
                        var employee = await _context.Employees
                            .AsNoTracking()
                            .FirstOrDefaultAsync(e => e.HrCode == employeeHrCode);

                        if (employee != null)
                        {
                            var approvalChain = new List<int>();

                            // Build chain in correct hierarchical order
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

                            // Remove duplicates while preserving order
                            approvalChain = approvalChain.Distinct().ToList();
                            int currentIndex = approvalChain.IndexOf(evaluatorHrCode);

                            if (currentIndex != -1 && currentIndex < approvalChain.Count - 1)
                            {
                                // Forward to next manager in chain
                                evaluation.CurrentApproverHrCode = approvalChain[currentIndex + 1];
                                evaluation.IsSubmitted = 0;
                            }
                            else
                            {
                                // No more managers in chain - evaluation is complete
                                evaluation.WorkflowStatus = (int)WorkflowStatus.Completed;
                                evaluation.IsSubmitted = 1; // Set to 1 only when completed


                                // [Replacement code for SubmitEvaluation]
                                if (evaluation.RecommendToPromote == 1)
                                {
                                    if (employee.AdjustmentPromotionManagerHrCode.HasValue)
                                    {
                                        evaluation.PromotionApproverHrCode = employee.AdjustmentPromotionManagerHrCode.Value;
                                        evaluation.PromotionStatus = 0; // Set to pending

                                        if (employee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                        {
                                            evaluation.SecondPromotionApproverHrCode = employee.SecondAdjustmentPromotionManagerHrCode.Value;
                                        }
                                    }
                                    else
                                    {
                                        // **FIX: No promotion manager assigned, so auto-approve.**
                                        evaluation.PromotionStatus = 1; // 1 = Approved
                                        evaluation.PromotionDecisionDate = DateTime.UtcNow;
                                        evaluation.PromotionApproverHrCode = null;
                                        evaluation.SecondPromotionApproverHrCode = null;
                                        evaluation.PromotionDecisionBy = currentUserHrCode;
                                    }
                                }

                                if (evaluation.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                                {
                                    if (employee.AdjustmentPromotionManagerHrCode.HasValue)
                                    {
                                        evaluation.SalaryAdjustmentApproverHrCode = employee.AdjustmentPromotionManagerHrCode.Value;
                                        evaluation.SalaryAdjustmentStatus = 0; // Set to pending

                                        if (employee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                        {
                                            evaluation.SecondSalaryAdjustmentApproverHrCode = employee.SecondAdjustmentPromotionManagerHrCode.Value;
                                        }
                                    }
                                    else
                                    {
                                        // **FIX: No adjustment manager assigned, so auto-approve.**
                                        evaluation.SalaryAdjustmentStatus = 1; // 1 = Approved
                                        evaluation.SalaryAdjustmentDecisionDate = DateTime.UtcNow;
                                        evaluation.SalaryAdjustmentApproverHrCode = null;
                                        evaluation.SecondSalaryAdjustmentApproverHrCode = null;
                                        evaluation.SalaryAdjustmentDecisionBy = currentUserHrCode;
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        // Save as draft
                        evaluation.IsSubmitted = 0;
                        evaluation.WorkflowStatus = (int)WorkflowStatus.Draft;
                    }

                    if (item is CompetencyItemViewModel competencyItem)
                    {
                        evaluation.Rating = competencyItem.Rating;
                        evaluation.Comment = competencyItem.Comment;
                    }
                    else if (item is KpiItemViewModel kpiItem)
                    {
                        evaluation.ActualScore = kpiItem.ActualScore;
                        evaluation.Comment = kpiItem.Comment;
                    }

                    newEvaluations.Add(evaluation);
                }

                if (newEvaluations.Any())
                {
                    await _context.Evaluations.AddRangeAsync(newEvaluations);
                }
            }

            await _context.SaveChangesAsync();

            // Set appropriate success message based on action
            if (action == "finalize")
            {
                TempData["SuccessMessage"] = "Evaluation finalized and submitted successfully!";

                // For finalized evaluations, redirect to StartEvaluation to prevent resubmission
                return RedirectToAction("StartEvaluation");
            }
            else
            {
                TempData["SuccessMessage"] = "Evaluation saved as draft successfully!";

                // For drafts, redirect back to the form with the submission identifier
                // so the user can continue editing
                return RedirectToAction("StartEvaluation", new
                {
                    managerId = viewModel.SelectedManagerId,
                    department = viewModel.SelectedDepartment,
                    unit = viewModel.SelectedUnit,
                    employeeHrCode = viewModel.SelectedEmployeeId,
                    submissionIdentifier = submissionIdentifier
                });
            }
        }


        //Update Evaluation Get Function
        //Update Evaluation Get Function
        //Update Evaluation Get Function - DEBUG VERSION
        // In EvaluationsController.cs

        public async Task<IActionResult> UpdateEvaluation(Guid submissionIdentifier)
        {
            // --- 1. Fetch all evaluation records for this submission ---
            var existingEvaluations = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();

            if (!existingEvaluations.Any())
            {
                return NotFound();
            }

            // --- 2. Get essential entities based on the first record ---
            var firstRecord = existingEvaluations.First();
            var employee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);
            var initialEvaluator = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == firstRecord.EvaluatorHrCode);

            if (employee == null || initialEvaluator == null)
            {
                return NotFound();
            }

            //int showAdherence = (employee.Level == "Managerial") ? 0 : 1;


            //int showAdherence = (employee.Level == "Managerial" || employee.Level == "managerial") ? 0 : 1;
            //int showKpi = (employee.Level == "Managerial" || employee.Level == "managerial") ? 0 : 1;
            // Always show sections for all employees, including managers
            int showAdherence = 1;
            int showKpi = 1;

            // --- 3. Get current logged-in user details ---
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null)
            {
                return Forbid();
            }

            if (!currentUser.IsAdmin && firstRecord.CurrentApproverHrCode != currentUserHrCode)
            {
                TempData["ErrorMessage"] = "You do not have permission to access this evaluation.";
                return RedirectToAction("StartEvaluation");
            }

            // --- 4. Prepare Workflow Data ---
            var currentApprover = await _context.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.HrCode == firstRecord.CurrentApproverHrCode);

            int firstApproverInChain = employee.SubUnitManagerHrCode
                                       ?? employee.UnitManagerHrCode
                                       ?? employee.DepartmentManagerHrCode
                                       ?? employee.TopLevelManagerHrCode
                                       ?? employee.SecondTopLevelManagerHrCode
                                       ?? 0;

            bool isFirstApprover = firstRecord.CurrentApproverHrCode == firstApproverInChain;

            // --- 5. Initialize and populate the ViewModel ---
            var viewModel = new FormReportViewModel
            {
                IsUserAdmin = currentUser.IsAdmin,
                SubmissionIdentifier = submissionIdentifier,
                ShowAdherenceSection = showAdherence,
                ShowKpiScoreSection = showKpi,
                SelectedEmployeeId = employee.HrCode,
                SelectedManagerId = initialEvaluator.HrCode,
                SelectedDepartment = employee.Department,
                SelectedUnit = employee.Unit,
                CurrentApproverHrCode = firstRecord.CurrentApproverHrCode,
                WorkflowStatus = firstRecord.WorkflowStatus,
                CurrentApproverName = currentApprover?.FullName ?? "Unknown Approver",
                IsFirstApprover = isFirstApprover,
                EmployeeDetails = new EmployeeInfo
                {
                    EmployeeCode = employee.HrCode,
                    Name = employee.FullName,
                    StartingDate = employee.StartingDate,
                    Sector = employee.Sector,
                    Department = employee.Department,
                    Unit = employee.Unit,
                    Title = employee.Title,
                    Level = employee.Level,
                    DirectManager = employee.SubUnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.SubUnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : employee.UnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.UnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null,
                    DepartmentManager = employee.DepartmentManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.DepartmentManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null
                },
                RecommendToPromote = firstRecord.RecommendToPromote,
                PromotionJustification = firstRecord.PromotionJustification,
                PlansAchieved = firstRecord.PlansAchieved,
                PlansImprovement = firstRecord.PlansImprovement,
                Recommomendations = firstRecord.Recommomendations,
                //OtherRecommendations = firstRecord.OtherRecommendations
                SalaryAdjustment = firstRecord.SalaryAdjustment

            };
            ViewBag.IsAdmin = currentUser.IsAdmin;

            // --- 6. Load additional display data (Charts) ---
            viewModel.BioData = await _context.BioData.AsNoTracking().FirstOrDefaultAsync(b => b.HrCode == employee.HrCode);
            viewModel.PriorAppraisal = await _context.PiriorAppresials.AsNoTracking().FirstOrDefaultAsync(p => p.HrCode == employee.HrCode);

            // --- 7. Populate dropdown lists for display ---
            viewModel.Managers.Add(new SelectListItem { Value = initialEvaluator.HrCode.ToString(), Text = initialEvaluator.FullName, Selected = true });
            viewModel.Employees.Add(new SelectListItem { Value = employee.HrCode.ToString(), Text = employee.FullName, Selected = true });
            var departments = await _context.Employees.Where(e => !string.IsNullOrEmpty(e.Department)).Select(e => e.Department).Distinct().OrderBy(d => d).ToListAsync();
            viewModel.Departments = departments.Select(d => new SelectListItem { Value = d, Text = d, Selected = d == employee.Department }).ToList();
            var units = await _context.Employees.Where(e => e.Department == employee.Department && !string.IsNullOrEmpty(e.Unit)).Select(e => e.Unit).Distinct().OrderBy(u => u).ToListAsync();
            viewModel.Units = units.Select(u => new SelectListItem { Value = u, Text = u, Selected = u == employee.Unit }).ToList();

            // --- 8. Rebuild the list of Evaluation Items from the saved database records ---
            var adherenceDefinition = await _context.Adherences.AsNoTracking().FirstOrDefaultAsync();
            var currentAdherenceScore = await _context.AdherenceScores.AsNoTracking().FirstOrDefaultAsync(s => s.EmployeeHrCode == employee.HrCode);

            foreach (var evaluation in existingEvaluations)
            {
                if (evaluation.ItemType == "Competency")
                {
                    var source = await _context.FormAssignments.Include(fa => fa.Question).FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId)
                              ?? await _context.Forms.Include(f => f.Question).Where(f => f.Id == evaluation.OriginalRecordId).Select(f => new FormAssignment { Question = f.Question, MaxScore = f.Score }).FirstOrDefaultAsync();
                    if (source?.Question != null)
                    {
                        viewModel.EvaluationItems.Add(new CompetencyItemViewModel { Id = evaluation.Id, RecordId = evaluation.OriginalRecordId, Competency = source.Question.Competency ?? "General", QuestionText = source.Question.Definition, MaxScore = source.MaxScore ?? 5, Rating = evaluation.Rating, Comment = evaluation.Comment });
                    }
                }
                else if (evaluation.ItemType == "KPI")
                {
                    // --- MODIFIED BLOCK ---
                    if (viewModel.ShowAdherenceSection == 1 && evaluation.OriginalRecordId == -1 && adherenceDefinition != null)
                    {
                        viewModel.EvaluationItems.Add(new KpiItemViewModel
                        {
                            Id = evaluation.Id,
                            RecordId = -1,
                            KpiText = adherenceDefinition.QuestionText,
                            ActualScore = currentAdherenceScore?.Score,
                            Comment = currentAdherenceScore?.Comment,
                            MinUnAcceptable = adherenceDefinition.MinUnAcceptable,
                            MaxUnAcceptable = adherenceDefinition.MaxUnAcceptable,
                            MinAcceptable = adherenceDefinition.MinAcceptable,
                            MaxAcceptable = adherenceDefinition.MaxAcceptable,
                            MinGood = adherenceDefinition.MinGood,
                            MaxGood = adherenceDefinition.MaxGood,
                            MinVGood = adherenceDefinition.MinVGood,
                            MaxVGood = adherenceDefinition.MaxVGood,
                            MinOutStanding = adherenceDefinition.MinOutStanding,
                            MaxOutStanding = adherenceDefinition.MaxOutStanding
                        });
                    }
                    else if (evaluation.OriginalRecordId > -1) // Check for non-adherence KPIs
                    {
                        var assignmentSource = await _context.FormAssignments.Include(fa => fa.Kpi).FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);
                        if (assignmentSource?.Kpi != null)
                        {
                            viewModel.EvaluationItems.Add(new KpiItemViewModel { Id = evaluation.Id, RecordId = evaluation.OriginalRecordId, KpiText = assignmentSource.Kpi.Kbis, ActualScore = evaluation.ActualScore, Comment = evaluation.Comment, MinUnAcceptable = assignmentSource.Kpi.MinUnAcceptable, MaxUnAcceptable = assignmentSource.Kpi.MaxUnAcceptable, MinAcceptable = assignmentSource.Kpi.MinAcceptable, MaxAcceptable = assignmentSource.Kpi.MaxAcceptable, MinGood = assignmentSource.Kpi.MinGood, MaxGood = assignmentSource.Kpi.MaxGood, MinVGood = assignmentSource.Kpi.MinVGood, MaxVGood = assignmentSource.Kpi.MaxVGood, MinOutStanding = assignmentSource.Kpi.MinOutStanding, MaxOutStanding = assignmentSource.Kpi.MaxOutStanding });
                        }
                        else // Fallback for old system
                        {
                            // ===============================================
                            // === START: THIS IS THE CORRECTED CODE BLOCK ===
                            // ===============================================
                            var kpiFormSource = await _context.KpiForms
                                .Where(f => f.Id == evaluation.OriginalRecordId)
                                .Select(f => new Kpi
                                {
                                    Kbis = f.KpiText,
                                    MinUnAcceptable = f.MinUnAcceptable ?? 0,
                                    MaxUnAcceptable = f.MaxUnAcceptable ?? 0,
                                    MinAcceptable = f.MinAcceptable ?? 0,
                                    MaxAcceptable = f.MaxAcceptable ?? 0,
                                    MinGood = f.MinGood ?? 0,
                                    MaxGood = f.MaxGood ?? 0,
                                    MinVGood = f.MinVGood ?? 0,
                                    MaxVGood = f.MaxVGood ?? 0,
                                    MinOutStanding = f.MinOutStanding ?? 0,
                                    MaxOutStanding = f.MaxOutStanding ?? 0
                                })
                                .FirstOrDefaultAsync();
                            // ===============================================
                            // === END: CORRECTED CODE BLOCK =================
                            // ===============================================

                            if (kpiFormSource != null)
                            {
                                viewModel.EvaluationItems.Add(new KpiItemViewModel
                                {
                                    Id = evaluation.Id,
                                    RecordId = evaluation.OriginalRecordId,
                                    KpiText = kpiFormSource.Kbis,
                                    ActualScore = evaluation.ActualScore,
                                    Comment = evaluation.Comment,
                                    MinUnAcceptable = kpiFormSource.MinUnAcceptable,
                                    MaxUnAcceptable = kpiFormSource.MaxUnAcceptable,
                                    MinAcceptable = kpiFormSource.MinAcceptable,
                                    MaxAcceptable = kpiFormSource.MaxAcceptable,
                                    MinGood = kpiFormSource.MinGood,
                                    MaxGood = kpiFormSource.MaxGood,
                                    MinVGood = kpiFormSource.MinVGood,
                                    MaxVGood = kpiFormSource.MaxVGood,
                                    MinOutStanding = kpiFormSource.MinOutStanding,
                                    MaxOutStanding = kpiFormSource.MaxOutStanding
                                });
                            }
                        }
                    }
                }
            }

            return View("UpdateEvaluation", viewModel);
        }


        // In EvaluationsController.cs

        // In EvaluationsController.cs

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEvaluation(FormReportViewModel viewModel, string action = "")
        {
            // --- Initial validation and data capture from form ---
            if (!viewModel.SubmissionIdentifier.HasValue) ModelState.AddModelError("", "The evaluation identifier is missing.");

            // Read form values
            viewModel.RecommendToPromote = Request.Form["RecommendToPromote"].Contains("1") ? 1 : 0;
            viewModel.PromotionJustification = Request.Form["PromotionJustification"].FirstOrDefault();
            viewModel.PlansAchieved = Request.Form["PlansAchieved"].FirstOrDefault();
            viewModel.PlansImprovement = Request.Form["PlansImprovement"].FirstOrDefault();
            viewModel.Recommomendations = Request.Form["Recommomendations"].FirstOrDefault();

            //viewModel.OtherRecommendations = Request.Form["OtherRecommendations"].FirstOrDefault();

            if (Enum.TryParse<SalaryAdjustmentOption>(Request.Form["SalaryAdjustment"].FirstOrDefault(), out var salaryAdjustment))
            {
                viewModel.SalaryAdjustment = salaryAdjustment;
            }

            if (viewModel.RecommendToPromote == 1)
            {
                viewModel.SalaryAdjustment = SalaryAdjustmentOption.Nothing;
            }
            else if (viewModel.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
            {
                viewModel.RecommendToPromote = 0;
            }

            // Conditional validation for finalize action
            if (action == "finalize" && viewModel.RecommendToPromote == 1 && string.IsNullOrWhiteSpace(viewModel.PromotionJustification))
            {
                ModelState.AddModelError("PromotionJustification", "Promotion justification is required when recommending an employee for promotion.");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "The form has validation errors. Please correct them and try again.";
                return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = viewModel.SubmissionIdentifier.Value });
            }

            // --- Get current user information ---
            var hrCodeClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return RedirectToAction("Login", "Account");

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) return Forbid();

            var isAdmin = currentUser.IsAdmin;

            // --- Fetch existing records from the database ---
            var recordsToUpdate = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == viewModel.SubmissionIdentifier.Value)
                .ToListAsync();

            if (!recordsToUpdate.Any()) return NotFound();

            // --- Security Check ---
            if (!isAdmin && recordsToUpdate.First().CurrentApproverHrCode != currentUserHrCode)
            {
                TempData["ErrorMessage"] = "This evaluation is not currently assigned to you or has already been forwarded.";
                return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = viewModel.SubmissionIdentifier.Value });
            }

            var evaluatedEmployee = await _context.Employees
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.HrCode == recordsToUpdate.First().EmployeeHrCode);

            if (evaluatedEmployee == null) return NotFound();

            // --- Reconstruct the submitted evaluation items from the form ---
            var reconstructedItems = new List<EvaluationItemViewModel>();
            for (int i = 0; i < 100; i++)
            {
                var itemType = Request.Form[$"EvaluationItems[{i}].ItemType"].FirstOrDefault();
                if (string.IsNullOrEmpty(itemType)) continue;

                if (itemType == "Competency")
                {
                    reconstructedItems.Add(new CompetencyItemViewModel
                    {
                        Id = int.Parse(Request.Form[$"EvaluationItems[{i}].Id"].FirstOrDefault() ?? "0"),
                        Rating = int.TryParse(Request.Form[$"EvaluationItems[{i}].Rating"].FirstOrDefault(), out var r) ? r : null,
                        Comment = Request.Form[$"EvaluationItems[{i}].Comment"].FirstOrDefault()
                    });
                }
                else if (itemType == "KPI")
                {
                    reconstructedItems.Add(new KpiItemViewModel
                    {
                        Id = int.Parse(Request.Form[$"EvaluationItems[{i}].Id"].FirstOrDefault() ?? "0"),
                        ActualScore = int.TryParse(Request.Form[$"EvaluationItems[{i}].ActualScore"].FirstOrDefault(), out var s) ? s : null,
                        Comment = Request.Form[$"EvaluationItems[{i}].Comment"].FirstOrDefault()
                    });
                }
            }
            viewModel.EvaluationItems = reconstructedItems;

            // --- Initialize workflow variables ---
            int nextApproverHrCode = recordsToUpdate.First().CurrentApproverHrCode;
            int finalStatus = recordsToUpdate.First().WorkflowStatus;
            string successMessage = "Evaluation updated successfully.";

            // --- Update all database records with the new data FIRST ---
            var evaluationDate = DateTime.UtcNow;
            foreach (var record in recordsToUpdate)
            {
                record.EvaluationDate = evaluationDate;
                record.RecommendToPromote = viewModel.RecommendToPromote;
                record.PromotionJustification = viewModel.PromotionJustification;
                record.PlansAchieved = viewModel.PlansAchieved;
                record.PlansImprovement = viewModel.PlansImprovement;
                record.Recommomendations = viewModel.Recommomendations;
                // record.OtherRecommendations = viewModel.OtherRecommendations;
                record.SalaryAdjustment = viewModel.SalaryAdjustment;

                if (record.RecommendToPromote == 1)
                {
                    // 'currentUserHrCode' is already defined at the top of this method.
                    var currentEmployee = await _context.Employees.AsNoTracking()
                        .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                    if (currentEmployee != null)
                    {
                        // Set the promotion recommender info
                        record.PromotionRecommendedByHrCode = currentUserHrCode;
                        record.PromotionRecommendedByName = currentEmployee.FullName;
                        record.PromotionRecommendedDate = DateTime.UtcNow;
                    }
                }
                else
                {
                    // Clear promotion recommender if promotion is not recommended
                    record.PromotionRecommendedByHrCode = null;
                    record.PromotionRecommendedByName = null;
                    record.PromotionRecommendedDate = null;
                }

                if (record.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                {
                    // 'currentUserHrCode' is already defined at the top of this method.
                    var currentEmployee = await _context.Employees.AsNoTracking()
                        .FirstOrDefaultAsync(e => e.HrCode == currentUserHrCode);

                    if (currentEmployee != null)
                    {
                        // Set the salary adjustment recommender info
                        record.SalaryAdjustementRecommendByHrCode = currentUserHrCode;
                        record.SalaryAdjustementRecommendByName = currentEmployee.FullName;
                        record.SalaryAdjustementRecommendedDate = DateTime.UtcNow;
                    }
                }
                else
                {
                    // Clear salary adjustment recommender if no adjustment is selected
                    record.SalaryAdjustementRecommendByHrCode = null;
                    record.SalaryAdjustementRecommendByName = null;
                    record.SalaryAdjustementRecommendedDate = null;
                }


                var matchedItem = viewModel.EvaluationItems.FirstOrDefault(item => item.Id == record.Id);
                if (matchedItem != null)
                {
                    bool isAdherenceKpi = record.OriginalRecordId == -1 && record.ItemType == "KPI";
                    if (isAdherenceKpi && isAdmin)
                    {
                        var adherenceScoreRecord = await _context.AdherenceScores.FirstOrDefaultAsync(s => s.EmployeeHrCode == record.EmployeeHrCode);
                        if (adherenceScoreRecord != null)
                        {
                            adherenceScoreRecord.Score = (matchedItem as KpiItemViewModel).ActualScore ?? 0;
                            adherenceScoreRecord.Comment = (matchedItem as KpiItemViewModel).Comment;
                            _context.AdherenceScores.Update(adherenceScoreRecord);
                        }
                    }

                    if (matchedItem is CompetencyItemViewModel competencyItem)
                    {
                        record.Rating = competencyItem.Rating;
                        record.Comment = competencyItem.Comment;
                    }
                    //else if (matchedItem is KpiItemViewModel kpiItem && (!isAdherenceKpi || isAdmin))
                    else if (matchedItem is KpiItemViewModel kpiItem)
                    {
                        record.ActualScore = kpiItem.ActualScore;
                        record.Comment = kpiItem.Comment;
                    }
                }
            }

            // --- Handle workflow progression for "finalize" action ---
            if (action == "finalize")
            {
                // === CORRECTED APPROVAL CHAIN BUILDING LOGIC ===
                var approvalChain = new List<int>();

                // Build chain in correct hierarchical order
                if (evaluatedEmployee.SubUnitManagerHrCode.HasValue)
                    approvalChain.Add(evaluatedEmployee.SubUnitManagerHrCode.Value);
                if (evaluatedEmployee.UnitManagerHrCode.HasValue)
                    approvalChain.Add(evaluatedEmployee.UnitManagerHrCode.Value);
                if (evaluatedEmployee.DepartmentManagerHrCode.HasValue)
                    approvalChain.Add(evaluatedEmployee.DepartmentManagerHrCode.Value);
                if (evaluatedEmployee.TopLevelManagerHrCode.HasValue)
                    approvalChain.Add(evaluatedEmployee.TopLevelManagerHrCode.Value);
                if (evaluatedEmployee.SecondTopLevelManagerHrCode.HasValue)
                    approvalChain.Add(evaluatedEmployee.SecondTopLevelManagerHrCode.Value);

                // Remove duplicates while preserving order
                approvalChain = approvalChain.Distinct().ToList();

                // Debug information
               // System.Diagnostics.Debug.WriteLine($"UpdateEvaluation - Approval Chain for Employee {evaluatedEmployee.HrCode}: {string.Join(" -> ", approvalChain)}");
               // System.Diagnostics.Debug.WriteLine($"UpdateEvaluation - Current Approver: {currentApproverHrCode}, Index: {approvalChain.IndexOf(currentApproverHrCode)}");

                int currentApproverHrCode = recordsToUpdate.First().CurrentApproverHrCode;
                int currentIndex = approvalChain.IndexOf(currentApproverHrCode);

                if (currentIndex != -1 && currentIndex < approvalChain.Count - 1)
                {
                    nextApproverHrCode = approvalChain[currentIndex + 1];
                    finalStatus = (int)WorkflowStatus.InProgress;
                    successMessage = "Evaluation finalized and forwarded to the next manager successfully!";
                }
                else
                {
                    // No more managers in chain - evaluation is complete
                    finalStatus = (int)WorkflowStatus.Completed;
                    successMessage = "Evaluation finalized and completed!";

                    // CRITICAL: Set promotion approver if recommended for promotion
                    // Now using the UPDATED viewModel.RecommendToPromote value
                    if (viewModel.RecommendToPromote == 1)
                    {
                        foreach (var record in recordsToUpdate)
                        {
                            if (evaluatedEmployee.AdjustmentPromotionManagerHrCode.HasValue)
                            {
                                record.PromotionApproverHrCode = evaluatedEmployee.AdjustmentPromotionManagerHrCode.Value;
                                record.PromotionStatus = 0; // Pending

                                if (evaluatedEmployee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                {
                                    record.SecondPromotionApproverHrCode = evaluatedEmployee.SecondAdjustmentPromotionManagerHrCode.Value;
                                }
                            }
                            else
                            {
                                // **FIX: No promotion manager assigned, so auto-approve.**
                                record.PromotionStatus = 1; // 1 = Approved
                                record.PromotionDecisionDate = DateTime.UtcNow;
                                record.PromotionApproverHrCode = null;
                                record.SecondPromotionApproverHrCode = null;
                                record.PromotionDecisionBy = currentUserHrCode;
                            }
                        }
                    }

                    if (viewModel.SalaryAdjustment != SalaryAdjustmentOption.Nothing)
                    {
                        foreach (var record in recordsToUpdate)
                        {
                            if (evaluatedEmployee.AdjustmentPromotionManagerHrCode.HasValue)
                            {
                                record.SalaryAdjustmentApproverHrCode = evaluatedEmployee.AdjustmentPromotionManagerHrCode.Value;
                                record.SalaryAdjustmentStatus = 0; // Pending

                                if (evaluatedEmployee.SecondAdjustmentPromotionManagerHrCode.HasValue)
                                {
                                    record.SecondSalaryAdjustmentApproverHrCode = evaluatedEmployee.SecondAdjustmentPromotionManagerHrCode.Value;
                                }
                            }
                            else
                            {
                                // **FIX: No adjustment manager assigned, so auto-approve.**
                                record.SalaryAdjustmentStatus = 1; // 1 = Approved
                                record.SalaryAdjustmentDecisionDate = DateTime.UtcNow;
                                record.SalaryAdjustmentApproverHrCode = null;
                                record.SecondSalaryAdjustmentApproverHrCode = null;
                                record.SalaryAdjustmentDecisionBy = currentUserHrCode;
                            }
                        }
                    }
                }

                // Apply workflow status changes to all records
                foreach (var record in recordsToUpdate)
                {
                    record.CurrentApproverHrCode = nextApproverHrCode;
                    record.WorkflowStatus = finalStatus;
                    record.IsSubmitted = (finalStatus == (int)WorkflowStatus.Completed) ? 1 : 0;

                }
            }
            // For draft saves, workflow status remains unchanged

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = successMessage;

            return RedirectToAction("UpdateEvaluation", new { submissionIdentifier = viewModel.SubmissionIdentifier.Value });
        }

        private int? GetIntFromForm(int index, string propertyName)
        {
            var value = Request.Form[$"EvaluationItems[{index}].{propertyName}"].FirstOrDefault();
            return int.TryParse(value, out int result) ? (int?)result : null;
        }

        private async Task RepopulateDropdowns(FormReportViewModel viewModel)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode)) { return; }
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null) { return; }
            viewModel.IsUserAdmin = currentUser.IsAdmin;

            var departments = await _context.Employees.Where(e => !string.IsNullOrEmpty(e.Department)).Select(e => e.Department).Distinct().OrderBy(d => d).ToListAsync();
            viewModel.Departments = departments.Select(d => new SelectListItem { Value = d, Text = d, Selected = d == viewModel.SelectedDepartment }).ToList();

            if (!string.IsNullOrEmpty(viewModel.SelectedDepartment))
            {
                var units = await _context.Employees.Where(e => e.Department == viewModel.SelectedDepartment && !string.IsNullOrEmpty(e.Unit)).Select(e => e.Unit).Distinct().OrderBy(u => u).ToListAsync();
                viewModel.Units = units.Select(u => new SelectListItem { Value = u, Text = u, Selected = u == viewModel.SelectedUnit }).ToList();
            }

            if (!viewModel.Managers.Any() && viewModel.SelectedManagerId.HasValue)
            {
                var selectedManager = await _context.Employees
                   .Where(e => e.HrCode == viewModel.SelectedManagerId.Value)
                   .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName, Selected = true })
                   .FirstOrDefaultAsync();
                if (selectedManager != null) viewModel.Managers.Add(selectedManager);
            }
            if (!viewModel.Employees.Any() && viewModel.SelectedEmployeeId.HasValue)
            {
                var selectedEmployee = await _context.Employees
                    .Where(e => e.HrCode == viewModel.SelectedEmployeeId.Value)
                    .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName, Selected = true })
                    .FirstOrDefaultAsync();
                if (selectedEmployee != null) viewModel.Employees.Add(selectedEmployee);
            }
        }

        #region AJAX Methods
        public async Task<JsonResult> SearchManagers(string term)
        {
            var allManagerCodes = await _context.Employees
                .Select(e => e.DepartmentManagerHrCode).Union(_context.Employees.Select(e => e.UnitManagerHrCode))
                .Union(_context.Employees.Select(e => e.SubUnitManagerHrCode)).Union(_context.Employees.Select(e => e.TopLevelManagerHrCode)).Union(_context.Employees.Select(e => e.SecondTopLevelManagerHrCode))
                .Where(id => id.HasValue).Select(id => id.Value).Distinct().ToListAsync();

            var query = _context.Employees.Where(e => allManagerCodes.Contains(e.HrCode));

            if (!string.IsNullOrEmpty(term))
            {
                query = query.Where(e => EF.Functions.Like(e.FullName.ToUpper(), $"%{term.ToUpper()}%"));
            }

            var managers = await query
                .Select(e => new { id = e.HrCode, text = e.FullName + " (" + e.HrCode + ")" })
                .Take(20)
                .ToListAsync();

            return Json(new { results = managers });
        }

        [HttpGet]
        public async Task<JsonResult> GetUnits(string department, int? managerId)
        {
            if (string.IsNullOrEmpty(department))
            {
                return Json(new List<object>());
            }

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return Json(new { error = "Unauthorized" });
            }

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null)
            {
                return Json(new { error = "Unauthorized" });
            }

            // Determine which manager's employees to look for.
            // If the user is an admin and selected a manager, use that manager's ID.
            // Otherwise, use the logged-in user's ID.
            int effectiveManagerId = (currentUser.IsAdmin && managerId.HasValue) ? managerId.Value : currentUserHrCode;

            // Find all employees managed by the effective manager
            var managedEmployeesQuery = _context.Employees
                .Where(e => e.DepartmentManagerHrCode == effectiveManagerId ||
                            e.UnitManagerHrCode == effectiveManagerId ||
                            e.SubUnitManagerHrCode == effectiveManagerId ||
                            e.TopLevelManagerHrCode == effectiveManagerId ||
                            e.SecondTopLevelManagerHrCode == effectiveManagerId);

            // From that list of managed employees, find the distinct units within the selected department
            var unitsQuery = managedEmployeesQuery
                .Where(e => e.Department == department && !string.IsNullOrEmpty(e.Unit))
                .Select(e => e.Unit);

            var units = await unitsQuery
                .Distinct()
                .OrderBy(u => u)
                .Select(u => new { id = u, text = u })
                .ToListAsync();

            return Json(units);
        }

        public async Task<JsonResult> SearchEmployees(string department, string unit, string term, int showOnlyUnitManagers = 0)
        {
            if (string.IsNullOrEmpty(department) || string.IsNullOrEmpty(unit))
                return Json(new { results = new List<object>() });

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
                return Json(new { results = new List<object>() });

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null)
                return Json(new { results = new List<object>() });

            var query = _context.Employees.Where(e => e.Department == department && e.Unit == unit);

            // --- NEW: Filter for unit managers only if requested ---
            // Use 1 for true, 0 for false (Oracle doesn't support boolean)
            if (showOnlyUnitManagers == 1)
            {
                // Get all unit manager HR codes for this unit
                var unitManagerHrCodes = await _context.Employees
                    .Where(e => e.Department == department && e.Unit == unit && e.UnitManagerHrCode.HasValue)
                    .Select(e => e.UnitManagerHrCode.Value)
                    .Distinct()
                    .ToListAsync();

                query = query.Where(e => unitManagerHrCodes.Contains(e.HrCode));
            }

            if (!currentUser.IsAdmin)
            {
                query = query.Where(e =>
                    (e.DepartmentManagerHrCode == currentUserHrCode ||
                     e.UnitManagerHrCode == currentUserHrCode ||
                     e.SubUnitManagerHrCode == currentUserHrCode ||
                     e.TopLevelManagerHrCode == currentUserHrCode ||
                     e.SecondTopLevelManagerHrCode == currentUserHrCode) &&
                     e.HrCode != currentUserHrCode
                );
            }

            if (!string.IsNullOrEmpty(term))
            {
                query = query.Where(e => EF.Functions.Like(e.FullName.ToUpper(), $"%{term.ToUpper()}%"));
            }

            var employees = await query
                .Select(e => new { id = e.HrCode, text = e.FullName + " (" + e.HrCode + ")" })
                .Take(20)
                .ToListAsync();

            return Json(new { results = employees });
        }
        #endregion

        [HttpGet]
        public async Task<JsonResult> GetDepartmentsForManager(int managerId)
        {
            if (managerId == 0)
            {
                return Json(new List<object>());
            }

            var managedDepartments = await _context.Employees
                .Where(e => e.DepartmentManagerHrCode == managerId ||
                            e.UnitManagerHrCode == managerId ||
                            e.SubUnitManagerHrCode == managerId ||
                            e.TopLevelManagerHrCode == managerId ||               
                            e.SecondTopLevelManagerHrCode == managerId)
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .Select(d => new { id = d, text = d }) // Format for Select2
                .ToListAsync();

            return Json(managedDepartments);
        }



        // In EvaluationsController.cs, add this new method

        // In EvaluationsController.cs

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RollbackEvaluation(Guid submissionIdentifier)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            // Fetch all evaluation records for this submission
            var recordsToUpdate = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();

            if (!recordsToUpdate.Any())
            {
                TempData["ErrorMessage"] = "Evaluation not found.";
                return RedirectToAction("StartEvaluation");
            }

            var firstRecord = recordsToUpdate.First();

            // Security check: Ensure current user is the current approver
            if (firstRecord.CurrentApproverHrCode != currentUserHrCode)
            {
                TempData["ErrorMessage"] = "You are not the current approver for this evaluation.";
                return RedirectToAction("StartEvaluation");
            }

            var evaluatedEmployee = await _context.Employees
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);

            if (evaluatedEmployee == null)
            {
                TempData["ErrorMessage"] = "Employee not found.";
                return RedirectToAction("StartEvaluation");
            }

            // Build the approval chain from the employee's hierarchy
            // === CORRECTED APPROVAL CHAIN BUILDING LOGIC ===
            var approvalChain = new List<int>();

            // Build chain in correct hierarchical order
            if (evaluatedEmployee.SubUnitManagerHrCode.HasValue)
                approvalChain.Add(evaluatedEmployee.SubUnitManagerHrCode.Value);
            if (evaluatedEmployee.UnitManagerHrCode.HasValue)
                approvalChain.Add(evaluatedEmployee.UnitManagerHrCode.Value);
            if (evaluatedEmployee.DepartmentManagerHrCode.HasValue)
                approvalChain.Add(evaluatedEmployee.DepartmentManagerHrCode.Value);
            if (evaluatedEmployee.TopLevelManagerHrCode.HasValue)
                approvalChain.Add(evaluatedEmployee.TopLevelManagerHrCode.Value);
            if (evaluatedEmployee.SecondTopLevelManagerHrCode.HasValue)
                approvalChain.Add(evaluatedEmployee.SecondTopLevelManagerHrCode.Value);

            // Remove duplicates while preserving order
            approvalChain = approvalChain.Distinct().ToList();

            // Debug information
            //System.Diagnostics.Debug.WriteLine($"Rollback - Approval Chain for Employee {evaluatedEmployee.HrCode}: {string.Join(" -> ", approvalChain)}");
            //System.Diagnostics.Debug.WriteLine($"Rollback - Current Approver: {currentUserHrCode}, Index: {approvalChain.IndexOf(currentUserHrCode)}");
            // Find current user's position in the chain
            int currentIndex = approvalChain.IndexOf(currentUserHrCode);

            if (currentIndex <= 0)
            {
                TempData["ErrorMessage"] = "This is the first step in the approval process; the evaluation cannot be rolled back.";
                return RedirectToAction("StartEvaluation");
            }

            // Get the previous approver
            int previousApproverHrCode = approvalChain[currentIndex - 1];

            // Update all records with the previous approver
            foreach (var record in recordsToUpdate)
            {
                record.CurrentApproverHrCode = previousApproverHrCode;
                record.WorkflowStatus = (int)WorkflowStatus.InProgress;
                record.EvaluationDate = DateTime.UtcNow; // Update timestamp
            }


            var previousManager = await _context.Employees
    .AsNoTracking()
    .FirstOrDefaultAsync(e => e.HrCode == previousApproverHrCode);
            System.Diagnostics.Debug.WriteLine("Changes saved successfully");

            System.Diagnostics.Debug.WriteLine($"Rolling back from {currentUserHrCode} to {previousApproverHrCode} ({previousManager?.FullName})");
            System.Diagnostics.Debug.WriteLine($"Updating {recordsToUpdate.Count} records");
            // Save changes - no need for UpdateRange since entities are already tracked
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Evaluation has been successfully rolled back to the previous manager.";

            // CRITICAL: Redirect to StartEvaluation WITHOUT parameters
            // This prevents the page from trying to reload the same evaluation
            return RedirectToAction("StartEvaluation");
        }



        private async Task<IActionResult> LoadExistingEvaluation(FormReportViewModel viewModel, Guid submissionIdentifier, int currentUserHrCode, bool isUserAdmin)
        {
            var existingEvaluations = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();

            if (!existingEvaluations.Any())
            {
                return NotFound();
            }

            var firstRecord = existingEvaluations.First();
            var employee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == firstRecord.EmployeeHrCode);
            var initialEvaluator = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == firstRecord.EvaluatorHrCode);

            if (employee == null || initialEvaluator == null)
            {
                return NotFound();
            }

            //if (employee.Level == "Managerial" || employee.Level == "managerial")
            //{
            //    viewModel.ShowAdherenceSection = 0; // hide
            //    viewModel.ShowKpiScoreSection = 0; //same
            //}
            //else
            //{
            //    viewModel.ShowAdherenceSection = 1; // برضو هيبينها هنا
            //    viewModel.ShowKpiScoreSection = 1; //ههههههه

            //}

            // Populate basic info
            viewModel.SubmissionIdentifier = submissionIdentifier;
            viewModel.SelectedEmployeeId = employee.HrCode;
            viewModel.SelectedManagerId = initialEvaluator.HrCode;
            viewModel.SelectedDepartment = employee.Department;
            viewModel.SelectedUnit = employee.Unit;

            // Populate dropdowns
            viewModel.Managers.Add(new SelectListItem { Value = initialEvaluator.HrCode.ToString(), Text = initialEvaluator.FullName, Selected = true });
            viewModel.Employees.Add(new SelectListItem { Value = employee.HrCode.ToString(), Text = employee.FullName, Selected = true });

            var departments = await _context.Employees.Where(e => !string.IsNullOrEmpty(e.Department)).Select(e => e.Department).Distinct().OrderBy(d => d).ToListAsync();
            viewModel.Departments = departments.Select(d => new SelectListItem { Value = d, Text = d, Selected = d == employee.Department }).ToList();

            var units = await _context.Employees.Where(e => e.Department == employee.Department && !string.IsNullOrEmpty(e.Unit)).Select(e => e.Unit).Distinct().OrderBy(u => u).ToListAsync();
            viewModel.Units = units.Select(u => new SelectListItem { Value = u, Text = u, Selected = u == employee.Unit }).ToList();

            // Load employee details
            var subUnitManagerName = employee.SubUnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.SubUnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;
            var unitManagerName = employee.UnitManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.UnitManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;
            var departmentManagerName = employee.DepartmentManagerHrCode.HasValue ? await _context.Employees.Where(e => e.HrCode == employee.DepartmentManagerHrCode.Value).Select(e => e.FullName).FirstOrDefaultAsync() : null;

            viewModel.EmployeeDetails = new EmployeeInfo
            {
                EmployeeCode = employee.HrCode,
                Name = employee.FullName,
                StartingDate = employee.StartingDate,
                Sector = employee.Sector,
                Department = employee.Department,
                Unit = employee.Unit,
                Title = employee.Title,
                Level = employee.Level,
                DirectManager = !string.IsNullOrEmpty(subUnitManagerName) ? subUnitManagerName : unitManagerName,
                DepartmentManager = departmentManagerName
            };

            viewModel.BioData = await _context.BioData.AsNoTracking().FirstOrDefaultAsync(b => b.HrCode == employee.HrCode);
            viewModel.PriorAppraisal = await _context.PiriorAppresials.AsNoTracking().FirstOrDefaultAsync(p => p.HrCode == employee.HrCode);

            // Load evaluation items from existing evaluation
            foreach (var evaluation in existingEvaluations)
            {
                if (evaluation.ItemType == "Competency")
                {
                    var source = await _context.FormAssignments.Include(fa => fa.Question).FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId)
                              ?? await _context.Forms.Include(f => f.Question).Where(f => f.Id == evaluation.OriginalRecordId).Select(f => new FormAssignment { Question = f.Question, MaxScore = f.Score }).FirstOrDefaultAsync();
                    if (source?.Question != null)
                    {
                        viewModel.EvaluationItems.Add(new CompetencyItemViewModel
                        {
                            Id = evaluation.Id,
                            RecordId = evaluation.OriginalRecordId,
                            Competency = source.Question.Competency ?? "General",
                            QuestionText = source.Question.Definition,
                            MaxScore = source.MaxScore ?? 5,
                            Rating = evaluation.Rating,
                            Comment = evaluation.Comment
                        });
                    }
                }
                else if (evaluation.ItemType == "KPI")
                {
                    // --- MODIFIED BLOCK ---
                    if (viewModel.ShowAdherenceSection == 1 && evaluation.OriginalRecordId == -1)
                    {
                        var adherenceDefinition = await _context.Adherences.AsNoTracking().FirstOrDefaultAsync();
                        var currentAdherenceScore = await _context.AdherenceScores.AsNoTracking().FirstOrDefaultAsync(s => s.EmployeeHrCode == employee.HrCode);

                        if (adherenceDefinition != null)
                        {
                            viewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
                                Id = evaluation.Id,
                                RecordId = -1,
                                KpiText = adherenceDefinition.QuestionText,
                                ActualScore = currentAdherenceScore?.Score,
                                Comment = currentAdherenceScore?.Comment ?? "",
                                MinUnAcceptable = adherenceDefinition.MinUnAcceptable,
                                MaxUnAcceptable = adherenceDefinition.MaxUnAcceptable,
                                MinAcceptable = adherenceDefinition.MinAcceptable,
                                MaxAcceptable = adherenceDefinition.MaxAcceptable,
                                MinGood = adherenceDefinition.MinGood,
                                MaxGood = adherenceDefinition.MaxGood,
                                MinVGood = adherenceDefinition.MinVGood,
                                MaxVGood = adherenceDefinition.MaxVGood,
                                MinOutStanding = adherenceDefinition.MinOutStanding,
                                MaxOutStanding = adherenceDefinition.MaxOutStanding
                            });
                        }
                    }
                    else if (evaluation.OriginalRecordId > -1) // Check for non-adherence KPIs
                    {
                        var assignmentSource = await _context.FormAssignments.Include(fa => fa.Kpi).FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);
                        if (assignmentSource?.Kpi != null)
                        {
                            viewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
                                Id = evaluation.Id,
                                RecordId = evaluation.OriginalRecordId,
                                KpiText = assignmentSource.Kpi.Kbis,
                                ActualScore = evaluation.ActualScore,
                                Comment = evaluation.Comment,
                                MinUnAcceptable = assignmentSource.Kpi.MinUnAcceptable,
                                MaxUnAcceptable = assignmentSource.Kpi.MaxUnAcceptable,
                                MinAcceptable = assignmentSource.Kpi.MinAcceptable,
                                MaxAcceptable = assignmentSource.Kpi.MaxAcceptable,
                                MinGood = assignmentSource.Kpi.MinGood,
                                MaxGood = assignmentSource.Kpi.MaxGood,
                                MinVGood = assignmentSource.Kpi.MinVGood,
                                MaxVGood = assignmentSource.Kpi.MaxVGood,
                                MinOutStanding = assignmentSource.Kpi.MinOutStanding,
                                MaxOutStanding = assignmentSource.Kpi.MaxOutStanding
                            });
                        }
                    }
                }
            }

            // Load summary data from first record
            viewModel.RecommendToPromote = firstRecord.RecommendToPromote;
            viewModel.PromotionJustification = firstRecord.PromotionJustification;
            viewModel.PlansAchieved = firstRecord.PlansAchieved;
            viewModel.PlansImprovement = firstRecord.PlansImprovement;
            viewModel.Recommomendations = firstRecord.Recommomendations;
            viewModel.SalaryAdjustment = firstRecord.SalaryAdjustment;

            return View("StartEvaluation", viewModel);
        }


        [HttpGet]
        public async Task<JsonResult> GetUnitManager(string unit)
        {
            if (string.IsNullOrEmpty(unit))
                return Json(new { error = "Unit is required" });

            try
            {
                var unitManager = await _context.Employees
                    .Where(e => e.Unit == unit && e.UnitManagerHrCode != null)
                    .Select(e => new
                    {
                        id = e.UnitManagerHrCode.Value,
                        text = e.FullName + " (Unit Manager)"
                    })
                    .FirstOrDefaultAsync();

                if (unitManager != null)
                {
                    return Json(unitManager);
                }

                // If no unit manager found, return empty
                return Json(new { });
            }
            catch (Exception ex)
            {
                return Json(new { error = "Error fetching unit manager: " + ex.Message });
            }
        }


        // In emp_demo5/Controllers/EvaluationsController.cs, preferably within the #region AJAX Methods

        [HttpGet]
        public async Task<JsonResult> SearchDepartmentManagers(string department, string term)
        {
            if (string.IsNullOrEmpty(department))
            {
                return Json(new { results = new List<object>() });
            }

            // Find the HrCode of the department manager for the specified department.
            var deptManagerHrCode = await _context.Employees
                .Where(e => e.Department == department && e.DepartmentManagerHrCode.HasValue)
                .Select(e => e.DepartmentManagerHrCode)
                .FirstOrDefaultAsync();

            if (!deptManagerHrCode.HasValue || deptManagerHrCode.Value == 0)
            {
                return Json(new { results = new List<object>() });
            }

            // Now, find the employee who is the department manager.
            var query = _context.Employees.Where(e => e.HrCode == deptManagerHrCode.Value);

            // Optional: filter by search term if provided
            if (!string.IsNullOrEmpty(term))
            {
                query = query.Where(e => EF.Functions.Like(e.FullName.ToUpper(), $"%{term.ToUpper()}%"));
            }

            var departmentManagers = await query
                .Select(e => new { id = e.HrCode, text = e.FullName + " (" + e.HrCode + ")" })
                .ToListAsync();

            return Json(new { results = departmentManagers });
        }
        [HttpGet]
        public async Task<JsonResult> GetDepartmentManager(string department)
        {
            if (string.IsNullOrEmpty(department))
            {
                return Json(new { error = "A department must be selected." });
            }

            var deptManagerHrCode = await _context.Employees
                .Where(e => e.Department == department && e.DepartmentManagerHrCode.HasValue)
                .Select(e => e.DepartmentManagerHrCode)
                .FirstOrDefaultAsync();

            if (!deptManagerHrCode.HasValue || deptManagerHrCode.Value == 0)
            {
                return Json(new { error = "No department manager found for the selected department." });
            }

            var manager = await _context.Employees
                .Where(e => e.HrCode == deptManagerHrCode.Value)
                .Select(e => new { id = e.HrCode, text = e.FullName })
                .FirstOrDefaultAsync();

            if (manager == null)
            {
                return Json(new { error = "Department manager record could not be found." });
            }

            return Json(manager);
        }

        #region Delete Evaluations

        [HttpGet]
        [Authorize(Policy = "HasControllerAccess")]
        public async Task<IActionResult> Delete()
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            // Security Check: Only administrators can access this page.
            if (currentUser == null || !currentUser.IsAdmin)
            {
                return Forbid();
            }

            return View(new DeleteEvaluationViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "HasControllerAccess")]
        public async Task<IActionResult> Delete(DeleteEvaluationViewModel viewModel)
        {
            // Security Check: Re-verify user is an admin before processing.
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }
            var currentUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);
            if (currentUser == null || !currentUser.IsAdmin)
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(viewModel.EmployeeHrCodes))
            {
                ModelState.AddModelError("EmployeeHrCodes", "Please enter at least one employee HR code.");
                return View(viewModel);
            }

            // Parse the input string into a distinct list of integer HR codes.
            // This handles codes separated by commas, spaces, or new lines.
            var hrCodesToDelete = viewModel.EmployeeHrCodes
                .Split(new char[] { ',', ';', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(codeStr => int.TryParse(codeStr.Trim(), out int hrCode) ? hrCode : (int?)null)
                .Where(hrCode => hrCode.HasValue)
                .Select(hrCode => hrCode.Value)
                .Distinct()
                .ToList();

            if (!hrCodesToDelete.Any())
            {
                ModelState.AddModelError("EmployeeHrCodes", "No valid numeric HR codes were found in the input.");
                return View(viewModel);
            }

            // Find all evaluation records for the specified employees.
            var evaluationsToDelete = await _context.Evaluations
                .Where(e => hrCodesToDelete.Contains(e.EmployeeHrCode))
                .ToListAsync();

            if (!evaluationsToDelete.Any())
            {
                TempData["InfoMessage"] = "No evaluation records were found for the specified employee(s). No data was deleted.";
                return RedirectToAction("Delete");
            }

            int recordCount = evaluationsToDelete.Count;
            int employeeCount = evaluationsToDelete.Select(e => e.EmployeeHrCode).Distinct().Count();

            // Remove the found records from the database.
            _context.Evaluations.RemoveRange(evaluationsToDelete);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Successfully deleted {recordCount} evaluation record(s) for {employeeCount} employee(s).";
            return RedirectToAction("Delete");
        }

        #endregion




        [HttpGet]
        public async Task<JsonResult> GlobalSearchEmployee(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return Json(new { results = new List<object>() });
            }

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return Json(new { error = "Unauthorized" });
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null)
            {
                return Json(new { error = "Unauthorized" });
            }

            IQueryable<Employee> query;

            // If admin, search all employees
            if (currentUser.IsAdmin)
            {
                query = _context.Employees.AsQueryable();
            }
            else
            {
                // For non-admin users, only search employees they manage
                query = _context.Employees.Where(e =>
                    e.DepartmentManagerHrCode == currentUserHrCode ||
                    e.UnitManagerHrCode == currentUserHrCode ||
                    e.SubUnitManagerHrCode == currentUserHrCode ||
                    e.TopLevelManagerHrCode == currentUserHrCode
                );
            }

            // Search by name or HR code
            var searchTerm = term.Trim().ToUpper();

            // Try to parse as integer for HR code search
            if (int.TryParse(term.Trim(), out int hrCodeSearch))
            {
                // If the input is a number, search by HR code OR by name (in case the name contains numbers)
                query = query.Where(e =>
                    e.HrCode == hrCodeSearch ||
                    e.HrCode.ToString().Contains(term.Trim()) ||
                    EF.Functions.Like(e.FullName.ToUpper(), $"%{searchTerm}%")
                );
            }
            else
            {
                // If the input is text, also check if HR code contains the text (partial match)
                query = query.Where(e =>
                    EF.Functions.Like(e.FullName.ToUpper(), $"%{searchTerm}%") ||
                    EF.Functions.Like(e.HrCode.ToString(), $"%{term.Trim()}%")
                );
            }

            var employees = await query
                .OrderBy(e => e.FullName)
                .Select(e => new
                {
                    hrCode = e.HrCode,
                    fullName = e.FullName,
                    department = e.Department,
                    unit = e.Unit,
                    title = e.Title,
                    // Include manager hierarchy for admin navigation
                    subUnitManagerHrCode = e.SubUnitManagerHrCode,
                    unitManagerHrCode = e.UnitManagerHrCode,
                    departmentManagerHrCode = e.DepartmentManagerHrCode,
                    topLevelManagerHrCode = e.TopLevelManagerHrCode,
                    // Include manager info for display
                    text = e.FullName + " (" + e.HrCode + ") - " + e.Department + " / " + e.Unit
                })
                .Take(20)
                .ToListAsync();

            return Json(new { results = employees });
        }
    }

}