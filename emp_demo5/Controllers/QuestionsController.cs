using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using emp_demo5.Controllers;
using emp_demo5.Services;

namespace emp_demo5.Controllers
{
    //[Authorize]
    [Authorize(Policy = "HasControllerAccess")]

    public class QuestionsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EmployeeService _employeeService;

        public QuestionsController(ApplicationDbContext context, EmployeeService employeeService)
        {
            _context = context;
            _employeeService = employeeService;

        }


        // GET: Questions
        // QuestionsController.cs

        // GET: Questions
        public async Task<IActionResult> Index(
            string filterBy,        // Captures the category, e.g., "Department"
            string filterValue,     // Captures the value, e.g., "IT"
            string searchString)
        {
            // --- Store current filters to maintain state in the view ---
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;
            ViewData["CurrentSearchString"] = searchString;

            // --- Populate ViewBag with distinct values for filter dropdowns ---
            ViewBag.Departments = await _context.Questions.Select(q => q.Department).Distinct().OrderBy(d => d).ToListAsync();
            ViewBag.Titles = await _context.Questions.Select(q => q.Title).Distinct().OrderBy(t => t).ToListAsync();
            ViewBag.Levels = await _context.Questions.Select(q => q.Level).Distinct().OrderBy(l => l).ToListAsync();
            ViewBag.Competencies = await _context.Questions.Select(q => q.Competency).Where(c => !string.IsNullOrEmpty(c)).Distinct().OrderBy(c => c).ToListAsync();

            var questionsQuery = _context.Questions.AsQueryable();

            // --- Apply filters based on user selection from the new parameters ---
            if (!string.IsNullOrEmpty(filterValue))
            {
                switch (filterBy)
                {
                    case "Department":
                        questionsQuery = questionsQuery.Where(q => q.Department == filterValue);
                        break;
                    case "Title":
                        questionsQuery = questionsQuery.Where(q => q.Title == filterValue);
                        break;
                    case "Level":
                        questionsQuery = questionsQuery.Where(q => q.Level == filterValue);
                        break;
                    case "Competency":
                        questionsQuery = questionsQuery.Where(q => q.Competency == filterValue);
                        break;
                }
            }

            // --- Apply search string to filter by content ---
            if (!string.IsNullOrEmpty(searchString))
            {
                questionsQuery = questionsQuery.Where(q =>
                    q.Title.Contains(searchString) ||
                    q.Definition.Contains(searchString) ||
                    (q.Tag != null && q.Tag.Contains(searchString))
                );
            }

            var filteredQuestions = await questionsQuery.ToListAsync();
            return View(filteredQuestions);
        }

        [HttpGet]
        public async Task<IActionResult> GetFilterSuggestions(string filterBy, string term)
        {
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(filterBy))
            {
                return Json(new List<string>());
            }

            IQueryable<string> suggestionsQuery;

            switch (filterBy)
            {
                case "Department":
                    suggestionsQuery = _context.Questions
                        .Where(q => q.Department != null && q.Department.Contains(term))
                        .Select(q => q.Department);
                    break;
                case "Title":
                    suggestionsQuery = _context.Questions
                        .Where(q => q.Title != null && q.Title.Contains(term))
                        .Select(q => q.Title);
                    break;
                case "Level":
                    suggestionsQuery = _context.Questions
                        .Where(q => q.Level != null && q.Level.Contains(term))
                        .Select(q => q.Level);
                    break;
                case "Competency":
                    suggestionsQuery = _context.Questions
                        .Where(q => q.Competency != null && q.Competency.Contains(term))
                        .Select(q => q.Competency);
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



        public async Task<IActionResult> Details(int? id) {

            if (id == null) {
                return NotFound();
            }

            var question = await _context.Questions.FirstOrDefaultAsync(m => m.Id == id);
            if (question == null)
            {
                return NotFound();
            }

            return View(question);
        
        }

        // the returnation for the questions Autocomplete search

        // GET: Questions/Create
        public async Task<IActionResult> Create()

        {
            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Units = await _employeeService.GetExistingUnits();
            //ViewBag.Departments = await GetExistingDepartments();
            return View();
        }

        // POST: Questions/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Section,Competency,Level,Definition,Tag,Title,Department,DefinitionId")] Question question)
        {
            if (ModelState.IsValid)
            {
                _context.Add(question);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            return View(question);
        }

        // GET: Questions/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var question = await _context.Questions.FindAsync(id);
            if (question == null)
            {
                return NotFound();
            }
            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Units = await _employeeService.GetExistingUnits();
            return View(question);
        }

        // POST: Questions/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Section,Competency,Level,Definition,Tag,Title,Department,DefinitionId")] Question question)
        {
            if (id != question.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(question);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!QuestionExists(question.Id))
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
            return View(question);
        }

        // GET: Questions/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var question = await _context.Questions
                .FirstOrDefaultAsync(m => m.Id == id);
            if (question == null)
            {
                return NotFound();
            }

            return View(question);
        }

