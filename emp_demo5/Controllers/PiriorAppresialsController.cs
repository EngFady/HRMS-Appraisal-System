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

namespace emp_demo5.Controllers
{
    public class PiriorAppresialsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PiriorAppresialsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: PiriorAppresials with Search
        // GET: PiriorAppresials with Search
        public async Task<IActionResult> Index(string searchString)
        {
            ViewData["CurrentFilter"] = searchString;

            var piriorAppresialsQuery = _context.PiriorAppresials.Include(p => p.Employee).AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                // Create an uppercase version of the search string
                string upperSearchString = searchString.ToUpper();

                piriorAppresialsQuery = piriorAppresialsQuery.Where(s =>
                                    // Compare uppercase FullName to uppercase search string
                                    s.Employee.FullName.ToUpper().Contains(upperSearchString)
                                    || s.HrCode.ToString().Contains(searchString));
            }

            return View(await piriorAppresialsQuery.OrderBy(p => p.Employee.FullName).ToListAsync());
        }

        // Action for Employee Autocomplete Search (for Create View)
        // Action for Employee Autocomplete Search (for Create View)
        // Action for Employee Autocomplete Search (for Create View)
        [HttpGet]
        public async Task<IActionResult> SearchEmployees(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2)
            {
                return Json(new List<object>());
            }

            // Create an uppercase version of the search term
            string upperTerm = term.ToUpper();

            // Find all HrCodes that already have a prior appraisal record.
            var existingAppraisalHrCodes = await _context.PiriorAppresials
                .Select(p => p.HrCode)
                .ToHashSetAsync();

            // Search for employees who do NOT have a prior appraisal record and match the search term.
            var employees = await _context.Employees
                .Where(e => !existingAppraisalHrCodes.Contains(e.HrCode) &&
                            // Compare uppercase FullName to uppercase search term
                            (e.FullName.ToUpper().Contains(upperTerm) || e.HrCode.ToString().Contains(term)))
                .Select(e => new
                {
                    label = e.FullName + " (" + e.HrCode + ")",
                    value = e.HrCode
                })
                .Take(10)
                .ToListAsync();

            return Json(employees);
        }

        // GET: PiriorAppresials/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var piriorAppresial = await _context.PiriorAppresials
                .Include(p => p.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (piriorAppresial == null)
            {
                return NotFound();
            }

            return View(piriorAppresial);
        }

        // GET: PiriorAppresials/Create
        public IActionResult Create()
        {
            ViewData["HrCode"] = new SelectList(_context.Employees, "HrCode", "Email");
            return View();
        }

        // POST: PiriorAppresials/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,HrCode,FirstYear,SecondYear,ThirdYear,FourthYear,FifthYear")] PiriorAppresial piriorAppresial)
        {
            if (ModelState.IsValid)
            {
                _context.Add(piriorAppresial);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["HrCode"] = new SelectList(_context.Employees, "HrCode", "Email", piriorAppresial.HrCode);
            return View(piriorAppresial);
        }

        // GET: PiriorAppresials/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var piriorAppresial = await _context.PiriorAppresials
                .Include(p => p.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (piriorAppresial == null)
            {
                return NotFound();
            }
            return View(piriorAppresial);
        }

        // POST: PiriorAppresials/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,HrCode,FirstYear,SecondYear,ThirdYear,FourthYear,FifthYear")] PiriorAppresial piriorAppresial)
        {
            if (id != piriorAppresial.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(piriorAppresial);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!PiriorAppresialExists(piriorAppresial.Id))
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
            return View(piriorAppresial);
        }

        // GET: PiriorAppresials/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var piriorAppresial = await _context.PiriorAppresials
                .Include(p => p.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (piriorAppresial == null)
            {
                return NotFound();
            }

            return View(piriorAppresial);
        }

        // POST: PiriorAppresials/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var piriorAppresial = await _context.PiriorAppresials.FindAsync(id);
            if (piriorAppresial != null)
            {
                _context.PiriorAppresials.Remove(piriorAppresial);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool PiriorAppresialExists(int id)
        {
            return _context.PiriorAppresials.Any(e => e.Id == id);
        }

        // GET: PiriorAppresials/BulkInsert
        [HttpGet]
        public IActionResult BulkInsert()
        {
            return View();
        }

        // GET: /PiriorAppresials/DownloadPriorAppraisalSampleSheet
        public IActionResult DownloadPriorAppraisalSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Prior Appraisals");
                int currentYear = DateTime.Now.Year;

                // Create dynamic headers for the last 5 years
                worksheet.Cells[1, 1].Value = "HrCode";
                worksheet.Cells[1, 2].Value = $"{currentYear - 5}-appresial";
                worksheet.Cells[1, 3].Value = $"{currentYear - 4}-appresial";
                worksheet.Cells[1, 4].Value = $"{currentYear - 3}-appresial";
                worksheet.Cells[1, 5].Value = $"{currentYear - 2}-appresial";
                worksheet.Cells[1, 6].Value = $"{currentYear - 1}-appresial";


                // Style header
                using (var range = worksheet.Cells[1, 1, 1, 6])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                }

                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Prior_Appraisals_Sample.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }


        // POST: PiriorAppresials/BulkInsert
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkInsert(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var appraisalsToInsert = new List<PiriorAppresial>();
            var errorMessages = new List<string>();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                    {
                        ModelState.AddModelError("file", "The Excel file is empty or corrupted.");
                        return View();
                    }

                    // Pre-fetch existing data for validation
                    var allEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToHashSetAsync();
                    var existingAppraisalHrCodes = await _context.PiriorAppresials.Select(p => p.HrCode).ToHashSetAsync();

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        try
                        {
                            // Validate HR Code
                            var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString()?.Trim();
                            if (string.IsNullOrWhiteSpace(hrCodeStr) || !int.TryParse(hrCodeStr, out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                                continue;
                            }

                            if (!allEmployeeHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: Employee with HR Code {hrCode} does not exist.");
                                continue;
                            }

                            if (existingAppraisalHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: Prior appraisal data for HR Code {hrCode} already exists.");
                                continue;
                            }

                            var appraisal = new PiriorAppresial { HrCode = hrCode };
                            bool rowHasError = false;

                            // --- START OF MODIFIED LOGIC ---

                            // An array to hold the nullable float values
                            float?[] appraisalValues = new float?[5];

                            // Loop through the 5 appraisal year columns
                            for (int col = 2; col <= 6; col++)
                            {
                                var cellValue = worksheet.Cells[row, col].Value?.ToString()?.Trim();
                                int yearIndex = col - 2; // 0 to 4

                                // If the cell is NOT empty, parse and validate it.
                                if (!string.IsNullOrWhiteSpace(cellValue))
                                {
                                    if (!float.TryParse(cellValue, out float value))
                                    {
                                        errorMessages.Add($"Row {row}, Column {col}: Value '{cellValue}' is not a valid number.");
                                        rowHasError = true;
                                        break; // Stop processing this row
                                    }

                                    if (value < 0 || value > 100)
                                    {
                                        errorMessages.Add($"Row {row}, Column {col}: Value {value} must be between 0 and 100.");
                                        rowHasError = true;
                                        break; // Stop processing this row
                                    }

                                    appraisalValues[yearIndex] = value;
                                }
                                else
                                {
                                    // If the cell IS empty, the value is null.
                                    appraisalValues[yearIndex] = null;
                                }
                            }

                            if (rowHasError)
                            {
                                continue; // Skip to the next row
                            }

                            // Assign the parsed values (which can be null) to the model
                            appraisal.FirstYear = appraisalValues[0];
                            appraisal.SecondYear = appraisalValues[1];
                            appraisal.ThirdYear = appraisalValues[2];
                            appraisal.FourthYear = appraisalValues[3];
                            appraisal.FifthYear = appraisalValues[4];

                            // --- END OF MODIFIED LOGIC ---

                            appraisalsToInsert.Add(appraisal);
                            existingAppraisalHrCodes.Add(hrCode); // Add to set to catch duplicates within the same file
                        }
                        catch (Exception ex)
                        {
                            errorMessages.Add($"Row {row}: An unexpected error occurred: {ex.Message}");
                        }
                    }
                }
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            if (appraisalsToInsert.Any())
            {
                await _context.PiriorAppresials.AddRangeAsync(appraisalsToInsert);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{appraisalsToInsert.Count} prior appraisal records have been inserted successfully.";
                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("file", "No valid data found to insert. Please check the file for errors or empty rows.");
                return View();
            }
        }

        // GET: PiriorAppresials/BulkUpdate
        [HttpGet]
        public IActionResult BulkUpdate()
        {
            return View();
        }

        // POST: PiriorAppresials/BulkUpdate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdate(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var errorMessages = new List<string>();
            int updatedCount = 0;
            int currentYear = DateTime.Now.Year;

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                    {
                        ModelState.AddModelError("file", "The Excel file is empty or corrupted.");
                        return View();
                    }

                    var appraisalsToUpdate = await _context.PiriorAppresials.ToDictionaryAsync(p => p.HrCode, p => p);

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        try
                        {
                            var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString()?.Trim();
                            if (string.IsNullOrWhiteSpace(hrCodeStr) || !int.TryParse(hrCodeStr, out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                                continue;
                            }

                            if (!appraisalsToUpdate.TryGetValue(hrCode, out var appraisal))
                            {
                                errorMessages.Add($"Row {row}: Prior appraisal data for HR Code {hrCode} not found in the database. Please insert it first.");
                                continue;
                            }

                            bool hasUpdateForThisRow = false;

                            // Loop through the 5 appraisal year columns
                            for (int col = 2; col <= 6; col++)
                            {
                                var cellValue = worksheet.Cells[row, col].Value?.ToString()?.Trim();
                                int yearForErrorMessage = currentYear - 5 + (col - 2);

                                // Only process the cell if it's NOT empty
                                if (!string.IsNullOrWhiteSpace(cellValue))
                                {
                                    if (!float.TryParse(cellValue, out float value))
                                    {
                                        errorMessages.Add($"Row {row}: Appraisal value for year {yearForErrorMessage} ('{cellValue}') is not a valid number.");
                                        continue; // Skip to next column
                                    }

                                    if (value < 0 || value > 100)
                                    {
                                        errorMessages.Add($"Row {row}: Appraisal value for year {yearForErrorMessage} ({value}) must be between 0 and 100.");
                                        continue; // Skip to next column
                                    }

                                    // Update the correct property based on the column index
                                    switch (col)
                                    {
                                        case 2: appraisal.FirstYear = value; break;
                                        case 3: appraisal.SecondYear = value; break;
                                        case 4: appraisal.ThirdYear = value; break;
                                        case 5: appraisal.FourthYear = value; break;
                                        case 6: appraisal.FifthYear = value; break;
                                    }
                                    hasUpdateForThisRow = true;
                                }
                                // If the cell is empty, we do nothing and just move to the next column.
                            }

                            if (hasUpdateForThisRow)
                            {
                                _context.Update(appraisal);
                                updatedCount++;
                            }
                        }
                        catch (Exception ex)
                        {
                            errorMessages.Add($"Row {row}: An unexpected error occurred: {ex.Message}");
                        }
                    }
                }
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            if (updatedCount > 0)
            {
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{updatedCount} prior appraisal records have been updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("file", "No valid data found to update. Please check the file for errors or empty rows.");
                return View();
            }
        }

        // GET: PiriorAppresials/BulkDelete
        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

        // GET: PiriorAppresials/DownloadDeleteSampleSheet
        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("HR Codes for Deletion");
                worksheet.Cells["A1"].Value = "HrCode";
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Column(1).AutoFit();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Prior_Appraisals_Delete_Sample.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }

        // POST: PiriorAppresials/BulkDelete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError("file", "Please select a file to upload.");
                return View();
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var hrCodesToDelete = new List<int>();
            var errorMessages = new List<string>();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                    {
                        ModelState.AddModelError("file", "The Excel file is empty or corrupted.");
                        return View();
                    }

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString()?.Trim();
                        if (string.IsNullOrWhiteSpace(hrCodeStr) || !int.TryParse(hrCodeStr, out int hrCode))
                        {
                            errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                            continue;
                        }
                        hrCodesToDelete.Add(hrCode);
                    }
                }
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            if (hrCodesToDelete.Any())
            {
                var appraisalsToDelete = await _context.PiriorAppresials
                    .Where(p => hrCodesToDelete.Contains(p.HrCode))
                    .ToListAsync();

                var foundHrCodes = appraisalsToDelete.Select(p => p.HrCode).ToHashSet();
                var notFoundHrCodes = hrCodesToDelete.Where(id => !foundHrCodes.Contains(id)).ToList();

                if (notFoundHrCodes.Any())
                {
                    foreach (var hrCode in notFoundHrCodes)
                    {
                        errorMessages.Add($"Prior appraisal data for HR Code {hrCode} not found.");
                    }
                    ViewBag.ErrorMessages = errorMessages;
                }

                if (appraisalsToDelete.Any())
                {
                    _context.PiriorAppresials.RemoveRange(appraisalsToDelete);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"{appraisalsToDelete.Count} prior appraisal records have been deleted successfully.";
                }



                if (notFoundHrCodes.Any())
                {
                    return View(); // Return view with errors about not found records
                }

                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("file", "No HR Codes found in the file to delete.");
                return View();
            }
        }
    }
}

