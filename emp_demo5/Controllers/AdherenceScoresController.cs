using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace emp_demo5.Controllers
{
    public class AdherenceScoresController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdherenceScoresController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: AdherenceScores
        public async Task<IActionResult> Index(string searchString, string filterBy, string filterValue)
        {
            ViewData["CurrentSearchString"] = searchString;
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;

            // Start with the base query, including the related Employee data
            var scoresQuery = _context.AdherenceScores
                                      .Include(s => s.Employee)
                                      .AsQueryable();

            // Apply search string filter to Employee's name
            if (!string.IsNullOrEmpty(searchString))
            {
                scoresQuery = scoresQuery.Where(s => s.Employee.FullName.Contains(searchString));
            }

            // Apply dropdown filter
            if (!string.IsNullOrEmpty(filterBy) && !string.IsNullOrEmpty(filterValue))
            {
                switch (filterBy)
                {
                    case "EmployeeName":
                        scoresQuery = scoresQuery.Where(s => s.Employee.FullName.Contains(filterValue));
                        break;
                }
            }

            return View(await scoresQuery.ToListAsync());
        }

        // GET: AdherenceScores/GetFilterSuggestions for autocomplete
        [HttpGet]
        public async Task<IActionResult> GetFilterSuggestions(string term, string filterBy)
        {
            if (string.IsNullOrEmpty(term) || filterBy != "EmployeeName")
            {
                return Json(new string[0]);
            }

            // CORRECTED LINE: Changed from _context.Users to _context.Employees
            var suggestions = await _context.Employees
                                          .Where(e => e.FullName.Contains(term)) // 'e' for Employee
                                          .Select(e => e.FullName)
                                          .Distinct()
                                          .Take(10)
                                          .ToListAsync();

            return Json(suggestions);
        }

        // GET: AdherenceScores/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherenceScore = await _context.AdherenceScores
                .Include(a => a.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (adherenceScore == null)
            {
                return NotFound();
            }

            return View(adherenceScore);
        }

        // GET: AdherenceScores/Create
        public IActionResult Create()
        {
            //ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "Email");
            return View();
        }
        /// <summary>
        /// Provides autocomplete suggestions for employee search.
        /// Searches by FullName (case-insensitive) or HrCode.
        /// </summary>
        /// <summary>
        /// Provides autocomplete suggestions for employee search.
        /// Searches by FullName (case-insensitive) or HrCode.
        /// </summary>
        /// <summary>
        /// Provides autocomplete suggestions for employee search.
        /// Searches by FullName (case-insensitive) or HrCode.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SearchEmployees(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2)
            {
                // Return empty list if search term is too short
                return Json(new List<object>());
            }

            string searchTermUpper = term.ToUpper();
            string searchTermLower = term.ToLower();

            // Check if the search term could be a number (for HrCode)
            bool isNumericSearch = int.TryParse(term, out _);

            var query = _context.Employees.AsQueryable();

            if (isNumericSearch)
            {
                // If it's a number, search BOTH name and HrCode
                query = query.Where(e =>
                    EF.Functions.Like(e.FullName.ToUpper(), $"%{searchTermUpper}%") ||
                    e.HrCode.ToString().StartsWith(term));
            }
            else
            {
                // If it's NOT a number, ONLY search FullName using case-insensitive comparison
                query = query.Where(e =>
                    EF.Functions.Like(e.FullName.ToUpper(), $"%{searchTermUpper}%"));
            }

            var employees = await query
                .Select(e => new
                {
                    label = e.FullName + " (" + e.HrCode + ")", // Text to display: "John Doe (1001)"
                    value = e.HrCode                             // Value to submit: 1001
                })
                .Take(10) // Limit results
                .ToListAsync();

            return Json(employees);
        }





        // POST: AdherenceScores/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        //public async Task<IActionResult> Create([Bind("Id,EmployeeHrCode,Score")] AdherenceScore adherenceScore)

        public async Task<IActionResult> Create([Bind("EmployeeHrCode,Score,Comment")] AdherenceScore adherenceScore)
        {
            if (ModelState.IsValid)
            {
                _context.Add(adherenceScore);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "Email", adherenceScore.EmployeeHrCode);
            return View(adherenceScore);
        }

        // GET: AdherenceScores/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherenceScore = await _context.AdherenceScores.FindAsync(id);
            if (adherenceScore == null)
            {
                return NotFound();
            }
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "Email", adherenceScore.EmployeeHrCode);
            return View(adherenceScore);
        }

        // POST: AdherenceScores/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,EmployeeHrCode,Score,Comment")] AdherenceScore adherenceScore)
        {
            if (id != adherenceScore.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(adherenceScore);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!AdherenceScoreExists(adherenceScore.Id))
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
            ViewData["EmployeeHrCode"] = new SelectList(_context.Employees, "HrCode", "Email", adherenceScore.EmployeeHrCode);
            return View(adherenceScore);
        }

        // GET: AdherenceScores/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherenceScore = await _context.AdherenceScores
                .Include(a => a.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (adherenceScore == null)
            {
                return NotFound();
            }

            return View(adherenceScore);
        }

        // POST: AdherenceScores/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var adherenceScore = await _context.AdherenceScores.FindAsync(id);
            if (adherenceScore != null)
            {
                _context.AdherenceScores.Remove(adherenceScore);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool AdherenceScoreExists(int id)
        {
            return _context.AdherenceScores.Any(e => e.Id == id);
        }

        [HttpGet]
        public IActionResult BulkInsert()
        {
            return View();
        }

        /// <summary>
        /// POST action to process the uploaded Excel file and insert adherence scores.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkInsert(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var scoresToInsert = new List<AdherenceScore>();
            var errorMessages = new List<string>();

            // For efficiency, fetch all existing employee HR codes and existing scores into memory.
            var allEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToHashSetAsync();
            var existingScoreHrCodes = await _context.AdherenceScores.Select(s => s.EmployeeHrCode).ToHashSetAsync();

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
                        try
                        {
                            var hrCodeValue = worksheet.Cells[row, 1].Value;
                            var scoreValue = worksheet.Cells[row, 2].Value;
                            var commentValue = worksheet.Cells[row, 3].Value?.ToString().Trim();


                            // --- Validation ---
                            if (hrCodeValue == null || scoreValue == null)
                            {
                                errorMessages.Add($"Row {row}: HR Code and Score cannot be empty.");
                                continue;
                            }

                            if (!int.TryParse(hrCodeValue.ToString(), out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: Invalid HR Code format '{hrCodeValue}'. It must be a number.");
                                continue;
                            }

                            if (!int.TryParse(scoreValue.ToString(), out int score))
                            {
                                errorMessages.Add($"Row {row}: Invalid Score format '{scoreValue}'. It must be a number.");
                                continue;
                            }
                            if (score < 0 || score > 10)
                            {
                                errorMessages.Add($"Row {row}: Score for HR Code {hrCode} must be between 0 and 10.");
                                continue;
                            }

                            if (!allEmployeeHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: Employee with HR Code {hrCode} does not exist in the system.");
                                continue;
                            }

                            if (existingScoreHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: An adherence score already exists for employee with HR Code {hrCode}. Please use the Bulk Update feature instead.");
                                continue;
                            }
                            if (scoresToInsert.Any(s => s.EmployeeHrCode == hrCode))
                            {
                                errorMessages.Add($"Row {row}: Duplicate HR Code {hrCode} found within the Excel file.");
                                continue;
                            }


                            // --- Add to list if valid ---
                            scoresToInsert.Add(new AdherenceScore { EmployeeHrCode = hrCode, Score = score,
                                Comment = commentValue // ADD THIS
                            });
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
                ViewBag.ErrorMessages = errorMessages;
                ModelState.AddModelError("file", "The file has errors and could not be processed.");
                return View();
            }

            if (scoresToInsert.Any())
            {
                _context.AdherenceScores.AddRange(scoresToInsert);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{scoresToInsert.Count} adherence scores have been successfully inserted.";
                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("file", "No valid data found to insert.");
                return View();
            }
        }

        /// <summary>
        /// Generates and downloads a sample Excel template for the bulk insert.
        /// </summary>
        [HttpGet]
        public IActionResult DownloadSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("AdherenceScores");

                // Headers
                worksheet.Cells[1, 1].Value = "EmployeeHrCode";
                worksheet.Cells[1, 2].Value = "Score";
                worksheet.Cells[1, 3].Value = "Comment"; // ADD THIS HEADER

                // Style Headers
                using (var range = worksheet.Cells[1, 1, 1, 3]) // EXPAND RANGE TO 3
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                }

                // Add example data
                worksheet.Cells[2, 1].Value = "1001";
                worksheet.Cells[2, 2].Value = "9";
                worksheet.Cells[2, 3].Value = "Excellent compliance this year."; // ADD EXAMPLE

                worksheet.Cells[3, 1].Value = "1002";
                worksheet.Cells[3, 2].Value = "7";
                worksheet.Cells[3, 3].Value = "Generally good, one minor incident noted."; // ADD EXAMPLE

                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Adherence_Scores_Sample.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }

        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        /// <summary>
        /// POST action to process an Excel file and update existing adherence scores.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var errorMessages = new List<string>();
            var scoresToUpdate = new List<AdherenceScore>();
            int updatedCount = 0;

            // For efficiency, fetch all existing scores into a dictionary for fast lookups.
            var existingScores = await _context.AdherenceScores
                .ToDictionaryAsync(s => s.EmployeeHrCode, s => s);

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
                        try
                        {
                            var hrCodeValue = worksheet.Cells[row, 1].Value;
                            if (hrCodeValue == null || string.IsNullOrWhiteSpace(hrCodeValue.ToString()))
                            {
                                errorMessages.Add($"Row {row}: EmployeeHrCode is required and cannot be empty.");
                                continue;
                            }

                            if (!int.TryParse(hrCodeValue.ToString(), out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: Invalid EmployeeHrCode format '{hrCodeValue}'. It must be a number.");
                                continue;
                            }

                            if (!existingScores.TryGetValue(hrCode, out var scoreToUpdate))
                            {
                                errorMessages.Add($"Row {row}: No existing Adherence Score found for EmployeeHrCode {hrCode}. Cannot update.");
                                continue;
                            }

                            bool hasUpdates = false;

                            // Update Score if a value is provided in the Excel sheet
                            var scoreCell = worksheet.Cells[row, 2].Value;
                            if (scoreCell != null && !string.IsNullOrWhiteSpace(scoreCell.ToString()))
                            {
                                if (int.TryParse(scoreCell.ToString(), out int newScore))
                                {
                                    if (newScore >= 0 && newScore <= 10)
                                    {
                                        scoreToUpdate.Score = newScore;
                                        hasUpdates = true;
                                    }
                                    else
                                    {
                                        errorMessages.Add($"Row {row}: Score '{newScore}' for HR Code {hrCode} is invalid. It must be between 0 and 10.");
                                    }
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Score format '{scoreCell}' for HR Code {hrCode} is invalid.");
                                }
                            }

                            // Update Comment if a value is provided
                            var commentCell = worksheet.Cells[row, 3].Value;
                            // Corrected logic: process the cell if it's not null. An empty string is a valid value to clear a comment.
                            if (commentCell != null && commentCell.ToString() != null) // Allow empty strings to clear a comment
                            {
                                scoreToUpdate.Comment = commentCell.ToString().Trim();
                                hasUpdates = true;
                            }

                            if (hasUpdates)
                            {
                                scoresToUpdate.Add(scoreToUpdate);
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
                ViewBag.ErrorMessages = errorMessages;
                ModelState.AddModelError("file", "The file has errors and could not be processed.");
                return View();
            }

            if (scoresToUpdate.Any())
            {
                _context.AdherenceScores.UpdateRange(scoresToUpdate.Distinct());
                updatedCount = await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{updatedCount} adherence scores have been successfully updated.";
                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("file", "No valid data found to update in the file.");
                return View();
            }
        }
        public IActionResult DownloadUpdateSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("AdherenceScoresUpdate");

                // Headers
                worksheet.Cells[1, 1].Value = "EmployeeHrCode";
                worksheet.Cells[1, 2].Value = "Score";
                worksheet.Cells[1, 3].Value = "Comment";

                // Style Headers
                using (var range = worksheet.Cells[1, 1, 1, 3])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                }

                // Add instructions in the header
                // Replace the incorrect lines with these:
                worksheet.Cells["A1"].AddComment("This column is required. It identifies which employee's record to update.", "System");
                worksheet.Cells["B1"].AddComment("Optional. Leave blank to keep the existing score. Enter a new number (0-10) to update.", "System");
                worksheet.Cells["C1"].AddComment("Optional. Leave blank to keep the existing comment. Enter new text to update, or enter a single space ' ' to clear the existing comment.", "System");

                // Add example data
                worksheet.Cells[2, 1].Value = "1001";
                worksheet.Cells[2, 2].Value = "10";
                worksheet.Cells[2, 3].Value = "Performance has improved significantly.";

                worksheet.Cells[3, 1].Value = "1002";
                // Score is left blank, so it won't be updated for this employee
                worksheet.Cells[3, 3].Value = "Incident has been resolved.";

                worksheet.Cells[4, 1].Value = "1003";
                worksheet.Cells[4, 2].Value = "5";
                // Comment is left blank, so it won't be updated.

                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Adherence_Scores_Update_Sample.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }

        // ADD THESE THREE METHODS TO YOUR AdherenceScoresController.cs FILE

        /// <summary>
        /// GET action to display the file upload form for bulk deleting scores.
        /// </summary>
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        /// <summary>
        /// POST action to process an Excel file of HR Codes and delete the corresponding adherence scores.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var errorMessages = new List<string>();
            var hrCodesToDelete = new HashSet<int>();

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
                        try
                        {
                            var hrCodeValue = worksheet.Cells[row, 1].Value;
                            if (hrCodeValue == null || string.IsNullOrWhiteSpace(hrCodeValue.ToString()))
                            {
                                // Skip empty rows silently
                                continue;
                            }

                            if (!int.TryParse(hrCodeValue.ToString(), out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: Invalid EmployeeHrCode format '{hrCodeValue}'. It must be a number.");
                                continue;
                            }
                            hrCodesToDelete.Add(hrCode);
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
                ViewBag.ErrorMessages = errorMessages;
                ModelState.AddModelError("file", "The file has errors and could not be processed.");
                return View();
            }

            if (!hrCodesToDelete.Any())
            {
                ModelState.AddModelError("file", "No valid HR Codes were found in the file to delete.");
                return View();
            }

            var scoresToDelete = await _context.AdherenceScores
                .Where(s => hrCodesToDelete.Contains(s.EmployeeHrCode))
                .ToListAsync();

            // Optional: Notify user about HR Codes that were not found
            var foundHrCodes = scoresToDelete.Select(s => s.EmployeeHrCode).ToHashSet();
            var notFoundHrCodes = hrCodesToDelete.Except(foundHrCodes);
            if (notFoundHrCodes.Any())
            {
                foreach (var code in notFoundHrCodes)
                {
                    errorMessages.Add($"Warning: No Adherence Score record was found for HR Code {code}, so it was skipped.");
                }
                ViewBag.ErrorMessages = errorMessages;
            }

            if (scoresToDelete.Any())
            {
                _context.AdherenceScores.RemoveRange(scoresToDelete);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{scoresToDelete.Count} adherence scores have been successfully deleted.";
            }
            else
            {
                ModelState.AddModelError("file", "None of the provided HR Codes matched existing records.");
            }

            return View();
        }

        /// <summary>
        /// Generates and downloads a sample Excel template for the bulk delete.
        /// </summary>
        [HttpGet]
        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("AdherenceScoresDelete");

                // Header
                worksheet.Cells[1, 1].Value = "EmployeeHrCode";

                // Style Header
                using (var range = worksheet.Cells[1, 1, 1, 1])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                    range.AddComment("Enter all the Employee HR Codes for the records you want to delete. Any other columns will be ignored.", "System");
                }

                // Add example data
                worksheet.Cells[2, 1].Value = "1001";
                worksheet.Cells[3, 1].Value = "1002";

                worksheet.Column(1).AutoFit();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Adherence_Scores_Delete_Sample.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }


    }
}
