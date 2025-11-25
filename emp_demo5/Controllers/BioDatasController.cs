using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using emp_demo5.Data;
using emp_demo5.Models;
using OfficeOpenXml;

namespace emp_demo5.Controllers
{
    public class BioDatasController : Controller
    {
        private readonly ApplicationDbContext _context;

        public BioDatasController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Action for Employee Autocomplete Search
        // Action for Employee Autocomplete Search
        [HttpGet]
        public async Task<IActionResult> SearchEmployees(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2)
            {
                return Json(new List<object>());
            }

            // Create an uppercase version of the search term
            string upperTerm = term.ToUpper();

            var existingBioDataHrCodes = await _context.BioData
                .Select(b => b.HrCode)
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => !existingBioDataHrCodes.Contains(e.HrCode) &&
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


        // GET: BioDatas with Search
        // GET: BioDatas with Search
        public async Task<IActionResult> Index(string searchString)
        {
            ViewData["CurrentFilter"] = searchString;

            var bioDataQuery = _context.BioData.Include(b => b.Employee).AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                // Create an uppercase version of the search string for comparison
                string upperSearchString = searchString.ToUpper();

                bioDataQuery = bioDataQuery.Where(s =>
                                    // Convert the database value to uppercase before comparing
                                    s.Employee.FullName.ToUpper().Contains(upperSearchString) ||
                                    s.HrCode.ToString().Contains(searchString));
            }

            return View(await bioDataQuery.OrderBy(b => b.Employee.FullName).ToListAsync());
        }

        // GET: BioDatas/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var bioData = await _context.BioData
                .Include(b => b.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (bioData == null)
            {
                return NotFound();
            }

            return View(bioData);
        }

