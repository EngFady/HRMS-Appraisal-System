using emp_demo5.Data;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using emp_demo5.Models;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class EmpConfirmController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EmpConfirmController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(Guid? submissionIdentifier)
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return Unauthorized("User HR Code not found in claims.");
            }

            var currentUser = await _context.Users
                .AsNoTracking()
                .Include(u => u.Employee) // Eager load employee details for their name
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null)
            {
                return Unauthorized("User not found in the database.");
            }

            var viewModel = new EmpConfirmationViewModel
            {
                IsUserAdmin = currentUser.IsAdmin,
                EmployeeName = currentUser.Employee?.FullName ?? "Employee"
            };

            if (currentUser.IsAdmin)
            {
                // --- Admin Path ---
                viewModel.Status = ConfirmationStatus.SelectEvaluation;
                await PopulateAdminDropdown(viewModel);
                if (submissionIdentifier.HasValue)
                {
                    await LoadEvaluationDetails(viewModel, submissionIdentifier.Value);
                }
            }
            // Around line 46 in EmpConfirmController.cs

            else
            {
                // --- Employee Path ---
                Guid? identifierToLoad = submissionIdentifier;

                // If no identifier is passed in the URL (e.g., user is navigating directly to the page),
                // try to find the latest evaluation that is ready for their confirmation.
                if (!identifierToLoad.HasValue)
                {
                    var pendingEvaluation = await _context.Evaluations
                        .AsNoTracking()
                        .Where(e => e.EmployeeHrCode == currentUserHrCode && e.IsConfirmed == 0)
                        .OrderByDescending(e => e.EvaluationDate)
                        .FirstOrDefaultAsync();

                    if (pendingEvaluation != null)
                    {
                        // Check if the pending evaluation is actually ready to be viewed and confirmed.
                        bool isWorkflowComplete = pendingEvaluation.WorkflowStatus == (int)WorkflowStatus.Completed;
                        bool isPromotionRequestComplete = pendingEvaluation.RecommendToPromote == 0 || (pendingEvaluation.RecommendToPromote == 1 && pendingEvaluation.PromotionStatus != 0);
                        bool isSalaryAdjustmentRequestComplete = pendingEvaluation.SalaryAdjustment == SalaryAdjustmentOption.Nothing || (pendingEvaluation.SalaryAdjustment != SalaryAdjustmentOption.Nothing && pendingEvaluation.SalaryAdjustmentStatus != 0);

                        if (isWorkflowComplete && isPromotionRequestComplete && isSalaryAdjustmentRequestComplete)
                        {
                            identifierToLoad = pendingEvaluation.SubmissionIdentifier;
                        }
                    }
                }

                // If we have an identifier to load (either from the URL or from the check above), display it.
                if (identifierToLoad.HasValue)
                {
                    await LoadEvaluationDetails(viewModel, identifierToLoad.Value);

                    // Security check: ensure the loaded evaluation belongs to the current user and wasn't manually entered in the URL.
                    if (viewModel.EvaluationDetails != null && viewModel.EvaluationDetails.EmployeeDetails.EmployeeCode == currentUserHrCode)
                    {
                        viewModel.Status = ConfirmationStatus.EvaluationReady;
                    }
                    else
                    {
                        // The requested evaluation does not belong to this user, show the pending page.
                        viewModel.EvaluationDetails = null; // Clear any loaded data.
                        viewModel.Status = ConfirmationStatus.NoEvaluationPending;
                    }
                }
                else
                {
                    // No specific evaluation was requested via URL, and no pending evaluations were found.
                    viewModel.Status = ConfirmationStatus.NoEvaluationPending;
                }
            }

            return View(viewModel);
        }

        private async Task PopulateAdminDropdown(EmpConfirmationViewModel viewModel)
        {
            var pendingSubmissions = await _context.Evaluations
                .Where(e => e.IsSubmitted == 1 && e.IsConfirmed == 0)
                .Select(e => new { e.SubmissionIdentifier, e.EmployeeHrCode, e.EvaluationDate })
                .Distinct()
                .OrderByDescending(e => e.EvaluationDate)
                .ToListAsync();

            var employeeIds = pendingSubmissions.Select(p => p.EmployeeHrCode).Distinct();
            var employees = await _context.Employees
                .AsNoTracking()
                .Where(e => employeeIds.Contains(e.HrCode))
                .ToDictionaryAsync(e => e.HrCode, e => e.FullName);

            foreach (var submission in pendingSubmissions)
            {
                if (employees.TryGetValue(submission.EmployeeHrCode, out var employeeName))
                {
                    viewModel.PendingEvaluations.Add(new SelectListItem
                    {
                        Value = submission.SubmissionIdentifier.ToString(),
                        Text = $"{employeeName} - {submission.EvaluationDate:dd-MMM-yyyy}"
                    });
                }
            }
            viewModel.PendingEvaluations = viewModel.PendingEvaluations.GroupBy(x => x.Value).Select(x => x.First()).ToList();
        }

        private async Task LoadEvaluationDetails(EmpConfirmationViewModel viewModel, Guid identifier)
        {
            viewModel.SelectedSubmissionId = identifier;
            var existingEvaluations = await _context.Evaluations
                .AsNoTracking()
                .Where(e => e.SubmissionIdentifier == identifier)
                .ToListAsync();

            if (!existingEvaluations.Any()) return;

            var recordWithSummaryData = existingEvaluations.FirstOrDefault(e =>
                !string.IsNullOrEmpty(e.PlansAchieved) || !string.IsNullOrEmpty(e.PromotionJustification))
                ?? existingEvaluations.First();

            var employee = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.HrCode == recordWithSummaryData.EmployeeHrCode);
            if (employee == null) return;

            var bioData = await _context.BioData.AsNoTracking().FirstOrDefaultAsync(b => b.HrCode == employee.HrCode);
            var priorAppraisal = await _context.PiriorAppresials.AsNoTracking().FirstOrDefaultAsync(p => p.HrCode == employee.HrCode);

            var subUnitManagerName = employee.SubUnitManagerHrCode.HasValue ? (await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == employee.SubUnitManagerHrCode.Value))?.FullName : null;
            var unitManagerName = employee.UnitManagerHrCode.HasValue ? (await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == employee.UnitManagerHrCode.Value))?.FullName : null;
            var departmentManagerName = employee.DepartmentManagerHrCode.HasValue ? (await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == employee.DepartmentManagerHrCode.Value))?.FullName : null;

            var detailsViewModel = new FormReportViewModel
            {
                SubmissionIdentifier = identifier,
                IsConfirmed = recordWithSummaryData.IsConfirmed == 1,
                RecommendToPromote = recordWithSummaryData.RecommendToPromote,
                PlansAchieved = recordWithSummaryData.PlansAchieved,
                PlansImprovement = recordWithSummaryData.PlansImprovement,
                Recommomendations = recordWithSummaryData.Recommomendations,
                //OtherRecommendations = recordWithSummaryData.OtherRecommendations,
                SalaryAdjustment = recordWithSummaryData.SalaryAdjustment,
                PromotionJustification = recordWithSummaryData.PromotionJustification,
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
                    DirectManager = !string.IsNullOrEmpty(subUnitManagerName) ? subUnitManagerName : unitManagerName,
                    DepartmentManager = departmentManagerName
                },
                BioData = bioData,
                PriorAppraisal = priorAppraisal,
                EvaluationItems = new System.Collections.Generic.List<EvaluationItemViewModel>()
            };

            var adherenceDefinition = await _context.Adherences.AsNoTracking().FirstOrDefaultAsync();

            // --- START: CORRECTED DUAL-SYSTEM LOGIC ---
            foreach (var evaluation in existingEvaluations)
            {
                if (evaluation.ItemType == "Competency")
                {
                    var assignmentSource = await _context.FormAssignments.Include(fa => fa.Question)
                        .AsNoTracking().FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);

                    if (assignmentSource?.Question != null)
                    {
                        detailsViewModel.EvaluationItems.Add(new CompetencyItemViewModel
                        {
                            RecordId = evaluation.OriginalRecordId,
                            Competency = assignmentSource.Question.Competency ?? "General",
                            QuestionText = assignmentSource.Question.Definition,
                            MaxScore = assignmentSource.MaxScore ?? 5,
                            Rating = evaluation.Rating,
                            Comment = evaluation.Comment
                        });
                    }
                    else // Fallback for Competency from old system
                    {
                        var formSource = await _context.Forms.Include(f => f.Question)
                            .AsNoTracking().FirstOrDefaultAsync(f => f.Id == evaluation.OriginalRecordId);
                        if (formSource?.Question != null)
                        {
                            detailsViewModel.EvaluationItems.Add(new CompetencyItemViewModel
                            {
                                RecordId = evaluation.OriginalRecordId,
                                Competency = formSource.Question.Competency ?? "General",
                                QuestionText = formSource.Question.Definition ?? "N/A",
                                MaxScore = formSource.Score,
                                Rating = evaluation.Rating,
                                Comment = evaluation.Comment
                            });
                        }
                    }
                }
                else if (evaluation.ItemType == "KPI")
                {
                    if (evaluation.OriginalRecordId == -1) // Adherence KPI
                    {
                        var liveAdherenceScore = await _context.AdherenceScores.AsNoTracking()
                            .FirstOrDefaultAsync(s => s.EmployeeHrCode == evaluation.EmployeeHrCode);
                        if (adherenceDefinition != null)
                        {
                            detailsViewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
                                RecordId = evaluation.OriginalRecordId,
                                KpiText = adherenceDefinition.QuestionText,
                                ActualScore = liveAdherenceScore?.Score,
                                Comment = liveAdherenceScore?.Comment,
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
                    else // Regular KPIs
                    {
                        var assignmentSource = await _context.FormAssignments.Include(fa => fa.Kpi)
                            .AsNoTracking().FirstOrDefaultAsync(fa => fa.Id == evaluation.OriginalRecordId);

                        if (assignmentSource?.Kpi != null)
                        {
                            detailsViewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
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
                        else // Fallback for KPI from old system
                        {
                            var kpiFormSource = await _context.KpiForms
                                .AsNoTracking().FirstOrDefaultAsync(f => f.Id == evaluation.OriginalRecordId);
                            if (kpiFormSource != null)
                            {
                                detailsViewModel.EvaluationItems.Add(new KpiItemViewModel
                                {
                                    RecordId = evaluation.OriginalRecordId,
                                    KpiText = kpiFormSource.KpiText,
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
            // --- END: CORRECTED DUAL-SYSTEM LOGIC ---

            viewModel.EvaluationDetails = detailsViewModel;
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(Guid submissionIdentifier)
        {
            if (submissionIdentifier == Guid.Empty)
            {
                return BadRequest();
            }

            var evaluationsToUpdate = await _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToListAsync();

            if (!evaluationsToUpdate.Any())
            {
                return NotFound();
            }

            foreach (var evaluation in evaluationsToUpdate)
            {
                evaluation.IsConfirmed = 1; // 1 for true
                evaluation.ConfirmationDate = DateTime.UtcNow;
            }

            // Around line 301 in EmpConfirmController.cs

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Evaluation confirmed successfully!";
            // CRITICAL CHANGE: Redirect back to the same evaluation to show its confirmed status.
            return RedirectToAction("Index", new { submissionIdentifier = submissionIdentifier });
        }
    }
}