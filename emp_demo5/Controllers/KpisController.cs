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
using System.ComponentModel.DataAnnotations;
using OfficeOpenXml.Style;
using System.Drawing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.CodeAnalysis;
using emp_demo5.Services;

namespace emp_demo5.Controllers
{

    //[Authorize]
    [Authorize(Policy = "HasControllerAccess")]
    public class KpisController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EmployeeService _employeeService;

        public KpisController(ApplicationDbContext context, EmployeeService employeeService)
        {
            _context = context;
            _employeeService = employeeService;
        }

        // GET: Kpis
        // GET: Kpis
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
            ViewBag.Departments = await _context.Kpis
                .Select(k => k.Department)
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            ViewBag.Titles = await _context.Kpis
                .Select(k => k.Title)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            var kpisQuery = _context.Kpis.AsQueryable();

            // --- Apply filters based on user selection from the new parameters ---
            if (!string.IsNullOrEmpty(filterValue))
            {
                switch (filterBy)
                {
                    case "Department":
                        kpisQuery = kpisQuery.Where(k => k.Department == filterValue);
                        break;
                    case "Title":
                        kpisQuery = kpisQuery.Where(k => k.Title == filterValue);
                        break;
                }
            }

            // --- Apply search string to filter by KPI Statement (Kbis) ---
            if (!string.IsNullOrEmpty(searchString))
            {
                kpisQuery = kpisQuery.Where(k => k.Kbis.Contains(searchString));
            }

            var filteredKpis = await kpisQuery.ToListAsync();
            return View(filteredKpis);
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
                    suggestionsQuery = _context.Kpis
                        .Where(k => k.Department != null && k.Department.Contains(term))
                        .Select(k => k.Department);
                    break;
                case "Title":
                    suggestionsQuery = _context.Kpis
                        .Where(k => k.Title != null && k.Title.Contains(term))
                        .Select(k => k.Title);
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





        #region Standard CRUD
        // GET: Kpis/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpi = await _context.Kpis
                .FirstOrDefaultAsync(m => m.Id == id);
            if (kpi == null)
            {
                return NotFound();
            }

