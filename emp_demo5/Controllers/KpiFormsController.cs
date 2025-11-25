using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Http;
using OfficeOpenXml;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authorization;
using emp_demo5.Services;

namespace emp_demo5.Controllers
{

    //[Authorize]
    [Authorize(Policy = "HasControllerAccess")]
    public class KpiFormsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<KpiFormsController> _logger;
        private readonly EmployeeService _employeeService;

        public KpiFormsController(ApplicationDbContext context, ILogger<KpiFormsController> logger, EmployeeService employeeService)
        {
            _employeeService = employeeService;
            _context = context;
            _logger = logger;
        }

        #region Standard CRUD Actions

        public async Task<IActionResult> Index(
            string filterBy,
            string filterValue,
            string searchString)
        {
            // --- Store current filters to maintain state in the view ---
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;
            ViewData["CurrentSearchString"] = searchString;

            // --- Base query including related data ---
            var kpiFormsQuery = _context.KpiForms
                                        .Include(k => k.Employee)
                                        .Include(k => k.Evaluator)
                                        .AsQueryable();

            // --- Apply filters based on user selection ---
            if (!string.IsNullOrEmpty(filterValue))
            {
                switch (filterBy)
                {
                    case "Department":
                        kpiFormsQuery = kpiFormsQuery.Where(k => k.DepartmentName == filterValue);
                        break;
                    case "Title":
                        kpiFormsQuery = kpiFormsQuery.Where(k => k.Title == filterValue);
                        break;
                    case "EmployeeName":
                        // Filters by the employee's full name via the included Employee entity
                        kpiFormsQuery = kpiFormsQuery.Where(k => k.Employee != null && k.Employee.FullName.Contains(filterValue));
                        break;
                }
            }

            // --- Apply search string to filter by KPI Definition (KpiText) or Employee Name ---
            if (!string.IsNullOrEmpty(searchString))
            {
                kpiFormsQuery = kpiFormsQuery.Where(k =>
                    (k.KpiText != null && k.KpiText.Contains(searchString)) ||
                    (k.Employee != null && k.Employee.FullName.Contains(searchString))
                );
            }

            var filteredKpiForms = await kpiFormsQuery.ToListAsync();
            return View(filteredKpiForms);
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
                case "Department":
                    suggestionsQuery = _context.KpiForms
                        .Where(k => k.DepartmentName != null && k.DepartmentName.Contains(term))
                        .Select(k => k.DepartmentName);
                    break;
                case "Title":
                    suggestionsQuery = _context.KpiForms
                        .Where(k => k.Title != null && k.Title.Contains(term))
                        .Select(k => k.Title);
                    break;
                case "EmployeeName":
                    // Directly query the Employees table for better performance
                    suggestionsQuery = _context.Employees
                        .Where(e => e.FullName != null && e.FullName.Contains(term))
                        .Select(e => e.FullName);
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



        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpiForm = await _context.KpiForms
                .Include(k => k.Employee)
                .Include(k => k.Evaluator)
                .Include(k => k.Kpi)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (kpiForm == null)
            {
                return NotFound();
            }

            return View(kpiForm);
        }

        // GET: KpiForms/Create
        public async Task<IActionResult> Create()
        {
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["KpiId"] = new SelectList(_context.Kpis, "KpiId", "Kbis");

            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            return View();
        }

        // POST: KpiForms/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,FormName,EmployeeHrCode,DepartmentName,Title,Section,KpiText,KpiId,Tag,EvaluationHrCode,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding,KpiFormIdentifier")] KpiForm kpiForm)
        {
            if (ModelState.IsValid)
            {
                _context.Add(kpiForm);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "KpiId", "Kbis", kpiForm.KpiId);
            return View(kpiForm);
        }

        // GET: KpiForms/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpiForm = await _context.KpiForms.FindAsync(id);
            if (kpiForm == null)
            {
                return NotFound();
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "KpiId", "Kbis", kpiForm.KpiId);

