// Controllers/KpiReportsController.cs
using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

[Authorize(Policy = "HasControllerAccess")]
public class KpiReportsController : Controller
{
    private readonly ApplicationDbContext _context;

    public KpiReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: /KpiReports or /KpiReports/Index
    public async Task<IActionResult> Index()
    {
        var departmentReports = await _context.Kpis
            .GroupBy(k => k.Department)
            .Select(g => new DepartmentReportViewModel
            {
                DepartmentName = g.Key,
                QuestionCount = g.Count(),
                UniqueLevelCount = 0, // Not applicable for KPIs
                UniqueTitleCount = g.Select(k => k.Title).Distinct().Count(),
                UniqueCompetencyCount = g.Select(k => k.Tag).Distinct().Count()
            })
            .OrderBy(r => r.DepartmentName)
            .ToListAsync();

        return View(departmentReports);
    }

    // GET: /KpiReports/Dashboard?department=IT
    public async Task<IActionResult> Dashboard(string department)
    {
        if (string.IsNullOrWhiteSpace(department))
        {
            return NotFound();
        }

        var departmentKpis = await _context.Kpis
            .Where(k => k.Department == department)
            .AsNoTracking()
            .ToListAsync();

        if (!departmentKpis.Any())
        {
            return NotFound();
        }

        var viewModel = new KpiDashboardViewModel
        {
            DepartmentName = department,
            TotalKpis = departmentKpis.Count,

            // Data for "KPIs per Title" Bar Chart
            KpisPerTitleChart = new ChartDataModel
            {
                Labels = departmentKpis.GroupBy(k => k.Title).Select(g => g.Key).ToList(),
                Data = departmentKpis.GroupBy(k => k.Title).Select(g => g.Count()).ToList()
            },

            // Data for "KPIs per Tag" Bar Chart
            KpisPerTagChart = new ChartDataModel
            {
                Labels = departmentKpis.GroupBy(k => k.Tag).Select(g => g.Key).ToList(),
                Data = departmentKpis.GroupBy(k => k.Tag).Select(g => g.Count()).ToList()
            },

            // Data for "Top 10 Frequent KPIs" Bar Chart
            Top10FrequentKpis = departmentKpis
                .GroupBy(k => k.Kbis)
                .Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
                .OrderByDescending(kvp => kvp.Value)
                .Take(10)
                .ToList(),

            // Data for "Most Frequent KPI per Title"
            MostFrequentKpiPerTitle = departmentKpis
                .GroupBy(k => k.Title)
                .ToDictionary(
                    g => g.Key,
                    g => g.GroupBy(k => k.Kbis)
                          .OrderByDescending(kbisGroup => kbisGroup.Count())
                          .First().Key
                ),

            // Full list of KPIs for the table, ordered by Title
            AllDepartmentKpis = departmentKpis
                .OrderBy(k => k.Title)
                .ThenBy(k => k.Tag)
                .ToList()
        };

        return View(viewModel);
    }
}