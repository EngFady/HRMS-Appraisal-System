using Accord.Statistics.Kernels;
using ClosedXML.Excel;
using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using MathNet.Numerics.Distributions;
using MathNet.Numerics.Statistics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks; // --- ADDED --- for async operations

namespace emp_demo5.Controllers
{
    public class HrTrackingController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HrTrackingController(ApplicationDbContext context)
        {
            _context = context;
        }

        private class EmployeeScoreBreakdown
        {
            public int CompetencyScore { get; set; }
            public int KpiScore { get; set; }
            public int AdherenceScore { get; set; }
            public int OverallScore => CompetencyScore + KpiScore + AdherenceScore;
        }

        private class EmployeeReportData
        {
            public EmployeeScoreBreakdown Scores { get; set; }
            public Evaluation LatestEvaluation { get; set; }
        }

        // --- MODIFIED --- Made async and added company filter
        public async Task<IActionResult> Index(string company = null)
        {
            var viewModel = new HrTrackingDashboardViewModel
            {
                DepartmentStatuses = new List<DepartmentStatus>(),
                DepartmentFormCounts = new Dictionary<string, int>(),
                DepartmentAverageScores = new Dictionary<string, double>(),
                SelectedCompany = company // --- ADDED ---
            };

            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsNoTracking();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            // Get a list of all employee HR codes for the selected company
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            // --- MODIFIED --- Filter TotalEmployees by company
            viewModel.TotalEmployees = companyEmployeeHrCodes.Count;

            // --- MODIFIED --- Filter evaluations by companyEmployeeHrCodes
            var evaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // ADDED filter
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var submittedHrCodes = evaluations
                .Where(e => e != null && e.IsSubmitted == 1)
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToList();

            // --- MODIFIED --- Filter hrCodesWithForms by company
            var hrCodesWithOldForms = _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(f.EmployeeHrCode.Value)) // MODIFIED
                .Select(f => f.EmployeeHrCode.Value)
                .Union(_context.KpiForms.Where(k => k.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(k.EmployeeHrCode.Value)).Select(k => k.EmployeeHrCode.Value)); // MODIFIED

            var hrCodesWithForms = hrCodesWithOldForms
                .Union(_context.FormAssignments
                    .Where(fa => companyEmployeeHrCodes.Contains(fa.EmployeeHrCode)) // MODIFIED
                    .Select(fa => fa.EmployeeHrCode))
                .Distinct()
                .ToList();

            // --- MODIFIED --- These counts are now correct because the base 'evaluations' list is filtered
            viewModel.NotSubmittedCount = hrCodesWithForms.Except(submittedHrCodes).Count();

            // ADDED: Local function to define the new "fully confirmed" logic.
            bool isFullyConfirmed(Evaluation e)
            {
                if (e == null) return false;
                return e.IsSubmitted == 1 &&
                       e.IsConfirmed == 1 &&
                       (e.RecommendToPromote == 0 || e.PromotionStatus == 1) && // Promotion must be approved if recommended
                       (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1); // Salary adjustment must be approved if recommended
            }

            // CHANGED: Update counter logic to use the new definition of "confirmed".
            viewModel.SubmittedAndConfirmedCount = evaluations.Count(isFullyConfirmed);
            int totalSubmittedCount = evaluations.Count(e => e != null && e.IsSubmitted == 1);
            viewModel.SubmittedNotConfirmedCount = totalSubmittedCount - viewModel.SubmittedAndConfirmedCount;

            viewModel.RecommendedForPromotionCount = evaluations.Count(e => e != null && e.RecommendToPromote == 1 && e.PromotionStatus == 1);
            viewModel.SalaryAdjustmentRequestedCount = evaluations.Count(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 1);
            viewModel.PendingPromotionCount = evaluations.Count(e => e != null && e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0);
            viewModel.PendingSalaryAdjustmentCount = evaluations.Count(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0);
            viewModel.RejectedPromotionCount = evaluations.Count(e => e != null && e.PromotionStatus == 2); // 2 = Rejected
            viewModel.RejectedSalaryAdjustmentCount = evaluations.Count(e => e != null && e.SalaryAdjustmentStatus == 2); // 2 = Rejected
            viewModel.NotRecommendedForPromotionCount = evaluations.Count(e => e != null && e.RecommendToPromote == 0);
            // --- END ---

            if (viewModel.TotalEmployees > 0)
            {
                viewModel.OverallCompletionPercentage = Math.Round((double)totalSubmittedCount / viewModel.TotalEmployees * 100, 2);
            }
            else
            {
                viewModel.OverallCompletionPercentage = 0;
            }

            viewModel.EmployeesWithoutFormsCount = viewModel.TotalEmployees - hrCodesWithForms.Count();