        // POST: Questions/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var question = await _context.Questions.FindAsync(id);
            if (question != null)
            {
                _context.Questions.Remove(question);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool QuestionExists(int id)
        {
            return _context.Questions.Any(e => e.Id == id);
        }

        //================================================================================
        // Bulk Insert Actions Ronald R2
        //================================================================================

        // GET: /Questions/BulkInsert
        [HttpGet]
        public IActionResult BulkInsert()
        {
            return View();
        }

        // POST: /Questions/BulkInsert
        // POST: /Questions/BulkInsert
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkInsert(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var questionsToInsert = new List<Question>();
            var errorMessages = new List<string>();
            var definitionIdsInFile = new HashSet<int>(); // To track IDs for uniqueness within the file.

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Get the current maximum DefinitionId from the database.
                // If the table is empty, start with 0.
                var maxDefinitionId = (await _context.Questions.MaxAsync(q => (int?)q.DefinitionId)) ?? 0;

                var nextAvailableDefinitionId = maxDefinitionId + 1;

                using var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                using var package = new ExcelPackage(stream);
                var worksheet = package.Workbook.Worksheets.FirstOrDefault();

                if (worksheet == null || worksheet.Dimension == null)
                {
                    ModelState.AddModelError("file", "The Excel file is empty or invalid.");
                    return View();
                }

                for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                {
                    try
                    {
                        string section = worksheet.Cells[row, 1].Text?.Trim();
                        string competency = worksheet.Cells[row, 2].Text?.Trim();
                        string level = worksheet.Cells[row, 3].Text?.Trim();
                        string definition = worksheet.Cells[row, 4].Text?.Trim();
                        string tag = worksheet.Cells[row, 5].Text?.Trim();
                        string title = worksheet.Cells[row, 6].Text?.Trim();
                        string department = worksheet.Cells[row, 7].Text?.Trim();

                        string definitionIdStr = worksheet.Cells[row, 8].Text?.Trim();
                        int definitionId;

                        // 2. Logic to handle DefinitionId: Assign new ID if empty, otherwise parse existing.
                        if (string.IsNullOrWhiteSpace(definitionIdStr))
                        {
                            // If the cell is empty, assign the next available ID and increment the counter.
                            definitionId = nextAvailableDefinitionId;
                            nextAvailableDefinitionId++;
                        }
                        else
                        {
                            // If the cell has a value, parse and validate it.
                            if (!int.TryParse(definitionIdStr, out definitionId) || definitionId <= 0)
                            {
                                errorMessages.Add($"Row {row}: Definition ID must be a valid positive number.");
                                continue; // Skip to the next row.
                            }
                        }

                        // 3. Validate for duplicates within the uploaded file itself.
                        if (!definitionIdsInFile.Add(definitionId))
                        {
                            errorMessages.Add($"Row {row}: Duplicate Definition ID '{definitionId}' found in the file.");
                            continue;
                        }

                        var validationErrors = new List<string>();
                        if (string.IsNullOrWhiteSpace(section)) validationErrors.Add("Section is required");
                        if (string.IsNullOrWhiteSpace(level)) validationErrors.Add("Level is required");
                        if (string.IsNullOrWhiteSpace(definition)) validationErrors.Add("Definition is required");
                        if (string.IsNullOrWhiteSpace(title)) validationErrors.Add("Title is required");
                        if (string.IsNullOrWhiteSpace(department)) validationErrors.Add("Department is required");

                        if (validationErrors.Any())
                        {
                            errorMessages.Add($"Row {row}: " + string.Join(", ", validationErrors));
                            continue;
                        }

                        var question = new Question
                        {
                            Section = section,
                            Competency = competency ?? string.Empty,
                            Level = level,
                            Definition = definition,
                            Tag = tag,
                            Title = title,
                            Department = department,
                            DefinitionId = definitionId // Assign the determined ID.
                        };
                        questionsToInsert.Add(question);
                    }
                    catch (Exception ex)
                    {
                        errorMessages.Add($"Row {row}: Error processing row - {ex.Message}");
                    }
                }

                // 4. After processing the file, check if any IDs conflict with existing database records.
                if (definitionIdsInFile.Any())
                {
                    var existingIdsInDb = await _context.Questions
                        .Where(q => definitionIdsInFile.Contains(q.DefinitionId))
                        .Select(q => q.DefinitionId)
                        .ToListAsync();

                    if (existingIdsInDb.Any())
                    {
                        errorMessages.Add($"Database Conflict: The following Definition IDs already exist: {string.Join(", ", existingIdsInDb)}. Please use unique IDs for records you provide an ID for.");
                    }
                }

                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    await transaction.RollbackAsync();
                    return View();
                }

                if (questionsToInsert.Any())
                {
                    await _context.Questions.AddRangeAsync(questionsToInsert);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    TempData["SuccessMessage"] = $"Successfully added {questionsToInsert.Count} questions.";
                    return RedirectToAction(nameof(Index));
                }
                else
                {
                    ModelState.AddModelError("file", "No valid questions found in the uploaded file.");
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                errorMessages.Add($"Transaction failed: {ex.Message}");
                ViewBag.ErrorMessages = errorMessages;
            }

            return View();
        }

