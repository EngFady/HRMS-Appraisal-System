using emp_demo5.Data;
using emp_demo5.Models;
using emp_demo5.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using emp_demo5.Services;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class FormsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<FormsController> _logger;
        private readonly EmployeeService _employeeService;

        public FormsController(ApplicationDbContext context, ILogger<FormsController> logger, EmployeeService employeeService)
        {
            _context = context;
            _logger = logger;
            _employeeService = employeeService;
        }

        #region Report Actions

        // GET: Forms/Report
        public async Task<IActionResult> Report(int? managerId, int? employeeHrCode)
        {
            var viewModel = new FormReportViewModel();

            // Populate managers dropdown
            var allManagerCodes = await _context.Employees
                .Select(e => e.DepartmentManagerHrCode)
                .Union(_context.Employees.Select(e => e.UnitManagerHrCode))
                .Union(_context.Employees.Select(e => e.SubUnitManagerHrCode))
                .Union(_context.Employees.Select(e => e.TopLevelManagerHrCode))
                .Where(id => id.HasValue)
                .Select(id => id.Value)
                .Distinct()
                .ToListAsync();

            viewModel.Managers = await _context.Employees
                .Where(e => allManagerCodes.Contains(e.HrCode))
                .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName })
                .ToListAsync();

            var evaluatorCodes = await _context.Forms
            .Where(f => f.EvaluationHrCode.HasValue)
            .Select(f => f.EvaluationHrCode.Value)
            .Distinct()
            .ToListAsync();

            var allPossibleManagers = allManagerCodes.Union(evaluatorCodes).Distinct();

            viewModel.Managers = await _context.Employees
                .Where(e => allPossibleManagers.Contains(e.HrCode))
                .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName })
                .ToListAsync();

            if (managerId.HasValue)
            {
                viewModel.SelectedManagerId = managerId;

                // Get employees managed by this manager
                var managedEmployees = await _context.Employees
                    .Where(e => e.DepartmentManagerHrCode == managerId ||
                               e.UnitManagerHrCode == managerId ||
                               e.SubUnitManagerHrCode == managerId ||
                               e.TopLevelManagerHrCode == managerId)
                    .Select(e => e.HrCode)
                    .ToListAsync();

                // Get employees evaluated by this manager, ensuring we handle nullable EmployeeHrCode
                var evaluatedEmployees = await _context.Forms
                    .Where(f => f.EvaluationHrCode == managerId && f.EmployeeHrCode.HasValue)
                    .Select(f => f.EmployeeHrCode.Value) // Select the non-nullable value
                    .Distinct()
                    .ToListAsync();

                // Combine both lists (now they are both List<int>)
                var allEmployeeCodes = managedEmployees.Union(evaluatedEmployees).Distinct();

                viewModel.Employees = await _context.Employees
                    .Where(e => allEmployeeCodes.Contains(e.HrCode))
                    .Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName })
                    .ToListAsync();
            }


            if (employeeHrCode.HasValue)
            {
                viewModel.SelectedEmployeeId = employeeHrCode;
                var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == employeeHrCode);
                if (employee != null)
                {
                    viewModel.EmployeeDetails = new EmployeeInfo { Name = employee.FullName, Level = employee.Level, Title = employee.Title };

                    // --- CORRECTED LOGIC ---
                    // Find the latest identifier for EACH form type separately.
                    var latestFormId = await _context.Forms
                        .Where(f => f.EmployeeHrCode == employeeHrCode)
                        .MaxAsync(f => (int?)f.FormIdentifier);

                    var latestKpiFormId = await _context.KpiForms
                        .Where(f => f.EmployeeHrCode == employeeHrCode)
                        .MaxAsync(f => (int?)f.KpiFormIdentifier);

                    // Fetch Competency Forms if a latest evaluation exists
                    if (latestFormId.HasValue)
                    {
                        var competencyForms = await _context.Forms
                            .Include(f => f.Question)
                            .Where(f => f.EmployeeHrCode == employeeHrCode && f.FormIdentifier == latestFormId)
                            .ToListAsync();

                        foreach (var form in competencyForms)
                        {
                            viewModel.EvaluationItems.Add(new CompetencyItemViewModel
                            {
                                RecordId = form.Id,
                                QuestionText = form.Question?.Definition ?? "N/A",
                                MaxScore = form.Score,
                                Rating = form.Score,
                                // Comment = form.Comment 
                            });
                        }
                    }

                    // Fetch KPI Forms if a latest evaluation exists
                    if (latestKpiFormId.HasValue)
                    {
                        var kpiForms = await _context.KpiForms
                            .Where(f => f.EmployeeHrCode == employeeHrCode && f.KpiFormIdentifier == latestKpiFormId)
                            .ToListAsync();

                        foreach (var kpiForm in kpiForms)
                        {
                            viewModel.EvaluationItems.Add(new KpiItemViewModel
                            {
                                RecordId = kpiForm.Id,
                                KpiText = kpiForm.KpiText,
                                // ActualScore = kpiForm.ActualScore,
                                // Comment = kpiForm.Comment,
                                MinUnAcceptable = kpiForm.MinUnAcceptable,
                                MaxUnAcceptable = kpiForm.MaxUnAcceptable,
                                MinAcceptable = kpiForm.MinAcceptable,
                                MaxAcceptable = kpiForm.MaxAcceptable,
                                MinGood = kpiForm.MinGood,
                                MaxGood = kpiForm.MaxGood,
                                MinVGood = kpiForm.MinVGood,
                                MaxVGood = kpiForm.MaxVGood,
                                MinOutStanding = kpiForm.MinOutStanding,
                                MaxOutStanding = kpiForm.MaxOutStanding,
                            });
                        }
                    }
                }
            }

            return View("Report", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Report(FormReportViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                for (int i = 0; i < viewModel.EvaluationItems.Count; i++)
                {
                    var item = viewModel.EvaluationItems[i];
                    if (item.ItemType == "Competency" && item is CompetencyItemViewModel competencyItem)
                    {
                        var formRecord = await _context.Forms.FindAsync(competencyItem.RecordId);
                        if (formRecord != null)
                        {
                            formRecord.Score = competencyItem.Rating ?? 0;
                            // formRecord.Comment = competencyItem.Comment; // Add Comment property to Form.cs
                        }
                    }
                    else if (item.ItemType == "KPI" && item is KpiItemViewModel kpiItem)
                    {
                        var kpiFormRecord = await _context.KpiForms.FindAsync(kpiItem.RecordId);
                        if (kpiFormRecord != null)
                        {
                            // kpiFormRecord.ActualScore = kpiItem.ActualScore; // Add ActualScore property to KpiForm.cs
                            // kpiFormRecord.Comment = kpiItem.Comment; // Add Comment property to KpiForm.cs
                        }
                    }
                }
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Report saved successfully!";
                return RedirectToAction("Report", new { managerId = viewModel.SelectedManagerId, employeeHrCode = viewModel.SelectedEmployeeId });
            }

            // Repopulate dropdowns if model state is invalid
            var allManagerCodes = await _context.Employees.Select(e => e.DepartmentManagerHrCode).Union(_context.Employees.Select(e => e.UnitManagerHrCode)).Union(_context.Employees.Select(e => e.SubUnitManagerHrCode)).Union(_context.Employees.Select(e => e.TopLevelManagerHrCode)).Where(id => id.HasValue).Select(id => id.Value).Distinct().ToListAsync();
            viewModel.Managers = await _context.Employees.Where(e => allManagerCodes.Contains(e.HrCode)).Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName }).ToListAsync();
            if (viewModel.SelectedManagerId.HasValue)
            {
                viewModel.Employees = await _context.Employees.Where(e => e.DepartmentManagerHrCode == viewModel.SelectedManagerId || e.UnitManagerHrCode == viewModel.SelectedManagerId || e.SubUnitManagerHrCode == viewModel.SelectedManagerId || e.TopLevelManagerHrCode == viewModel.SelectedManagerId).Select(e => new SelectListItem { Value = e.HrCode.ToString(), Text = e.FullName }).ToListAsync();
            }
            return View("Report", viewModel);
        }

        public async Task<JsonResult> GetEmployeesForManager(int managerId)
        {
            // Get employees managed by this manager
            var managedEmployees = await _context.Employees
                .Where(e => e.DepartmentManagerHrCode == managerId ||
                           e.UnitManagerHrCode == managerId ||
                           e.SubUnitManagerHrCode == managerId ||
                           e.TopLevelManagerHrCode == managerId)
                .Select(e => e.HrCode)
                .ToListAsync();

            // Get employees evaluated by this manager
            var evaluatedEmployees = await _context.Forms
                .Where(f => f.EvaluationHrCode == managerId && f.EmployeeHrCode.HasValue)
                .Select(f => f.EmployeeHrCode.Value)
                .Distinct()
                .ToListAsync();

            var allEmployeeCodes = managedEmployees.Union(evaluatedEmployees).Distinct();

            var employees = await _context.Employees
                .Where(e => allEmployeeCodes.Contains(e.HrCode))
                .Select(e => new { Id = e.HrCode, Name = e.FullName })
                .ToListAsync();

            return Json(employees);
        }
        #endregion

        #region Standard CRUD Actions
        // GET: Forms
        // GET: Forms
        public async Task<IActionResult> Index(
            string filterBy,        // Captures the category, e.g., "DepartmentName"
            string filterValue,     // Captures the value, e.g., "IT"
            string searchString)
        {
            // --- Store current filters to maintain state in the view ---
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;
            ViewData["CurrentSearchString"] = searchString;

            // --- Populate ViewBag with distinct values for filter dropdowns ---
            ViewBag.DepartmentNames = await _context.Forms
                .Select(f => f.DepartmentName)
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            ViewBag.Titles = await _context.Forms
                .Select(f => f.Title)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            ViewBag.Levels = await _context.Forms
                .Select(f => f.Level)
                .Where(l => !string.IsNullOrEmpty(l))
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();

            ViewBag.Competencies = await _context.Forms
                .Select(f => f.Competency)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var formsQuery = _context.Forms
                .Include(f => f.Employee)
                .Include(f => f.Evaluator)
                .Include(f => f.Question)
                .AsQueryable();

            // --- Apply filters based on user selection from the new parameters ---
            if (!string.IsNullOrEmpty(filterValue))
            {
                switch (filterBy)
                {
                    case "DepartmentName":
                        formsQuery = formsQuery.Where(f => f.DepartmentName == filterValue);
                        break;
                    case "Title":
                        formsQuery = formsQuery.Where(f => f.Title == filterValue);
                        break;
                    case "Level":
                        formsQuery = formsQuery.Where(f => f.Level == filterValue);
                        break;
                    case "Competency":
                        formsQuery = formsQuery.Where(f => f.Competency == filterValue);
                        break;
                }
            }

            // --- Apply search string to filter by content ---
            if (!string.IsNullOrEmpty(searchString))
            {
                formsQuery = formsQuery.Where(f =>
                    f.FormName.Contains(searchString) ||
                    f.DepartmentName.Contains(searchString) ||
                    f.Title.Contains(searchString) ||
                    f.Level.Contains(searchString) ||
                    f.Competency.Contains(searchString) ||
                    (f.Tag != null && f.Tag.Contains(searchString)) ||
                    (f.Question != null && f.Question.Definition.Contains(searchString))
                );
            }

            var filteredForms = await formsQuery.ToListAsync();
            return View(filteredForms);
        }

        [HttpGet]
        public async Task<JsonResult> GetFilterSuggestions(string filterBy, string term)
        {
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(filterBy))
            {
                return Json(new List<string>());
            }

            IQueryable<string> suggestionsQuery;

            switch (filterBy)
            {
                case "DepartmentName":
                    suggestionsQuery = _context.Forms
                        .Where(f => f.DepartmentName != null && f.DepartmentName.Contains(term))
                        .Select(f => f.DepartmentName);
                    break;
                case "Title":
                    suggestionsQuery = _context.Forms
                        .Where(f => f.Title != null && f.Title.Contains(term))
                        .Select(f => f.Title);
                    break;
                case "Level":
                    suggestionsQuery = _context.Forms
                        .Where(f => f.Level != null && f.Level.Contains(term))
                        .Select(f => f.Level);
                    break;
                case "Competency":
                    suggestionsQuery = _context.Forms
                        .Where(f => f.Competency != null && f.Competency.Contains(term))
                        .Select(f => f.Competency);
                    break;
                default:
                    return Json(new List<string>());
            }

            var suggestions = await suggestionsQuery
                .Distinct()
                .Take(10) // Limit results for performance
                .ToListAsync();

            return Json(suggestions);
        }

        // GET: Forms/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var form = await _context.Forms
                .Include(f => f.Employee)
                .Include(f => f.Evaluator)
                .Include(f => f.Question)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (form == null)
            {
                return NotFound();
            }

            return View(form);
        }

        // GET: Forms/Create
        public async Task<IActionResult> Create()
        {
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["DefinitionId"] = new SelectList(_context.Questions, "DefinitionId", "Definition");
            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Units = await _employeeService.GetExistingUnits();

            return View();
        }

        // POST: Forms/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,FormName,EmployeeHrCode,DepartmentName,UnitName,Title,Level,Section,Competency,Tag,DefinitionId,EvaluationHrCode,Score,FormIdentifier")] Form form)
        {
            if (ModelState.IsValid)
            {
                var maxId = await _context.Forms.MaxAsync(f => (int?)f.FormIdentifier) ?? 0;
                form.FormIdentifier = maxId + 1;

                _context.Add(form);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EvaluationHrCode);
            ViewData["DefinitionId"] = new SelectList(_context.Questions, "DefinitionId", "Definition", form.DefinitionId);
            return View(form);
        }

        // GET: Forms/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var form = await _context.Forms.FindAsync(id);
            if (form == null)
            {
                return NotFound();
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EvaluationHrCode);
            ViewData["DefinitionId"] = new SelectList(_context.Questions, "DefinitionId", "Definition", form.DefinitionId);


            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Units = await _employeeService.GetExistingUnits();
            return View(form);
        }

        // POST: Forms/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FormName,EmployeeHrCode,DepartmentName,UnitName,Title,Level,Section,Competency,Tag,DefinitionId,EvaluationHrCode,Score,FormIdentifier")] Form form)
        {
            if (id != form.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(form);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!FormExists(form.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", form.EvaluationHrCode);
            ViewData["DefinitionId"] = new SelectList(_context.Questions, "DefinitionId", "Definition", form.DefinitionId);
            return View(form);
        }

        // GET: Forms/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var form = await _context.Forms
                .Include(f => f.Employee)
                .Include(f => f.Evaluator)
                .Include(f => f.Question)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (form == null)
            {
                return NotFound();
            }

            return View(form);
        }

        // POST: Forms/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var form = await _context.Forms.FindAsync(id);
            if (form != null)
            {
                _context.Forms.Remove(form);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        private bool FormExists(int id)
        {
            return _context.Forms.Any(e => e.Id == id);
        }
        #endregion

        #region Bulk Insert
        [HttpGet]
        public IActionResult BulkInsert()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkInsert(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var errorMessages = new List<string>();
            var formsToInsert = new List<Form>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {


                // Pre-load data from the database for better performance
                var allQuestions = await _context.Questions.AsNoTracking().ToListAsync();
                var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();
                var existingHrCodes = new HashSet<int>(allEmployees.Select(e => e.HrCode));

                // Get the maximum FormIdentifier from the database
                int maxFormIdentifier = await _context.Forms.MaxAsync(f => (int?)f.FormIdentifier) ?? 0;
                var processedUpdateIdentifiers = new HashSet<int>();

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null)
                        {
                            ModelState.AddModelError("file", "The Excel file contains no worksheets.");
                            return View();
                        }

                        // Process each data row in the Excel file, starting from the second row
                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            try
                            {
                                int? employeeHrCodeFromExcel = GetNullableInt(worksheet.Cells[row, 2]);

                                // Create a template object from the Excel row data
                                var formTemplate = new Form
                                {
                                    FormName = GetString(worksheet.Cells[row, 1]),
                                    DepartmentName = GetString(worksheet.Cells[row, 3]),
                                    UnitName = GetString(worksheet.Cells[row, 4]),
                                    Title = GetString(worksheet.Cells[row, 5]),
                                    Level = GetString(worksheet.Cells[row, 6]),
                                    Section = GetString(worksheet.Cells[row, 7]),
                                    Competency = GetString(worksheet.Cells[row, 8]),
                                    Tag = GetString(worksheet.Cells[row, 9]),
                                    EvaluationHrCode = GetNullableInt(worksheet.Cells[row, 11]),
                                    Score = GetNullableInt(worksheet.Cells[row, 12]) ?? 0
                                };

                                // Step 1: Determine the target employee(s) for this row
                                var targetEmployees = new List<Employee>();
                                if (employeeHrCodeFromExcel.HasValue)
                                {
                                    // Case 1: HR Code is specified - target a single employee
                                    if (!existingHrCodes.Contains(employeeHrCodeFromExcel.Value))
                                    {
                                        errorMessages.Add($"Row {row}: Employee HR Code '{employeeHrCodeFromExcel.Value}' is invalid or does not exist.");
                                        continue;
                                    }
                                    var employee = allEmployees.First(e => e.HrCode == employeeHrCodeFromExcel.Value);

                                    // NEW SIMPLE CHECK: Starting date must be before July 10, 2025
                                    DateTime cutoffDate = new DateTime(2025, 7, 10);
                                    if (employee.StartingDate >= cutoffDate)
                                    {
                                        errorMessages.Add($"Row {row}: Employee '{employee.FullName}' (HR Code: {employee.HrCode}) is not eligible for appraisal. Starting date must be before 2025-07-10.");
                                        continue;
                                    }

                                    targetEmployees.Add(allEmployees.First(e => e.HrCode == employeeHrCodeFromExcel.Value));
                                }
                                else
                                {
                                    // Case 2: HR Code is NOT specified - find employees by conditional grouping
                                    var employeeQuery = allEmployees.AsEnumerable();

                                    // **IMPROVED LOGIC**: Normalize strings by removing spaces and ignoring case for a more robust match.
                                    string departmentFromExcel = formTemplate.DepartmentName?.Replace(" ", "").Trim();
                                    string titleFromExcel = formTemplate.Title?.Replace(" ", "").Trim();
                                    string levelFromExcel = formTemplate.Level?.Replace(" ", "").Trim();

                                    if (!string.IsNullOrWhiteSpace(departmentFromExcel))
                                    {
                                        employeeQuery = employeeQuery.Where(e => e.Department != null && e.Department.Replace(" ", "").Trim().Equals(departmentFromExcel, StringComparison.OrdinalIgnoreCase));
                                    }
                                    if (!string.IsNullOrWhiteSpace(titleFromExcel))
                                    {
                                        employeeQuery = employeeQuery.Where(e => e.Title != null && e.Title.Replace(" ", "").Trim().Equals(titleFromExcel, StringComparison.OrdinalIgnoreCase));
                                    }
                                    if (!string.IsNullOrWhiteSpace(levelFromExcel))
                                    {
                                        employeeQuery = employeeQuery.Where(e => e.Level != null && e.Level.Replace(" ", "").Trim().Equals(levelFromExcel, StringComparison.OrdinalIgnoreCase));
                                    }

                                    DateTime cutoffDate = new DateTime(2025, 7, 10);
                                    employeeQuery = employeeQuery.Where(e => e.StartingDate < cutoffDate);

                                    targetEmployees = employeeQuery.ToList();

                                    if (!targetEmployees.Any())
                                    {
                                        errorMessages.Add($"Row {row}: No employees found matching the conditional grouping criteria. Please check for typos or formatting differences (e.g., 'Team Leader' vs 'Teamleader').");
                                        continue;
                                    }
                                }

                                // Step 2: Find all questions that match the criteria in the row
                                var questionsToProcess = FindAllQuestionsForRow(allQuestions, worksheet, row, out string findError);
                                if (!questionsToProcess.Any())
                                {
                                    errorMessages.Add($"Row {row}: {findError}");
                                    continue;
                                }

                                // Step 3: Create the form records by combining the target employees and questions
                                var formsFromThisRow = new List<Form>();
                                foreach (var employee in targetEmployees)
                                {
                                    foreach (var question in questionsToProcess)
                                    {
                                        var newForm = CloneFormFromTemplate(formTemplate);
                                        newForm.EmployeeHrCode = employee.HrCode;
                                        newForm.DefinitionId = question.DefinitionId;
                                        formsFromThisRow.Add(newForm);
                                    }
                                }

                                // Step 4: Assign a Form Identifier for insert vs. update logic
                                int? formIdentifierFromExcel = GetNullableInt(worksheet.Cells[row, 13]);

                                // If FormIdentifier is empty, generate a new one
                                if (!formIdentifierFromExcel.HasValue)
                                {
                                    maxFormIdentifier++;
                                    formIdentifierFromExcel = maxFormIdentifier;
                                }
                                else
                                {
                                    // This is an UPDATE (replace) operation. Delete existing forms with this identifier first.
                                    if (!processedUpdateIdentifiers.Contains(formIdentifierFromExcel.Value))
                                    {
                                        var formsToDelete = await _context.Forms.Where(f => f.FormIdentifier == formIdentifierFromExcel.Value).ToListAsync();
                                        if (formsToDelete.Any()) _context.Forms.RemoveRange(formsToDelete);
                                        processedUpdateIdentifiers.Add(formIdentifierFromExcel.Value);
                                    }
                                }

                                formsFromThisRow.ForEach(f => f.FormIdentifier = formIdentifierFromExcel.Value);
                                formsToInsert.AddRange(formsFromThisRow);
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: An unexpected error occurred - {ex.Message}");
                            }
                        }
                    }
                }

                if (errorMessages.Any())
                {
                    await transaction.RollbackAsync();
                    ViewBag.ErrorMessages = errorMessages;
                    return View();
                }

                await _context.Forms.AddRangeAsync(formsToInsert);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully processed and created {formsToInsert.Count} form entries.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"A critical error occurred: {ex.Message}");
                return View();
            }
        }

        public IActionResult DownloadInsertSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Forms");
                worksheet.Cells[1, 1].Value = "Form Name";
                worksheet.Cells[1, 2].Value = "Employee HR Code*";
                worksheet.Cells[1, 3].Value = "Department Name";
                worksheet.Cells[1, 4].Value = "Unit Name";
                worksheet.Cells[1, 5].Value = "Title";
                worksheet.Cells[1, 6].Value = "Level";
                worksheet.Cells[1, 7].Value = "Section";
                worksheet.Cells[1, 8].Value = "Competency";
                worksheet.Cells[1, 9].Value = "Tag";
                worksheet.Cells[1, 10].Value = "Definition ID";
                worksheet.Cells[1, 11].Value = "Evaluator HR Code";
                worksheet.Cells[1, 12].Value = "Score";
                worksheet.Cells[1, 13].Value = "Form Identifier (for updates)";

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Creation_Template.xlsx");
            }
        }

        private List<Question> FindAllQuestionsForRow(List<Question> allQuestions, ExcelWorksheet worksheet, int row, out string errorMessage)
        {
            errorMessage = null;
            int? definitionIdFromExcel = GetNullableInt(worksheet.Cells[row, 10]);
            string tag = GetString(worksheet.Cells[row, 9]);
            string section = GetString(worksheet.Cells[row, 7]);
            var competency = GetString(worksheet.Cells[row, 8]);
            var level = GetString(worksheet.Cells[row, 6]);
            var title = GetString(worksheet.Cells[row, 5]);
            var department = GetString(worksheet.Cells[row, 3]);

            // Priority 1: Find by Definition ID
            if (definitionIdFromExcel.HasValue)
            {
                var question = allQuestions.FirstOrDefault(q => q.DefinitionId == definitionIdFromExcel.Value);
                if (question != null) return new List<Question> { question };
                errorMessage = $"No question found with Definition ID '{definitionIdFromExcel.Value}'";
                return new List<Question>();
            }

            // Priority 2: Find by Tag
            if (!string.IsNullOrWhiteSpace(tag))
            {
                var questions = allQuestions.Where(q => q.Tag?.Equals(tag, StringComparison.OrdinalIgnoreCase) == true).ToList();
                if (questions.Any()) return questions;
                errorMessage = $"No questions found with tag '{tag}'";
                return new List<Question>();
            }

            // Priority 3: Find by Conditional Grouping
            if (!string.IsNullOrWhiteSpace(section) || !string.IsNullOrWhiteSpace(competency) || !string.IsNullOrWhiteSpace(level) || !string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(department))
            {
                var groupQuestions = allQuestions.Where(q =>
                    (string.IsNullOrEmpty(section) || q.Section == section) &&
                    (string.IsNullOrEmpty(competency) || q.Competency == competency) &&
                    (string.IsNullOrEmpty(level) || q.Level == level) &&
                    (string.IsNullOrEmpty(title) || q.Title == title) &&
                    (string.IsNullOrEmpty(department) || q.Department == department))
                    .ToList();
                if (groupQuestions.Any()) return groupQuestions;
            }

            errorMessage = "No questions match the specified criteria (Definition ID, Tag, or Group Conditions).";
            return new List<Question>();
        }

        private Form CloneFormFromTemplate(Form template) => new Form
        {
            FormName = template.FormName,
            EmployeeHrCode = template.EmployeeHrCode,
            DepartmentName = template.DepartmentName,
            UnitName = template.UnitName,
            Title = template.Title,
            Level = template.Level,
            Section = template.Section,
            Competency = template.Competency,
            Tag = template.Tag,
            EvaluationHrCode = template.EvaluationHrCode,
            Score = template.Score
        };

        private string GetString(ExcelRange cell) => cell?.Value?.ToString().Trim();
        private int? GetNullableInt(ExcelRange cell)
        {
            var cellValue = cell?.Value?.ToString().Trim();
            if (string.IsNullOrEmpty(cellValue)) return null;
            if (int.TryParse(cellValue, out int result)) return result;
            return null;
        }
        #endregion

        #region Bulk Update Actions

        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var errorMessages = new List<string>();
            var updatedFormsCount = 0;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();

                var allQuestions = await _context.Questions.AsNoTracking().ToListAsync();
                var existingHrCodes = new HashSet<int>(await _context.Employees.Select(e => e.HrCode).ToListAsync());

                // First, collect all form identifiers from the Excel file
                var formIdentifiersFromExcel = new List<int>();
                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null)
                        {
                            ModelState.AddModelError("file", "The Excel file contains no worksheets.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            int? formIdentifier = GetNullableInt(worksheet.Cells[row, 13]);
                            if (formIdentifier.HasValue)
                            {
                                formIdentifiersFromExcel.Add(formIdentifier.Value);
                            }
                        }
                    }
                }

                // Fetch all forms with the identifiers from Excel in a single query
                var existingForms = await _context.Forms
                    .Where(f => formIdentifiersFromExcel.Contains(f.FormIdentifier.Value))
                    .ToListAsync();

                // Reset the stream to read the file again
                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null)
                        {
                            ModelState.AddModelError("file", "The Excel file contains no worksheets.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            try
                            {
                                int? formIdentifier = GetNullableInt(worksheet.Cells[row, 13]);
                                if (!formIdentifier.HasValue)
                                {
                                    errorMessages.Add($"Row {row}: Form Identifier is required for update.");
                                    continue;
                                }

                                // Get forms with this identifier
                                var formsToUpdate = existingForms
                                    .Where(f => f.FormIdentifier == formIdentifier.Value)
                                    .ToList();

                                if (!formsToUpdate.Any())
                                {
                                    errorMessages.Add($"Row {row}: No forms found with Form Identifier '{formIdentifier.Value}'.");
                                    continue;
                                }

                                // Create update template from Excel data (only non-empty values)
                                var updateTemplate = new Form
                                {
                                    FormName = GetString(worksheet.Cells[row, 1]),
                                    EmployeeHrCode = GetNullableInt(worksheet.Cells[row, 2]) ?? 0,
                                    DepartmentName = GetString(worksheet.Cells[row, 3]),
                                    UnitName = GetString(worksheet.Cells[row, 4]),
                                    Title = GetString(worksheet.Cells[row, 5]),
                                    Level = GetString(worksheet.Cells[row, 6]),
                                    Section = GetString(worksheet.Cells[row, 7]),
                                    Competency = GetString(worksheet.Cells[row, 8]),
                                    Tag = GetString(worksheet.Cells[row, 9]),
                                    EvaluationHrCode = GetNullableInt(worksheet.Cells[row, 11]),
                                    Score = GetNullableInt(worksheet.Cells[row, 12]) ?? 0
                                };

                                if (updateTemplate.EmployeeHrCode != 0)
                                {
                                    var employee = allEmployees.FirstOrDefault(e => e.HrCode == updateTemplate.EmployeeHrCode);
                                    if (employee == null)
                                    {
                                        errorMessages.Add($"Row {row}: Employee HR Code {updateTemplate.EmployeeHrCode} does not exist.");
                                        continue;
                                    }

                                    // Check eligibility for updates as well
                                    DateTime cutoffDate = new DateTime(2025, 7, 10);
                                    if (employee.StartingDate >= cutoffDate)
                                    {
                                        errorMessages.Add($"Row {row}: Cannot assign form to employee '{employee.FullName}' (HR Code: {employee.HrCode}) as they are not eligible for appraisal. Starting date must be before 2025-07-10.");
                                        continue;
                                    }
                                }


                                // Check if we need to filter by question criteria
                                int? definitionIdFromExcel = GetNullableInt(worksheet.Cells[row, 10]);
                                string tag = GetString(worksheet.Cells[row, 9]);
                                bool hasQuestionCriteria = definitionIdFromExcel.HasValue ||
                                                          !string.IsNullOrEmpty(tag) ||
                                                          !string.IsNullOrEmpty(updateTemplate.Section) ||
                                                          !string.IsNullOrEmpty(updateTemplate.Competency) ||
                                                          !string.IsNullOrEmpty(updateTemplate.Level) ||
                                                          !string.IsNullOrEmpty(updateTemplate.Title) ||
                                                          !string.IsNullOrEmpty(updateTemplate.DepartmentName);

                                if (hasQuestionCriteria)
                                {
                                    // Find questions based on criteria
                                    var questionsToProcess = FindAllQuestionsForRow(allQuestions, worksheet, row, out string findError);
                                    if (!questionsToProcess.Any())
                                    {
                                        errorMessages.Add($"Row {row}: {findError}");
                                        continue;
                                    }

                                    // Filter forms by question criteria
                                    var questionIds = questionsToProcess.Select(q => q.DefinitionId).ToList();
                                    formsToUpdate = formsToUpdate
                                        .Where(f => f.DefinitionId.HasValue && questionIds.Contains(f.DefinitionId.Value))
                                        .ToList();
                                }

                                // Update existing forms with new values (only non-empty ones)
                                foreach (var form in formsToUpdate)
                                {
                                    if (!string.IsNullOrEmpty(updateTemplate.FormName)) form.FormName = updateTemplate.FormName;
                                    if (updateTemplate.EmployeeHrCode != 0) form.EmployeeHrCode = updateTemplate.EmployeeHrCode;
                                    if (!string.IsNullOrEmpty(updateTemplate.DepartmentName)) form.DepartmentName = updateTemplate.DepartmentName;
                                    if (!string.IsNullOrEmpty(updateTemplate.UnitName)) form.UnitName = updateTemplate.UnitName;
                                    if (!string.IsNullOrEmpty(updateTemplate.Title)) form.Title = updateTemplate.Title;
                                    if (!string.IsNullOrEmpty(updateTemplate.Level)) form.Level = updateTemplate.Level;
                                    if (!string.IsNullOrEmpty(updateTemplate.Section)) form.Section = updateTemplate.Section;
                                    if (!string.IsNullOrEmpty(updateTemplate.Competency)) form.Competency = updateTemplate.Competency;
                                    if (!string.IsNullOrEmpty(updateTemplate.Tag)) form.Tag = updateTemplate.Tag;
                                    if (updateTemplate.EvaluationHrCode.HasValue) form.EvaluationHrCode = updateTemplate.EvaluationHrCode;
                                    if (updateTemplate.Score != 0) form.Score = updateTemplate.Score;

                                    _context.Forms.Update(form);
                                    updatedFormsCount++;
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: An unexpected error occurred - {ex.Message}");
                            }
                        }
                    }
                }

                if (errorMessages.Any())
                {
                    await transaction.RollbackAsync();
                    ViewBag.ErrorMessages = errorMessages;
                    return View();
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully updated {updatedFormsCount} form entries.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"A critical error occurred: {ex.Message}");
                return View();
            }
        }

        public IActionResult DownloadUpdateSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Forms Update");

                // Header row
                worksheet.Cells[1, 1].Value = "Form Name";
                worksheet.Cells[1, 2].Value = "Employee HR Code";
                worksheet.Cells[1, 3].Value = "Department Name";
                worksheet.Cells[1, 4].Value = "Unit Name";
                worksheet.Cells[1, 5].Value = "Title";
                worksheet.Cells[1, 6].Value = "Level";
                worksheet.Cells[1, 7].Value = "Section";
                worksheet.Cells[1, 8].Value = "Competency";
                worksheet.Cells[1, 9].Value = "Tag";
                worksheet.Cells[1, 10].Value = "Definition ID";
                worksheet.Cells[1, 11].Value = "Evaluator HR Code";
                worksheet.Cells[1, 12].Value = "Score";
                worksheet.Cells[1, 13].Value = "Form Identifier *";

                // Add some sample data
                worksheet.Cells[2, 13].Value = 1001; // Sample Form Identifier
                worksheet.Cells[2, 12].Value = 4;    // Sample Score update

                // Formatting
                worksheet.Cells[1, 1, 1, 13].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();

                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Update_Template.xlsx");
            }
        }

        #endregion

        #region Bulk Delete

        [HttpGet]
        public IActionResult BulkDelete()
        {
            // This action simply displays the upload form view for the delete functionality.
            return View();
        }

        // POST: Forms/BulkDelete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var errorMessages = new List<string>();
            var formIdentifiersToDelete = new List<int>();

            // Step 1: Read all Form Identifiers from the Excel file.
            try
            {
                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null)
                        {
                            ModelState.AddModelError("file", "The Excel file is empty or invalid.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            var identifier = GetNullableInt(worksheet.Cells[row, 1]);
                            if (identifier.HasValue)
                            {
                                formIdentifiersToDelete.Add(identifier.Value);
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Contains an invalid or empty Form Identifier. It will be skipped.");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading the Excel file for bulk delete.");
                ModelState.AddModelError("file", "There was an error reading the uploaded file.");
                return View();
            }

            if (!formIdentifiersToDelete.Any())
            {
                ModelState.AddModelError("file", "The file did not contain any valid Form Identifiers to delete.");
                return View();
            }

            // Use a transaction to ensure atomicity.
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Step 2: Find all 'Form' records that match the identifiers.
                var formsToDelete = await _context.Forms
                    .Where(f => f.FormIdentifier.HasValue && formIdentifiersToDelete.Contains(f.FormIdentifier.Value))
                    .ToListAsync();

                if (formsToDelete.Any())
                {
                    // Step 3: IMPORTANT - Find and delete associated 'Evaluation' records first.
                    var originalFormIds = formsToDelete.Select(f => f.Id).ToList();
                    var evaluationsToDelete = await _context.Evaluations
                        .Where(e => e.ItemType == "Competency" && originalFormIds.Contains(e.OriginalRecordId))
                        .ToListAsync();

                    if (evaluationsToDelete.Any())
                    {
                        _context.Evaluations.RemoveRange(evaluationsToDelete);
                    }

                    // Step 4: Delete the 'Form' records.
                    _context.Forms.RemoveRange(formsToDelete);

                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully deleted {formsToDelete.Count} form entries and their associated evaluations.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "A critical error occurred during the bulk delete process.");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred during the deletion process. No records were deleted.");
                return View();
            }
        }

        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Form Deletion");

                // Simple template with only the required column.
                worksheet.Cells[1, 1].Value = "Form Identifier*";
                worksheet.Cells[1, 1].AddComment("Enter the unique group number for each form group you want to delete. All records with this identifier will be permanently removed.");

                // Example Row
                worksheet.Cells[2, 1].Value = 1001;

                worksheet.Cells["A1:A1"].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();

                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Deletion_Template.xlsx");
            }
        }
        #endregion




        //التقرير بتاع الفرومس هههه
        [HttpGet]
        public async Task<IActionResult> CompetencyFormReport()
        {
            ViewBag.Departments = await _context.Forms
                .Select(fq => fq.DepartmentName)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();
            ViewBag.Levels = await _context.Forms
                .Select(fq => fq.Level)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();
            ViewBag.Titles = await _context.Forms
                .Select(fq => fq.Title)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();
            ViewBag.Competencies = await _context.Forms
                .Select(fq => fq.Competency)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
            ViewBag.HrCode = await _context.Forms
                .Select(fq => fq.EmployeeHrCode)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            return View();

        }

        [HttpPost]
        public async Task<IActionResult> GenerateCompetencyFormReport
            (
            string departmentFilter,
            string levelFilter,
            string titleFilter,
            string competencyFilter,
           string HrCodeFilter
            )
        {

            try
            {
                var query = _context.Forms.AsQueryable();

                if (!string.IsNullOrEmpty(departmentFilter) && departmentFilter != "All")
                    query = query.Where(fq => fq.DepartmentName == departmentFilter);

                if (!string.IsNullOrEmpty(levelFilter) && levelFilter != "All")
                    query = query.Where(fq => fq.Level == levelFilter);
                if (!string.IsNullOrEmpty(titleFilter) && titleFilter != "All")
                    query = query.Where(fq => fq.Title == titleFilter);
                if (!string.IsNullOrEmpty(competencyFilter) && competencyFilter != "All")
                    query = query.Where(fq => fq.Competency == competencyFilter);

                if (!string.IsNullOrEmpty(HrCodeFilter) && HrCodeFilter != "All")
                    query = query.Where(fq => fq.EmployeeHrCode.ToString() == HrCodeFilter);
                var formQuestions = await query.OrderBy(fq => fq.DepartmentName)
                                               .ThenBy(fq => fq.Level)
                                               .ThenBy(fq => fq.Title)
                                               .ThenBy(fq => fq.Competency)
                                               .ThenBy(fq => fq.EmployeeHrCode)
                                               .ToListAsync();

                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Competency Report");

                    // Add headers

                    worksheet.Cells[1, 1].Value = "Department";
                    worksheet.Cells[1, 2].Value = "Level";
                    worksheet.Cells[1, 3].Value = "Competency";
                    worksheet.Cells[1, 4].Value = "Title";
                    worksheet.Cells[1, 5].Value = "Tag";
                    worksheet.Cells[1, 6].Value = "Section";
                    worksheet.Cells[1, 7].Value = "Definition ID";
                    worksheet.Cells[1, 8].Value = "Employee HR Code";


                    using (var range = worksheet.Cells[1, 1, 1, 8])
                    {
                        range.Style.Font.Bold = true;
                        range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                        range.Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        range.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                    }

                    for (int i = 0; i < formQuestions.Count; i++)
                    {
                        var fq = formQuestions[i];
                        int row = i + 2;

                        worksheet.Cells[row, 1].Value = fq.DepartmentName;
                        worksheet.Cells[row, 2].Value = fq.Level;
                        worksheet.Cells[row, 3].Value = fq.Competency;
                        worksheet.Cells[row, 4].Value = fq.Title;
                        worksheet.Cells[row, 5].Value = fq.Tag;
                        worksheet.Cells[row, 6].Value = fq.Section;
                        worksheet.Cells[row, 7].Value = fq.DefinitionId;
                        worksheet.Cells[row, 8].Value = fq.EmployeeHrCode;


                    }
                    worksheet.Cells.AutoFitColumns();
                    string fileName = $"Competency_form_Report_{DateTime.Now:yyyyMMddHHmmss}.xlsx";
                    return File(package.GetAsByteArray(),
                               "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                               fileName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating competency form report.");
                TempData["ErrorMessage"] = "An error occurred while generating the report. Please try again.";
                return RedirectToAction(nameof(CompetencyFormReport));
            }
        }


    }
}