            // --- MODIFIED --- Filter departmentScores query
            var departmentScores = _context.Evaluations
                .Where(e => e.IsSubmitted == 1 && (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1)
                && companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // ADDED filter
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => new {
                    HrCode = g.Key,
                    TotalScore = g.Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0))
                })
                .Join(employeeQuery, // MODIFIED: Join against filtered employeeQuery
                      scoreInfo => scoreInfo.HrCode,
                      employee => employee.HrCode,
                      (scoreInfo, employee) => new { employee.Department, scoreInfo.TotalScore }
                )
                .Where(x => !string.IsNullOrEmpty(x.Department))
                .GroupBy(x => x.Department)
                .Select(g => new {
                    DepartmentName = g.Key,
                    AverageScore = g.Average(x => x.TotalScore)
                })
                .OrderBy(x => x.DepartmentName)
                .ToDictionary(x => x.DepartmentName, x => Math.Round(x.AverageScore, 2));

            viewModel.DepartmentAverageScores = departmentScores;

            // --- MODIFIED --- Filter allSubmittedEvaluations query
            var allSubmittedEvaluations = _context.Evaluations
                .Where(e => e.IsSubmitted == 1 && companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // ADDED filter
                .ToList();

            var totalUniqueSubmittedEmployees = allSubmittedEvaluations
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .Count();

            // --- MODIFIED --- This logic is now correct as it's based on filtered data
            if (totalUniqueSubmittedEmployees > 0)
            {
                var totalCompetency = allSubmittedEvaluations.Where(i => i.ItemType == "Competency").Sum(i => i.Rating ?? 0);
                var totalKpi = allSubmittedEvaluations.Where(i => i.ItemType == "KPI" && i.OriginalRecordId != -1).Sum(i => i.ActualScore ?? 0);
                var totalAdherence = allSubmittedEvaluations.Where(i => i.ItemType == "KPI" && i.OriginalRecordId == -1).Sum(i => i.ActualScore ?? 0);

                viewModel.CompanyAverages = new CompanyScoreAverages
                {
                    AverageCompetencyScore = Math.Round((double)totalCompetency / totalUniqueSubmittedEmployees, 2),
                    AverageKpiScore = Math.Round((double)totalKpi / totalUniqueSubmittedEmployees, 2),
                    AverageAdherenceScore = Math.Round((double)totalAdherence / totalUniqueSubmittedEmployees, 2)
                };
            }

            // --- MODIFIED --- Filter departments list
            var departments = await employeeQuery
                .Select(e => e.Department)
                .Distinct()
                .ToListAsync();

            foreach (var dept in departments)
            {
                if (string.IsNullOrEmpty(dept)) continue;

                // --- MODIFIED --- Filter deptEmployeeHrCodes
                var deptEmployeeHrCodes = await employeeQuery
                    .Where(e => e.Department == dept)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                var deptHrCodesWithForms = hrCodesWithForms.Intersect(deptEmployeeHrCodes).ToList();
                var deptSubmittedHrCodes = submittedHrCodes.Intersect(deptEmployeeHrCodes).ToList();
                var deptNotSubmittedCount = deptHrCodesWithForms.Except(deptSubmittedHrCodes).Count();

                // --- MODIFIED --- This is now correct as 'evaluations' is pre-filtered
                var deptEvaluations = evaluations
                    .Where(e => e != null && deptEmployeeHrCodes.Contains(e.EmployeeHrCode))
                    .ToList();

                // CHANGED: Department status breakdown now uses the new "fully confirmed" logic.
                var deptSubmittedConfirmedCount = deptEvaluations.Count(isFullyConfirmed);
                var deptTotalSubmitted = deptEvaluations.Count(e => e.IsSubmitted == 1);

                viewModel.DepartmentStatuses.Add(new DepartmentStatus
                {
                    DepartmentName = dept,
                    NotSubmittedCount = deptNotSubmittedCount,
                    SubmittedNotConfirmedCount = deptTotalSubmitted - deptSubmittedConfirmedCount,
                    SubmittedConfirmedCount = deptSubmittedConfirmedCount
                });
            }

            foreach (var dept in departments)
            {
                if (string.IsNullOrEmpty(dept)) continue;

                // --- MODIFIED --- Filter form count queries
                var competencyFormEmployees = _context.Forms
                    .Where(f => f.DepartmentName == dept && f.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(f.EmployeeHrCode.Value)) // MODIFIED
                    .Select(f => f.EmployeeHrCode.Value);

                var kpiFormEmployees = _context.KpiForms
                    .Where(k => k.DepartmentName == dept && k.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(k.EmployeeHrCode.Value)) // MODIFIED
                    .Select(k => k.EmployeeHrCode.Value);

                var totalUniqueEmployeesWithForms = competencyFormEmployees.Union(kpiFormEmployees).Distinct().Count();
                viewModel.DepartmentFormCounts.Add(dept, totalUniqueEmployeesWithForms);
            }

            // --- MODIFIED --- This is correct as 'evaluations' is pre-filtered
            var promotionTenureData = evaluations
                 .Where(e => e != null && e.IsSubmitted == 1)
                 .Join(
                     employeeQuery.Where(emp => emp.StartingDate != default && !string.IsNullOrEmpty(emp.Level)), // MODIFIED: Use filtered employeeQuery
                     eval => eval.EmployeeHrCode,
                     emp => emp.HrCode,
                     (eval, emp) => new
                     {
                         emp.StartingDate,
                         emp.Level,
                         emp.FullName,
                         eval.RecommendToPromote
                     })
                 .ToList();

            var allPoints = new List<PromotionScatterPoint>();
            foreach (var item in promotionTenureData)
            {
                double actualYearsOfService = (DateTime.Now - item.StartingDate).TotalDays / 365.25;
                double expectedYears = GetExpectedYearsForLevel(item.Level);
                double readinessScore = (expectedYears > 0) ? actualYearsOfService / expectedYears : 0;

                allPoints.Add(new PromotionScatterPoint
                {
                    x = Math.Round(readinessScore, 2),
                    y = item.RecommendToPromote,
                    employeeName = item.FullName,
                    Level = item.Level
                });
            }

            viewModel.TenureDataByLevel = allPoints
                .GroupBy(p => p.Level)
                .ToDictionary(g => g.Key, g => g.ToList());

            // --- MODIFIED --- This is correct as 'evaluations' is pre-filtered
            //var submissionIdentifiers = evaluations.Where(isFullyConfirmed).Select(e => e.SubmissionIdentifier).ToList();
            var submissionIdentifiers = evaluations
                .Where(e => e != null && e.IsSubmitted == 1 && !isFullyConfirmed(e))
                .Select(e => e.SubmissionIdentifier)
                .ToList();
            var allEvaluationItemsForBio = _context.Evaluations.Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier)).ToList();

            // --- MODIFIED --- Filter bioDataRecords
            var bioDataRecords = _context.BioData.AsNoTracking()
                .Where(b => companyEmployeeHrCodes.Contains(b.HrCode)) // ADDED filter
                .ToList();

            // --- MODIFIED --- This is correct as 'allEvaluationItemsForBio' is pre-filtered
            var employeeScores = allEvaluationItemsForBio
                .GroupBy(item => item.EmployeeHrCode)
                .Select(g => new EmployeeScores
                {
                    HrCode = g.Key,
                    CompetencyScore = g.Where(i => i.ItemType == "Competency").Sum(i => i.Rating ?? 0),
                    KpiScore = g.Where(i => i.ItemType == "KPI" && i.OriginalRecordId != -1).Sum(i => i.ActualScore ?? 0),
                    AdherenceScore = g.Where(i => i.ItemType == "KPI" && i.OriginalRecordId == -1).Sum(i => i.ActualScore ?? 0)
                })
                .ToList();

            var combinedData = employeeScores
                .Join(bioDataRecords, s => s.HrCode, b => b.HrCode, (s, b) => new EmployeeWorkStyleData { Score = s, Bio = b })
                .ToList();

            var wfhDominant = new List<EmployeeWorkStyleData>();
            var wfoDominant = new List<EmployeeWorkStyleData>();
            var fullOffice = new List<EmployeeWorkStyleData>();

            foreach (var item in combinedData)
            {
                if (item.Bio.WorkingFromOffice >= 100) { fullOffice.Add(item); }
                else if (item.Bio.WorkingFromHome > item.Bio.WorkingFromOffice) { wfhDominant.Add(item); }
                else if (item.Bio.WorkingFromOffice > item.Bio.WorkingFromHome) { wfoDominant.Add(item); }
            }

            var categories = new[]
            {
                new { Label = "WFH-Dominant", Data = wfhDominant },
                new { Label = "WFO-Dominant", Data = wfoDominant },
                new { Label = "100% Office", Data = fullOffice }
            };

            // --- MODIFIED --- All this chart logic is correct as it's based on filtered data
            foreach (var category in categories)
            {
                viewModel.WorkStyleScoreCompositionChart.Labels.Add(category.Label);
                viewModel.WorkStyleScoreCompositionChart.MedianCompetencyScores.Add(CalculateMedian(category.Data.Select(d => d.Score.CompetencyScore)));
                viewModel.WorkStyleScoreCompositionChart.MedianKpiScores.Add(CalculateMedian(category.Data.Select(d => d.Score.KpiScore)));
                viewModel.WorkStyleScoreCompositionChart.MedianAdherenceScores.Add(CalculateMedian(category.Data.Select(d => d.Score.AdherenceScore)));
                viewModel.WorkStyleCocktailChart.Labels.Add(category.Label);
                viewModel.WorkStyleCocktailChart.EmployeeCounts.Add(category.Data.Count);

                if (category.Data.Any())
                {
                    var totalScores = category.Data.Select(d => d.Score.CompetencyScore + d.Score.KpiScore + d.Score.AdherenceScore);
                    viewModel.WorkStyleCocktailChart.MedianTotalScores.Add(CalculateMedian(totalScores));
                    var normalizedRatios = category.Data.Select(d =>
                    {
                        float total = d.Bio.WorkingFromHome + d.Bio.WorkingFromOffice;
                        if (total == 0) return new { WFH = 0f, WFO = 0f };
                        return new
                        {
                            WFH = (d.Bio.WorkingFromHome / total) * 100f,
                            WFO = (d.Bio.WorkingFromOffice / total) * 100f
                        };
                    }).ToList();
                    viewModel.WorkStyleCocktailChart.AverageWfhRatios.Add(normalizedRatios.Average(r => r.WFH));
                    viewModel.WorkStyleCocktailChart.AverageWfoRatios.Add(normalizedRatios.Average(r => r.WFO));
                }
                else
                {
                    viewModel.WorkStyleCocktailChart.MedianTotalScores.Add(0);
                    viewModel.WorkStyleCocktailChart.AverageWfhRatios.Add(0);
                    viewModel.WorkStyleCocktailChart.AverageWfoRatios.Add(0);
                }
            }

            var employeeScoresDict = employeeScores.ToDictionary(s => s.HrCode, s => s.CompetencyScore + s.KpiScore + s.AdherenceScore);

            // --- MODIFIED --- This is correct as 'evaluations' is pre-filtered
            var evaluationsByManager = evaluations
                .Where(e => e != null && e.IsSubmitted == 1)
                .GroupBy(e => e.EvaluatorHrCode);

            // --- MODIFIED --- This is correct as 'evaluationsByManager' is pre-filtered
            foreach (var managerGroup in evaluationsByManager)
            {
                var managerHrCode = managerGroup.Key;
                var manager = _context.Employees.FirstOrDefault(e => e.HrCode == managerHrCode);
                if (manager == null) continue;
                var teamMemberHrCodes = managerGroup.Select(ev => ev.EmployeeHrCode).ToList();
                var teamScores = employeeScoresDict
                    .Where(kvp => teamMemberHrCodes.Contains(kvp.Key))
                    .Select(kvp => kvp.Value)
                    .ToList();
                if (!teamScores.Any()) continue;
                var promotedCount = managerGroup.Count(ev => ev.RecommendToPromote == 1);
                var promotionRate = (double)promotedCount / teamScores.Count * 100;
                viewModel.ManagerLeaderboard.Add(new ManagerPerformanceViewModel
                {
                    ManagerName = manager.FullName,
                    TeamSize = teamScores.Count,
                    AverageTeamScore = Math.Round(teamScores.Average(), 2),
                    MedianTeamScore = CalculateMedian(teamScores),
                    ScoreStandardDeviation = Math.Round(CalculateStandardDeviation(teamScores), 2),
                    PromotionRate = Math.Round(promotionRate, 2)
                });
            }

            viewModel.ManagerLeaderboard = viewModel.ManagerLeaderboard
                .OrderByDescending(m => m.AverageTeamScore)
                .ToList();

            // --- MODIFIED --- Logic to populate Manager Pending Requests table
            // --- MODIFIED --- Logic to populate Manager Pending Requests table
            try
            {
                // 1. Get all pending items and group them by the responsible manager

                // Appraisals (This was already correct, but included for context)
                var pendingAppraisalCounts = _context.Evaluations
                    .Where(e => (e.WorkflowStatus == (int)WorkflowStatus.InProgress || e.WorkflowStatus == (int)WorkflowStatus.Draft)
                           && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                    .GroupBy(e => e.CurrentApproverHrCode)
                    .Select(g => new { ManagerHrCode = g.Key, Count = g.Select(e => e.SubmissionIdentifier).Distinct().Count() })
                    .ToDictionary(x => x.ManagerHrCode, x => x.Count);

                // Promotions (FIXED: Added Select(...).Distinct().Count())
                var pendingPromotionCounts = _context.Evaluations
                    .Where(e => e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0 && e.PromotionApproverHrCode.HasValue
                           && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                    .GroupBy(e => e.PromotionApproverHrCode.Value)
                    .Select(g => new {
                        ManagerHrCode = g.Key,
                        Count = g.Select(e => e.SubmissionIdentifier).Distinct().Count() // <--- CHANGED HERE
                    })
                    .ToDictionary(x => x.ManagerHrCode, x => x.Count);

                // Salary Adjustments (FIXED: Added Select(...).Distinct().Count())
                var pendingSalaryCounts = _context.Evaluations
                    .Where(e => e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0 && e.SalaryAdjustmentApproverHrCode.HasValue
                           && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                    .GroupBy(e => e.SalaryAdjustmentApproverHrCode.Value)
                    .Select(g => new {
                        ManagerHrCode = g.Key,
                        Count = g.Select(e => e.SubmissionIdentifier).Distinct().Count() // <--- CHANGED HERE
                    })
                    .ToDictionary(x => x.ManagerHrCode, x => x.Count);

                // 2. Get all unique manager HR codes from all pending item types
                var allManagerHrCodes = pendingAppraisalCounts.Keys
                    .Union(pendingPromotionCounts.Keys)
                    .Union(pendingSalaryCounts.Keys)
                    .Distinct()
                    .ToList();

                // 3. Get manager details (Name, Level)
                var allManagers = _context.Employees
                    .Where(e => allManagerHrCodes.Contains(e.HrCode))
                    .Select(e => new { e.HrCode, e.FullName, e.Level })
                    .ToList();

                // 4. Build the ViewModel list
                foreach (var manager in allManagers)
                {
                    // Logic for "N/A": Check if the manager's level is "Team Leader"
                    bool canApprove = !(manager.Level?.ToLower().Contains("team leader") ?? false);

                    var managerVm = new ManagerPendingRequestsViewModel
                    {
                        ManagerHrCode = manager.HrCode,
                        ManagerName = manager.FullName,

                        // Appraisals always have a count
                        PendingAppraisalsCount = pendingAppraisalCounts.TryGetValue(manager.HrCode, out var paCount) ? paCount : 0,

                        // Promotions are NULL (for N/A) if manager can't approve, otherwise show count (or 0)
                        PendingPromotionsCount = canApprove
                            ? (pendingPromotionCounts.TryGetValue(manager.HrCode, out var ppCount) ? ppCount : 0)
                            : (int?)null,

                        // Salary Adjustments follow the same logic
                        PendingSalaryAdjustmentsCount = canApprove
                            ? (pendingSalaryCounts.TryGetValue(manager.HrCode, out var psCount) ? psCount : 0)
                            : (int?)null
                    };

                    viewModel.ManagerPendingRequests.Add(managerVm);
                }

                // Order the list by manager name
                viewModel.ManagerPendingRequests = viewModel.ManagerPendingRequests
                    .OrderBy(m => m.ManagerName)
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error populating ManagerPendingRequests: {ex.Message}");
            }
            // --- END --- Logic for Manager Pending Requests

            // --- MODIFIED --- This is correct as 'wfhDominant', etc. are pre-filtered
            var hypothesisViewModel = new WorkStyleHypothesisTestViewModel();
            var wfhScores = wfhDominant.Select(d => (double)d.Score.OverallScore).ToArray();
            var wfoScores = wfoDominant.Select(d => (double)d.Score.OverallScore).ToArray();
            var fullOfficeScores = fullOffice.Select(d => (double)d.Score.OverallScore).ToArray();
            var scoreGroups = new List<double[]> { wfhScores, wfoScores, fullOfficeScores }.Where(g => g.Length > 1).ToList();
            if (scoreGroups.Count >= 2)
            {
                hypothesisViewModel.AnovaPValue = StatisticsHelper.GetAnovaPValue(scoreGroups);
            }

            foreach (var category in categories)
            {
                var scores = category.Data.Select(d => (double)d.Score.OverallScore).ToList();
                if (scores.Any())
                {
                    var stats = new DescriptiveStatistics(scores);
                    double mean = stats.Mean;
                    int n = scores.Count;
                    double marginOfError = 0;
                    if (n > 1)
                    {
                        double stdDev = stats.StandardDeviation;
                        marginOfError = 1.96 * (stdDev / Math.Sqrt(n));
                    }
                    if (double.IsNaN(marginOfError))
                    {
                        marginOfError = 0;
                    }
                    hypothesisViewModel.ConfidenceIntervals.Add(new WorkStyleConfidenceInterval
                    {
                        Label = category.Label,
                        Mean = Math.Round(mean, 2),
                        LowerBound = Math.Round(mean - marginOfError, 2),
                        UpperBound = Math.Round(mean + marginOfError, 2)
                    });
                }
            }

            var allSubmittedLatestEvals = evaluations.Where(e => e != null && e.IsSubmitted == 1).ToList();
            int wfhPromoted = wfhDominant.Count(d => allSubmittedLatestEvals.Any(e => e.EmployeeHrCode == d.Bio.HrCode && e.RecommendToPromote == 1));
            int wfoPromoted = wfoDominant.Count(d => allSubmittedLatestEvals.Any(e => e.EmployeeHrCode == d.Bio.HrCode && e.RecommendToPromote == 1));
            int fullOfficePromoted = fullOffice.Count(d => allSubmittedLatestEvals.Any(e => e.EmployeeHrCode == d.Bio.HrCode && e.RecommendToPromote == 1));
            var contingencyTable = new double[,]
            {
                { wfhPromoted, wfhDominant.Count - wfhPromoted },
                { wfoPromoted, wfoDominant.Count - wfoPromoted },
                { fullOfficePromoted, fullOffice.Count - fullOfficePromoted }
            };

            if (wfhDominant.Any() || wfoDominant.Any() || fullOffice.Any())
            {
                hypothesisViewModel.ChiSquaredPValue = CalculateChiSquaredPValue(contingencyTable);
            }

            viewModel.HypothesisTestData = hypothesisViewModel;

            // --- MODIFIED --- Filter PendingAppraisalsCount
            var pendingEvaluationsCount = _context.Evaluations
                .Where(e => (e.WorkflowStatus == (int)WorkflowStatus.InProgress || e.WorkflowStatus == (int)WorkflowStatus.Draft)
                       && companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // ADDED filter
                .Select(e => e.SubmissionIdentifier)
                .Distinct()
                .Count();

            viewModel.PendingAppraisalsCount = pendingEvaluationsCount;
            await PopulateSalaryData(viewModel, company);

            return View(viewModel);
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadNotSubmitted(string departmentName, string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var submittedHrCodes = _context.Evaluations
                .Where(e => e.IsSubmitted == 1 && companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // MODIFIED
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToList();

            // --- MODIFIED --- Filter forms queries
            var hrCodesWithOldForms = _context.Forms
                .Where(f => f.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(f.EmployeeHrCode.Value)) // MODIFIED
                .Select(f => f.EmployeeHrCode.Value)
                .Union(_context.KpiForms.Where(k => k.EmployeeHrCode.HasValue && companyEmployeeHrCodes.Contains(k.EmployeeHrCode.Value)).Select(k => k.EmployeeHrCode.Value)); // MODIFIED

            var hrCodesWithForms = hrCodesWithOldForms
                .Union(_context.FormAssignments
                    .Where(fa => companyEmployeeHrCodes.Contains(fa.EmployeeHrCode)) // MODIFIED
                    .Select(fa => fa.EmployeeHrCode))
                .Distinct()
                .ToList();

            var notSubmittedHrCodes = hrCodesWithForms.Except(submittedHrCodes).ToList();

            // --- MODIFIED --- Use the filtered employeeQuery as the base
            var filteredEmployeeQuery = employeeQuery
                .Where(e => notSubmittedHrCodes.Contains(e.HrCode));

            if (!string.IsNullOrEmpty(departmentName))
            {
                filteredEmployeeQuery = filteredEmployeeQuery.Where(e => e.Department == departmentName);
            }

            var employeesToReport = await filteredEmployeeQuery.ToListAsync(); // MODIFIED to async

            var managerHrCodes = employeesToReport
                .Select(e => e.SubUnitManagerHrCode)
                .Union(employeesToReport.Select(e => e.UnitManagerHrCode))
                .Union(employeesToReport.Select(e => e.DepartmentManagerHrCode))
                .Union(employeesToReport.Select(e => e.TopLevelManagerHrCode))
                .Where(code => code.HasValue)
                .Select(code => code.Value)
                .Distinct()
                .ToList();
            var managers = _context.Employees
                .Where(e => managerHrCodes.Contains(e.HrCode))
                .ToDictionary(m => m.HrCode, m => m.FullName);
            var reportData = employeesToReport.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers)
            }).ToList();

            string safeDepartmentName = string.IsNullOrEmpty(departmentName)
                ? "All_Departments"
                : departmentName.Replace(" ", "_");
            string fileName = $"NotSubmitted_{safeDepartmentName}";
            return CreateNotSubmittedReportExcelFile(fileName, reportData.Cast<dynamic>().ToList());
        }

        private string GetManagerName(Employee emp, Dictionary<int, string> managers)
        {
            if (emp.SubUnitManagerHrCode.HasValue && managers.TryGetValue(emp.SubUnitManagerHrCode.Value, out var subUnitManager))
                return subUnitManager;
            if (emp.UnitManagerHrCode.HasValue && managers.TryGetValue(emp.UnitManagerHrCode.Value, out var unitManager))
                return unitManager;
            if (emp.DepartmentManagerHrCode.HasValue && managers.TryGetValue(emp.DepartmentManagerHrCode.Value, out var deptManager))
                return deptManager;
            if (emp.TopLevelManagerHrCode.HasValue && managers.TryGetValue(emp.TopLevelManagerHrCode.Value, out var topManager))
                return topManager;
            return "N/A";
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadSubmittedNotConfirmed(string departmentName, string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // CHANGED: Update filter logic for "Submitted Not Confirmed".
            // An evaluation is "not confirmed" if it's submitted but doesn't meet the full confirmation criteria.
            var submittedEvaluations = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1)
                .ToList();

            // ADDED: Reusable logic for full confirmation.
            bool isFullyConfirmed(Evaluation e)
            {
                return e.IsConfirmed == 1 &&
                       (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                       (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);
            }

            var filteredEvaluations = submittedEvaluations
                .Where(e => !isFullyConfirmed(e))
                .ToList();

            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = filteredEvaluations.Select(e => e.SubmissionIdentifier).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            IQueryable<Employee> filteredEmployeeQuery = employeeQuery;
            if (!string.IsNullOrEmpty(departmentName))
            {
                filteredEmployeeQuery = filteredEmployeeQuery.Where(e => e.Department == departmentName);
            }

            var employees = await filteredEmployeeQuery // --- MODIFIED ---
                .Where(e => filteredHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            var reportData = (from emp in employees
                              join manager in _context.Employees on emp.UnitManagerHrCode equals manager.HrCode into managerGroup
                              from mgr in managerGroup.DefaultIfEmpty()
                              let latestEval = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode)
                              let evalItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
                              select new
                              {
                                  Employee = emp,
                                  DirectManagerName = mgr != null ? mgr.FullName : "N/A",
                                  LatestEvaluation = latestEval,
                                  CompetencyScore = evalItems.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0),
                                  KpiScore = evalItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0),
                                  AdherenceScore = evalItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0)
                              }).ToList();

            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "All_Departments" : departmentName.Replace(" ", "_");
            string fileName = $"SubmittedNotConfirmed_{safeDepartmentName}";

            return CreateSubmittedNotConfirmedExcelFile(fileName, reportData.Cast<dynamic>().ToList());
        }

        // --- MODIFIED --- Added company parameter
        // --- MODIFIED --- Added company parameter AND made async
        public async Task<IActionResult> DownloadSubmittedConfirmed(string departmentName, string company = null)
        {
            // This now correctly calls the updated DownloadEmployeesByStatus method
            return await DownloadEmployeesByStatus(departmentName, 1, 1, "SubmittedAndConfirmed", company); // --- MODIFIED (added await) ---
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadEmployeesWithoutForms(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            // --- END ---

            // --- MODIFIED --- Apply filter to base query
            var employeesWithoutForms = await employeeQuery
                .Where(e => !_context.Forms.Any(f => f.EmployeeHrCode == e.HrCode) &&
                           !_context.KpiForms.Any(k => k.EmployeeHrCode == e.HrCode) &&
                           !_context.FormAssignments.Any(fa => fa.EmployeeHrCode == e.HrCode))
                .ToListAsync();

            return CreateExcelFile("EmployeesWithoutForms", employeesWithoutForms);
        }

        // --- MODIFIED --- Added company parameter, made private and async
        private async Task<IActionResult> DownloadEmployeesByStatus(string departmentName, int isSubmitted, int isConfirmed, string fileNamePrefix, string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // CHANGED: The logic for filtering evaluations is updated here.
            List<Evaluation> filteredEvaluations;

            if (isSubmitted == 1)
            {
                var submittedEvaluations = latestEvaluations.Where(e => e != null && e.IsSubmitted == 1).ToList();

                // ADDED: Reusable logic for full confirmation.
                bool isFullyConfirmed(Evaluation e) =>
                    e.IsConfirmed == 1 &&
                    (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                    (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);

                if (isConfirmed == 1) // For "Submitted and Confirmed"
                {
                    filteredEvaluations = submittedEvaluations.Where(isFullyConfirmed).ToList();
                }
                else // For "Submitted and Not Confirmed"
                {
                    filteredEvaluations = submittedEvaluations.Where(e => !isFullyConfirmed(e)).ToList();
                }
            }
            else
            {
                // Fallback for non-submitted cases (no change here)
                filteredEvaluations = latestEvaluations
                    .Where(e => e != null && e.IsSubmitted == isSubmitted && e.IsConfirmed == isConfirmed)
                    .ToList();
            }

            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            IQueryable<Employee> filteredEmployeeQuery = employeeQuery;
            if (!string.IsNullOrEmpty(departmentName))
            {
                filteredEmployeeQuery = filteredEmployeeQuery.Where(e => e.Department == departmentName);
            }
            var employees = await filteredEmployeeQuery // --- MODIFIED ---
                .Where(e => filteredHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var submissionIdentifiers = filteredEvaluations
                .Select(e => e.SubmissionIdentifier)
                .ToList();
            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();
            var employeeScoreBreakdowns = allEvaluationItems
                .GroupBy(e => e.EmployeeHrCode)
                .ToDictionary(
                    g => g.Key,
                    g => new EmployeeScoreBreakdown
                    {
                        CompetencyScore = g.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0),
                        KpiScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0),
                        AdherenceScore = g.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0)
                    }
                );
            var employeeReportData = employees.ToDictionary(
                emp => emp.HrCode,
                emp => {
                    employeeScoreBreakdowns.TryGetValue(emp.HrCode, out var scores);
                    var latestEval = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    return new EmployeeReportData
                    {
                        Scores = scores ?? new EmployeeScoreBreakdown(),
                        LatestEvaluation = latestEval
                    };
                }
            );
            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "All_Departments" : departmentName.Replace(" ", "_");
            string fileName = $"{fileNamePrefix}_{safeDepartmentName}";
            return CreateExcelFile(fileName, employees, employeeReportData);
        }

        private FileResult CreateExcelFile(string fileName, List<Employee> employees, Dictionary<int, EmployeeReportData> employeeReportData = null)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Employees");
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Email";
                worksheet.Cell(1, 4).Value = "Department";
                worksheet.Cell(1, 5).Value = "Title";
                if (employeeReportData != null)
                {
                    worksheet.Cell(1, 6).Value = "Competency Score";
                    worksheet.Cell(1, 7).Value = "KPI Score";
                    worksheet.Cell(1, 8).Value = "Adherence Score";
                    worksheet.Cell(1, 9).Value = "Overall Score";
                    worksheet.Cell(1, 10).Value = "Recommended for Promotion";
                    worksheet.Cell(1, 11).Value = "Next Promotion Level";
                    worksheet.Cell(1, 12).Value = "Plans Achieved";
                    worksheet.Cell(1, 13).Value = "Plans for Improvement";
                    worksheet.Cell(1, 14).Value = "Training & Course Recommendations";
                    worksheet.Cell(1, 15).Value = "Salary Adjustment";
                    worksheet.Cell(1, 16).Value = "Promotion Justification";
                }
                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    int currentRow = i + 2;
                    worksheet.Cell(currentRow, 1).Value = employee.HrCode;
                    worksheet.Cell(currentRow, 2).Value = employee.FullName;
                    worksheet.Cell(currentRow, 3).Value = employee.Email;
                    worksheet.Cell(currentRow, 4).Value = employee.Department;
                    worksheet.Cell(currentRow, 5).Value = employee.Title;
                    if (employeeReportData != null && employeeReportData.TryGetValue(employee.HrCode, out var reportData))
                    {
                        worksheet.Cell(currentRow, 6).Value = reportData.Scores.CompetencyScore;
                        worksheet.Cell(currentRow, 7).Value = reportData.Scores.KpiScore;
                        worksheet.Cell(currentRow, 8).Value = reportData.Scores.AdherenceScore;
                        worksheet.Cell(currentRow, 9).Value = reportData.Scores.OverallScore;
                        if (reportData.LatestEvaluation != null)
                        {
                            var promotionCell = worksheet.Cell(currentRow, 11);
                            bool isRecommended = reportData.LatestEvaluation.RecommendToPromote == 1;
                            worksheet.Cell(currentRow, 10).Value = isRecommended ? "Yes" : "No";
                            if (isRecommended)
                            {
                                string nextLevel = GetNextPromotionLevel(employee.Level);
                                if (!string.IsNullOrEmpty(nextLevel) && nextLevel != "N/A")
                                {
                                    promotionCell.Value = nextLevel;
                                    promotionCell.Style.Fill.BackgroundColor = XLColor.Yellow;
                                }
                            }
                            worksheet.Cell(currentRow, 12).Value = reportData.LatestEvaluation.PlansAchieved;
                            worksheet.Cell(currentRow, 13).Value = reportData.LatestEvaluation.PlansImprovement;
                            worksheet.Cell(currentRow, 14).Value = reportData.LatestEvaluation.Recommomendations;
                            worksheet.Cell(currentRow, 15).Value = FormatSalaryAdjustment(reportData.LatestEvaluation.SalaryAdjustment);
                            worksheet.Cell(currentRow, 16).Value = reportData.LatestEvaluation.PromotionJustification;
                        }
                    }
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadRecommendedForPromotion(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var recommendedEvaluations = latestEvaluations
                .Where(e => e != null && e.RecommendToPromote == 1 && e.PromotionStatus == 1)
                .ToList();

            var recommendedHrCodes = recommendedEvaluations
                .Select(e => e.EmployeeHrCode)
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employeesToDownload = await employeeQuery
                .Where(e => recommendedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            return CreatePromotionExcelFile("RecommendedForPromotion", employeesToDownload, recommendedEvaluations);
        }

        private string GetNextPromotionLevel(string currentLevel)
        {
            if (string.IsNullOrWhiteSpace(currentLevel))
            {
                return "N/A";
            }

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

        private FileResult CreatePromotionExcelFile(string fileName, List<Employee> employees, List<Evaluation> evaluations)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Recommended Employees");
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Current Level";
                worksheet.Cell(1, 5).Value = "Next Promotion Level";
                worksheet.Cell(1, 6).Value = "Justification";
                worksheet.Row(1).Style.Font.Bold = true;

                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    var evaluation = evaluations.FirstOrDefault(e => e.EmployeeHrCode == employee.HrCode);
                    worksheet.Cell(i + 2, 1).Value = employee.HrCode;
                    worksheet.Cell(i + 2, 2).Value = employee.FullName;
                    worksheet.Cell(i + 2, 3).Value = employee.Department;
                    worksheet.Cell(i + 2, 4).Value = employee.Level;
                    worksheet.Cell(i + 2, 5).Value = GetNextPromotionLevel(employee.Level);
                    worksheet.Cell(i + 2, 6).Value = evaluation?.PromotionJustification;
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        // ========================================================================
        // === DEPARTMENT DETAIL ACTIONS (These are NOT filtered by company) ====
        // ========================================================================

        public IActionResult DepartmentDetail(string departmentName)
        {
            if (string.IsNullOrEmpty(departmentName))
            {
                return NotFound();
            }

            //var detailViewModel = new HrTrackingDepartmentDetail { DepartmentName = departmentName, Units = new List<UnitViewModel>() };
            var detailViewModel = new HrTrackingDepartmentDetail
            {
                DepartmentName = departmentName,
                Units = new List<UnitViewModel>(),              // You added this 
                TopEmployeesByUnit = new List<EmployeeScoreInfo>(), // Add this
                DepartmentAverages = new CompanyScoreAverages(),    // CRITICAL: This prevents the crash in the Chart script
                CompanyAverages = new CompanyScoreAverages()        // CRITICAL: This prevents the crash in the Chart script
            };
            var deptEmployees = _context.Employees
                .Where(e => e.Department == departmentName)
                .ToList();

            if (!deptEmployees.Any())
            {
                return View(detailViewModel);
            }
            var deptEmployeeHrCodes = deptEmployees.Select(e => e.HrCode).ToList();
            var allLatestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();
            var deptEvaluations = allLatestEvaluations
                .Where(e => e != null && deptEmployeeHrCodes.Contains(e.EmployeeHrCode))
                .ToList();
            var deptSubmittedHrCodes = deptEvaluations
                .Where(e => e.IsSubmitted == 1)
                .Select(e => e.EmployeeHrCode)
                .ToList();
            var allHrCodesWithForms = _context.FormAssignments
                .Select(fa => fa.EmployeeHrCode)
                .Union(_context.Forms.Where(f => f.EmployeeHrCode.HasValue).Select(f => f.EmployeeHrCode.Value))
                .Union(_context.KpiForms.Where(k => k.EmployeeHrCode.HasValue).Select(k => k.EmployeeHrCode.Value))
                .Distinct()
                .ToList();
            var deptHrCodesWithForms = allHrCodesWithForms.Intersect(deptEmployeeHrCodes).ToList();

            // --- ADD THIS NEW LOGIC ---
            // Calculate the new promotion/salary status counts for THIS department

            detailViewModel.RecommendedForPromotionCount = deptEvaluations.Count(e => e != null && e.RecommendToPromote == 1 && e.PromotionStatus == 1);
            detailViewModel.SalaryAdjustmentRequestedCount = deptEvaluations.Count(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 1);

            //detailViewModel.PendingPromotionCount = deptEvaluations.Count(e => e != null && e.RecommendToPromote == 1 && e.PromotionStatus == 0);
            detailViewModel.PendingPromotionCount = deptEvaluations.Count(e => e != null && e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0);
            detailViewModel.PendingSalaryAdjustmentCount = deptEvaluations.Count(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0);

            detailViewModel.RejectedPromotionCount = deptEvaluations.Count(e => e != null && e.PromotionStatus == 2);
            detailViewModel.RejectedSalaryAdjustmentCount = deptEvaluations.Count(e => e != null && e.SalaryAdjustmentStatus == 2);

            // --- END OF NEW LOGIC ---
            detailViewModel.NotSubmittedCount = deptHrCodesWithForms.Except(deptSubmittedHrCodes).Count();

            // ADDED: Local function for new "fully confirmed" logic.
            bool isFullyConfirmed(Evaluation e)
            {
                if (e == null) return false;
                return e.IsSubmitted == 1 &&
                       e.IsConfirmed == 1 &&
                       (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                       (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);
            }

            // CHANGED: Update counters in department detail view.
            var deptSubmittedConfirmedCount = deptEvaluations.Count(isFullyConfirmed);
            var deptTotalSubmittedCount = deptEvaluations.Count(e => e != null && e.IsSubmitted == 1);
            detailViewModel.SubmittedConfirmedCount = deptSubmittedConfirmedCount;
            detailViewModel.SubmittedNotConfirmedCount = deptTotalSubmittedCount - deptSubmittedConfirmedCount;
            detailViewModel.PendingAppraisalsCount = deptEvaluations.Count(e => e.WorkflowStatus == (int)WorkflowStatus.InProgress || e.WorkflowStatus == (int)WorkflowStatus.Draft);


            var submittedDeptEvaluations = deptEvaluations.Where(e => e.IsSubmitted == 1).ToList();
            var submissionIdentifiers = submittedDeptEvaluations.Select(e => e.SubmissionIdentifier).ToList();
            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();
            var employeeScores = new List<EmployeeScoreInfo>();
            foreach (var employee in deptEmployees.Where(e => submittedDeptEvaluations.Any(de => de.EmployeeHrCode == e.HrCode)))
            {
                var employeeEvaluationItems = allEvaluationItems.Where(e => e.EmployeeHrCode == employee.HrCode).ToList();
                var latestEval = submittedDeptEvaluations.FirstOrDefault(e => e.EmployeeHrCode == employee.HrCode);
                var competencyScore = employeeEvaluationItems.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0);
                var kpiScore = employeeEvaluationItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0);
                var adherenceScore = employeeEvaluationItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0);
                employeeScores.Add(new EmployeeScoreInfo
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
            detailViewModel.AverageScore = employeeScores.Any() ? Math.Round(employeeScores.Average(s => s.TotalScore), 2) : 0;
            detailViewModel.TopEmployeesByUnit = employeeScores.OrderByDescending(e => e.TotalScore).ToList();
            var units = deptEmployees.Where(e => !string.IsNullOrWhiteSpace(e.Unit)).Select(e => e.Unit).Distinct().ToList();
            foreach (var unitName in units)
            {
                var unitViewModel = new UnitViewModel { UnitName = unitName };
                var unitEmployeeHrCodes = deptEmployees.Where(e => e.Unit == unitName).Select(e => e.HrCode).ToList();
                unitViewModel.Employees = employeeScores.Where(s => unitEmployeeHrCodes.Contains(s.HrCode)).OrderByDescending(s => s.TotalScore).ToList();
                detailViewModel.Units.Add(unitViewModel);
            }
            var deptSubmittedUniqueEmployees = submittedDeptEvaluations.Select(e => e.EmployeeHrCode).Distinct().Count();
            if (deptSubmittedUniqueEmployees > 0)
            {
                var deptCompetency = allEvaluationItems.Where(i => i.ItemType == "Competency").Sum(i => i.Rating ?? 0);
                var deptKpi = allEvaluationItems.Where(i => i.ItemType == "KPI" && i.OriginalRecordId != -1).Sum(i => i.ActualScore ?? 0);
                var deptAdherence = allEvaluationItems.Where(i => i.ItemType == "KPI" && i.OriginalRecordId == -1).Sum(i => i.ActualScore ?? 0);
                detailViewModel.DepartmentAverages = new CompanyScoreAverages
                {
                    AverageCompetencyScore = Math.Round((double)deptCompetency / deptSubmittedUniqueEmployees, 2),
                    AverageKpiScore = Math.Round((double)deptKpi / deptSubmittedUniqueEmployees, 2),
                    AverageAdherenceScore = Math.Round((double)deptAdherence / deptSubmittedUniqueEmployees, 2)
                };
            }
            var allSubmittedEvals = _context.Evaluations.Where(e => e.IsSubmitted == 1).ToList();
            var totalUniqueSubmittedEmployeesAll = allSubmittedEvals.Select(e => e.EmployeeHrCode).Distinct().Count();
            if (totalUniqueSubmittedEmployeesAll > 0)
            {
                var totalCompetency = allSubmittedEvals.Where(i => i.ItemType == "Competency").Sum(i => i.Rating ?? 0);
                var totalKpi = allSubmittedEvals.Where(i => i.ItemType == "KPI" && i.OriginalRecordId != -1).Sum(i => i.ActualScore ?? 0);
                var totalAdherence = allSubmittedEvals.Where(i => i.ItemType == "KPI" && i.OriginalRecordId == -1).Sum(i => i.ActualScore ?? 0);
                detailViewModel.CompanyAverages = new CompanyScoreAverages
                {
                    AverageCompetencyScore = Math.Round((double)totalCompetency / totalUniqueSubmittedEmployeesAll, 2),
                    AverageKpiScore = Math.Round((double)totalKpi / totalUniqueSubmittedEmployeesAll, 2),
                    AverageAdherenceScore = Math.Round((double)totalAdherence / totalUniqueSubmittedEmployeesAll, 2)
                };
            }
            return View(detailViewModel);
        }

        public IActionResult DownloadDepartmentConfirmed(string departmentName)
        {
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();
            var deptEmployeeHrCodes = _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToList();

            // ADDED: Local function for confirmation logic.
            bool isFullyConfirmed(Evaluation e) =>
                e != null &&
                e.IsSubmitted == 1 &&
                e.IsConfirmed == 1 &&
                deptEmployeeHrCodes.Contains(e.EmployeeHrCode) &&
                (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);

            // CHANGED: Use the new filter logic.
            var filteredEvaluations = latestEvaluations
                .Where(isFullyConfirmed)
                .ToList();

            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = filteredEvaluations.Select(e => e.SubmissionIdentifier).ToList();
            var employees = _context.Employees.Where(e => filteredHrCodes.Contains(e.HrCode)).ToList();
            var allEvaluationItems = _context.Evaluations.Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier)).ToList();
            var managerHrCodes = employees.Select(e => e.SubUnitManagerHrCode).Union(employees.Select(e => e.UnitManagerHrCode)).Union(employees.Select(e => e.DepartmentManagerHrCode)).Where(code => code.HasValue).Select(code => code.Value).Distinct().ToList();
            var managers = _context.Employees.Where(e => managerHrCodes.Contains(e.HrCode)).ToDictionary(m => m.HrCode, m => m.FullName);
            var reportData = employees.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers),
                LatestEvaluation = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode),
                EvaluationItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
            }).ToList();
            return CreateMasterReportExcelFile($"Confirmed_{departmentName.Replace(" ", "_")}", reportData.Cast<dynamic>().ToList());
        }

        // ... (The rest of the file remains the same until DownloadDepartmentSubmittedNotConfirmed)

        public IActionResult DownloadEmployeeDetailReport(int hrCode)
        {
            var employee = _context.Employees.FirstOrDefault(e => e.HrCode == hrCode);
            if (employee == null)
            {
                return NotFound("Employee not found.");
            }

            var latestEvaluation = _context.Evaluations
                .Where(e => e.EmployeeHrCode == hrCode && e.IsSubmitted == 1)
                .OrderByDescending(e => e.EvaluationDate)
                .FirstOrDefault();

            if (latestEvaluation == null)
            {
                return NotFound("No submitted evaluation found for this employee.");
            }

            var submissionIdentifier = latestEvaluation.SubmissionIdentifier;

            var allEvaluationItems = _context.Evaluations
                .Where(e => e.SubmissionIdentifier == submissionIdentifier)
                .ToList();


            var evaluationsWithForms = (from eval in allEvaluationItems
                                        where eval.ItemType == "Competency"
                                        join form in _context.Forms on eval.OriginalRecordId equals form.Id into formGroup
                                        from form in formGroup.DefaultIfEmpty() // LEFT JOIN
                                        select new { Evaluation = eval, Form = form })
                                        .ToList();


            var competencyItems = (from temp in evaluationsWithForms
                                   join question in _context.Questions on temp.Form?.DefinitionId equals question.DefinitionId into questionGroup
                                   from question in questionGroup.DefaultIfEmpty() // LEFT JOIN
                                   select new
                                   {
                                       QuestionText = question?.Definition ?? $"Competency (ID: {temp.Evaluation.OriginalRecordId}) - Text Not Found",
                                       Rating = temp.Evaluation.Rating ?? 0,
                                       Comment = temp.Evaluation.Comment
                                   }).ToList();


            var kpiItems = (from eval in allEvaluationItems
                            where eval.ItemType == "KPI" && eval.OriginalRecordId != -1
                            join kpiForm in _context.KpiForms on eval.OriginalRecordId equals kpiForm.Id
                            select new
                            {
                                KpiText = kpiForm.KpiText,
                                Score = eval.ActualScore ?? 0,
                                Comment = eval.Comment
                            }).ToList();

            var adherenceItem = allEvaluationItems
                .FirstOrDefault(e => e.ItemType == "KPI" && e.OriginalRecordId == -1);

            int competencyScore = competencyItems.Sum(i => i.Rating);
            int kpiScore = kpiItems.Sum(i => i.Score);
            int adherenceScore = adherenceItem?.ActualScore ?? 0;
            int totalScore = competencyScore + kpiScore + adherenceScore;
            bool isRecommended = latestEvaluation.RecommendToPromote == 1;
            string nextPromotion = isRecommended ? GetNextPromotionLevel(employee.Level) : "N/A";

            return CreateEmployeeDetailExcelFile(employee, competencyScore, kpiScore, adherenceScore, totalScore, isRecommended, nextPromotion, competencyItems, kpiItems, adherenceItem);
        }

        private FileResult CreateEmployeeDetailExcelFile(
            Employee employee,
            int competencyScore, int kpiScore, int adherenceScore, int totalScore,
            bool isRecommended, string nextPromotion,
            IEnumerable<dynamic> competencyItems,
            IEnumerable<dynamic> kpiItems,
            Evaluation adherenceItem)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add(employee.HrCode.ToString());
                int currentRow = 1;


                var headerStyle = worksheet.Style;
                headerStyle.Font.Bold = true;
                headerStyle.Fill.BackgroundColor = XLColor.FromHtml("#2A3248");
                headerStyle.Font.FontColor = XLColor.FromHtml("#F8F9FA");
                var subHeaderStyle = worksheet.Style;
                subHeaderStyle.Font.Bold = true;
                subHeaderStyle.Fill.BackgroundColor = XLColor.FromHtml("#1C2436");

                worksheet.Cell(currentRow, 1).Value = "Employee Evaluation Summary";
                worksheet.Range(currentRow, 1, currentRow, 3).Merge().Style = headerStyle;
                currentRow += 2;

                worksheet.Cell(currentRow, 1).Value = "Employee Name";
                worksheet.Cell(currentRow, 2).Value = employee.FullName;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Total Score";
                worksheet.Cell(currentRow, 2).Value = totalScore;
                worksheet.Cell(currentRow, 2).Style.Font.Bold = true;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "KPI Score";
                worksheet.Cell(currentRow, 2).Value = kpiScore;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Competency Score";
                worksheet.Cell(currentRow, 2).Value = competencyScore;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Adherence Score";
                worksheet.Cell(currentRow, 2).Value = adherenceScore;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Recommended for Promotion?";
                worksheet.Cell(currentRow, 2).Value = isRecommended ? "Yes" : "No";
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Next Promotion";
                worksheet.Cell(currentRow, 2).Value = nextPromotion;
                currentRow += 2;

                worksheet.Cell(currentRow, 1).Value = "Competency Details";
                worksheet.Range(currentRow, 1, currentRow, 3).Merge().Style = headerStyle;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "Competency";
                worksheet.Cell(currentRow, 2).Value = "Score";
                worksheet.Cell(currentRow, 3).Value = "Comment";
                worksheet.Row(currentRow).Style = subHeaderStyle;
                currentRow++;
                foreach (var item in competencyItems)
                {
                    worksheet.Cell(currentRow, 1).Value = item.QuestionText;
                    worksheet.Cell(currentRow, 2).Value = item.Rating;
                    worksheet.Cell(currentRow, 3).Value = item.Comment ?? "";
                    currentRow++;
                }
                currentRow++;

                worksheet.Cell(currentRow, 1).Value = "KPI Details";
                worksheet.Range(currentRow, 1, currentRow, 3).Merge().Style = headerStyle;
                currentRow++;
                worksheet.Cell(currentRow, 1).Value = "KPI";
                worksheet.Cell(currentRow, 2).Value = "Score";
                worksheet.Cell(currentRow, 3).Value = "Comment";
                worksheet.Row(currentRow).Style = subHeaderStyle;
                currentRow++;
                foreach (var item in kpiItems)
                {
                    worksheet.Cell(currentRow, 1).Value = item.KpiText;
                    worksheet.Cell(currentRow, 2).Value = item.Score;
                    worksheet.Cell(currentRow, 3).Value = item.Comment ?? "";
                    currentRow++;
                }
                currentRow++;


                if (adherenceItem != null)
                {
                    worksheet.Cell(currentRow, 1).Value = "Adherence Details";
                    worksheet.Range(currentRow, 1, currentRow, 3).Merge().Style = headerStyle;
                    currentRow++;
                    worksheet.Cell(currentRow, 1).Value = "Item";
                    worksheet.Cell(currentRow, 2).Value = "Score";
                    worksheet.Cell(currentRow, 3).Value = "Comment";
                    worksheet.Row(currentRow).Style = subHeaderStyle;
                    currentRow++;
                    worksheet.Cell(currentRow, 1).Value = "Adherence Score";
                    worksheet.Cell(currentRow, 2).Value = adherenceItem.ActualScore ?? 0;
                    worksheet.Cell(currentRow, 3).Value = adherenceItem.Comment ?? "";
                }

                worksheet.Column(1).Width = 60;
                worksheet.Column(2).Width = 10;
                worksheet.Column(3).Width = 60;
                worksheet.Columns().Style.Alignment.WrapText = true;

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    string fileName = $"Evaluation_Report_{employee.FullName.Replace(" ", "_")}.xlsx";
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
        }



        private FileResult CreateSubmittedNotConfirmedExcelFile(string fileName, List<dynamic> reportData)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Submitted Not Confirmed");
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#2A3248");
                headerRow.Style.Font.FontColor = XLColor.White;

                worksheet.Cell(1, 1).Value = "Full Name";
                worksheet.Cell(1, 2).Value = "Title";
                worksheet.Cell(1, 3).Value = "Level";
                worksheet.Cell(1, 4).Value = "Email";
                worksheet.Cell(1, 5).Value = "Department";
                worksheet.Cell(1, 6).Value = "Unit";
                worksheet.Cell(1, 7).Value = "Direct Manager";
                worksheet.Cell(1, 8).Value = "Competency Score";
                worksheet.Cell(1, 9).Value = "KPI Score";
                worksheet.Cell(1, 10).Value = "Adherence Score";
                worksheet.Cell(1, 11).Value = "Plans Achieved";
                worksheet.Cell(1, 12).Value = "Plans for Improvement";
                worksheet.Cell(1, 13).Value = "Training & Course Recommendations";
                worksheet.Cell(1, 14).Value = "Salary Adjustment";
                worksheet.Cell(1, 15).Value = "Salary Adjustment Status";
                worksheet.Cell(1, 16).Value = "Recommend for Promotion";
                worksheet.Cell(1, 17).Value = "Promotion Status";
                worksheet.Cell(1, 18).Value = "Next Promotion";
                worksheet.Cell(1, 19).Value = "Promotion Justification";


                for (int i = 0; i < reportData.Count; i++)
                {
                    var data = reportData[i];
                    Employee employee = data.Employee;
                    Evaluation latestEval = data.LatestEvaluation;
                    int currentRow = i + 2;

                    worksheet.Cell(currentRow, 1).Value = employee.FullName;
                    worksheet.Cell(currentRow, 2).Value = employee.Title;
                    worksheet.Cell(currentRow, 3).Value = employee.Level;
                    worksheet.Cell(currentRow, 4).Value = employee.Email;
                    worksheet.Cell(currentRow, 5).Value = employee.Department;
                    worksheet.Cell(currentRow, 6).Value = employee.Unit;
                    worksheet.Cell(currentRow, 7).Value = data.DirectManagerName;

                    worksheet.Cell(currentRow, 8).Value = data.CompetencyScore;
                    worksheet.Cell(currentRow, 9).Value = data.KpiScore;
                    worksheet.Cell(currentRow, 10).Value = data.AdherenceScore;

                    if (latestEval != null)
                    {
                        worksheet.Cell(currentRow, 11).Value = latestEval.PlansAchieved;
                        worksheet.Cell(currentRow, 12).Value = latestEval.PlansImprovement;
                        worksheet.Cell(currentRow, 13).Value = latestEval.Recommomendations;
                        worksheet.Cell(currentRow, 14).Value = FormatSalaryAdjustment(latestEval.SalaryAdjustment);

                        // ---==[ التعديل هنا ]==---
                        // التحقق أولاً إذا كانت التوصية "Nothing"
                        string salaryStatus = latestEval.SalaryAdjustment == SalaryAdjustmentOption.Nothing
                            ? "N/A"
                            : FormatStatus(latestEval.SalaryAdjustmentStatus);
                        worksheet.Cell(currentRow, 15).Value = salaryStatus;

                        bool isRecommended = latestEval.RecommendToPromote == 1;
                        worksheet.Cell(currentRow, 16).Value = isRecommended ? "Yes" : "No";

                        // ---==[ التعديل هنا ]==---
                        // التحقق أولاً إذا كانت التوصية "No"
                        string promotionStatus = !isRecommended
                            ? "N/A"
                            : FormatStatus(latestEval.PromotionStatus);
                        worksheet.Cell(currentRow, 17).Value = promotionStatus;

                        if (isRecommended)
                        {
                            worksheet.Cell(currentRow, 18).Value = GetNextPromotionLevel(employee.Level);
                        }
                        worksheet.Cell(currentRow, 19).Value = latestEval.PromotionJustification;
                    }
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }


        private FileResult CreateNotSubmittedReportExcelFile(string fileName, List<dynamic> reportData)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Not Submitted Employees");
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#2A3248");
                headerRow.Style.Font.FontColor = XLColor.White;

                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Email";
                worksheet.Cell(1, 4).Value = "Title";
                worksheet.Cell(1, 5).Value = "Department";
                worksheet.Cell(1, 6).Value = "Unit";
                worksheet.Cell(1, 7).Value = "Direct Manager";

                for (int i = 0; i < reportData.Count; i++)
                {
                    var data = reportData[i];
                    Employee employee = data.Employee;
                    int currentRow = i + 2;

                    worksheet.Cell(currentRow, 1).Value = employee.HrCode;
                    worksheet.Cell(currentRow, 2).Value = employee.FullName;
                    worksheet.Cell(currentRow, 3).Value = employee.Email;
                    worksheet.Cell(currentRow, 4).Value = employee.Title;
                    worksheet.Cell(currentRow, 5).Value = employee.Department;
                    worksheet.Cell(currentRow, 6).Value = employee.Unit;
                    worksheet.Cell(currentRow, 7).Value = data.DirectManagerName;
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadAllSubmittedReport(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var submittedEvaluations = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1)
                .ToList();

            var submittedHrCodes = submittedEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = submittedEvaluations.Select(e => e.SubmissionIdentifier).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => submittedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            var managerHrCodes = employees
              // ... (rest of manager lookup)
              .ToList();

            // --- MODIFIED --- Using explicit Enumerable.Join syntax to fix compiler error


            //تعديل هنا 
            // Convert your manager list to list<int> first
            var managerHrCodeList = managerHrCodes
                .Select(m => m.HrCode)
                .ToList();

            // Load all employees from DB
            var allEmployees = await _context.Employees.ToListAsync();

            // Join on HrCode
            var managersList = allEmployees.Join(
                managerHrCodeList,
                emp => emp.HrCode,
                id => id,
                (emp, id) => emp
            );

            // Convert to dictionary
            var managers = managersList.ToDictionary(m => m.HrCode, m =>m.FullName);


            var reportData = employees.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers),
                LatestEvaluation = submittedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode),
                EvaluationItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
            }).ToList();

            return CreateMasterReportExcelFile("AllSubmittedEvaluations", reportData.Cast<dynamic>().ToList());
        }


        private FileResult CreateMasterReportExcelFile(string fileName, List<dynamic> reportData)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("All Submitted Evaluations");
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#2A3248");
                headerRow.Style.Font.FontColor = XLColor.White;

                worksheet.Cell(1, 1).Value = "Full Name";
                worksheet.Cell(1, 2).Value = "Title";
                worksheet.Cell(1, 3).Value = "Level";
                worksheet.Cell(1, 4).Value = "Email";
                worksheet.Cell(1, 5).Value = "Department";
                worksheet.Cell(1, 6).Value = "Unit";
                worksheet.Cell(1, 7).Value = "Direct Manager";
                worksheet.Cell(1, 8).Value = "Competency Score";
                worksheet.Cell(1, 9).Value = "KPI Score";
                worksheet.Cell(1, 10).Value = "Adherence Score";
                worksheet.Cell(1, 11).Value = "Plans Achieved";
                worksheet.Cell(1, 12).Value = "Plans for Improvement";
                worksheet.Cell(1, 13).Value = "Training & Course Recommendations";
                worksheet.Cell(1, 14).Value = "Salary Adjustment";
                worksheet.Cell(1, 15).Value = "Salary Adjustment Status";
                worksheet.Cell(1, 16).Value = "Recommend for Promotion";
                worksheet.Cell(1, 17).Value = "Promotion Status";
                worksheet.Cell(1, 18).Value = "Next Promotion";
                worksheet.Cell(1, 19).Value = "Promotion Justification";

                for (int i = 0; i < reportData.Count; i++)
                {
                    var data = reportData[i];
                    Employee employee = data.Employee;
                    Evaluation latestEval = data.LatestEvaluation;
                    List<Evaluation> evalItems = data.EvaluationItems;
                    int currentRow = i + 2;

                    worksheet.Cell(currentRow, 1).Value = employee.FullName;
                    worksheet.Cell(currentRow, 2).Value = employee.Title;
                    worksheet.Cell(currentRow, 3).Value = employee.Level;
                    worksheet.Cell(currentRow, 4).Value = employee.Email;
                    worksheet.Cell(currentRow, 5).Value = employee.Department;
                    worksheet.Cell(currentRow, 6).Value = employee.Unit;
                    worksheet.Cell(currentRow, 7).Value = data.DirectManagerName;

                    worksheet.Cell(currentRow, 8).Value = evalItems.Where(item => item.ItemType == "Competency").Sum(item => item.Rating ?? 0);
                    worksheet.Cell(currentRow, 9).Value = evalItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId != -1).Sum(item => item.ActualScore ?? 0);
                    worksheet.Cell(currentRow, 10).Value = evalItems.Where(item => item.ItemType == "KPI" && item.OriginalRecordId == -1).Sum(item => item.ActualScore ?? 0);

                    if (latestEval != null)
                    {
                        worksheet.Cell(currentRow, 11).Value = latestEval.PlansAchieved;
                        worksheet.Cell(currentRow, 12).Value = latestEval.PlansImprovement;
                        worksheet.Cell(currentRow, 13).Value = latestEval.Recommomendations;
                        worksheet.Cell(currentRow, 14).Value = FormatSalaryAdjustment(latestEval.SalaryAdjustment);

                        // ---==[ التعديل هنا ]==---
                        // التحقق أولاً إذا كانت التوصية "Nothing"
                        string salaryStatus = latestEval.SalaryAdjustment == SalaryAdjustmentOption.Nothing
                            ? "N/A"
                            : FormatStatus(latestEval.SalaryAdjustmentStatus);
                        worksheet.Cell(currentRow, 15).Value = salaryStatus;

                        bool isRecommended = latestEval.RecommendToPromote == 1;
                        worksheet.Cell(currentRow, 16).Value = isRecommended ? "Yes" : "No";

                        // ---==[ التعديل هنا ]==---
                        // التحقق أولاً إذا كانت التوصية "No"
                        string promotionStatus = !isRecommended
                            ? "N/A"
                            : FormatStatus(latestEval.PromotionStatus);
                        worksheet.Cell(currentRow, 17).Value = promotionStatus;


                        if (isRecommended)
                        {
                            worksheet.Cell(currentRow, 18).Value = GetNextPromotionLevel(employee.Level);
                        }
                        worksheet.Cell(currentRow, 19).Value = latestEval.PromotionJustification;
                    }
                }

                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }


        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> GetRecommendedEmployeesJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var recommendedEvaluations = latestEvaluations
                .Where(e => e != null && e.RecommendToPromote == 1 && e.PromotionStatus == 1)
                .ToList();

            var recommendedHrCodes = recommendedEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = recommendedEvaluations.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => recommendedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = recommendedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);

                    return new
                    {
                        HrCode = emp.HrCode,
                        FullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,

                        OverallScore = allEvaluationItems
                            .Where(item => item.EmployeeHrCode == emp.HrCode)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0)),
                        Level = emp.Level,
                        NextPromotionLevel = GetNextPromotionLevel(emp.Level),
                        PromotionJustification = relevantEvaluation?.PromotionJustification
                    };
                })
                .ToList();

            return Json(employeesData);
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadSubmittedAndConfirmedReport(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // ADDED: Local function for new "fully confirmed" logic.
            bool isFullyConfirmed(Evaluation e) =>
                e != null &&
                e.IsSubmitted == 1 &&
                e.IsConfirmed == 1 &&
                (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);

            // CHANGED: Filter evaluations using the new logic.
            var filteredEvaluations = latestEvaluations
                .Where(isFullyConfirmed)
                .ToList();

            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = filteredEvaluations.Select(e => e.SubmissionIdentifier).ToList();


            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => filteredHrCodes.Contains(e.HrCode))
                .ToListAsync();


            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();


            var managerHrCodes = employees
                // ... (rest of manager lookup)
                .ToList();

            var managerHrCodeList = managerHrCodes
                .Select(m => m.HrCode)
                .ToList();

            // Load all employees from DB
            var allEmployees = await _context.Employees.ToListAsync();

            // Join on HrCode
            var managersList = allEmployees.Join(
                managerHrCodeList,
                emp => emp.HrCode,
                id => id,
                (emp, id) => emp
            );

            // Convert to dictionary
            var managers = managersList.ToDictionary(m => m.HrCode, m => m.FullName);

            var reportData = employees.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers),
                LatestEvaluation = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode),
                EvaluationItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
            }).ToList();

            return CreateMasterReportExcelFile("SubmittedAndConfirmed", reportData.Cast<dynamic>().ToList());
        }


        public IActionResult DownloadDepartmentSubmittedNotConfirmed(string departmentName)
        {
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();
            var deptEmployeeHrCodes = _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToList();

            // CHANGED: Apply new "not confirmed" logic for department-specific download.
            var submittedInDept = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1 && deptEmployeeHrCodes.Contains(e.EmployeeHrCode));

            bool isFullyConfirmed(Evaluation e) =>
                e.IsConfirmed == 1 &&
                (e.RecommendToPromote == 0 || e.PromotionStatus == 1) &&
                (e.SalaryAdjustment == SalaryAdjustmentOption.Nothing || e.SalaryAdjustmentStatus == 1);

            var filteredEvaluations = submittedInDept
                .Where(e => !isFullyConfirmed(e))
                .ToList();

            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = filteredEvaluations.Select(e => e.SubmissionIdentifier).ToList();
            var employees = _context.Employees.Where(e => filteredHrCodes.Contains(e.HrCode)).ToList();
            var allEvaluationItems = _context.Evaluations.Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier)).ToList();
            var managerHrCodes = employees.Select(e => e.SubUnitManagerHrCode).Union(employees.Select(e => e.UnitManagerHrCode)).Union(employees.Select(e => e.DepartmentManagerHrCode)).Where(code => code.HasValue).Select(code => code.Value).Distinct().ToList();
            var managers = _context.Employees.Where(e => managerHrCodes.Contains(e.HrCode)).ToDictionary(m => m.HrCode, m => m.FullName);
            var reportData = employees.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers),
                LatestEvaluation = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode),
                EvaluationItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
            }).ToList();
            return CreateMasterReportExcelFile($"SubmittedNotConfirmed_{departmentName.Replace(" ", "_")}", reportData.Cast<dynamic>().ToList());
        }

        public IActionResult DownloadDepartmentAllSubmitted(string departmentName)
        {
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();
            var deptEmployeeHrCodes = _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToList();
            var filteredEvaluations = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1 && deptEmployeeHrCodes.Contains(e.EmployeeHrCode))
                .ToList();
            var filteredHrCodes = filteredEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = filteredEvaluations.Select(e => e.SubmissionIdentifier).ToList();
            var employees = _context.Employees.Where(e => filteredHrCodes.Contains(e.HrCode)).ToList();
            var allEvaluationItems = _context.Evaluations.Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier)).ToList();
            var managerHrCodes = employees.Select(e => e.SubUnitManagerHrCode).Union(employees.Select(e => e.UnitManagerHrCode)).Union(employees.Select(e => e.DepartmentManagerHrCode)).Where(code => code.HasValue).Select(code => code.Value).Distinct().ToList();
            var managers = _context.Employees.Where(e => managerHrCodes.Contains(e.HrCode)).ToDictionary(m => m.HrCode, m => m.FullName);
            var reportData = employees.Select(emp => new
            {
                Employee = emp,
                DirectManagerName = GetManagerName(emp, managers),
                LatestEvaluation = filteredEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode),
                EvaluationItems = allEvaluationItems.Where(item => item.EmployeeHrCode == emp.HrCode).ToList()
            }).ToList();
            return CreateMasterReportExcelFile($"AllSubmitted_{departmentName.Replace(" ", "_")}", reportData.Cast<dynamic>().ToList());
        }

        private double GetExpectedYearsForLevel(string currentLevel)
        {
            if (string.IsNullOrWhiteSpace(currentLevel))
            {
                return 0;
            }
            switch (currentLevel.ToLower().Trim())
            {
                case "junior": return 2.0;
                case "senior": return 3.0;
                case "team leader": return 3.0;
                case "supervisory":
                case "act as supervisory": return 4.0;
                case "senior supervisory": return 4.0;
                case "managerial": return 5.0;
                case "senior managerial": return 5.0;
                case "director": return 6.0;
                default: return 0;
            }
        }

        private double CalculateMedian(IEnumerable<int> numbers)
        {
            if (numbers == null || !numbers.Any())
            {
                return 0;
            }
            var sortedNumbers = numbers.OrderBy(n => n).ToList();
            int count = sortedNumbers.Count;
            int mid = count / 2;
            if (count % 2 == 0)
            {
                return (sortedNumbers[mid - 1] + sortedNumbers[mid]) / 2.0;
            }
            else
            {
                return sortedNumbers[mid];
            }
        }

        private class EmployeeScores
        {
            public int HrCode { get; set; }
            public int CompetencyScore { get; set; }
            public int KpiScore { get; set; }
            public int AdherenceScore { get; set; }
            public int OverallScore => CompetencyScore + KpiScore + AdherenceScore;
        }

        private class EmployeeWorkStyleData
        {
            public EmployeeScores Score { get; set; }
            public BioData Bio { get; set; }
        }

        private double CalculateStandardDeviation(IEnumerable<int> numbers)
        {
            if (numbers == null || numbers.Count() < 2)
            {
                return 0;
            }
            double avg = numbers.Average();
            double sumOfSquares = numbers.Sum(num => Math.Pow(num - avg, 2));
            return Math.Sqrt(sumOfSquares / numbers.Count());
        }

        private double CalculateChiSquaredPValue(double[,] contingencyTable)
        {
            int numRows = contingencyTable.GetLength(0);
            int numCols = contingencyTable.GetLength(1);
            double[] rowTotals = new double[numRows];
            double[] colTotals = new double[numCols];
            double grandTotal = 0;
            for (int i = 0; i < numRows; i++)
            {
                for (int j = 0; j < numCols; j++)
                {
                    rowTotals[i] += contingencyTable[i, j];
                    colTotals[j] += contingencyTable[i, j];
                }
            }
            grandTotal = rowTotals.Sum();
            if (grandTotal == 0) return 1.0;
            double chiSquaredStatistic = 0;
            for (int i = 0; i < numRows; i++)
            {
                for (int j = 0; j < numCols; j++)
                {
                    double expected = (rowTotals[i] * colTotals[j]) / grandTotal;
                    if (expected == 0) continue;
                    double observed = contingencyTable[i, j];
                    chiSquaredStatistic += Math.Pow(observed - expected, 2) / expected;
                }
            }
            int degreesOfFreedom = (numRows - 1) * (numCols - 1);
            if (degreesOfFreedom <= 0) return 1.0;
            return 1.0 - ChiSquared.CDF(degreesOfFreedom, chiSquaredStatistic);
        }

        public static class StatisticsHelper
        {
            public static double GetAnovaPValue(List<double[]> groups)
            {
                int k = groups.Count;
                int n = groups.Sum(g => g.Length);
                double grandMean = groups.SelectMany(g => g).Average();
                double ssBetween = groups.Sum(g => g.Length * Math.Pow(g.Average() - grandMean, 2));
                double ssWithin = groups.Sum(g => g.Sum(x => Math.Pow(x - g.Average(), 2)));
                int dfBetween = k - 1;
                int dfWithin = n - k;
                double msBetween = ssBetween / dfBetween;
                double msWithin = ssWithin / dfWithin;
                double fStatistic = msBetween / msWithin;
                double pValue = 1.0 - FisherSnedecor.CDF(dfBetween, dfWithin, fStatistic);
                return pValue;
            }
        }

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> DownloadPendingAppraisals(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var pendingEvaluationsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          join approver in _context.Employees on eval.CurrentApproverHrCode equals approver.HrCode
                                          where (eval.WorkflowStatus == (int)WorkflowStatus.InProgress || eval.WorkflowStatus == (int)WorkflowStatus.Draft)
                                             && companyEmployeeHrCodes.Contains(eval.EmployeeHrCode) // --- MODIFIED ---
                                          select new
                                          {
                                              eval.SubmissionIdentifier,
                                              emp.HrCode,
                                              emp.FullName,
                                              emp.Department,
                                              emp.Unit,
                                              ApproverFullName = approver.FullName
                                          };
            var results = await pendingEvaluationsQuery.ToListAsync();
            var distinctPendingList = results
                .GroupBy(r => r.SubmissionIdentifier)
                .Select(g => g.First())
                .Select(r => new PendingAppraisalViewModel
                {
                    EmployeeHrCode = r.HrCode,
                    EmployeeFullName = r.FullName,
                    Department = r.Department,
                    EmployeeUnit = r.Unit,
                    PendingWithManagerName = r.ApproverFullName
                })
                .ToList();
            return CreatePendingAppraisalsExcelFile("CompanyWide_Pending_Appraisals", distinctPendingList);
        }

        private FileResult CreatePendingAppraisalsExcelFile(string fileName, List<PendingAppraisalViewModel> data)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Pending Appraisals");
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#4A7BFF");
                headerRow.Style.Font.FontColor = XLColor.White;
                worksheet.Cell(1, 1).Value = "Employee HR Code";
                worksheet.Cell(1, 2).Value = "Employee Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Unit";
                worksheet.Cell(1, 5).Value = "Pending With Manager";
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

        private string FormatSalaryAdjustment(SalaryAdjustmentOption adjustment)
        {
            switch (adjustment)
            {
                case SalaryAdjustmentOption.Nothing:
                    return "Nothing";
                case SalaryAdjustmentOption.FivePercent:
                    return "5%";
                case SalaryAdjustmentOption.TenPercent:
                    return "10%";
                default:
                    return "N/A";
            }
        }
        private string FormatStatus(int status)
        {
            switch (status)
            {
                case 0: return "Pending";
                case 1: return "Approved";
                case 2: return "Rejected";
                default: return "N/A";
            }
        }

        // In HrTrackingController.cs

        // --- MODIFIED --- Added company parameter
        public async Task<IActionResult> GetApprovedSalaryAdjustmentsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var approvedAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 1)
                .ToList();

            var employeeHrCodes = approvedAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = approvedAdjustmentEvals.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = approvedAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    var overallScore = allEvaluationItems
                        .Where(item => item.EmployeeHrCode == emp.HrCode)
                        .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                    return new HrTrackingSalaryAdjustmentRequestInfo
                    {
                        EmployeeHrCode = emp.HrCode,
                        EmployeeFullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,
                        OverallScore = overallScore,
                        CurrentLevel = emp.Level,
                        RequestedAdjustment = FormatSalaryAdjustment(relevantEvaluation.SalaryAdjustment),
                        Justification = relevantEvaluation?.PromotionJustification // Uses the same justification field
                    };
                })
                .ToList();

            return Json(employeesData);
        }


        // In HrTrackingController.cs

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> GetPendingPromotionsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // Filter for PENDING (Status == 0)
            // Filter for PENDING (Status == 0) AND a COMPLETED workflow (IsSubmitted == 1)
            var pendingEvaluations = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0)
                .ToList();

            var pendingHrCodes = pendingEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = pendingEvaluations.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => pendingHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // Get all managers for an efficient lookup
            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string approverName = "N/A";

                    // Find the approver's name
                    if (relevantEvaluation?.PromotionApproverHrCode.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.PromotionApproverHrCode.Value, out approverName);
                    }

                    return new
                    {
                        HrCode = emp.HrCode,
                        FullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,
                        OverallScore = allEvaluationItems
                            .Where(item => item.EmployeeHrCode == emp.HrCode)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0)),
                        Level = emp.Level,
                        NextPromotionLevel = GetNextPromotionLevel(emp.Level),
                        PromotionJustification = relevantEvaluation?.PromotionJustification,
                        PendingWith = approverName ?? "N/A" // Add the approver name
                    };
                })
                .ToList();

            return Json(employeesData);
        }

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> GetPendingSalaryAdjustmentsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // Filter for PENDING (Status == 0)
            var pendingAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0)
                .ToList();

            var employeeHrCodes = pendingAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = pendingAdjustmentEvals.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // Get all managers for an efficient lookup
            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    var overallScore = allEvaluationItems
                        .Where(item => item.EmployeeHrCode == emp.HrCode)
                        .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                    string approverName = "N/A";

                    // Find the approver's name
                    if (relevantEvaluation?.SalaryAdjustmentApproverHrCode.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.SalaryAdjustmentApproverHrCode.Value, out approverName);
                    }

                    return new HrTrackingSalaryAdjustmentRequestInfo
                    {
                        EmployeeHrCode = emp.HrCode,
                        EmployeeFullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,
                        OverallScore = overallScore,
                        CurrentLevel = emp.Level,
                        RequestedAdjustment = FormatSalaryAdjustment(relevantEvaluation.SalaryAdjustment),
                        Justification = relevantEvaluation?.PromotionJustification,
                        PendingWith = approverName ?? "N/A" // Add the approver name
                    };
                })
                .ToList();

            return Json(employeesData);
        }

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> GetRejectedPromotionsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // Filter for REJECTED (Status == 2)
            var rejectedEvaluations = latestEvaluations
                .Where(e => e != null && e.PromotionStatus == 2)
                .ToList();

            var rejectedHrCodes = rejectedEvaluations.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = rejectedEvaluations.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => rejectedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = rejectedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string rejectedByName = "N/A";

                    if (relevantEvaluation?.PromotionDecisionBy.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.PromotionDecisionBy.Value, out rejectedByName);
                    }

                    return new
                    {
                        HrCode = emp.HrCode,
                        FullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,
                        OverallScore = allEvaluationItems
                            .Where(item => item.EmployeeHrCode == emp.HrCode)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0)),
                        Level = emp.Level,
                        RejectionReason = relevantEvaluation?.PromotionRejectionReason,
                        RejectedBy = rejectedByName ?? "N/A"
                    };
                })
                .ToList();

            return Json(employeesData);
        }

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> DownloadRejectedPromotions(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var rejectedEvaluations = latestEvaluations
                .Where(e => e != null && e.PromotionStatus == 2)
                .ToList();

            var rejectedHrCodes = rejectedEvaluations.Select(e => e.EmployeeHrCode).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => rejectedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = rejectedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string rejectedByName = "N/A";

                    if (relevantEvaluation?.PromotionDecisionBy.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.PromotionDecisionBy.Value, out rejectedByName);
                    }

                    return new
                    {
                        Employee = emp,
                        RejectionReason = relevantEvaluation?.PromotionRejectionReason,
                        RejectedBy = rejectedByName ?? "N/A"
                    };
                })
                .ToList();

            return CreateRejectedExcelFile("Rejected_Promotions", reportData.Cast<dynamic>().ToList());
        }

        // === ADDED ACTIONS FOR REJECTED SALARY ADJUSTMENTS ===

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> GetRejectedSalaryAdjustmentsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // Filter for REJECTED (Status == 2)
            var rejectedAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustmentStatus == 2)
                .ToList();

            var employeeHrCodes = rejectedAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();
            var submissionIdentifiers = rejectedAdjustmentEvals.Select(e => e.SubmissionIdentifier).ToList();

            var allEvaluationItems = _context.Evaluations
                .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                .ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var employeesData = employees
                .Select(emp => {
                    var relevantEvaluation = rejectedAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    var overallScore = allEvaluationItems
                        .Where(item => item.EmployeeHrCode == emp.HrCode)
                        .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                    string rejectedByName = "N/A";

                    if (relevantEvaluation?.SalaryAdjustmentDecisionBy.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.SalaryAdjustmentDecisionBy.Value, out rejectedByName);
                    }

                    return new
                    {
                        EmployeeHrCode = emp.HrCode,
                        EmployeeFullName = emp.FullName,
                        Department = emp.Department,
                        Title = emp.Title,
                        OverallScore = overallScore,
                        CurrentLevel = emp.Level,
                        Justification = relevantEvaluation?.PromotionJustification, // Re-using this field
                        RejectionReason = relevantEvaluation?.SalaryAdjustmentRejectionReason,
                        RejectedBy = rejectedByName ?? "N/A"
                    };
                })
                .ToList();

            return Json(employeesData);
        }

        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> DownloadRejectedSalaryAdjustments(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var rejectedAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustmentStatus == 2)
                .ToList();

            var employeeHrCodes = rejectedAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employees = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            var managers = _context.Employees.AsNoTracking().ToDictionary(e => e.HrCode, e => e.FullName);

            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = rejectedAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string rejectedByName = "N/A";

                    if (relevantEvaluation?.SalaryAdjustmentDecisionBy.HasValue == true)
                    {
                        managers.TryGetValue(relevantEvaluation.SalaryAdjustmentDecisionBy.Value, out rejectedByName);
                    }

                    return new
                    {
                        Employee = emp,
                        RejectionReason = relevantEvaluation?.SalaryAdjustmentRejectionReason,
                        RejectedBy = rejectedByName ?? "N/A"
                    };
                })
                .ToList();

            return CreateRejectedExcelFile("Rejected_Salary_Adjustments", reportData.Cast<dynamic>().ToList());
        }

        private FileResult CreateRejectedExcelFile(string fileName, List<dynamic> reportData)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Rejected Requests");
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Title";
                worksheet.Cell(1, 5).Value = "Level";
                worksheet.Cell(1, 6).Value = "Rejected By";
                worksheet.Cell(1, 7).Value = "Rejection Reason";
                worksheet.Row(1).Style.Font.Bold = true;
                worksheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#F87171"); // Red color
                worksheet.Row(1).Style.Font.FontColor = XLColor.White;

                for (int i = 0; i < reportData.Count; i++)
                {
                    var data = reportData[i];
                    Employee employee = data.Employee;
                    int row = i + 2;

                    worksheet.Cell(row, 1).Value = employee.HrCode;
                    worksheet.Cell(row, 2).Value = employee.FullName;
                    worksheet.Cell(row, 3).Value = employee.Department;
                    worksheet.Cell(row, 4).Value = employee.Title;
                    worksheet.Cell(row, 5).Value = employee.Level;
                    worksheet.Cell(row, 6).Value = data.RejectedBy;
                    worksheet.Cell(row, 7).Value = data.RejectionReason;
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        // In HrTrackingController.cs

        private FileResult CreateApprovedSalaryExcelFile(string fileName, List<Employee> employees, List<Evaluation> evaluations)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Approved Salary");
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Current Level";
                worksheet.Cell(1, 5).Value = "Requested Adjustment";
                worksheet.Cell(1, 6).Value = "Justification";
                worksheet.Row(1).Style.Font.Bold = true;
                worksheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#2DD4BF"); // Green
                worksheet.Row(1).Style.Font.FontColor = XLColor.Black;

                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    var evaluation = evaluations.FirstOrDefault(e => e.EmployeeHrCode == employee.HrCode);
                    worksheet.Cell(i + 2, 1).Value = employee.HrCode;
                    worksheet.Cell(i + 2, 2).Value = employee.FullName;
                    worksheet.Cell(i + 2, 3).Value = employee.Department;
                    worksheet.Cell(i + 2, 4).Value = employee.Level;
                    worksheet.Cell(i + 2, 5).Value = evaluation != null ? FormatSalaryAdjustment(evaluation.SalaryAdjustment) : "N/A";
                    worksheet.Cell(i + 2, 6).Value = evaluation?.PromotionJustification; // Re-using justification field
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        private FileResult CreatePendingExcelFile(string fileName, List<dynamic> reportData)
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Pending Requests");
                worksheet.Cell(1, 1).Value = "HR Code";
                worksheet.Cell(1, 2).Value = "Full Name";
                worksheet.Cell(1, 3).Value = "Department";
                worksheet.Cell(1, 4).Value = "Title";
                worksheet.Cell(1, 5).Value = "Level";
                worksheet.Cell(1, 6).Value = "Pending With";
                worksheet.Cell(1, 7).Value = "Justification";
                worksheet.Row(1).Style.Font.Bold = true;
                worksheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#A78BFA"); // Purple
                worksheet.Row(1).Style.Font.FontColor = XLColor.White;

                for (int i = 0; i < reportData.Count; i++)
                {
                    var data = reportData[i];
                    Employee employee = data.Employee;
                    int row = i + 2;

                    worksheet.Cell(row, 1).Value = employee.HrCode;
                    worksheet.Cell(row, 2).Value = employee.FullName;
                    worksheet.Cell(row, 3).Value = employee.Department;
                    worksheet.Cell(row, 4).Value = employee.Title;
                    worksheet.Cell(row, 5).Value = employee.Level;
                    worksheet.Cell(row, 6).Value = data.PendingWith;
                    worksheet.Cell(row, 7).Value = data.Justification;
                }
                worksheet.Columns().AdjustToContents();
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{fileName}.xlsx");
                }
            }
        }

        // --- ADDED --- JSON endpoint for the main dashboard modal (from request 1)
        // --- MODIFIED --- Added company parameter
        [HttpGet]
        public async Task<IActionResult> GetPendingAppraisalsJson(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var pendingEvaluationsQuery = from eval in _context.Evaluations
                                          join emp in _context.Employees on eval.EmployeeHrCode equals emp.HrCode
                                          join approver in _context.Employees on eval.CurrentApproverHrCode equals approver.HrCode
                                          where (eval.WorkflowStatus == (int)WorkflowStatus.InProgress || eval.WorkflowStatus == (int)WorkflowStatus.Draft)
                                            && companyEmployeeHrCodes.Contains(eval.EmployeeHrCode) // --- MODIFIED ---
                                          select new
                                          {
                                              eval.SubmissionIdentifier,
                                              emp.HrCode,
                                              emp.FullName,
                                              emp.Department,
                                              emp.Unit,
                                              ApproverFullName = approver.FullName
                                          };
            var results = await pendingEvaluationsQuery.ToListAsync();

            var distinctPendingList = results
                .GroupBy(r => r.SubmissionIdentifier)
                .Select(g => g.First())
                .Select(r => new
                {
                    EmployeeHrCode = r.HrCode,
                    EmployeeFullName = r.FullName,
                    Department = r.Department,
                    EmployeeUnit = r.Unit,
                    PendingWithManagerName = r.ApproverFullName
                })
                .ToList();

            return Json(distinctPendingList);
        }

        // --- ADDED --- JSON endpoint for the new Manager Pending Items modal (from request 2)
        // --- MODIFIED --- Added company parameter
        [HttpGet]
        // [GET] /HrTracking/GetPendingEmployeesForManager
        public async Task<IActionResult> GetPendingEmployeesForManager(int managerHrCode, string company = null)
        {
            // 1. Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();

            // 2. Get HashSet of Employee HR Codes for each category
            // Appraisals
            var appraisalHrCodes = await _context.Evaluations
                .Where(e => (e.WorkflowStatus == (int)WorkflowStatus.InProgress || e.WorkflowStatus == (int)WorkflowStatus.Draft)
                            && e.CurrentApproverHrCode == managerHrCode
                            && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            // Promotions
            var promotionHrCodes = await _context.Evaluations
                .Where(e => e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0
                            && e.PromotionApproverHrCode == managerHrCode
                            && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            // Salary Adjustments
            var salaryHrCodes = await _context.Evaluations
                .Where(e => e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0
                            && e.SalaryAdjustmentApproverHrCode == managerHrCode
                            && companyEmployeeHrCodes.Contains(e.EmployeeHrCode))
                .Select(e => e.EmployeeHrCode)
                .Distinct()
                .ToListAsync();

            // 3. Combine unique HR codes to fetch employee details
            var allUniqueHrCodes = appraisalHrCodes
                .Union(promotionHrCodes)
                .Union(salaryHrCodes)
                .Distinct()
                .ToList();

            var employees = await _context.Employees
                .Where(e => allUniqueHrCodes.Contains(e.HrCode))
                .Select(e => new
                {
                    e.FullName,
                    e.HrCode,
                    e.Department,
                    e.Unit
                })
                .OrderBy(e => e.FullName)
                .ToListAsync();

            // 4. Construct the final result with the "RequestType" string
            var result = employees.Select(e =>
            {
                var types = new List<string>();
                if (appraisalHrCodes.Contains(e.HrCode)) types.Add("Appraisal");
                if (promotionHrCodes.Contains(e.HrCode)) types.Add("Promotion");
                if (salaryHrCodes.Contains(e.HrCode)) types.Add("Salary Adj.");

                return new
                {
                    EmployeeName = e.FullName,
                    HrCode = e.HrCode,
                    Department = e.Department,
                    Unit = e.Unit,
                    RequestType = string.Join(", ", types) // e.g., "Appraisal, Promotion"
                };
            });

            return Json(result);
        }

        // --- ADDED --- This method was missing but called by Index.cshtml
        [HttpGet]
        public async Task<IActionResult> DownloadApprovedSalaryAdjustments(string company = null)
        {
            // --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // --- MODIFIED ---
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            var approvedAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 1)
                .ToList();

            var employeeHrCodes = approvedAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();

            // --- MODIFIED --- Use filtered employeeQuery
            var employeesToDownload = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            return CreateApprovedSalaryExcelFile("Approved_Salary_Adjustments", employeesToDownload, approvedAdjustmentEvals);
        }

        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadPendingPromotions(string company = null)
        {
            // 1. --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            // 2. Get latest evaluations
            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filtered by company
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // 3. Filter for PENDING (Status == 0) AND a COMPLETED workflow (IsSubmitted == 1)
            var pendingEvaluations = latestEvaluations
                .Where(e => e != null && e.IsSubmitted == 1 && e.RecommendToPromote == 1 && e.PromotionStatus == 0)
                .ToList();

            // 4. Get employee HR codes
            var pendingHrCodes = pendingEvaluations.Select(e => e.EmployeeHrCode).ToList();

            // 5. Get employee details
            var employees = await employeeQuery
                .Where(e => pendingHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Get manager (approver) details
            var managerHrCodes = pendingEvaluations
                .Where(e => e.PromotionApproverHrCode.HasValue)
                .Select(e => e.PromotionApproverHrCode.Value)
                .Distinct()
                .ToList();

            // --- MODIFIED --- Using HashSet fix
            var allEmployees = await _context.Employees.ToListAsync();
            var managerHrCodeSet = new HashSet<int>(managerHrCodes);
            var managersList = allEmployees
                .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
            var managers = managersList.ToDictionary(m => m.HrCode, m => m);
            // --- END FIX ---

            // 7. Build the report data
            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string approverName = "N/A";

                    if (relevantEvaluation?.PromotionApproverHrCode.HasValue == true)
                    {
                        // Use the helper function to safely get the name
                        if (managers.TryGetValue(relevantEvaluation.PromotionApproverHrCode.Value, out var approver))
                        {
                            approverName = approver.FullName;
                        }
                    }

                    return new
                    {
                        Employee = emp, // Pass the whole employee object
                        Justification = relevantEvaluation?.PromotionJustification,
                        PendingWith = approverName ?? "N/A"
                    };
                })
                .ToList();

            // 8. Create and return the Excel file using your existing helper
            return CreatePendingExcelFile("Pending_Promotions", reportData.Cast<dynamic>().ToList());
        }

        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadPendingSalaryAdjustments(string company = null)
        {
            // 1. --- ADDED --- Base query filter for company
            IQueryable<Employee> employeeQuery = _context.Employees.AsQueryable();
            if (!string.IsNullOrEmpty(company) && Enum.TryParse<Employee.Company>(company, out var companyEnum))
            {
                employeeQuery = employeeQuery.Where(e => e.CompanyName == companyEnum);
            }
            var companyEmployeeHrCodes = await employeeQuery.Select(e => e.HrCode).ToListAsync();
            // --- END ---

            // 2. Get latest evaluations
            var latestEvaluations = _context.Evaluations
                .Where(e => companyEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filtered by company
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList();

            // 3. Filter for PENDING salary adjustments (Status == 0)
            var pendingAdjustmentEvals = latestEvaluations
                .Where(e => e != null && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing && e.SalaryAdjustmentStatus == 0)
                .ToList();

            // 4. Get employee HR codes
            var employeeHrCodes = pendingAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();

            // 5. Get employee details
            var employees = await employeeQuery
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Get manager (approver) details
            var managerHrCodes = pendingAdjustmentEvals
                .Where(e => e.SalaryAdjustmentApproverHrCode.HasValue)
                .Select(e => e.SalaryAdjustmentApproverHrCode.Value)
                .Distinct()
                .ToList();

            // --- MODIFIED --- Using HashSet fix
            var allEmployees = await _context.Employees.ToListAsync();
            var managerHrCodeSet = new HashSet<int>(managerHrCodes);
            var managersList = allEmployees
                .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
            var managers = managersList.ToDictionary(m => m.HrCode, m => m);
            // --- END FIX ---

            // 7. Build the report data
            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string approverName = "N/A";

                    if (relevantEvaluation?.SalaryAdjustmentApproverHrCode.HasValue == true)
                    {
                        // Use the helper function to safely get the name
                        if (managers.TryGetValue(relevantEvaluation.SalaryAdjustmentApproverHrCode.Value, out var approver))
                        {
                            approverName = approver.FullName;
                        }
                    }

                    return new
                    {
                        Employee = emp, // Pass the whole employee object
                        Justification = relevantEvaluation?.PromotionJustification, // Re-using this field
                        PendingWith = approverName ?? "N/A"
                    };
                })
                .ToList();

            // 8. Create and return the Excel file using your existing helper
            return CreatePendingExcelFile("Pending_Salary_Adjustments", reportData.Cast<dynamic>().ToList());
        }

        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadDepartmentPendingPromotions(string departmentName)
        {
            // 1. Get latest evaluations (all of them, we'll filter soon)
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList(); // ToList() is fine here, we filter in-memory next

            // 2. Get HR codes for employees *only* in this department
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            // 3. Filter evaluations for pending promotions *in this department*
            var pendingEvaluations = latestEvaluations
                .Where(e => e != null
                            && e.IsSubmitted == 1
                            && e.RecommendToPromote == 1
                            && e.PromotionStatus == 0
                            && deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // <-- The department filter
                .ToList();

            // 4. Get the HR codes of the pending employees
            var pendingHrCodes = pendingEvaluations.Select(e => e.EmployeeHrCode).ToList();

            // 5. Get the actual Employee objects for the report
            var employees = await _context.Employees
                .Where(e => pendingHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Get the manager (approver) HR codes
            var managerHrCodes = pendingEvaluations
                .Where(e => e.PromotionApproverHrCode.HasValue)
                .Select(e => e.PromotionApproverHrCode.Value)
                .Distinct()
                .ToList();

            // 7. --- MODIFIED --- Using HashSet fix
            var allEmployees = await _context.Employees.ToListAsync();
            var managerHrCodeSet = new HashSet<int>(managerHrCodes);
            var managersList = allEmployees
                .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
            var managers = managersList.ToDictionary(m => m.HrCode, m => m);
            // --- END FIX ---

            // 8. Build the report data
            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string approverName = "N/A";

                    if (relevantEvaluation?.PromotionApproverHrCode.HasValue == true)
                    {
                        if (managers.TryGetValue(relevantEvaluation.PromotionApproverHrCode.Value, out var approver))
                        {
                            approverName = approver.FullName;
                        }
                    }

                    return new
                    {
                        Employee = emp, // Pass the whole employee object
                        Justification = relevantEvaluation?.PromotionJustification,
                        PendingWith = approverName ?? "N/A"
                    };
                })
                .ToList();

            // 9. Create and return the Excel file
            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "Dept" : departmentName.Replace(" ", "_");
            return CreatePendingExcelFile($"Pending_Promotions_{safeDepartmentName}", reportData.Cast<dynamic>().ToList());
        }


        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadDepartmentPendingSalaryAdjustments(string departmentName)
        {
            // 1. Get latest evaluations (all of them, we'll filter soon)
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList(); // ToList() is fine here, we filter in-memory next

            // 2. Get HR codes for employees *only* in this department
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            // 3. Filter evaluations for pending salary adjustments *in this department*
            var pendingAdjustmentEvals = latestEvaluations
                .Where(e => e != null
                            && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                            && e.SalaryAdjustmentStatus == 0
                            && deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // <-- The department filter
                .ToList();

            // 4. Get the HR codes of the pending employees
            var employeeHrCodes = pendingAdjustmentEvals.Select(e => e.EmployeeHrCode).ToList();

            // 5. Get the actual Employee objects for the report
            var employees = await _context.Employees
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Get the manager (approver) HR codes
            var managerHrCodes = pendingAdjustmentEvals
                .Where(e => e.SalaryAdjustmentApproverHrCode.HasValue)
                .Select(e => e.SalaryAdjustmentApproverHrCode.Value)
                .Distinct()
                .ToList();

            // 7. --- MODIFIED --- Using HashSet fix
            var allEmployees = await _context.Employees.ToListAsync();
            var managerHrCodeSet = new HashSet<int>(managerHrCodes);
            var managersList = allEmployees
                .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
            var managers = managersList.ToDictionary(m => m.HrCode, m => m);
            // --- END FIX ---

            // 8. Build the report data
            var reportData = employees
                .Select(emp => {
                    var relevantEvaluation = pendingAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);
                    string approverName = "N/A";

                    if (relevantEvaluation?.SalaryAdjustmentApproverHrCode.HasValue == true)
                    {
                        if (managers.TryGetValue(relevantEvaluation.SalaryAdjustmentApproverHrCode.Value, out var approver))
                        {
                            approverName = approver.FullName;
                        }
                    }

                    return new
                    {
                        Employee = emp, // Pass the whole employee object
                        Justification = relevantEvaluation?.PromotionJustification, // Re-using this field
                        PendingWith = approverName ?? "N/A"
                    };
                })
                .ToList();

            // 9. Create and return the Excel file
            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "Dept" : departmentName.Replace(" ", "_");
            return CreatePendingExcelFile($"Pending_Salary_Adjustments_{safeDepartmentName}", reportData.Cast<dynamic>().ToList());
        }

        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadDepartmentApprovedPromotions(string departmentName)
        {
            // 1. Get latest evaluations (all of them, we'll filter soon)
            var latestEvaluations = _context.Evaluations
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList(); // ToList() is fine here, we filter in-memory next

            // 2. Get HR codes for employees *only* in this department
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            // 3. Filter evaluations for APPROVED promotions *in this department*
            var recommendedEvaluations = latestEvaluations
                .Where(e => e != null
                            && e.RecommendToPromote == 1
                            && e.PromotionStatus == 1 // 1 == Approved
                            && deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // <-- The department filter
                .ToList();

            // 4. Get the HR codes of the approved employees
            var recommendedHrCodes = recommendedEvaluations
                .Select(e => e.EmployeeHrCode)
                .ToList();

            // 5. Get the actual Employee objects for the report
            var employeesToDownload = await _context.Employees
                .Where(e => recommendedHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Create and return the Excel file using your existing helper
            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "Dept" : departmentName.Replace(" ", "_");
            return CreatePromotionExcelFile($"ApprovedPromotions_{safeDepartmentName}", employeesToDownload, recommendedEvaluations);
        }

        // --- MODIFIED --- Made async, added Try-Catch, and optimized the query
        [HttpGet]
        public async Task<IActionResult> GetDepartmentApprovedPromotionsJson(string departmentName)
        {
            try
            {
                // 1. Get HR codes for employees *only* in this department
                var deptEmployeeHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                if (!deptEmployeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty if no employees
                }

                // 2. Get the latest evaluations for *only* these employees
                var latestEvaluations = _context.Evaluations
                    .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filter by department first
                    .GroupBy(e => e.EmployeeHrCode)
                    .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                    .ToList(); // ToList is fine, we filter in-memory next

                // 3. Filter for APPROVED promotions
                var recommendedEvaluations = latestEvaluations
                    .Where(e => e != null
                                && e.RecommendToPromote == 1
                                && e.PromotionStatus == 1) // 1 == Approved
                    .ToList();

                // 4. Get the HR codes and Submission GUIDs
                var recommendedHrCodes = recommendedEvaluations
                    .Select(e => e.EmployeeHrCode)
                    .ToList();

                var submissionIdentifiers = recommendedEvaluations
                    .Select(e => e.SubmissionIdentifier)
                    .ToList();

                if (!recommendedHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty list if no one is approved
                }

                // 5. Get all evaluation items *only* for these submissions
                var allEvaluationItems = await _context.Evaluations
                    .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                    .ToListAsync();

                // 6. Get the Employee objects for the report
                var employees = await _context.Employees
                    .Where(e => recommendedHrCodes.Contains(e.HrCode)) // No need for dept filter, already done
                    .ToListAsync();

                // 7. Build the final data
                var employeesData = employees
                    .Select(emp => {
                        var relevantEvaluation = recommendedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);

                        // Calculate score efficiently by filtering the items list
                        var overallScore = allEvaluationItems
                            .Where(item => item.SubmissionIdentifier == relevantEvaluation.SubmissionIdentifier)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                        return new
                        {
                            HrCode = emp.HrCode,
                            FullName = emp.FullName,
                            Department = emp.Department,
                            Title = emp.Title,
                            OverallScore = overallScore, // Use the new score
                            Level = emp.Level,
                            NextPromotionLevel = GetNextPromotionLevel(emp.Level),
                            PromotionJustification = relevantEvaluation?.PromotionJustification
                        };
                    })
                    .ToList();

                return Json(employeesData);
            }
            catch (Exception ex)
            {
                // This will log the error to your console, helping debug
                Console.WriteLine($"Error in GetDepartmentApprovedPromotionsJson: {ex.Message}");
                // This tells the JavaScript fetch() to fail
                return StatusCode(500, "An internal server error occurred.");
            }
        }

        // --- MODIFIED --- Made async, added Try-Catch, and optimized the query
        [HttpGet]
        public async Task<IActionResult> GetDepartmentApprovedSalaryAdjustmentsJson(string departmentName)
        {
            try
            {
                // 1. Get HR codes for employees *only* in this department
                var deptEmployeeHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                if (!deptEmployeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty if no employees
                }

                // 2. Get the latest evaluations for *only* these employees
                var latestEvaluations = _context.Evaluations
                    .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filter by department first
                    .GroupBy(e => e.EmployeeHrCode)
                    .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                    .ToList(); // ToList is fine, we filter in-memory next

                // 3. Filter for APPROVED salary adjustments
                var approvedAdjustmentEvals = latestEvaluations
                    .Where(e => e != null
                                && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                                && e.SalaryAdjustmentStatus == 1) // 1 == Approved
                    .ToList();

                // 4. Get the HR codes and Submission GUIDs
                var employeeHrCodes = approvedAdjustmentEvals
                    .Select(e => e.EmployeeHrCode)
                    .ToList();

                var submissionIdentifiers = approvedAdjustmentEvals
                    .Select(e => e.SubmissionIdentifier)
                    .ToList();

                if (!employeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty list if no one is approved
                }

                // 5. Get all evaluation items *only* for these submissions
                var allEvaluationItems = await _context.Evaluations
                    .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                    .ToListAsync();

                // 6. Get the Employee objects for the report
                var employees = await _context.Employees
                    .Where(e => employeeHrCodes.Contains(e.HrCode))
                    .ToListAsync();

                // 7. Build the final data (using the HrTrackingSalaryAdjustmentRequestInfo model)
                var employeesData = employees
                    .Select(emp => {
                        var relevantEvaluation = approvedAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);

                        // Calculate score efficiently by filtering the items list
                        var overallScore = allEvaluationItems
                            .Where(item => item.SubmissionIdentifier == relevantEvaluation.SubmissionIdentifier)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                        return new HrTrackingSalaryAdjustmentRequestInfo
                        {
                            EmployeeHrCode = emp.HrCode,
                            EmployeeFullName = emp.FullName,
                            Department = emp.Department,
                            Title = emp.Title,
                            OverallScore = overallScore,
                            CurrentLevel = emp.Level,
                            RequestedAdjustment = FormatSalaryAdjustment(relevantEvaluation.SalaryAdjustment),
                            Justification = relevantEvaluation?.PromotionJustification // Uses the same justification field
                        };
                    })
                    .ToList();

                return Json(employeesData);
            }
            catch (Exception ex)
            {
                // This will log the error to your console, helping debug
                Console.WriteLine($"Error in GetDepartmentApprovedSalaryAdjustmentsJson: {ex.Message}");
                // This tells the JavaScript fetch() to fail
                return StatusCode(500, "An internal server error occurred.");
            }
        }

        // --- ADDED --- This method was missing, causing a 404 error
        [HttpGet]
        public async Task<IActionResult> DownloadDepartmentApprovedSalaryAdjustments(string departmentName)
        {
            // 1. Get HR codes for employees *only* in this department
            var deptEmployeeHrCodes = await _context.Employees
                .Where(e => e.Department == departmentName)
                .Select(e => e.HrCode)
                .ToListAsync();

            if (!deptEmployeeHrCodes.Any())
            {
                // No employees in this dept, return an empty file
                return CreateApprovedSalaryExcelFile($"ApprovedSalary_{departmentName.Replace(" ", "_")}", new List<Employee>(), new List<Evaluation>());
            }

            // 2. Get the latest evaluations for *only* these employees
            var latestEvaluations = _context.Evaluations
                .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filter by department first
                .GroupBy(e => e.EmployeeHrCode)
                .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                .ToList(); // ToList is fine, we filter in-memory next

            // 3. Filter for APPROVED salary adjustments
            var approvedAdjustmentEvals = latestEvaluations
                .Where(e => e != null
                            && e.SalaryAdjustment != SalaryAdjustmentOption.Nothing
                            && e.SalaryAdjustmentStatus == 1) // 1 == Approved
                .ToList();

            // 4. Get the HR codes of the approved employees
            var employeeHrCodes = approvedAdjustmentEvals
                .Select(e => e.EmployeeHrCode)
                .ToList();

            // 5. Get the actual Employee objects for the report
            var employeesToDownload = await _context.Employees
                .Where(e => employeeHrCodes.Contains(e.HrCode))
                .ToListAsync();

            // 6. Create and return the Excel file using your existing helper
            string safeDepartmentName = string.IsNullOrEmpty(departmentName) ? "Dept" : departmentName.Replace(" ", "_");
            return CreateApprovedSalaryExcelFile($"ApprovedSalary_{safeDepartmentName}", employeesToDownload, approvedAdjustmentEvals);
        }

        // --- MODIFIED --- Made async, added Try-Catch, and optimized the query
        [HttpGet]
        public async Task<IActionResult> GetDepartmentRejectedPromotionsJson(string departmentName)
        {
            try
            {
                // 1. Get HR codes for employees *only* in this department
                var deptEmployeeHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                if (!deptEmployeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty if no employees
                }

                // 2. Get the latest evaluations for *only* these employees
                var latestEvaluations = _context.Evaluations
                    .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filter by department first
                    .GroupBy(e => e.EmployeeHrCode)
                    .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                    .ToList(); // ToList is fine, we filter in-memory next

                // 3. Filter for REJECTED promotions (Status == 2)
                var rejectedEvaluations = latestEvaluations
                    .Where(e => e != null
                                && e.PromotionStatus == 2) // 2 == Rejected
                    .ToList();

                // 4. Get the HR codes and Submission GUIDs
                var rejectedHrCodes = rejectedEvaluations
                    .Select(e => e.EmployeeHrCode)
                    .ToList();

                var submissionIdentifiers = rejectedEvaluations
                    .Select(e => e.SubmissionIdentifier)
                    .ToList();

                if (!rejectedHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty list if no one was rejected
                }

                // 5. Get all evaluation items *only* for these submissions
                var allEvaluationItems = await _context.Evaluations
                    .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                    .ToListAsync();

                // 6. Get the Employee objects for the report
                var employees = await _context.Employees
                    .Where(e => rejectedHrCodes.Contains(e.HrCode))
                    .ToListAsync();

                // 7. Get the manager (rejecter) HR codes
                var managerHrCodes = rejectedEvaluations
                    .Where(e => e.PromotionDecisionBy.HasValue)
                    .Select(e => e.PromotionDecisionBy.Value)
                    .Distinct()
                    .ToList();

                // 8. --- MODIFIED --- Using HashSet fix
                var allEmployees = await _context.Employees.ToListAsync();
                var managerHrCodeSet = new HashSet<int>(managerHrCodes);
                var managersList = allEmployees
                    .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
                var managers = managersList.ToDictionary(m => m.HrCode, m => m);
                // --- END FIX ---

                // 9. Build the final data
                var employeesData = employees
                    .Select(emp => {
                        var relevantEvaluation = rejectedEvaluations.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);

                        var overallScore = allEvaluationItems
                            .Where(item => item.SubmissionIdentifier == relevantEvaluation.SubmissionIdentifier)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                        string rejectedByName = "N/A";
                        if (relevantEvaluation?.PromotionDecisionBy.HasValue == true)
                        {
                            if (managers.TryGetValue(relevantEvaluation.PromotionDecisionBy.Value, out var rejecter))
                            {
                                rejectedByName = rejecter.FullName;
                            }
                        }

                        return new
                        {
                            HrCode = emp.HrCode,
                            FullName = emp.FullName,
                            Department = emp.Department,
                            Title = emp.Title,
                            OverallScore = overallScore,
                            Level = emp.Level,
                            RejectionReason = relevantEvaluation?.PromotionRejectionReason ?? "N/A",
                            RejectedBy = rejectedByName
                        };
                    })
                    .ToList();

                return Json(employeesData);
            }
            catch (Exception ex)
            {
                // This will log the error to your console, helping debug
                Console.WriteLine($"Error in GetDepartmentRejectedPromotionsJson: {ex.Message}");
                // This tells the JavaScript fetch() to fail
                return StatusCode(500, "An internal server error occurred.");
            }
        }
        // --- MODIFIED --- Made async, added Try-Catch, and optimized the query
        [HttpGet]
        public async Task<IActionResult> GetDepartmentRejectedSalaryAdjustmentsJson(string departmentName)
        {
            try
            {
                // 1. Get HR codes for employees *only* in this department
                var deptEmployeeHrCodes = await _context.Employees
                    .Where(e => e.Department == departmentName)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                if (!deptEmployeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty if no employees
                }

                // 2. Get the latest evaluations for *only* these employees
                var latestEvaluations = _context.Evaluations
                    .Where(e => deptEmployeeHrCodes.Contains(e.EmployeeHrCode)) // Filter by department first
                    .GroupBy(e => e.EmployeeHrCode)
                    .Select(g => g.OrderByDescending(e => e.EvaluationDate).FirstOrDefault())
                    .ToList(); // ToList is fine, we filter in-memory next

                // 3. Filter for REJECTED salary adjustments (Status == 2)
                var rejectedAdjustmentEvals = latestEvaluations
                    .Where(e => e != null
                                && e.SalaryAdjustmentStatus == 2) // 2 == Rejected
                    .ToList();

                // 4. Get the HR codes and Submission GUIDs
                var employeeHrCodes = rejectedAdjustmentEvals
                    .Select(e => e.EmployeeHrCode)
                    .ToList();

                var submissionIdentifiers = rejectedAdjustmentEvals
                    .Select(e => e.SubmissionIdentifier)
                    .ToList();

                if (!employeeHrCodes.Any())
                {
                    return Json(new List<object>()); // Return empty list if no one was rejected
                }

                // 5. Get all evaluation items *only* for these submissions
                var allEvaluationItems = await _context.Evaluations
                    .Where(e => submissionIdentifiers.Contains(e.SubmissionIdentifier))
                    .ToListAsync();

                // 6. Get the Employee objects for the report
                var employees = await _context.Employees
                    .Where(e => employeeHrCodes.Contains(e.HrCode))
                    .ToListAsync();

                // 7. Get the manager (rejecter) HR codes
                var managerHrCodes = rejectedAdjustmentEvals
                    .Where(e => e.SalaryAdjustmentDecisionBy.HasValue)
                    .Select(e => e.SalaryAdjustmentDecisionBy.Value)
                    .Distinct()
                    .ToList();

                // 8. --- MODIFIED --- Using HashSet fix
                var allEmployees = await _context.Employees.ToListAsync();
                var managerHrCodeSet = new HashSet<int>(managerHrCodes);
                var managersList = allEmployees
                    .Where(emp => managerHrCodeSet.Contains(emp.HrCode));
                var managers = managersList.ToDictionary(m => m.HrCode, m => m);
                // --- END FIX ---

                // 9. Build the final data
                var employeesData = employees
                    .Select(emp => {
                        var relevantEvaluation = rejectedAdjustmentEvals.FirstOrDefault(e => e.EmployeeHrCode == emp.HrCode);

                        var overallScore = allEvaluationItems
                            .Where(item => item.SubmissionIdentifier == relevantEvaluation.SubmissionIdentifier)
                            .Sum(item => (item.Rating ?? 0) + (item.ActualScore ?? 0));

                        string rejectedByName = "N/A";
                        if (relevantEvaluation?.SalaryAdjustmentDecisionBy.HasValue == true)
                        {
                            if (managers.TryGetValue(relevantEvaluation.SalaryAdjustmentDecisionBy.Value, out var rejecter))
                            {
                                rejectedByName = rejecter.FullName;
                            }
                        }

                        return new
                        {
                            EmployeeHrCode = emp.HrCode,
                            EmployeeFullName = emp.FullName,
                            Department = emp.Department,
                            Title = emp.Title,
                            OverallScore = overallScore,
                            CurrentLevel = emp.Level,
                            Justification = relevantEvaluation?.PromotionJustification, // Re-using this field
                            RejectionReason = relevantEvaluation?.SalaryAdjustmentRejectionReason ?? "N/A",
                            RejectedBy = rejectedByName
                        };
                    })
                    .ToList();

                return Json(employeesData);
            }
            catch (Exception ex)
            {
                // This will log the error to your console, helping debug
                Console.WriteLine($"Error in GetDepartmentRejectedSalaryAdjustmentsJson: {ex.Message}");
                // This tells the JavaScript fetch() to fail
                return StatusCode(500, "An internal server error occurred.");
            }
        }



        // --- ADDED: Helper methods copied from CeoDashboardController ---
        // --- for PopulateSalaryData ---

        private async Task<List<HrEmployeeScoreInfo>> CalculateEmployeeScoresForSalary(List<Evaluation> evaluations)
        {
            var result = new List<HrEmployeeScoreInfo>();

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

                result.Add(new HrEmployeeScoreInfo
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

        private decimal CalculatePerformanceIncreaseRate(int score)
        {
            // Based on user's new rates:
            // Excellent (90.50-100): 20%
            // Very Good (85.50-90): 17%
            // Good (75.50-85): 14%
            // Acceptable (65.50-75): 10%
            // Unacceptable (0-65): 0%

            if (score >= 90.50m) return 20m; // Excellent
            if (score >= 85.50m) return 17m; // Very Good
            if (score >= 75.50m) return 14m; // Good
            if (score >= 65.50m) return 10m; // Acceptable
            return 0m;
        }

        private string GetCustomPerformanceRating(int score)
        {
            // Based on user's new ranges:
            if (score >= 90.50m) return "Excellent";  // 90.50+
            if (score >= 85.50m) return "Very Good";  // 85.50 - 90.49
            if (score >= 75.50m) return "Good";       // 75.50 - 85.49
            if (score >= 65.50m) return "Acceptable"; // 65.50 - 75.49
            return "Unacceptable";               // 0-65
        }

        // --- END HELPER METHODS ---

        // --- ADDED: Method to populate salary data, adapted from CeoDashboardController ---
        private async Task PopulateSalaryData(HrTrackingDashboardViewModel viewModel, string company = null)
        {
            // Get all latest salary uploads (INCLUDES ALLOWANCE)
            var latestSalaries = await _context.SalaryUploads
                .GroupBy(s => s.HrCode)
                .Select(g => g.OrderByDescending(s => s.UploadDate).FirstOrDefault())
                .ToListAsync();

            // Build employees query with all filters
            var employeesQuery = _context.Employees.AsQueryable();
            // This method is for the whole company (or filtered company), not a specific department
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

            var employeeScores = await CalculateEmployeeScoresForSalary(latestEvaluations); // Use the newly copied method

            viewModel.SalaryDetails = new List<HrEmployeeSalaryDetail>();

            foreach (var employee in employees)
            {
                var salary = latestSalaries.FirstOrDefault(s => s.HrCode == employee.HrCode);
                decimal baseSalary = salary?.Salary ?? 0;
                decimal allowance = salary?.Allowance ?? 0;
                decimal currentTotalPackage = baseSalary + allowance;

                var scoreInfo = employeeScores.FirstOrDefault(e => e.HrCode == employee.HrCode);

                if (scoreInfo == null)
                {
                    // Add employee with 0 increase if they have salary but no score
                    if (salary != null)
                    {
                        viewModel.SalaryDetails.Add(new HrEmployeeSalaryDetail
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
                    }
                    continue; // Skip employees with no salary and no score
                }

                var evaluation = latestEvaluations
                    .Where(e => e.EmployeeHrCode == employee.HrCode)
                    .GroupBy(e => e.SubmissionIdentifier)
                    .Select(g => g.First())
                    .FirstOrDefault();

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
                string promotionTo = (evaluation?.PromotionStatus == 1) ? GetNextPromotionLevel(employee.Level) : "N/A"; // Uses existing helper in HrTrackingController

                // 8. Add to ViewModel
                viewModel.SalaryDetails.Add(new HrEmployeeSalaryDetail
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

            // Sort by total score descending
            viewModel.SalaryDetails = viewModel.SalaryDetails
                .OrderByDescending(s => s.PerformanceScore)
                .ToList();
        }
    }
}