            ViewBag.Depatments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            return View(kpiForm);
        }

        // POST: KpiForms/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FormName,EmployeeHrCode,DepartmentName,Title,Section,KpiText,KpiId,Tag,EvaluationHrCode,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding,KpiFormIdentifier")] KpiForm kpiForm)
        {
            if (id != kpiForm.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(kpiForm);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!KpiFormExists(kpiForm.Id))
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
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", kpiForm.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "KpiId", "Kbis", kpiForm.KpiId);
            return View(kpiForm);
        }

        // GET: KpiForms/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpiForm = await _context.KpiForms
                .Include(k => k.Employee)
                .Include(k => k.Evaluator)
                .Include(k => k.Kpi)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (kpiForm == null)
            {
                return NotFound();
            }

            return View(kpiForm);
        }

        // POST: KpiForms/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var kpiForm = await _context.KpiForms.FindAsync(id);
            if (kpiForm != null)
            {
                _context.KpiForms.Remove(kpiForm);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool KpiFormExists(int id)
        {
            return _context.KpiForms.Any(e => e.Id == id);
        }
        #endregion

        #region Bulk Operations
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
            var kpiFormsToInsert = new List<KpiForm>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Pre-load data for performance
                var allKpis = await _context.Kpis.AsNoTracking().ToListAsync();
                var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();
                var existingHrCodes = new HashSet<int>(allEmployees.Select(e => e.HrCode));

                // Get the maximum KpiFormIdentifier from the database
                int maxIdentifier = await _context.KpiForms.MaxAsync(f => (int?)f.KpiFormIdentifier) ?? 0;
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

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            try
                            {
                                int? employeeHrCodeFromExcel = GetNullableInt(worksheet.Cells[row, 2]);

                                // Step 1: Determine target employees for this row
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
                                    string departmentFromExcel = GetString(worksheet.Cells[row, 3])?.Trim();
                                    string titleFromExcel = GetString(worksheet.Cells[row, 4])?.Trim();

                                    if (!string.IsNullOrWhiteSpace(departmentFromExcel))
                                    {
                                        employeeQuery = employeeQuery.Where(e => e.Department?.Trim().Equals(departmentFromExcel, StringComparison.OrdinalIgnoreCase) == true);
                                    }
                                    if (!string.IsNullOrWhiteSpace(titleFromExcel))
                                    {
                                        employeeQuery = employeeQuery.Where(e => e.Title?.Trim().Equals(titleFromExcel, StringComparison.OrdinalIgnoreCase) == true);
                                    }

                                    DateTime cutoffDate = new DateTime(2025, 7, 10);
                                    employeeQuery = employeeQuery.Where(e => e.StartingDate < cutoffDate);

                                    targetEmployees = employeeQuery.ToList();

                                    if (!targetEmployees.Any())
                                    {
                                        errorMessages.Add($"Row {row}: No employees found matching conditional grouping (Department: '{departmentFromExcel}', Title: '{titleFromExcel}').");
                                        continue;
                                    }
                                }

                                // Step 2: Find all KPIs that match the criteria in the row
                                var kpisToProcess = FindAllKpisForRow(allKpis, worksheet, row, out string findKpiError);
                                if (!kpisToProcess.Any())
                                {
                                    errorMessages.Add($"Row {row}: {findKpiError}");
                                    continue;
                                }

                                // Step 3: Create form records by combining target employees and KPIs
                                var kpiFormsFromThisRow = new List<KpiForm>();
                                foreach (var employee in targetEmployees)
                                {
                                    foreach (var kpi in kpisToProcess)
                                    {
                                        var newKpiForm = new KpiForm
                                        {
                                            FormName = GetString(worksheet.Cells[row, 1]),
                                            EmployeeHrCode = employee.HrCode,
                                            DepartmentName = kpi.Department,
                                            Title = kpi.Title,
                                            Section = kpi.Section,
                                            Tag = kpi.Tag,
                                            EvaluationHrCode = GetNullableInt(worksheet.Cells[row, 8]),
                                            KpiId = kpi.KpiId,
                                            KpiText = kpi.Kbis,
                                            MinUnAcceptable = kpi.MinUnAcceptable,
                                            MaxUnAcceptable = kpi.MaxUnAcceptable,
                                            MinAcceptable = kpi.MinAcceptable,
                                            MaxAcceptable = kpi.MaxAcceptable,
                                            MinGood = kpi.MinGood,
                                            MaxGood = kpi.MaxGood,
                                            MinVGood = kpi.MinVGood,
                                            MaxVGood = kpi.MaxVGood,
                                            MinOutStanding = kpi.MinOutStanding,
                                            MaxOutStanding = kpi.MaxOutStanding
                                        };
                                        kpiFormsFromThisRow.Add(newKpiForm);
                                    }
                                }

                                // Step 4: Assign an Identifier for insert vs. update logic
                                int? identifierFromExcel = GetNullableInt(worksheet.Cells[row, 9]);

                                // If KpiFormIdentifier is empty, generate a new one
                                if (!identifierFromExcel.HasValue)
                                {
                                    maxIdentifier++;
                                    identifierFromExcel = maxIdentifier;
                                }
                                else
                                {
                                    // This is an UPDATE (replace) operation
                                    if (!processedUpdateIdentifiers.Contains(identifierFromExcel.Value))
                                    {
                                        var formsToDelete = await _context.KpiForms.Where(f => f.KpiFormIdentifier == identifierFromExcel.Value).ToListAsync();
                                        if (formsToDelete.Any()) _context.KpiForms.RemoveRange(formsToDelete);
                                        processedUpdateIdentifiers.Add(identifierFromExcel.Value);
                                    }
                                }

                                kpiFormsFromThisRow.ForEach(f => f.KpiFormIdentifier = identifierFromExcel.Value);
                                kpiFormsToInsert.AddRange(kpiFormsFromThisRow);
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

                await _context.KpiForms.AddRangeAsync(kpiFormsToInsert);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully processed {kpiFormsToInsert.Count} KPI form entries.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"A critical error occurred: {ex.Message}");
                return View();
            }
        }

        public IActionResult DownloadKpiFormTemplate()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("KPI Forms");
                worksheet.Cells[1, 1].Value = "Form Name";
                worksheet.Cells[1, 2].Value = "Employee HR Code (Optional)";
                worksheet.Cells[1, 3].Value = "Department";
                worksheet.Cells[1, 4].Value = "Title";
                worksheet.Cells[1, 5].Value = "KPI ID";
                worksheet.Cells[1, 6].Value = "Tag";
                worksheet.Cells[1, 7].Value = "Section";
                worksheet.Cells[1, 8].Value = "Evaluator HR Code";
                worksheet.Cells[1, 9].Value = "KpiFormIdentifier (for updates)";


                worksheet.Cells[3, 1].Value = "INSTRUCTIONS:";
                worksheet.Cells[4, 1].Value = "1. If 'Employee HR Code' is provided, the form is for that specific employee.";
                worksheet.Cells[5, 1].Value = "2. If 'Employee HR Code' is BLANK, forms will be created for ALL employees matching the 'Department' and 'Title' specified in this row.";
                worksheet.Cells[6, 1].Value = "3. To INSERT a new group, leave 'KpiFormIdentifier' BLANK.";
                worksheet.Cells[7, 1].Value = "4. To UPDATE an existing group, provide its 'KpiFormIdentifier'. This will DELETE all old records for that ID and replace them.";
                worksheet.Cells[8, 1].Value = "5. To find KPIs, provide criteria in ONE of the following ways per row: KPI ID, Tag, OR Group (Section, Department, Title).";

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Kpi_Form_Creation_Template.xlsx");
            }
        }

        private List<Kpi> FindAllKpisForRow(List<Kpi> allKpis, ExcelWorksheet worksheet, int row, out string errorMessage)
        {
            errorMessage = null;
            int? kpiId = GetNullableInt(worksheet.Cells[row, 5]);
            string tag = GetString(worksheet.Cells[row, 6]);
            string section = GetString(worksheet.Cells[row, 7]);
            string department = GetString(worksheet.Cells[row, 3]);
            string title = GetString(worksheet.Cells[row, 4]);

            // Priority 1: Find by KPI ID
            if (kpiId.HasValue)
            {
                var kpi = allKpis.FirstOrDefault(k => k.KpiId == kpiId.Value);
                if (kpi != null) return new List<Kpi> { kpi };
                errorMessage = $"No KPI found with KPI ID '{kpiId.Value}'";
                return new List<Kpi>();
            }

            // Priority 2: Find by Tag
            if (!string.IsNullOrWhiteSpace(tag))
            {
                var kpis = allKpis.Where(k => k.Tag?.Equals(tag, StringComparison.OrdinalIgnoreCase) == true).ToList();
                if (kpis.Any()) return kpis;
                errorMessage = $"No KPIs found with Tag '{tag}'";
                return new List<Kpi>();
            }

            // Priority 3: Find by Conditional Grouping
            if (!string.IsNullOrWhiteSpace(section) || !string.IsNullOrWhiteSpace(department) || !string.IsNullOrWhiteSpace(title))
            {
                var groupKpis = allKpis.Where(k =>
                    (string.IsNullOrEmpty(section) || k.Section.Equals(section, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(department) || k.Department.Equals(department, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(title) || k.Title.Equals(title, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                if (groupKpis.Any()) return groupKpis;
            }

            errorMessage = "No KPIs match the specified criteria (KPI ID, Tag, or Group Conditions).";
            return new List<Kpi>();
        }

        private string GetString(ExcelRange cell) => cell.Value?.ToString().Trim();
        private int? GetNullableInt(ExcelRange cell)
        {
            var cellValue = cell.Value?.ToString().Trim();
            if (string.IsNullOrEmpty(cellValue)) return null;
            if (int.TryParse(cellValue, out int result)) return result;
            return null;
        }
        #endregion


        // bulk update the kpi for the update without delete the id of the original id of the kpi form data from the database 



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

                var allKpis = await _context.Kpis.AsNoTracking().ToListAsync();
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
                            int? formIdentifier = GetNullableInt(worksheet.Cells[row, 9]);
                            if (formIdentifier.HasValue)
                            {
                                formIdentifiersFromExcel.Add(formIdentifier.Value);
                            }
                        }
                    }
                }

                // Fetch all forms with the identifiers from Excel in a single query
                var existingForms = await _context.KpiForms
                    .Where(f => formIdentifiersFromExcel.Contains(f.KpiFormIdentifier.Value))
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
                                int? formIdentifier = GetNullableInt(worksheet.Cells[row, 9]);
                                if (!formIdentifier.HasValue)
                                {
                                    errorMessages.Add($"Row {row}: KPI Form Identifier is required for update.");
                                    continue;
                                }

                                // Get forms with this identifier
                                var formsToUpdate = existingForms
                                    .Where(f => f.KpiFormIdentifier == formIdentifier.Value)
                                    .ToList();

                                if (!formsToUpdate.Any())
                                {
                                    errorMessages.Add($"Row {row}: No KPI forms found with Form Identifier '{formIdentifier.Value}'.");
                                    continue;
                                }

                                // Create update template from Excel data (only non-empty values)
                                var updateTemplate = new KpiForm
                                {
                                    FormName = GetString(worksheet.Cells[row, 1]),
                                    EmployeeHrCode = GetNullableInt(worksheet.Cells[row, 2]) ?? 0,
                                    DepartmentName = GetString(worksheet.Cells[row, 3]),
                                    Title = GetString(worksheet.Cells[row, 4]),
                                    Section = GetString(worksheet.Cells[row, 7]),
                                    Tag = GetString(worksheet.Cells[row, 6]),
                                    EvaluationHrCode = GetNullableInt(worksheet.Cells[row, 8]),
                                    KpiText = GetString(worksheet.Cells[row, 10]),
                                    MinUnAcceptable = GetNullableInt(worksheet.Cells[row, 11]),
                                    MaxUnAcceptable = GetNullableInt(worksheet.Cells[row, 12]),
                                    MinAcceptable = GetNullableInt(worksheet.Cells[row, 13]),
                                    MaxAcceptable = GetNullableInt(worksheet.Cells[row, 14]),
                                    MinGood = GetNullableInt(worksheet.Cells[row, 15]),
                                    MaxGood = GetNullableInt(worksheet.Cells[row, 16]),
                                    MinVGood = GetNullableInt(worksheet.Cells[row, 17]),
                                    MaxVGood = GetNullableInt(worksheet.Cells[row, 18]),
                                    MinOutStanding = GetNullableInt(worksheet.Cells[row, 19]),
                                    MaxOutStanding = GetNullableInt(worksheet.Cells[row, 20])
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
                                        errorMessages.Add($"Row {row}: Cannot assign KPI form to employee '{employee.FullName}' (HR Code: {employee.HrCode}) as they are not eligible for appraisal. Starting date must be before 2025-07-10.");
                                        continue;
                                    }
                                }
                                // Check if we need to filter by KPI criteria
                                int? kpiIdFromExcel = GetNullableInt(worksheet.Cells[row, 5]);
                                string tag = GetString(worksheet.Cells[row, 6]);
                                bool hasKpiCriteria = kpiIdFromExcel.HasValue ||
                                                     !string.IsNullOrEmpty(tag) ||
                                                     !string.IsNullOrEmpty(updateTemplate.Section) ||
                                                     !string.IsNullOrEmpty(updateTemplate.DepartmentName) ||
                                                     !string.IsNullOrEmpty(updateTemplate.Title);

                                if (hasKpiCriteria)
                                {
                                    // Find KPIs based on criteria
                                    var kpisToProcess = FindAllKpisForRow(allKpis, worksheet, row, out string findError);
                                    if (!kpisToProcess.Any())
                                    {
                                        errorMessages.Add($"Row {row}: {findError}");
                                        continue;
                                    }

                                    // Filter forms by KPI criteria
                                    var kpiIds = kpisToProcess.Select(k => k.KpiId).ToList();
                                    formsToUpdate = formsToUpdate
                                        .Where(f => kpiIds.Contains(f.KpiId))
                                        .ToList();
                                }

                                // Update existing forms with new values (only non-empty ones)
                                foreach (var form in formsToUpdate)
                                {
                                    if (!string.IsNullOrEmpty(updateTemplate.FormName)) form.FormName = updateTemplate.FormName;
                                    if (updateTemplate.EmployeeHrCode != 0) form.EmployeeHrCode = updateTemplate.EmployeeHrCode;
                                    if (!string.IsNullOrEmpty(updateTemplate.DepartmentName)) form.DepartmentName = updateTemplate.DepartmentName;
                                    if (!string.IsNullOrEmpty(updateTemplate.Title)) form.Title = updateTemplate.Title;
                                    if (!string.IsNullOrEmpty(updateTemplate.Section)) form.Section = updateTemplate.Section;
                                    if (!string.IsNullOrEmpty(updateTemplate.Tag)) form.Tag = updateTemplate.Tag;
                                    if (updateTemplate.EvaluationHrCode.HasValue) form.EvaluationHrCode = updateTemplate.EvaluationHrCode;
                                    if (!string.IsNullOrEmpty(updateTemplate.KpiText)) form.KpiText = updateTemplate.KpiText;
                                    if (updateTemplate.MinUnAcceptable.HasValue) form.MinUnAcceptable = updateTemplate.MinUnAcceptable;
                                    if (updateTemplate.MaxUnAcceptable.HasValue) form.MaxUnAcceptable = updateTemplate.MaxUnAcceptable;
                                    if (updateTemplate.MinAcceptable.HasValue) form.MinAcceptable = updateTemplate.MinAcceptable;
                                    if (updateTemplate.MaxAcceptable.HasValue) form.MaxAcceptable = updateTemplate.MaxAcceptable;
                                    if (updateTemplate.MinGood.HasValue) form.MinGood = updateTemplate.MinGood;
                                    if (updateTemplate.MaxGood.HasValue) form.MaxGood = updateTemplate.MaxGood;
                                    if (updateTemplate.MinVGood.HasValue) form.MinVGood = updateTemplate.MinVGood;
                                    if (updateTemplate.MaxVGood.HasValue) form.MaxVGood = updateTemplate.MaxVGood;
                                    if (updateTemplate.MinOutStanding.HasValue) form.MinOutStanding = updateTemplate.MinOutStanding;
                                    if (updateTemplate.MaxOutStanding.HasValue) form.MaxOutStanding = updateTemplate.MaxOutStanding;

                                    _context.KpiForms.Update(form);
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

                TempData["SuccessMessage"] = $"Successfully updated {updatedFormsCount} KPI form entries.";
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
                var worksheet = package.Workbook.Worksheets.Add("KPI Forms Update");

                // Header row
                worksheet.Cells[1, 1].Value = "Form Name";
                worksheet.Cells[1, 2].Value = "Employee HR Code";
                worksheet.Cells[1, 3].Value = "Department Name";
                worksheet.Cells[1, 4].Value = "Title";
                worksheet.Cells[1, 5].Value = "KPI ID";
                worksheet.Cells[1, 6].Value = "Tag";
                worksheet.Cells[1, 7].Value = "Section";
                worksheet.Cells[1, 8].Value = "Evaluator HR Code";
                worksheet.Cells[1, 9].Value = "KPI Form Identifier *";
                worksheet.Cells[1, 10].Value = "KPI Text";
                worksheet.Cells[1, 11].Value = "Min UnAcceptable";
                worksheet.Cells[1, 12].Value = "Max UnAcceptable";
                worksheet.Cells[1, 13].Value = "Min Acceptable";
                worksheet.Cells[1, 14].Value = "Max Acceptable";
                worksheet.Cells[1, 15].Value = "Min Good";
                worksheet.Cells[1, 16].Value = "Max Good";
                worksheet.Cells[1, 17].Value = "Min V.Good";
                worksheet.Cells[1, 18].Value = "Max V.Good";
                worksheet.Cells[1, 19].Value = "Min OutStanding";
                worksheet.Cells[1, 20].Value = "Max OutStanding";

                // Add some sample data
                worksheet.Cells[2, 9].Value = 1001; // Sample KPI Form Identifier
                worksheet.Cells[2, 10].Value = "Updated KPI Text"; // Sample KPI Text update

                // Formatting
                worksheet.Cells[1, 1, 1, 20].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();

                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "KPI_Form_Update_Template.xlsx");
            }
        }

        #endregion



        //Bulk Delete The Kpi 

        #region Bulk Delete Actions

        // GET: KpiForms/BulkDelete
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        // POST: KpiForms/BulkDelete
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

            var kpiFormIdentifiersToDelete = new List<int>();

            // Step 1: Read all KpiForm Identifiers from the Excel file.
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
                                kpiFormIdentifiersToDelete.Add(identifier.Value);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading the Excel file for KPI bulk delete.");
                ModelState.AddModelError("file", "There was an error reading the uploaded file.");
                return View();
            }

            if (!kpiFormIdentifiersToDelete.Any())
            {
                ModelState.AddModelError("file", "The file did not contain any valid KPI Form Identifiers to delete.");
                return View();
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Step 2: Find all 'KpiForm' records that match the identifiers.
                var kpiFormsToDelete = await _context.KpiForms
                    .Where(f => f.KpiFormIdentifier.HasValue && kpiFormIdentifiersToDelete.Contains(f.KpiFormIdentifier.Value))
                    .ToListAsync();

                if (kpiFormsToDelete.Any())
                {
                    // Step 3: IMPORTANT - Find and delete associated 'Evaluation' records.
                    var originalKpiFormIds = kpiFormsToDelete.Select(f => f.Id).ToList();
                    var evaluationsToDelete = await _context.Evaluations
                        .Where(e => e.ItemType == "KPI" && originalKpiFormIds.Contains(e.OriginalRecordId))
                        .ToListAsync();

                    if (evaluationsToDelete.Any())
                    {
                        _context.Evaluations.RemoveRange(evaluationsToDelete);
                    }

                    // Step 4: Delete the 'KpiForm' records.
                    _context.KpiForms.RemoveRange(kpiFormsToDelete);

                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully deleted {kpiFormsToDelete.Count} KPI form entries and their associated evaluations.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "A critical error occurred during the KPI bulk delete process.");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred during the deletion. No records were deleted.");
                return View();
            }
        }

        public IActionResult DownloadKpiDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("KPI Form Deletion");

                worksheet.Cells[1, 1].Value = "KpiForm Identifier*";
                worksheet.Cells[1, 1].AddComment("Enter the unique group number for each KPI form group you want to delete. All records with this identifier will be permanently removed.");

                worksheet.Cells[2, 1].Value = 2001; // Example data

                worksheet.Cells["A1:A1"].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();

                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Kpi_Form_Deletion_Template.xlsx");
            }
        }

        #endregion




        [HttpGet]
        public async Task<IActionResult> KpiQuestionsFormsReport()
        {

            ViewBag.Departments = await _context.KpiForms
                    .Select(kqf => kqf.DepartmentName)
                    .Distinct()
                    .OrderBy(d => d)
                    .ToListAsync();
            ViewBag.Titles = await _context.KpiForms
                    .Select(kqf => kqf.Title)
                    .Distinct()
                    .OrderBy(t => t)
                    .ToListAsync();
            ViewBag.EmployeeHrCodes = await _context.KpiForms
                    .Select(kqf => kqf.EmployeeHrCode)
                    .Distinct()
                    .OrderBy(hr => hr)
                    .ToListAsync();

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> KpiQuestionsFormsReport
            (
            string departmentFilter,
            string titleFilter,
            string HrCodeFilter
            )
        {
            try
            {
                var query = _context.KpiForms.AsQueryable();
                if (!string.IsNullOrEmpty(departmentFilter))
                {
                    query = query.Where(kqf => kqf.DepartmentName == departmentFilter);
                }
                if (!string.IsNullOrEmpty(titleFilter))
                {
                    query = query.Where(kqf => kqf.Title == titleFilter);
                }
                if (!string.IsNullOrEmpty(HrCodeFilter))
                {
                    if (int.TryParse(HrCodeFilter, out int hrCode))
                    {
                        query = query.Where(kqf => kqf.EmployeeHrCode == hrCode);
                    }
                }
                var kpiFormQuestions = await query.OrderBy(kqf => kqf.DepartmentName)
                                                 .ThenBy(kqf => kqf.Title)
                                                 .ThenBy(kqf => kqf.EmployeeHrCode)
                                                 .ToListAsync();
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("KPI Forms Report");
                    // Add headers
                    worksheet.Cells[1, 1].Value = "Form Name";
                    worksheet.Cells[1, 2].Value = "Employee HR Code";
                    worksheet.Cells[1, 3].Value = "Department Name";
                    worksheet.Cells[1, 4].Value = "Title";
                    worksheet.Cells[1, 5].Value = "Section";
                    worksheet.Cells[1, 6].Value = "KPI Text";
                    worksheet.Cells[1, 7].Value = "KPI ID";
                    worksheet.Cells[1, 8].Value = "Tag";
                    worksheet.Cells[1, 9].Value = "Evaluator HR Code";
                    worksheet.Cells[1, 10].Value = "Min UnAcceptable";
                    worksheet.Cells[1, 11].Value = "Max UnAcceptable";
                    worksheet.Cells[1, 12].Value = "Min Acceptable";
                    worksheet.Cells[1, 13].Value = "Max Acceptable";
                    worksheet.Cells[1, 14].Value = "Min Good";
                    worksheet.Cells[1, 15].Value = "Max Good";
                    worksheet.Cells[1, 16].Value = "Min V.Good";
                    worksheet.Cells[1, 17].Value = "Max V.Good";
                    worksheet.Cells[1, 18].Value = "Min OutStanding";
                    worksheet.Cells[1, 19].Value = "Max OutStanding";
                    worksheet.Cells[1, 20].Value = "KPI Form Identifier";

                    // Add data
                    for (int i = 0; i < kpiFormQuestions.Count; i++)
                    {
                        var kqf = kpiFormQuestions[i];
                        int row = i + 2;
                        worksheet.Cells[row, 1].Value = kqf.FormName;
                        worksheet.Cells[row, 2].Value = kqf.EmployeeHrCode;
                        worksheet.Cells[row, 3].Value = kqf.DepartmentName;
                        worksheet.Cells[row, 4].Value = kqf.Title;
                        worksheet.Cells[row, 5].Value = kqf.Section;
                        worksheet.Cells[row, 6].Value = kqf.KpiText;
                        worksheet.Cells[row, 7].Value = kqf.KpiId;
                        worksheet.Cells[row, 8].Value = kqf.Tag;
                        worksheet.Cells[row, 9].Value = kqf.EvaluationHrCode;
                        worksheet.Cells[row, 10].Value = kqf.MinUnAcceptable;
                        worksheet.Cells[row, 11].Value = kqf.MaxUnAcceptable;
                        worksheet.Cells[row, 12].Value = kqf.MinAcceptable;
                        worksheet.Cells[row, 13].Value = kqf.MaxAcceptable;
                        worksheet.Cells[row, 14].Value = kqf.MinGood;
                        worksheet.Cells[row, 15].Value = kqf.MaxGood;
                        worksheet.Cells[row, 16].Value = kqf.MinVGood;
                        worksheet.Cells[row, 17].Value = kqf.MaxVGood;
                        worksheet.Cells[row, 18].Value = kqf.MinOutStanding;
                        worksheet.Cells[row, 19].Value = kqf.MaxOutStanding;
                        worksheet.Cells[row, 20].Value = kqf.KpiFormIdentifier;

                    }
                    worksheet.Cells.AutoFitColumns();
                    string fileName = "KPI_Forms_Report.xlsx";
                    return File(package.GetAsByteArray(),
                               "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                               fileName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating competency form report.");
                TempData["ErrorMessage"] = "An error occurred while generating the report. Please try again.";
                return RedirectToAction(nameof(KpiQuestionsFormsReport));
            }
        }
    }
}