            return View(kpi);
        }

        // GET: Kpis/Create
        public async Task<IActionResult> Create()
        {
            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            return View();
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,KpiId,Section,Kbis,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding,Department,Title,Tag")] Kpi kpi)
        {
            if (ModelState.IsValid)
            {
                _context.Add(kpi);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(kpi);
        }

        // GET: Kpis/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpi = await _context.Kpis.FindAsync(id);
            if (kpi == null)
            {
                return NotFound();
            }

            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            return View(kpi);
        }

        // POST: Kpis/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,KpiId,Section,Kbis,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding,Department,Title,Tag")] Kpi kpi)
        {
            if (id != kpi.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(kpi);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!KpiExists(kpi.Id))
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
            return View(kpi);
        }

        // GET: Kpis/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var kpi = await _context.Kpis
                .FirstOrDefaultAsync(m => m.Id == id);
            if (kpi == null)
            {
                return NotFound();
            }

            return View(kpi);
        }

        // POST: Kpis/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var kpi = await _context.Kpis.FindAsync(id);
            if (kpi != null)
            {
                _context.Kpis.Remove(kpi);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool KpiExists(int id)
        {
            return _context.Kpis.Any(e => e.Id == id);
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
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file to upload.");
                return View();
            }

            var kpisToInsert = new List<Kpi>();
            var errorMessages = new List<string>();

            try
            {
                // Get the maximum KpiId ONCE before processing
                int maxKpiId = await _context.Kpis.MaxAsync(k => (int?)k.KpiId) ?? 0;
                int nextKpiId = maxKpiId + 1;

                // Process Excel file entirely in memory first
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
                                int kpiId;
                                var kpiIdCellValue = worksheet.Cells[row, 1].Text.Trim();

                                if (string.IsNullOrEmpty(kpiIdCellValue))
                                {
                                    kpiId = nextKpiId;
                                    nextKpiId++;
                                }
                                else if (!int.TryParse(kpiIdCellValue, out kpiId) || kpiId <= 0)
                                {
                                    errorMessages.Add($"Row {row}: KPI ID must be a positive number.");
                                    continue;
                                }

                                var kpi = new Kpi
                                {
                                    KpiId = kpiId,
                                    Section = worksheet.Cells[row, 2].Text.Trim(),
                                    Kbis = worksheet.Cells[row, 3].Text.Trim(),
                                    MinUnAcceptable = int.Parse(worksheet.Cells[row, 4].Text.Trim()),
                                    MaxUnAcceptable = int.Parse(worksheet.Cells[row, 5].Text.Trim()),
                                    MinAcceptable = int.Parse(worksheet.Cells[row, 6].Text.Trim()),
                                    MaxAcceptable = int.Parse(worksheet.Cells[row, 7].Text.Trim()),
                                    MinGood = int.Parse(worksheet.Cells[row, 8].Text.Trim()),
                                    MaxGood = int.Parse(worksheet.Cells[row, 9].Text.Trim()),
                                    MinVGood = int.Parse(worksheet.Cells[row, 10].Text.Trim()),
                                    MaxVGood = int.Parse(worksheet.Cells[row, 11].Text.Trim()),
                                    MinOutStanding = int.Parse(worksheet.Cells[row, 12].Text.Trim()),
                                    MaxOutStanding = int.Parse(worksheet.Cells[row, 13].Text.Trim()),
                                    Department = worksheet.Cells[row, 14].Text.Trim(),
                                    Title = worksheet.Cells[row, 15].Text.Trim(),
                                    Tag = worksheet.Cells[row, 16].Text.Trim()
                                };
                                kpisToInsert.Add(kpi);
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error processing row - {ex.Message}");
                            }
                        }
                    }
                }

                // Return errors if any validation failed
                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    return View();
                }

                // Now do the database operation with a transaction
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    await _context.Kpis.AddRangeAsync(kpisToInsert);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    TempData["SuccessMessage"] = $"Successfully added {kpisToInsert.Count} KPIs.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, $"An error occurred while saving: {ex.Message}");
                    return View();
                }
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, $"An error occurred: {ex.Message}");
                return View();
            }
        }

        public IActionResult DownloadKpiTemplate()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("KPIs");
                var headers = new string[]
                {
                    "KpiId*", "Section*", "Kbis*", "Min UnAcceptable*", "Max UnAcceptable*", "Min Acceptable*", "Max Acceptable*",
                    "Min Good*", "Max Good*", "Min V.Good*", "Max V.Good*", "Min OutStanding*", "Max OutStanding*",
                    "Department*", "Title*", "Tag" // Added Tag header
                };
                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[1, i + 1].Value = headers[i];
                }

                using (var range = worksheet.Cells[1, 1, 1, headers.Length])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                }

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Kpi_Template.xlsx");
            }
        }
        #endregion

        #region Bulk Update
        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var errorMessages = new List<string>();
            using var transaction = await _context.Database.BeginTransactionAsync();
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
                            ModelState.AddModelError("file", "The Excel file contains no worksheets.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            if (!int.TryParse(worksheet.Cells[row, 2].Text.Trim(), out int kpiId) || kpiId <= 0)
                            {
                                errorMessages.Add($"Row {row}: Invalid KPI ID.");
                                continue;
                            }

                            var kpi = await _context.Kpis.FirstOrDefaultAsync(k => k.KpiId == kpiId);
                            if (kpi == null)
                            {
                                errorMessages.Add($"Row {row}: KPI with ID {kpiId} not found.");
                                continue;
                            }

                            try
                            {
                                kpi.Section = worksheet.Cells[row, 3].Text.Trim();
                                kpi.Kbis = worksheet.Cells[row, 4].Text.Trim();
                                kpi.MinUnAcceptable = int.Parse(worksheet.Cells[row, 5].Text.Trim());
                                kpi.MaxUnAcceptable = int.Parse(worksheet.Cells[row, 6].Text.Trim());
                                kpi.MinAcceptable = int.Parse(worksheet.Cells[row, 7].Text.Trim());
                                kpi.MaxAcceptable = int.Parse(worksheet.Cells[row, 8].Text.Trim());
                                kpi.MinGood = int.Parse(worksheet.Cells[row, 9].Text.Trim());
                                kpi.MaxGood = int.Parse(worksheet.Cells[row, 10].Text.Trim());
                                kpi.MinVGood = int.Parse(worksheet.Cells[row, 11].Text.Trim());
                                kpi.MaxVGood = int.Parse(worksheet.Cells[row, 12].Text.Trim());
                                kpi.MinOutStanding = int.Parse(worksheet.Cells[row, 13].Text.Trim());
                                kpi.MaxOutStanding = int.Parse(worksheet.Cells[row, 14].Text.Trim());
                                kpi.Department = worksheet.Cells[row, 15].Text.Trim();
                                kpi.Title = worksheet.Cells[row, 16].Text.Trim();
                                kpi.Tag = worksheet.Cells[row, 17].Text.Trim(); // Update Tag from new column
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row} (KPI ID: {kpiId}): Error parsing data - {ex.Message}");
                            }
                        }
                    }
                }

                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    await transaction.RollbackAsync();
                    return View();
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["SuccessMessage"] = "KPIs updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"An error occurred: {ex.Message}");
                return View();
            }
        }

        public async Task<IActionResult> DownloadUpdateSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            var kpis = await _context.Kpis.AsNoTracking().ToListAsync();
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Update KPIs");
                var headers = new string[]
                {
                    "Id", "KpiId*", "Section*", "Kbis*", "Min UnAcceptable*", "Max UnAcceptable*", "Min Acceptable*", "Max Acceptable*",
                    "Min Good*", "Max Good*", "Min V.Good*", "Max V.Good*", "Min OutStanding*", "Max OutStanding*",
                    "Department*", "Title*", "Tag" // Added Tag header
                };
                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[1, i + 1].Value = headers[i];
                }

                for (int i = 0; i < kpis.Count; i++)
                {
                    var k = kpis[i];
                    int row = i + 2;
                    worksheet.Cells[row, 1].Value = k.Id;
                    worksheet.Cells[row, 2].Value = k.KpiId;
                    worksheet.Cells[row, 3].Value = k.Section;
                    worksheet.Cells[row, 4].Value = k.Kbis;
                    worksheet.Cells[row, 5].Value = k.MinUnAcceptable;
                    worksheet.Cells[row, 6].Value = k.MaxUnAcceptable;
                    worksheet.Cells[row, 7].Value = k.MinAcceptable;
                    worksheet.Cells[row, 8].Value = k.MaxAcceptable;
                    worksheet.Cells[row, 9].Value = k.MinGood;
                    worksheet.Cells[row, 10].Value = k.MaxGood;
                    worksheet.Cells[row, 11].Value = k.MinVGood;
                    worksheet.Cells[row, 12].Value = k.MaxVGood;
                    worksheet.Cells[row, 13].Value = k.MinOutStanding;
                    worksheet.Cells[row, 14].Value = k.MaxOutStanding;
                    worksheet.Cells[row, 15].Value = k.Department;
                    worksheet.Cells[row, 16].Value = k.Title;
                    worksheet.Cells[row, 17].Value = k.Tag; // Added Tag data
                }

                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Kpi_Update_Sheet.xlsx");
            }
        }
        #endregion

        #region Bulk Delete
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a valid Excel file.");
                return View();
            }

            var kpiIdsToDelete = new List<int>();
            var errorMessages = new List<string>();
            using var transaction = await _context.Database.BeginTransactionAsync();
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
                            ModelState.AddModelError("file", "The Excel file contains no worksheets.");
                            return View();
                        }

                        for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                        {
                            if (int.TryParse(worksheet.Cells[row, 1].Text.Trim(), out int kpiId))
                            {
                                kpiIdsToDelete.Add(kpiId);
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Invalid KPI ID.");
                            }
                        }
                    }
                }

                if (errorMessages.Any())
                {
                    ViewBag.ErrorMessages = errorMessages;
                    await transaction.RollbackAsync();
                    return View();
                }

                var kpisToDelete = await _context.Kpis.Where(k => kpiIdsToDelete.Contains(k.KpiId)).ToListAsync();
                _context.Kpis.RemoveRange(kpisToDelete);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Successfully deleted {kpisToDelete.Count} KPIs.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"An error occurred: {ex.Message}");
                return View();
            }
        }

        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Delete KPIs");
                worksheet.Cells[1, 1].Value = "KpiId*";
                worksheet.Cells.AutoFitColumns();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Kpi_Delete_Sheet.xlsx");
            }
        }
        #endregion



        // search for the update content 


        // KpisController.cs

        #region Update By Content

        // GET: /Kpis/UpdateByContent
        // This action displays the page with the search form.
        [HttpGet]
        public IActionResult UpdateByContent()
        {
            // The view is strongly typed to the Kpi model.
            return View(new Kpi());
        }

        // GET: /Kpis/SearchKpis
        // This action provides JSON data for the autocomplete search box.
        [HttpGet]
        public async Task<JsonResult> SearchKpis(string term)
        {
            if (string.IsNullOrWhiteSpace(term) || term.Length < 3)
            {
                return Json(new List<object>());
            }

            var kpis = await _context.Kpis
                .Where(k => k.Kbis.Contains(term))
                // CORRECTED: The GroupBy is now simplified to only use the main KPI statement (Kbis).
                .GroupBy(k => k.Kbis)
                .Select(g => new
                {
                    // The Key is now the Kbis string itself.
                    Kbis = g.Key,
                    // We get all other shared data from the *first* item in each group to populate the form.
                    Section = g.First().Section,
                    MinUnAcceptable = g.First().MinUnAcceptable,
                    MaxUnAcceptable = g.First().MaxUnAcceptable,
                    MinAcceptable = g.First().MinAcceptable,
                    MaxAcceptable = g.First().MaxAcceptable,
                    MinGood = g.First().MinGood,
                    MaxGood = g.First().MaxGood,
                    MinVGood = g.First().MinVGood,
                    MaxVGood = g.First().MaxVGood,
                    MinOutStanding = g.First().MinOutStanding,
                    MaxOutStanding = g.First().MaxOutStanding,
                    Tag = g.First().Tag,
                    // The count of variations is the total number of items in the group.
                    Count = g.Count()
                })
                .Take(10)
                .ToListAsync();

            return Json(kpis);
        }

        // POST: /Kpis/UpdateByContent
        // This action processes the form submission to update all matching KPIs.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateByContent(Kpi updatedKpi, string originalKbis)
        {
            
            ModelState.Remove("Department");
            ModelState.Remove("Title");
            ModelState.Remove("KpiId");

            if (ModelState.IsValid)
            {
                if (string.IsNullOrWhiteSpace(originalKbis))
                {
                    ModelState.AddModelError("", "Could not identify the original KPI to update. Please search again.");
                    return View(updatedKpi);
                }

                try
                {
                    
                    var kpisToUpdate = await _context.Kpis
                        .Where(k => k.Kbis == originalKbis)
                        .ToListAsync();

                    if (kpisToUpdate.Any())
                    {
                       
                        foreach (var kpi in kpisToUpdate)
                        {
                            kpi.Section = updatedKpi.Section;
                            kpi.Kbis = updatedKpi.Kbis;
                            kpi.MinUnAcceptable = updatedKpi.MinUnAcceptable;
                            kpi.MaxUnAcceptable = updatedKpi.MaxUnAcceptable;
                            kpi.MinAcceptable = updatedKpi.MinAcceptable;
                            kpi.MaxAcceptable = updatedKpi.MaxAcceptable;
                            kpi.MinGood = updatedKpi.MinGood;
                            kpi.MaxGood = updatedKpi.MaxGood;
                            kpi.MinVGood = updatedKpi.MinVGood;
                            kpi.MaxVGood = updatedKpi.MaxVGood;
                            kpi.MinOutStanding = updatedKpi.MinOutStanding;
                            kpi.MaxOutStanding = updatedKpi.MaxOutStanding;
                            kpi.Tag = updatedKpi.Tag;
                        }

                        _context.Kpis.UpdateRange(kpisToUpdate);
                        await _context.SaveChangesAsync();

                        TempData["SuccessMessage"] = $"Successfully updated the shared content for {kpisToUpdate.Count} KPI variations.";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        ModelState.AddModelError("", "No KPIs found with the specified original content.");
                    }
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", $"An error occurred during the update: {ex.Message}");
                }
            }

            
            return View(updatedKpi);
        }

        #endregion



        [HttpGet]
        public async Task<IActionResult> KpiQuestionsReport()
        {
            //ViewBag.Departments = await _context.Kpis
            //    .Select(k => k.Department)
            //    .Distinct()
            //    .OrderBy(d => d)
            //    .ToListAsync();


            ViewBag.Departments = await  _context.Kpis
                .Select(k => k.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();


            ViewBag.Titles = await _context.Kpis
                .Select(k => k.Title)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();


            return View();

        }


        [HttpPost]
        public async Task<IActionResult> KpiQuestionsReport(
            
            string departmentFilter, 
            string titleFilter
            )

        {
            try
            {
                var query = _context.Kpis.AsQueryable();
                if (!string.IsNullOrEmpty(departmentFilter) && departmentFilter != "All")
                {
                    query = query.Where(k => k.Department == departmentFilter);
                }

                if(!string.IsNullOrEmpty(titleFilter) && titleFilter != "All")
                {
                    query = query.Where(k => k.Title == titleFilter);
                }

               var  KpiQuestion = await query.OrderBy(k => k.Department)
                    .ThenBy(k => k.Title)
                    .ToListAsync();

                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("Kpi Questions Report");


                    worksheet.Cells[1, 1].Value = "Department";
                    worksheet.Cells[1, 2].Value = "Title";
                    worksheet.Cells[1, 3].Value = "Kpi Question";
                    worksheet.Cells[1, 4].Value = "Kpi Id";
                    worksheet.Cells[1,5].Value = "Min UnAcceptable";
                    worksheet.Cells[1,6].Value = "Max UnAcceptable";
                    worksheet.Cells[1,7].Value = "Min Acceptable";
                    worksheet.Cells[1,8].Value = "Max Acceptable";
                    worksheet.Cells[1,9].Value = "Min Good";
                    worksheet.Cells[1,10].Value = "Max Good";
                    worksheet.Cells[1,11].Value = "Min V.Good";
                    worksheet.Cells[1,12].Value = "Max V.Good";
                    worksheet.Cells[1,13].Value = "Min OutStanding";
                    worksheet.Cells[1,14].Value = "Max OutStanding";
                    using (var range = worksheet.Cells[1, 1, 1, 14])
                    {
                        range.Style.Font.Bold = true;
                        range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                        range.Style.Fill.BackgroundColor.SetColor(Color.LightBlue);
                        range.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                    }


                    // إضافة الداتاس
                    for (int i = 0; i < KpiQuestion.Count; i++)
                    {
                        var kpi = KpiQuestion[i];
                        int row = i + 2;
                        worksheet.Cells[row, 1].Value = kpi.Department;
                        worksheet.Cells[row, 2].Value = kpi.Title;
                        worksheet.Cells[row, 3].Value = kpi.Kbis;
                        worksheet.Cells[row, 4].Value = kpi.KpiId;
                        worksheet.Cells[row, 5].Value = kpi.MinUnAcceptable;
                        worksheet.Cells[row, 6].Value = kpi.MaxUnAcceptable;
                        worksheet.Cells[row, 7].Value = kpi.MinAcceptable;
                        worksheet.Cells[row, 8].Value = kpi.MaxAcceptable;
                        worksheet.Cells[row, 9].Value = kpi.MinGood;
                        worksheet.Cells[row, 10].Value = kpi.MaxGood;
                        worksheet.Cells[row, 11].Value = kpi.MinVGood;
                        worksheet.Cells[row, 12].Value = kpi.MaxVGood;
                        worksheet.Cells[row, 13].Value = kpi.MinOutStanding;
                        worksheet.Cells[row, 14].Value = kpi.MaxOutStanding;
                    }
                    worksheet.Cells.AutoFitColumns();

                    //generate the file name 

                    var fileName = $"Kpi_Questions_Report_unitil_this_moment_at_{DateTime.Now:yyyyMMdd}.xlsx";
                    return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                }
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"An error occurred while generating the report: {ex.Message}";
                return RedirectToAction(nameof(KpiQuestionsReport));

            }


        }
    }
}
