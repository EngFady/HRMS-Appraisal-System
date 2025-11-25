using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class FormAssignmentsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FormAssignmentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: FormAssignments
        // GET: FormAssignments
        // GET: FormAssignments
        public async Task<IActionResult> Index(string filterBy, string filterValue) // <-- searchString removed
        {
            // Pass filter values back to the view
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;
            // ViewData["CurrentSearchString"] removed

            // Start with the base query and all includes
            var query = _context.FormAssignments
                .Include(f => f.Employee)
                    .ThenInclude(e => e.SubUnitManager)
                .Include(f => f.Employee)
                    .ThenInclude(e => e.UnitManager)
                .Include(f => f.Employee)
                    .ThenInclude(e => e.DepartmentManager)
                .Include(f => f.Employee)
                    .ThenInclude(e => e.TopLevelManager)
                .Include(f => f.Employee)
                    .ThenInclude(e => e.SecondTopLevelManager)
                .Include(f => f.Evaluator)
                .Include(f => f.Kpi)
                .Include(f => f.Question)
                .AsQueryable();

            // 1. Apply new "Group By" filter
            if (!string.IsNullOrEmpty(filterBy) && !string.IsNullOrEmpty(filterValue) && filterBy != "All Columns")
            {
                string upperFilterValue = filterValue.ToUpper();
                switch (filterBy)
                {
                    case "Department":
                        query = query.Where(f => f.Employee.Department != null && f.Employee.Department.ToUpper().Contains(upperFilterValue));
                        break;
                    case "Title":
                        query = query.Where(f => f.Employee.Title != null && f.Employee.Title.ToUpper().Contains(upperFilterValue));
                        break;
                    case "Level":
                        query = query.Where(f => f.Employee.Level != null && f.Employee.Level.ToUpper().Contains(upperFilterValue));
                        break;
                    case "Competency":
                        query = query.Where(f => f.Question != null && f.Question.Competency != null && f.Question.Competency.ToUpper().Contains(upperFilterValue));
                        break;
                    case "KPI":
                        query = query.Where(f => f.Kpi != null && f.Kpi.Title != null && f.Kpi.Title.ToUpper().Contains(upperFilterValue));
                        break;
                }
            }

            // 2. The "General Search" block for searchString has been REMOVED.
            //    JavaScript will handle this client-side.

            // Apply ordering and execute the query
            var assignments = await query
                .OrderBy(f => f.Employee.FullName)
                .ToListAsync();

            return View(assignments);
        }

        // GET: FormAssignments/Create
        public IActionResult Create()
        {
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName");
            ViewData["KpiId"] = new SelectList(_context.Kpis, "Id", "Kbis");
            ViewData["QuestionId"] = new SelectList(_context.Questions, "Id", "Definition");
            return View();
        }

        // POST: FormAssignments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,FormIdentifier,EmployeeHrCode,EvaluationHrCode,QuestionId,KpiId,MaxScore")] FormAssignment formAssignment)
        {
            if (ModelState.IsValid)
            {
                _context.Add(formAssignment);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "Id", "Kbis", formAssignment.KpiId);
            ViewData["QuestionId"] = new SelectList(_context.Questions, "Id", "Definition", formAssignment.QuestionId);
            return View(formAssignment);
        }

        // GET: FormAssignments/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var formAssignment = await _context.FormAssignments.FindAsync(id);
            if (formAssignment == null)
            {
                return NotFound();
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "Id", "Kbis", formAssignment.KpiId);
            ViewData["QuestionId"] = new SelectList(_context.Questions, "Id", "Definition", formAssignment.QuestionId);
            return View(formAssignment);
        }

        // POST: FormAssignments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FormIdentifier,EmployeeHrCode,EvaluationHrCode,QuestionId,KpiId,MaxScore")] FormAssignment formAssignment)
        {
            if (id != formAssignment.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(formAssignment);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!FormAssignmentExists(formAssignment.Id))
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
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EmployeeHrCode);
            ViewData["EvaluationHrCode"] = new SelectList(_context.Employees, "HrCode", "FullName", formAssignment.EvaluationHrCode);
            ViewData["KpiId"] = new SelectList(_context.Kpis, "Id", "Kbis", formAssignment.KpiId);
            ViewData["QuestionId"] = new SelectList(_context.Questions, "Id", "Definition", formAssignment.QuestionId);
            return View(formAssignment);
        }

        // GET: FormAssignments/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var formAssignment = await _context.FormAssignments
                .Include(f => f.Employee)
                .Include(f => f.Evaluator)
                .Include(f => f.Kpi)
                .Include(f => f.Question)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (formAssignment == null)
            {
                return NotFound();
            }

            return View(formAssignment);
        }

        // POST: FormAssignments/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var formAssignment = await _context.FormAssignments.FindAsync(id);
            if (formAssignment == null)
            {
                return NotFound(); // Item not found, return 404
            }

            _context.FormAssignments.Remove(formAssignment);
            await _context.SaveChangesAsync();

            return Ok(); // Success, return 200
        }

        private bool FormAssignmentExists(int id)
        {
            return _context.FormAssignments.Any(e => e.Id == id);
        }

        // GET: /FormAssignments/DownloadSampleSheet
        public IActionResult DownloadSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Form Assignments");

                // Define headers for the Excel template
                worksheet.Cells[1, 1].Value = "Department";
                worksheet.Cells[1, 2].Value = "Title";
                worksheet.Cells[1, 3].Value = "Level (Optional)";
                worksheet.Cells[1, 4].Value = "Score (For Competencies)";

                // Style the header row
                using (var range = worksheet.Cells[1, 1, 1, 4])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                }

                // Add sample data to guide the user
                worksheet.Cells[2, 1].Value = "IT";
                worksheet.Cells[2, 2].Value = "Application Support Specialist";
                worksheet.Cells[2, 3].Value = "Junior";
                worksheet.Cells[2, 4].Value = 7;

                worksheet.Cells.AutoFitColumns();

                // Return the file to the user
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Assignment_Template.xlsx");
            }
        }

        // GET: /FormAssignments/BulkInsert
        [HttpGet]
        public IActionResult BulkInsert()
        {
            return View();
        }

        // POST: /FormAssignments/BulkInsert
        // POST: /FormAssignments/BulkInsert
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkInsert(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var assignmentsToInsert = new List<FormAssignment>();
            var errorMessages = new List<string>();

            // *** NEW CODE ***
            // This Set will track employees we have already processed in this batch
            // to prevent duplication from overlapping Excel rules.
            var processedEmployeeHrCodes = new HashSet<int>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Pre-load all necessary data from the database
                var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();
                var allQuestions = await _context.Questions.AsNoTracking().ToListAsync();
                var allKpis = await _context.Kpis.AsNoTracking().ToListAsync();

                int maxIdentifier = await _context.FormAssignments.MaxAsync(f => (int?)f.FormIdentifier) ?? 0;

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

                        // Loop through each row in the Excel sheet
                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            string department = worksheet.Cells[row, 1].Text?.Trim();
                            string title = worksheet.Cells[row, 2].Text?.Trim();
                            string level = worksheet.Cells[row, 3].Text?.Trim();
                            string scoreStr = worksheet.Cells[row, 4].Text?.Trim();

                            // --- Data Validation ---
                            if (string.IsNullOrWhiteSpace(department) || string.IsNullOrWhiteSpace(title))
                            {
                                errorMessages.Add($"Row {row}: 'Department' and 'Title' are required.");
                                continue;
                            }

                            int? score = null;
                            if (!string.IsNullOrEmpty(scoreStr) && int.TryParse(scoreStr, out int parsedScore))
                            {
                                score = parsedScore;
                            }
                            else if (!string.IsNullOrEmpty(scoreStr))
                            {
                                score = 5;
                            }

                            // --- Find Matching Employees based on this Excel row's rule ---
                            DateTime cutoffDate = new DateTime(2025, 7, 10);

                            var baseEmployees = allEmployees.Where(e =>
                                e.Department.Equals(department, StringComparison.OrdinalIgnoreCase) &&
                                e.Title.Equals(title, StringComparison.OrdinalIgnoreCase) &&
                                e.StartingDate < cutoffDate).ToList();

                            if (!baseEmployees.Any())
                            {
                                errorMessages.Add($"Row {row}: No employees found for Department '{department}' and Title '{title}' with a starting date before {cutoffDate:yyyy-MM-dd}.");
                                continue;
                            }

                            List<Employee> matchingEmployees;
                            bool levelFilterApplied = !string.IsNullOrWhiteSpace(level) && !level.Equals("All Level", StringComparison.OrdinalIgnoreCase);

                            if (levelFilterApplied)
                            {
                                matchingEmployees = baseEmployees.Where(e => e.Level.Equals(level, StringComparison.OrdinalIgnoreCase)).ToList();
                            }
                            else
                            {
                                matchingEmployees = baseEmployees;
                            }

                            if (!matchingEmployees.Any() && levelFilterApplied)
                            {
                                var existingLevels = baseEmployees.Select(e => e.Level).Distinct();
                                errorMessages.Add($"Row {row}: Found {baseEmployees.Count} employee(s) for Department '{department}' and Title '{title}', but none matched the specified Level '{level}'. (Found Levels: [{string.Join(", ", existingLevels)}]).");
                                continue;
                            }

                            // --- Create Assignment Records FOR EACH EMPLOYEE ---
                            foreach (var employee in matchingEmployees)
                            {
                                // *** NEW CODE ***
                                // Try to add the employee to the "processed" set.
                                // If .Add() returns 'false', it means the employee was *already* in the set
                                // and was processed by a previous Excel row. So, we skip them.
                                if (!processedEmployeeHrCodes.Add(employee.HrCode))
                                {
                                    continue; // Skip this employee, they are already handled.
                                }

                                // --- This is a new employee for this batch, so create assignments ---
                                maxIdentifier++;

                                // --- Find Matching Competency Questions ---
                                var matchingQuestions = allQuestions.Where(q =>
                                   q.Department.Equals(employee.Department, StringComparison.OrdinalIgnoreCase) &&
                                   q.Title.Equals(employee.Title, StringComparison.OrdinalIgnoreCase) &&
                                   (q.Level.Equals(employee.Level, StringComparison.OrdinalIgnoreCase) ||
                                    q.Level.Equals("All Level", StringComparison.OrdinalIgnoreCase))
                                ).ToList();

                                // --- Find Matching KPIs ---
                                var matchingKpis = allKpis.Where(k =>
                                    k.Department.Equals(employee.Department, StringComparison.OrdinalIgnoreCase) &&
                                    k.Title.Equals(employee.Title, StringComparison.OrdinalIgnoreCase)
                                ).ToList();

                                // Create assignments for competency questions
                                foreach (var question in matchingQuestions)
                                {
                                    assignmentsToInsert.Add(new FormAssignment
                                    {
                                        FormIdentifier = maxIdentifier,
                                        EmployeeHrCode = employee.HrCode,
                                        QuestionId = question.Id,
                                        KpiId = null,
                                        MaxScore = score
                                    });
                                }

                                // Create assignments for KPIs
                                foreach (var kpi in matchingKpis)
                                {
                                    assignmentsToInsert.Add(new FormAssignment
                                    {
                                        FormIdentifier = maxIdentifier,
                                        EmployeeHrCode = employee.HrCode,
                                        QuestionId = null,
                                        KpiId = kpi.Id,
                                        MaxScore = null
                                    });
                                }
                            }
                        }
                    }
                }

                // If any errors were found, roll back the transaction and show the errors
                if (errorMessages.Any())
                {
                    await transaction.RollbackAsync();
                    ViewBag.ErrorMessages = errorMessages;
                    return View();
                }

                // If everything is valid, add the new assignments to the database
                await _context.FormAssignments.AddRangeAsync(assignmentsToInsert);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully created {assignmentsToInsert.Count} form assignments for {processedEmployeeHrCodes.Count} unique employees.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                errorMessages.Add($"An unexpected error occurred: {ex.Message}");
                ViewBag.ErrorMessages = errorMessages;
            }

            return View();
        }


        // bulk update the forms to be updated 

        public async Task<IActionResult> DownloadUpdateSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            // This query groups the assignments by their identifier to get the original rules
            var assignmentGroups = await _context.FormAssignments
                .Include(fa => fa.Employee)
                .GroupBy(fa => fa.FormIdentifier)
                .Select(g => new {
                    FormIdentifier = g.Key,
                    // We take the details from the first employee in the group
                    FirstEmployee = g.Select(fa => fa.Employee).FirstOrDefault(),
                    // We get the score from the first competency question in the group
                    MaxScore = g.Where(fa => fa.MaxScore.HasValue).Select(fa => fa.MaxScore).FirstOrDefault()
                })
                .ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Update Form Assignments");

                // Define headers for the Excel template
                worksheet.Cells[1, 1].Value = "FormIdentifier (Read-Only)";
                worksheet.Cells[1, 2].Value = "Department";
                worksheet.Cells[1, 3].Value = "Title";
                worksheet.Cells[1, 4].Value = "Level (Optional)";
                worksheet.Cells[1, 5].Value = "Score (For Competencies)";

                using (var range = worksheet.Cells[1, 1, 1, 5])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                }

                // Populate the sheet with the current assignment rules
                for (int i = 0; i < assignmentGroups.Count; i++)
                {
                    var group = assignmentGroups[i];
                    int row = i + 2;
                    worksheet.Cells[row, 1].Value = group.FormIdentifier;
                    worksheet.Cells[row, 2].Value = group.FirstEmployee?.Department;
                    worksheet.Cells[row, 3].Value = group.FirstEmployee?.Title;
                    worksheet.Cells[row, 4].Value = group.FirstEmployee?.Level;
                    worksheet.Cells[row, 5].Value = group.MaxScore;
                }

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Assignment_Update_Template.xlsx");
            }
        }

        // GET: /FormAssignments/BulkUpdate
        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        // POST: /FormAssignments/BulkUpdate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var assignmentsToInsert = new List<FormAssignment>();
            var identifiersToUpdate = new List<int>();
            var errorMessages = new List<string>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var allEmployees = await _context.Employees.AsNoTracking().ToListAsync();
                var allQuestions = await _context.Questions.AsNoTracking().ToListAsync();
                var allKpis = await _context.Kpis.AsNoTracking().ToListAsync();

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
                            // --- Read Data and Validate ---
                            if (!int.TryParse(worksheet.Cells[row, 1].Text?.Trim(), out int formIdentifier))
                            {
                                errorMessages.Add($"Row {row}: 'FormIdentifier' is missing or invalid.");
                                continue;
                            }
                            identifiersToUpdate.Add(formIdentifier);

                            string department = worksheet.Cells[row, 2].Text?.Trim();
                            string title = worksheet.Cells[row, 3].Text?.Trim();
                            string level = worksheet.Cells[row, 4].Text?.Trim();
                            string scoreStr = worksheet.Cells[row, 5].Text?.Trim();

                            if (string.IsNullOrWhiteSpace(department) || string.IsNullOrWhiteSpace(title))
                            {
                                errorMessages.Add($"Row {row} (Identifier: {formIdentifier}): 'Department' and 'Title' are required.");
                                continue;
                            }

                            int? score = string.IsNullOrEmpty(scoreStr) ? 5 : (int.TryParse(scoreStr, out int parsedScore) ? parsedScore : 5);

                            // --- Find Matching Entities ---
                            // --- Find Matching Entities ---
                            // Start by filtering for the required Department and Title
                            var employeeQuery = allEmployees.Where(e =>
                                e.Department.Equals(department, StringComparison.OrdinalIgnoreCase) &&
                                e.Title.Equals(title, StringComparison.OrdinalIgnoreCase));


                            DateTime cutoffDate = new DateTime(2025, 7, 10);
                            employeeQuery = employeeQuery.Where(e => e.StartingDate < cutoffDate);

                            // ONLY apply the level filter if a level is specified AND it is NOT "All Level"
                            if (!string.IsNullOrWhiteSpace(level) && !level.Equals("All Level", StringComparison.OrdinalIgnoreCase))
                            {
                                employeeQuery = employeeQuery.Where(e => e.Level.Equals(level, StringComparison.OrdinalIgnoreCase));
                            }

                            // Now, get the final list of employees
                            var matchingEmployees = employeeQuery.ToList();
                            if (!matchingEmployees.Any())
                            {
                                errorMessages.Add($"Row {row}: No eligible employees found for the updated criteria. Employees must have starting date before 2025-07-10.");
                                continue;
                            }

                            var matchingQuestions = allQuestions.Where(q => q.Department.Equals(department, StringComparison.OrdinalIgnoreCase) && q.Title.Equals(title, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrWhiteSpace(level) || q.Level.Equals(level, StringComparison.OrdinalIgnoreCase))).ToList();
                            var matchingKpis = allKpis.Where(k => k.Department.Equals(department, StringComparison.OrdinalIgnoreCase) && k.Title.Equals(title, StringComparison.OrdinalIgnoreCase)).ToList();

                            // --- Prepare New Assignment Records ---
                            // --- Prepare New Assignment Records ---
                            foreach (var employee in matchingEmployees)
                            {
                                // Always add competency questions
                                foreach (var question in matchingQuestions)
                                {
                                    assignmentsToInsert.Add(new FormAssignment { FormIdentifier = formIdentifier, EmployeeHrCode = employee.HrCode, QuestionId = question.Id, MaxScore = score });
                                }

                                // ONLY add KPIs if the level from the Excel row is NOT "All Level"
                                if (!string.Equals(level, "All Level", StringComparison.OrdinalIgnoreCase))
                                {
                                    foreach (var kpi in matchingKpis)
                                    {
                                        assignmentsToInsert.Add(new FormAssignment { FormIdentifier = formIdentifier, EmployeeHrCode = employee.HrCode, KpiId = kpi.Id });
                                    }
                                }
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

                // --- Execute Update (Delete and Re-insert) ---
                var existingAssignments = await _context.FormAssignments
                    .Where(fa => identifiersToUpdate.Contains(fa.FormIdentifier))
                    .ToListAsync();
                _context.FormAssignments.RemoveRange(existingAssignments);

                await _context.FormAssignments.AddRangeAsync(assignmentsToInsert);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully updated {identifiersToUpdate.Count} assignment groups.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ViewBag.ErrorMessages = new List<string> { $"An unexpected error occurred: {ex.Message}" };
            }

            return View();
        }


        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Delete Assignments");
                worksheet.Cells[1, 1].Value = "FormIdentifier*";
                worksheet.Cells[1, 1].AddComment("Enter the unique group number for each form group you want to delete. All records with this identifier will be permanently removed.");
                worksheet.Cells[2, 1].Value = 1001; // Example Data
                worksheet.Cells["A1:A1"].Style.Font.Bold = true;
                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Form_Assignment_Deletion_Template.xlsx");
            }
        }

        // GET: /FormAssignments/BulkDelete
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        // POST: /FormAssignments/BulkDelete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var identifiersToDelete = new List<int>();
            var errorMessages = new List<string>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Step 1: Read all FormIdentifiers from the Excel file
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
                            if (int.TryParse(worksheet.Cells[row, 1].Text?.Trim(), out int identifier))
                            {
                                identifiersToDelete.Add(identifier);
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Contains an invalid or empty Form Identifier.");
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

                if (!identifiersToDelete.Any())
                {
                    ModelState.AddModelError("file", "The file did not contain any valid Form Identifiers to delete.");
                    return View();
                }

                // Step 2: Find all FormAssignment records to delete
                var assignmentsToDelete = await _context.FormAssignments
                    .Where(fa => identifiersToDelete.Contains(fa.FormIdentifier))
                    .ToListAsync();

                if (assignmentsToDelete.Any())
                {
                    // Step 3: Find and delete any associated Evaluation records to prevent orphaned data
                    var originalRecordIds = assignmentsToDelete.Select(fa => fa.Id).ToList();
                    var evaluationsToDelete = await _context.Evaluations
                        .Where(e => originalRecordIds.Contains(e.OriginalRecordId))
                        .ToListAsync();

                    if (evaluationsToDelete.Any())
                    {
                        _context.Evaluations.RemoveRange(evaluationsToDelete);
                    }

                    // Step 4: Delete the FormAssignment records
                    _context.FormAssignments.RemoveRange(assignmentsToDelete);
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully deleted {assignmentsToDelete.Count} form assignments and their associated evaluations.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ViewBag.ErrorMessages = new List<string> { $"An unexpected error occurred during the deletion: {ex.Message}" };
            }

            return View();
        }



        [HttpGet]
        public async Task<IActionResult> Report()
        {
            // The ViewBag properties are used to populate the filter dropdowns on the report view.
            ViewBag.Departments = await _context.FormAssignments
                .Select(fa => fa.Employee.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            ViewBag.Levels = await _context.FormAssignments
                .Select(fa => fa.Employee.Level)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();

            ViewBag.Titles = await _context.FormAssignments
                .Select(fa => fa.Employee.Title)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            ViewBag.HrCodes = await _context.FormAssignments
                .Select(fa => fa.EmployeeHrCode)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            return View();
        }

        // POST: FormAssignments/GenerateReport
        [HttpPost]
        public async Task<IActionResult> GenerateReport(string departmentFilter, string levelFilter, string titleFilter, string hrCodeFilter)
        {
            try
            {
                // Start with all form assignments and include related data for the report.
                var query = _context.FormAssignments
                    .Include(fa => fa.Employee)
                    .Include(fa => fa.Question)
                    .Include(fa => fa.Kpi)
                    .AsQueryable();

                // Apply filters based on user selection.
                if (!string.IsNullOrEmpty(departmentFilter) && departmentFilter != "All")
                    query = query.Where(fa => fa.Employee.Department == departmentFilter);

                if (!string.IsNullOrEmpty(levelFilter) && levelFilter != "All")
                    query = query.Where(fa => fa.Employee.Level == levelFilter);

                if (!string.IsNullOrEmpty(titleFilter) && titleFilter != "All")
                    query = query.Where(fa => fa.Employee.Title == titleFilter);

                if (!string.IsNullOrEmpty(hrCodeFilter) && hrCodeFilter != "All" && int.TryParse(hrCodeFilter, out int hrCode))
                    query = query.Where(fa => fa.EmployeeHrCode == hrCode);

                var assignments = await query
                    .OrderBy(fa => fa.Employee.Department)
                    .ThenBy(fa => fa.Employee.Title)
                    .ThenBy(fa => fa.EmployeeHrCode)
                    .ToListAsync();

                // --- Generate Excel File ---
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Form Assignments Report");

                    // Add headers
                    worksheet.Cells[1, 1].Value = "Form Identifier";
                    worksheet.Cells[1, 2].Value = "Employee HR Code";
                    worksheet.Cells[1, 3].Value = "Employee Name";
                    worksheet.Cells[1, 4].Value = "Department";
                    worksheet.Cells[1, 5].Value = "Title";
                    worksheet.Cells[1, 6].Value = "Level";
                    worksheet.Cells[1, 7].Value = "Item Type";
                    worksheet.Cells[1, 8].Value = "Item Text";
                    worksheet.Cells[1, 9].Value = "Max Score";

                    using (var range = worksheet.Cells[1, 1, 1, 9])
                    {
                        range.Style.Font.Bold = true;
                        range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                        range.Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                    }

                    // Add data rows
                    for (int i = 0; i < assignments.Count; i++)
                    {
                        var assignment = assignments[i];
                        int row = i + 2;

                        worksheet.Cells[row, 1].Value = assignment.FormIdentifier;
                        worksheet.Cells[row, 2].Value = assignment.EmployeeHrCode;
                        worksheet.Cells[row, 3].Value = assignment.Employee?.FullName;
                        worksheet.Cells[row, 4].Value = assignment.Employee?.Department;
                        worksheet.Cells[row, 5].Value = assignment.Employee?.Title;
                        worksheet.Cells[row, 6].Value = assignment.Employee?.Level;

                        // Determine Item Type and Text based on which ID is present
                        if (assignment.QuestionId.HasValue)
                        {
                            worksheet.Cells[row, 7].Value = "Competency";
                            worksheet.Cells[row, 8].Value = assignment.Question?.Definition;
                        }
                        else if (assignment.KpiId.HasValue)
                        {
                            worksheet.Cells[row, 7].Value = "KPI";
                            worksheet.Cells[row, 8].Value = assignment.Kpi?.Kbis;
                        }

                        worksheet.Cells[row, 9].Value = assignment.MaxScore;
                    }

                    worksheet.Cells.AutoFitColumns();
                    string fileName = $"Form_Assignments_Report_{DateTime.Now:yyyyMMddHHmmss}.xlsx";
                    return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                // Log the error (implement proper logging if not already done)
                TempData["ErrorMessage"] = "An error occurred while generating the report.";
                return RedirectToAction(nameof(Report));
            }
        }



        [HttpGet]
        public async Task<IActionResult> GetFilterSuggestions(string filterBy, string term)
        {
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(filterBy) || filterBy == "All Columns")
            {
                return Json(new List<string>());
            }

            IQueryable<string> suggestionsQuery;
            string upperTerm = term.ToUpper();

            switch (filterBy)
            {
                case "Department":
                    suggestionsQuery = _context.Employees
                        .Where(e => e.Department != null && e.Department.ToUpper().Contains(upperTerm))
                        .Select(e => e.Department);
                    break;
                case "Title":
                    suggestionsQuery = _context.Employees
                        .Where(e => e.Title != null && e.Title.ToUpper().Contains(upperTerm))
                        .Select(e => e.Title);
                    break;
                case "Level":
                    suggestionsQuery = _context.Employees
                        .Where(e => e.Level != null && e.Level.ToUpper().Contains(upperTerm))
                        .Select(e => e.Level);
                    break;
                case "Competency":
                    // Get suggestions from the Questions table
                    suggestionsQuery = _context.Questions
                        .Where(q => q.Competency != null && q.Competency.ToUpper().Contains(upperTerm))
                        .Select(q => q.Competency);
                    break;
                case "KPI":
                    // Get suggestions from the Kpis table (using Kpi Title)
                    suggestionsQuery = _context.Kpis
                        .Where(k => k.Title != null && k.Title.ToUpper().Contains(upperTerm))
                        .Select(k => k.Title);
                    break;
                default:
                    return Json(new List<string>());
            }

            var suggestions = await suggestionsQuery
                .Distinct()
                .Take(10)
                .ToListAsync();

            return Json(suggestions);
        }
    }
}