        // GET: /Questions/DownloadQuestionTemplate
        public IActionResult DownloadQuestionTemplate()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Questions");
                worksheet.Cells[1, 1].Value = "Section*";
                worksheet.Cells[1, 2].Value = "Competency";
                worksheet.Cells[1, 3].Value = "Level*";
                worksheet.Cells[1, 4].Value = "Definition*";
                worksheet.Cells[1, 5].Value = "Tag";
                worksheet.Cells[1, 6].Value = "Title*";
                worksheet.Cells[1, 7].Value = "Department*";
                worksheet.Cells[1, 8].Value = "Definition ID*";

                using (var range = worksheet.Cells[1, 1, 1, 8])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                }
                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Question_Template.xlsx");
            }
        }

        //================================================================================
        // Bulk Update Actions
        //================================================================================

        // GET: /Questions/BulkUpdate
        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        // GET: /Questions/DownloadUpdateSampleSheet
        [HttpGet]
        public async Task<IActionResult> DownloadUpdateSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            var questions = await _context.Questions.AsNoTracking().ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Update Questions");

                worksheet.Cells[1, 1].Value = "Id"; // Primary Key - Read-only
                worksheet.Cells[1, 2].Value = "Section*";
                worksheet.Cells[1, 3].Value = "Competency";
                worksheet.Cells[1, 4].Value = "Level*";
                worksheet.Cells[1, 5].Value = "Definition*";
                worksheet.Cells[1, 6].Value = "Tag";
                worksheet.Cells[1, 7].Value = "Title*";
                worksheet.Cells[1, 8].Value = "Department*";
                worksheet.Cells[1, 9].Value = "Definition ID*"; // The key for matching

                using (var range = worksheet.Cells[1, 1, 1, 9])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightYellow);
                }

                if (questions.Any())
                {
                    for (int i = 0; i < questions.Count; i++)
                    {
                        var q = questions[i];
                        int row = i + 2;
                        worksheet.Cells[row, 1].Value = q.Id;
                        worksheet.Cells[row, 2].Value = q.Section;
                        worksheet.Cells[row, 3].Value = q.Competency;
                        worksheet.Cells[row, 4].Value = q.Level;
                        worksheet.Cells[row, 5].Value = q.Definition;
                        worksheet.Cells[row, 6].Value = q.Tag;
                        worksheet.Cells[row, 7].Value = q.Title;
                        worksheet.Cells[row, 8].Value = q.Department;
                        worksheet.Cells[row, 9].Value = q.DefinitionId;
                    }
                }

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Questions_Update_Sheet.xlsx");
            }
        }

        // POST: /Questions/BulkUpdate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }


            var errorMessages = new List<string>();
            var questionsToUpdate = new List<Question>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                using var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                using var package = new ExcelPackage(stream);
                var worksheet = package.Workbook.Worksheets.FirstOrDefault();

                if (worksheet == null || worksheet.Dimension == null)
                {
                    ModelState.AddModelError("file", "The Excel file is empty or invalid.");
                    return View();
                }

                for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                {
                    try
                    {
                        string definitionIdStr = worksheet.Cells[row, 9].Text?.Trim();

                        if (!int.TryParse(definitionIdStr, out int definitionId) || definitionId <= 0)
                        {
                            errorMessages.Add($"Row {row}: Definition ID must be a positive integer.");
                            continue;
                        }

                        var questionToUpdate = await _context.Questions.FirstOrDefaultAsync(q => q.DefinitionId == definitionId);

                        if (questionToUpdate == null)
                        {
                            errorMessages.Add($"Row {row}: No question found with Definition ID '{definitionId}'.");
                            continue;
                        }

                        questionToUpdate.Section = worksheet.Cells[row, 2].Text?.Trim();
                        questionToUpdate.Competency = worksheet.Cells[row, 3].Text?.Trim() ?? string.Empty;
                        questionToUpdate.Level = worksheet.Cells[row, 4].Text?.Trim();
                        questionToUpdate.Definition = worksheet.Cells[row, 5].Text?.Trim();
                        questionToUpdate.Tag = worksheet.Cells[row, 6].Text?.Trim() ?? string.Empty;
                        questionToUpdate.Title = worksheet.Cells[row, 7].Text?.Trim();
                        questionToUpdate.Department = worksheet.Cells[row, 8].Text?.Trim();

                        var validationContext = new ValidationContext(questionToUpdate);
                        var validationResults = new List<ValidationResult>();
                        if (!Validator.TryValidateObject(questionToUpdate, validationContext, validationResults, true))
                        {
                            foreach (var result in validationResults)
                            {
                                errorMessages.Add($"Row {row} (Def. ID: {definitionId}): {result.ErrorMessage}");
                            }
                            continue;
                        }

                        questionsToUpdate.Add(questionToUpdate);
                    }
                    catch (Exception ex)
                    {
                        errorMessages.Add($"Row {row}: An unexpected error occurred - {ex.Message}");
                    }
                }

                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    await transaction.RollbackAsync();
                    return View();
                }

                if (questionsToUpdate.Any())
                {
                    _context.Questions.UpdateRange(questionsToUpdate);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    TempData["SuccessMessage"] = $"Successfully updated {questionsToUpdate.Count} questions.";
                    return RedirectToAction(nameof(Index));
                }
                else
                {
                    ModelState.AddModelError("file", "No valid questions to update were found in the file.");
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ViewBag.ErrorMessages = new List<string> { $"An error occurred during the process: {ex.Message}" };
            }

            return View();
        }

        //================================================================================
        // Bulk Delete Actions
        //================================================================================

        // GET: /Questions/BulkDelete
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        // GET: /Questions/DownloadDeleteSampleSheet
        [HttpGet]
        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Delete Questions");
                worksheet.Cells[1, 1].Value = "Definition ID*";

                using (var range = worksheet.Cells[1, 1, 1, 1])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.IndianRed);
                    range.Style.Font.Color.SetColor(Color.White);
                }
                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Questions_Delete_Sheet.xlsx");
            }
        }

        // POST: /Questions/BulkDelete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var questionsToDelete = new List<Question>();
            var errorMessages = new List<string>();
            var definitionIdsToDelete = new HashSet<int>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);
                    using (var package = new ExcelPackage(stream))
                    {
                        var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null || worksheet.Dimension == null)
                        {
                            ModelState.AddModelError("file", "The Excel file is empty or invalid.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            var definitionIdStr = worksheet.Cells[row, 1].Text?.Trim();
                            if (string.IsNullOrEmpty(definitionIdStr))
                            {
                                continue; // Skip empty rows
                            }

                            if (!int.TryParse(definitionIdStr, out int definitionId) || definitionId <= 0)
                            {
                                errorMessages.Add($"Row {row}: Invalid Definition ID '{definitionIdStr}'. It must be a positive number.");
                                continue;
                            }

                            if (!definitionIdsToDelete.Add(definitionId))
                            {
                                // Avoid duplicate processing
                                continue;
                            }
                        }
                    }
                }

                if (definitionIdsToDelete.Any())
                {
                    questionsToDelete = await _context.Questions
                        .Where(q => definitionIdsToDelete.Contains(q.DefinitionId))
                        .ToListAsync();

                    var foundIds = questionsToDelete.Select(q => q.DefinitionId).ToHashSet();
                    foreach (var id in definitionIdsToDelete.Where(id => !foundIds.Contains(id)))
                    {
                        errorMessages.Add($"No question found with Definition ID '{id}'.");
                    }
                }

                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    await transaction.RollbackAsync();
                    return View();
                }

                if (questionsToDelete.Any())
                {
                    _context.Questions.RemoveRange(questionsToDelete);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    TempData["SuccessMessage"] = $"Successfully deleted {questionsToDelete.Count} questions.";
                    return RedirectToAction(nameof(Index));
                }
                else
                {
                    ModelState.AddModelError("file", "No valid questions to delete were found in the file.");
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ViewBag.ErrorMessages = new List<string> { $"An error occurred during the process: {ex.Message}" };
            }

            return View();
        }



        // The Search By the content to handle the update for specific questions 

        // GET: /Questions/UpdateByContent
        [HttpGet]
        public IActionResult UpdateByContent()
        {
            // The view is strongly typed to the Question model, so we can pass a new instance.
            return View(new Question());
        }

        // GET: /Questions/SearchQuestions
        // This action provides JSON data for the autocomplete search box.
        [HttpGet]
        public async Task<JsonResult> SearchQuestions(string term)
        {
            if (string.IsNullOrWhiteSpace(term) || term.Length < 3)
            {
                return Json(new List<object>());
            }

            // Group questions by their shared content to get a single entry for each unique definition.
            var questions = await _context.Questions
                .Where(q => q.Definition.Contains(term) || q.Title.Contains(term))
                // Grouping is done only by the content that is meant to be identical across variations.
                .GroupBy(q => new { q.Section, q.Competency, q.Definition, q.Tag })
                .Select(g => new
                {
                    // The Key contains all the grouped-by fields.
                    g.Key.Section,
                    g.Key.Competency,
                    g.Key.Definition,
                    g.Key.Tag,
                    // We get the count of all variations (different titles, levels, etc.) for this definition.
                    Count = g.Count()
                })
                .Take(10) // Limit the number of search results for performance.
                .ToListAsync();

            return Json(questions);
        }

        // POST: /Questions/UpdateByContent
        // This action processes the form submission to update all matching questions.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateByContent(Question updatedQuestion, string originalDefinition)
        {
            // We remove model state validation for fields that are not on the form
            // to prevent unnecessary validation errors.
            ModelState.Remove("Level");
            ModelState.Remove("Department");
            ModelState.Remove("Title");
            ModelState.Remove("DefinitionId");

            if (ModelState.IsValid)
            {
                // Check if the identifier for the original records was provided.
                if (string.IsNullOrWhiteSpace(originalDefinition))
                {
                    ModelState.AddModelError("", "Could not identify the original question to update. Please search again.");
                    return View(updatedQuestion);
                }

                try
                {
                    // Find all question records that match the original definition text.
                    var questionsToUpdate = await _context.Questions
                        .Where(q => q.Definition == originalDefinition)
                        .ToListAsync();

                    if (questionsToUpdate.Any())
                    {
                        // Loop through each found record and update its shared content.
                        foreach (var question in questionsToUpdate)
                        {
                            // The unique Title, Level, and Department for each record are left untouched.
                            question.Section = updatedQuestion.Section;
                            question.Competency = updatedQuestion.Competency;
                            question.Definition = updatedQuestion.Definition;
                            question.Tag = updatedQuestion.Tag;
                        }

                        // Update all the modified records in the database in a single transaction.
                        _context.Questions.UpdateRange(questionsToUpdate);
                        await _context.SaveChangesAsync();

                        TempData["SuccessMessage"] = $"Successfully updated the shared content for {questionsToUpdate.Count} question variations.";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        ModelState.AddModelError("", "No questions found with the specified original content.");
                    }
                }
                catch (Exception ex)
                {
                    // Handle any database or other errors during the update process.
                    ModelState.AddModelError("", $"An error occurred during the update: {ex.Message}");
                }
            }

            // If the model state is invalid or an error occurred, redisplay the form with the user's entered data.
            return View(updatedQuestion);
        }


        //================================================================================
        // Competency Report Actions
        //================================================================================

        // GET: /Questions/CompetencyReport
        [HttpGet]
        public async Task<IActionResult> CompetencyReport()
        {
            // Get distinct values for filter dropdowns
            ViewBag.Departments = await _context.Questions
                .Select(q => q.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            ViewBag.Levels = await _context.Questions
                .Select(q => q.Level)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();

            ViewBag.Titles = await _context.Questions
                .Select(q => q.Title)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            ViewBag.Competencies = await _context.Questions
                .Select(q => q.Competency)
                .Distinct()
                .Where(c => !string.IsNullOrEmpty(c))
                .OrderBy(c => c)
                .ToListAsync();

            return View();
        }

        // POST: /Questions/GenerateCompetencyReport
        [HttpPost]
        public async Task<IActionResult> GenerateCompetencyReport(
            string departmentFilter,
            string levelFilter,
            string titleFilter,
            string competencyFilter)
        {
            try
            {
                // Start with all questions
                var query = _context.Questions.AsQueryable();

                // Apply filters if provided
                if (!string.IsNullOrEmpty(departmentFilter) && departmentFilter != "All")
                    query = query.Where(q => q.Department == departmentFilter);

                if (!string.IsNullOrEmpty(levelFilter) && levelFilter != "All")
                    query = query.Where(q => q.Level == levelFilter);

                if (!string.IsNullOrEmpty(titleFilter) && titleFilter != "All")
                    query = query.Where(q => q.Title == titleFilter);

                if (!string.IsNullOrEmpty(competencyFilter) && competencyFilter != "All")
                    query = query.Where(q => q.Competency == competencyFilter);

                var questions = await query.OrderBy(q => q.Department)
                                          .ThenBy(q => q.Level)
                                          .ThenBy(q => q.Competency)
                                          .ThenBy(q => q.Title)
                                          .ToListAsync();

                // Generate Excel report
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Competency Report");

                    // Add headers
                    worksheet.Cells[1, 1].Value = "Department";
                    worksheet.Cells[1, 2].Value = "Level";
                    worksheet.Cells[1, 3].Value = "Competency";
                    worksheet.Cells[1, 4].Value = "Title";
                    worksheet.Cells[1, 5].Value = "Definition";
                    worksheet.Cells[1, 6].Value = "Tag";
                    worksheet.Cells[1, 7].Value = "Section";
                    worksheet.Cells[1, 8].Value = "Definition ID";

                    // Style headers
                    using (var range = worksheet.Cells[1, 1, 1, 8])
                    {
                        range.Style.Font.Bold = true;
                        range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                        range.Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        range.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                    }

                    // Add data
                    for (int i = 0; i < questions.Count; i++)
                    {
                        var q = questions[i];
                        int row = i + 2;

                        worksheet.Cells[row, 1].Value = q.Department;
                        worksheet.Cells[row, 2].Value = q.Level;
                        worksheet.Cells[row, 3].Value = q.Competency;
                        worksheet.Cells[row, 4].Value = q.Title;
                        worksheet.Cells[row, 5].Value = q.Definition;
                        worksheet.Cells[row, 6].Value = q.Tag;
                        worksheet.Cells[row, 7].Value = q.Section;
                        worksheet.Cells[row, 8].Value = q.DefinitionId;
                    }

                    worksheet.Cells.AutoFitColumns();

                    // Generate file name with timestamp
                    string fileName = $"Competency_Report_{DateTime.Now:yyyyMMddHHmmss}.xlsx";

                    return File(package.GetAsByteArray(),
                               "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                               fileName);
                }
            }
            catch (Exception ex)
            {
                // Log error (you might want to implement proper logging)
                TempData["ErrorMessage"] = $"An error occurred while generating the report: {ex.Message}";
                return RedirectToAction(nameof(CompetencyReport));
            }
        }


    }
}