        // GET: BioDatas/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: BioDatas/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,HrCode,WorkingFromHome,WorkingFromOffice,SickLeave,AnnualCasualLeave,Other")] BioData bioData)
        {
            float total = bioData.WorkingFromHome + bioData.WorkingFromOffice + bioData.SickLeave + bioData.AnnualCasualLeave + bioData.Other;
            if (Math.Abs(total - 100.0f) > 0.001f)
            {
                ModelState.AddModelError(string.Empty, $"The sum of all percentages must be exactly 100. The current total is {total:F2}.");
            }

            if (ModelState.IsValid)
            {
                _context.Add(bioData);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(bioData);
        }

        // GET: BioDatas/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Correctly load the BioData with the related Employee
            var bioData = await _context.BioData
                .Include(b => b.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (bioData == null)
            {
                return NotFound();
            }
            return View(bioData);
        }

        // POST: BioDatas/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,HrCode,WorkingFromHome,WorkingFromOffice,SickLeave,AnnualCasualLeave,Other")] BioData bioData)
        {
            if (id != bioData.Id)
            {
                return NotFound();
            }

            float total = bioData.WorkingFromHome + bioData.WorkingFromOffice + bioData.SickLeave + bioData.AnnualCasualLeave + bioData.Other;
            if (Math.Abs(total - 100.0f) > 0.001f)
            {
                ModelState.AddModelError(string.Empty, $"The sum of all percentages must be exactly 100. The current total is {total:F2}.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(bioData);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!BioDataExists(bioData.Id))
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

            // Repopulate employee data if model state is invalid
            if (bioData.Employee == null)
            {
                bioData.Employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == bioData.HrCode);
            }

            return View(bioData);
        }

        // GET: BioDatas/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var bioData = await _context.BioData
                .Include(b => b.Employee)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (bioData == null)
            {
                return NotFound();
            }

            return View(bioData);
        }

        // POST: BioDatas/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var bioData = await _context.BioData.FindAsync(id);
            if (bioData != null)
            {
                _context.BioData.Remove(bioData);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool BioDataExists(int id)
        {
            return _context.BioData.Any(e => e.Id == id);
        }

        public IActionResult DownloadBioDataSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("BioData");

                worksheet.Cells[1, 1].Value = "HR Code";
                worksheet.Cells[1, 2].Value = "Working From Home (%)";
                worksheet.Cells[1, 3].Value = "Working From Office (%)";
                worksheet.Cells[1, 4].Value = "Sick Leave (%)";
                worksheet.Cells[1, 5].Value = "Annual & Casual Leave (%)";
                worksheet.Cells[1, 6].Value = "Other (%)";

                using (var range = worksheet.Cells[1, 1, 1, 6])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                }
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();
                var fileBytes = package.GetAsByteArray();
                return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "BioData_Sample_Sheet.xlsx");
            }
        }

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
                ModelState.AddModelError("file", "Please select a valid file to upload.");
                return View();
            }
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var errorMessages = new List<string>();
            var bioDataToInsert = new List<BioData>();
            var bioDataToUpdate = new List<BioData>();
            var existingEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToHashSetAsync();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                    {
                        ModelState.AddModelError("file", "The Excel file is empty or does not contain any worksheets.");
                        return View();
                    }

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        try
                        {
                            var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString();
                            if (!int.TryParse(hrCodeStr, out int hrCode) || hrCode == 0)
                            {
                                errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                                continue;
                            }

                            if (!existingEmployeeHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: Employee with HR Code {hrCode} not found.");
                                continue;
                            }

                            float? ParseFloat(object val)
                            {
                                if (val == null || string.IsNullOrWhiteSpace(val.ToString())) return null;
                                if (float.TryParse(val.ToString(), out float result))
                                {
                                    if (result > 100)
                                    {
                                        errorMessages.Add($"Row {row}: A value ({result}) for HR Code {hrCode} exceeds 100.");
                                        return null;
                                    }
                                    return result;
                                }
                                errorMessages.Add($"Row {row}: Invalid number format for HR Code {hrCode}. Value: '{val}'");
                                return null;
                            }

                            int initialErrorCount = errorMessages.Count;
                            var wfh = ParseFloat(worksheet.Cells[row, 2].Value);
                            var wfo = ParseFloat(worksheet.Cells[row, 3].Value);
                            var sick = ParseFloat(worksheet.Cells[row, 4].Value);
                            var annual = ParseFloat(worksheet.Cells[row, 5].Value);
                            var other = ParseFloat(worksheet.Cells[row, 6].Value);

                            if (errorMessages.Count > initialErrorCount) continue;

                            float total = (wfh ?? 0) + (wfo ?? 0) + (sick ?? 0) + (annual ?? 0);
                            float finalOther;

                            if (other.HasValue)
                            {
                                finalOther = other.Value;
                                total += finalOther;
                            }
                            else
                            {
                                finalOther = 100.0f - total;
                                if (finalOther < 0)
                                {
                                    errorMessages.Add($"Row {row}: Sum of provided values for HR Code {hrCode} is {total}, which exceeds 100. Cannot calculate 'Other'.");
                                    continue;
                                }
                                total = 100.0f;
                            }

                            if (Math.Abs(total - 100.0f) > 0.001f)
                            {
                                errorMessages.Add($"Row {row}: Total percentage for HR Code {hrCode} is {total:F2}, which is not 100.");
                                continue;
                            }

                            var existingBioData = await _context.BioData.FirstOrDefaultAsync(b => b.HrCode == hrCode);
                            if (existingBioData != null)
                            {
                                existingBioData.WorkingFromHome = wfh ?? 0;
                                existingBioData.WorkingFromOffice = wfo ?? 0;
                                existingBioData.SickLeave = sick ?? 0;
                                existingBioData.AnnualCasualLeave = annual ?? 0;
                                existingBioData.Other = finalOther;
                                bioDataToUpdate.Add(existingBioData);
                            }
                            else
                            {
                                bioDataToInsert.Add(new BioData
                                {
                                    HrCode = hrCode,
                                    WorkingFromHome = wfh ?? 0,
                                    WorkingFromOffice = wfo ?? 0,
                                    SickLeave = sick ?? 0,
                                    AnnualCasualLeave = annual ?? 0,
                                    Other = finalOther
                                });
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
                ViewBag.ErrorMessage = errorMessages;
                return View();
            }

            if (bioDataToInsert.Any()) await _context.BioData.AddRangeAsync(bioDataToInsert);
            if (bioDataToUpdate.Any()) _context.BioData.UpdateRange(bioDataToUpdate);

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"{bioDataToInsert.Count} records inserted and {bioDataToUpdate.Count} records updated successfully.";
            return RedirectToAction(nameof(Index));
        }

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
                ModelState.AddModelError("file", "Please select a valid file to upload.");
                return View();
            }
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Only .xlsx files are allowed.");
                return View();
            }

            var errorMessages = new List<string>();
            var bioDataToUpdate = new List<BioData>();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                    {
                        ModelState.AddModelError("file", "The Excel file is empty or does not contain any worksheets.");
                        return View();
                    }

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        try
                        {
                            var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString();
                            if (!int.TryParse(hrCodeStr, out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                                continue;
                            }

                            var existingBioData = await _context.BioData.AsTracking().FirstOrDefaultAsync(b => b.HrCode == hrCode);
                            if (existingBioData == null)
                            {
                                errorMessages.Add($"Row {row}: BioData for HR Code {hrCode} not found.");
                                continue;
                            }

                            var newWfh = existingBioData.WorkingFromHome;
                            var newWfo = existingBioData.WorkingFromOffice;
                            var newSick = existingBioData.SickLeave;
                            var newAnnual = existingBioData.AnnualCasualLeave;
                            var newOther = existingBioData.Other;
                            bool otherProvidedInSheet = false, hasUpdate = false, rowHasError = false;

                            void TryParseAndUpdate(int col, ref float target, bool isOtherField = false)
                            {
                                var cellValue = worksheet.Cells[row, col].Value;
                                if (cellValue == null || string.IsNullOrWhiteSpace(cellValue.ToString())) return;

                                if (float.TryParse(cellValue.ToString(), out float result))
                                {
                                    if (result > 100)
                                    {
                                        errorMessages.Add($"Row {row}: A value ({result}) for HR Code {hrCode} exceeds 100.");
                                        rowHasError = true;
                                        return;
                                    }
                                    target = result;
                                    hasUpdate = true;
                                    if (isOtherField) otherProvidedInSheet = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Invalid number format for HR Code {hrCode}. Value: '{cellValue}'");
                                    rowHasError = true;
                                }
                            }

                            TryParseAndUpdate(2, ref newWfh); if (rowHasError) continue;
                            TryParseAndUpdate(3, ref newWfo); if (rowHasError) continue;
                            TryParseAndUpdate(4, ref newSick); if (rowHasError) continue;
                            TryParseAndUpdate(5, ref newAnnual); if (rowHasError) continue;
                            TryParseAndUpdate(6, ref newOther, isOtherField: true); if (rowHasError) continue;

                            if (hasUpdate)
                            {
                                float currentTotalForCalc = newWfh + newWfo + newSick + newAnnual;
                                if (!otherProvidedInSheet)
                                {
                                    if (currentTotalForCalc > 100.0001f)
                                    {
                                        errorMessages.Add($"Row {row}: Sum of provided values for HR Code {hrCode} is {currentTotalForCalc:F2}, which already exceeds 100. Cannot calculate 'Other'.");
                                        continue;
                                    }
                                    newOther = 100.0f - currentTotalForCalc;
                                }
                                float finalTotal = newWfh + newWfo + newSick + newAnnual + newOther;
                                if (Math.Abs(finalTotal - 100.0f) > 0.001f)
                                {
                                    errorMessages.Add($"Row {row}: After update, the total for HR Code {hrCode} is {finalTotal:F2}, which is not 100%. The changes for this row were not applied.");
                                    _context.Entry(existingBioData).State = EntityState.Unchanged;
                                }
                                else
                                {
                                    existingBioData.WorkingFromHome = newWfh;
                                    existingBioData.WorkingFromOffice = newWfo;
                                    existingBioData.SickLeave = newSick;
                                    existingBioData.AnnualCasualLeave = newAnnual;
                                    existingBioData.Other = (float)Math.Round(newOther, 4);
                                    if (!bioDataToUpdate.Any(b => b.HrCode == existingBioData.HrCode)) bioDataToUpdate.Add(existingBioData);
                                }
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
                ViewBag.ErrorMessage = errorMessages;
                return View();
            }

            if (bioDataToUpdate.Any())
            {
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{bioDataToUpdate.Count} records updated successfully.";
            }
            else
            {
                TempData["SuccessMessage"] = "No records required an update based on the provided file.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public IActionResult BulkDelete()
        {
            return View();
        }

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
            var hrCodesToDelete = new List<int>();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                    {
                        ModelState.AddModelError("file", "Excel file contains no worksheets.");
                        return View();
                    }

                    for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                    {
                        var hrCodeValue = worksheet.Cells[row, 1].Value?.ToString();
                        if (int.TryParse(hrCodeValue, out int hrCode))
                        {
                            hrCodesToDelete.Add(hrCode);
                        }
                        else
                        {
                            errorMessages.Add($"Row {row}: Invalid or empty HR Code found.");
                        }
                    }
                }
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            var bioDataToDelete = await _context.BioData
                .Where(b => hrCodesToDelete.Contains(b.HrCode))
                .ToListAsync();

            var foundHrCodes = bioDataToDelete.Select(b => b.HrCode).ToList();
            var notFoundHrCodes = hrCodesToDelete.Except(foundHrCodes).ToList();

            if (notFoundHrCodes.Any())
            {
                foreach (var hrCode in notFoundHrCodes)
                {
                    errorMessages.Add($"BioData record for HR Code {hrCode} not found.");
                }
                ViewBag.ErrorMessages = errorMessages;
            }

            if (bioDataToDelete.Any())
            {
                _context.BioData.RemoveRange(bioDataToDelete);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{bioDataToDelete.Count} records have been deleted successfully.";
            }
            else if (!errorMessages.Any())
            {
                TempData["SuccessMessage"] = "No matching records found to delete.";
            }

            return View();
        }

        [HttpGet]
        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("HR Codes for Deletion");
                worksheet.Cells["A1"].Value = "HR Code";
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Column(1).AutoFit();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "BioData_Delete_Sample.xlsx");
            }
        }
    }
}

