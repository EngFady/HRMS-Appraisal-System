// Controllers/ReportsController.cs
using emp_demo5.Data;
using emp_demo5.Models;
//using emp_demo5.ViewModels;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;


//[Authorize]
[Authorize(Policy = "HasControllerAccess")]
public class CompetencyReportsController : Controller
{
    private readonly ApplicationDbContext _context;

    public CompetencyReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: /Reports or /Reports/Index
    // This action prepares the data for the main page with department cards.
    public async Task<IActionResult> Index()
    {
        var departmentReports = await _context.Questions
            .GroupBy(q => q.Department)
            .Select(g => new DepartmentReportViewModel
            {
                DepartmentName = g.Key,
                QuestionCount = g.Count(),
                UniqueLevelCount = g.Select(q => q.Level).Distinct().Count(),
                UniqueTitleCount = g.Select(q => q.Title).Distinct().Count(),
                UniqueCompetencyCount = g.Select(q => q.Competency).Distinct().Count()
            })
            .OrderBy(r => r.DepartmentName)
            .ToListAsync();

        return View(departmentReports);
    }

    // GET: /Reports/Dashboard?department=IT
    // This action prepares all the detailed data for a specific department's dashboard.
    public async Task<IActionResult> Dashboard(string department)
    {
        if (string.IsNullOrWhiteSpace(department))
        {
            return NotFound();
        }

        var departmentQuestions = await _context.Questions
            .Where(q => q.Department == department)
            .AsNoTracking()
            .ToListAsync();

        if (!departmentQuestions.Any())
        {
            return NotFound();
        }

        var viewModel = new DepartmentDashboardViewModel
        {
            DepartmentName = department,
            TotalQuestions = departmentQuestions.Count,

            // Data for "Questions per Title" Bar Chart
            QuestionsPerTitleChart = new ChartDataModel
            {
                Labels = departmentQuestions.GroupBy(q => q.Title).Select(g => g.Key).ToList(),
                Data = departmentQuestions.GroupBy(q => q.Title).Select(g => g.Count()).ToList()
            },

            // Data for "Questions per Level" Bar Chart
            QuestionsPerLevelChart = new ChartDataModel
            {
                Labels = departmentQuestions.GroupBy(q => q.Level).Select(g => g.Key).ToList(),
                Data = departmentQuestions.GroupBy(q => q.Level).Select(g => g.Count()).ToList()
            },

            // Data for "Questions per Competency" Donut Chart
            QuestionsPerCompetencyChart = new ChartDataModel
            {
                Labels = departmentQuestions.GroupBy(q => q.Competency).Select(g => g.Key).ToList(),
                Data = departmentQuestions.GroupBy(q => q.Competency).Select(g => g.Count()).ToList()
            },

            // Data for "Top 10 Frequent Questions" Bar Chart
            Top10FrequentQuestions = departmentQuestions
                .GroupBy(q => q.Definition)
                .Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
                .OrderByDescending(kvp => kvp.Value)
                .Take(10)
                .ToList(),

            // Data for "Most Frequent Question per Title"
            MostFrequentQuestionPerTitle = departmentQuestions
                .GroupBy(q => q.Title)
                .ToDictionary(
                    g => g.Key,
                    g => g.GroupBy(q => q.Definition)
                          .OrderByDescending(defGroup => defGroup.Count())
                          .First().Key
                ),

            // Full list of questions for the table, ordered as requested
            AllDepartmentQuestions = departmentQuestions
                .OrderBy(q => q.Title)
                .ThenBy(q => q.Level)
                .ToList()
        };

        return View(viewModel);
    }
}