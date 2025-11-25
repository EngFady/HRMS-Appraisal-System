using DocumentFormat.OpenXml.ExtendedProperties;
using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization; // <-- ADDED THIS

namespace emp_demo5.Controllers
{
    //[Authorize] // <-- ADDED THIS
    [Authorize(Policy = "HasControllerAccess")] // <-- ADDED THIS
    public class SalaryUploadsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SalaryUploadsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Action for Employee Autocomplete Search
        [HttpGet]
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> SearchEmployees(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2)
            {
                return Json(new List<object>());
            }

            // Create an uppercase version of the search term
            string upperTerm = term.ToUpper();

            var employees = await _context.Employees
                .Where(e => e.FullName.ToUpper().Contains(upperTerm) || e.HrCode.ToString().Contains(term))
                .Select(e => new
                {
                    label = e.FullName + " (" + e.HrCode + ")",
                    value = e.HrCode
                })
                .Take(10)
                .ToListAsync();

            return Json(employees);
        }

        // GET: SalaryUploads
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> Index()
        {
            // Include the related Employee data, and then include the Employee's DepartmentManager
            var salaryUploads = _context.SalaryUploads
                .Include(s => s.Employee)
                    .ThenInclude(e => e.DepartmentManager); // <-- ADDED THIS LINE

            return View(await salaryUploads.ToListAsync());
        }

        // GET: SalaryUploads/Details/5
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var salaryUpload = await _context.SalaryUploads
                .Include(s => s.Employee) // Include employee details
                    .ThenInclude(e => e.DepartmentManager) // <-- ADDED THIS LINE
                .FirstOrDefaultAsync(m => m.Id == id);

            if (salaryUpload == null)
            {
                return NotFound();
            }

            return View(salaryUpload);
        }

        // GET: SalaryUploads/Create
        //[Authorize] // <-- ADDED THIS
        public IActionResult Create()
        {
            // Pass employee list to a dropdown
            ViewData["EmployeeList"] = new SelectList(_context.Employees, "HrCode", "FullName");
            return View();
        }

        // POST: SalaryUploads/Create
        // POST: SalaryUploads/Create
        // POST: SalaryUploads/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
        //public async Task<IActionResult> Create([Bind("Id,HrCode,Salary,UploadDate")] SalaryUpload salaryUpload)
        public async Task<IActionResult> Create([Bind("Id,HrCode,Salary,Allowance,UploadDate")] SalaryUpload salaryUpload)
        {
            // Manually set UploadDate if not bound, just in case
            salaryUpload.UploadDate = DateTime.Now;

            // --- START MODIFICATION ---
            // Check if a salary record already exists for this employee
            // We use FirstOrDefaultAsync instead of AnyAsync to avoid ORA-00904 error
            var existingRecord = await _context.SalaryUploads
                .FirstOrDefaultAsync(s => s.HrCode == salaryUpload.HrCode);

            if (existingRecord != null) // Check if a record was found
            {
                // Add a model error and return to the view
                ModelState.AddModelError("HrCode", "A salary record already exists for this employee. Please use the Edit action to modify it.");
            }
            // --- END MODIFICATION ---

            // We only need to validate HrCode and Salary, as Id is generated and Date is set
            if (ModelState.IsValid)
            {
                _context.Add(salaryUpload);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // If model is invalid, reload the dropdown list
            ViewData["EmployeeList"] = new SelectList(_context.Employees, "HrCode", "FullName", salaryUpload.HrCode);
            return View(salaryUpload);
        }

        // GET: SalaryUploads/Edit/5
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var salaryUpload = await _context.SalaryUploads.FindAsync(id);
            if (salaryUpload == null)
            {
                return NotFound();
            }

            // Pass employee list to a dropdown
            ViewData["EmployeeList"] = new SelectList(_context.Employees, "HrCode", "FullName", salaryUpload.HrCode);
            return View(salaryUpload);
        }

        // POST: SalaryUploads/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
        //public async Task<IActionResult> Edit(int id, [Bind("Id,HrCode,Salary,UploadDate")] SalaryUpload salaryUpload)
        public async Task<IActionResult> Edit(int id, [Bind("Id,HrCode,Salary,Allowance,UploadDate")] SalaryUpload salaryUpload)
        {
            if (id != salaryUpload.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(salaryUpload);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!SalaryUploadExists(salaryUpload.Id))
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

            // If model is invalid, reload the dropdown list
            ViewData["EmployeeList"] = new SelectList(_context.Employees, "HrCode", "FullName", salaryUpload.HrCode);
            return View(salaryUpload);
        }

        // GET: SalaryUploads/Delete/5
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var salaryUpload = await _context.SalaryUploads
                .Include(s => s.Employee) // Include employee details
                .FirstOrDefaultAsync(m => m.Id == id);

            if (salaryUpload == null)
            {
                return NotFound();
            }

            return View(salaryUpload);
        }

        // POST: SalaryUploads/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var salaryUpload = await _context.SalaryUploads.FindAsync(id);
            if (salaryUpload != null)
            {
                _context.SalaryUploads.Remove(salaryUpload);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        private bool SalaryUploadExists(int id)
        {
            return _context.SalaryUploads.Any(e => e.Id == id);
        }

        // --- BULK OPERATIONS ---

        //[Authorize] // <-- ADDED THIS
        public IActionResult DownloadSalaryInsertSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Salaries");
                worksheet.Cells[1, 1].Value = "HR Code";
                worksheet.Cells[1, 2].Value = "Salary";
                worksheet.Cells[1, 3].Value = "Allowance"; // --- ADDED ---

                using (var range = worksheet.Cells[1, 1, 1, 3])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.LightGray);
                }
                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit(); // --- ADDED ---
                var fileBytes = package.GetAsByteArray();
                return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Salary_Insert_Sample_Sheet.xlsx");
            }
        }

        [HttpGet]
        //[Authorize] // <-- ADDED THIS
        public IActionResult BulkInsert()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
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
            var salariesToInsert = new List<SalaryUpload>();
            var existingEmployeeHrCodes = await _context.Employees.Select(e => e.HrCode).ToHashSetAsync();
            var existingSalaryHrCodes = await _context.SalaryUploads.Select(s => s.HrCode).ToHashSetAsync();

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
                            // --- 1. Parse HR Code ---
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

                            // --- 2. Parse Salary ---
                            var salaryStr = worksheet.Cells[row, 2].Value?.ToString();
                            if (!decimal.TryParse(salaryStr, out decimal salary) || salary < 0)
                            {
                                errorMessages.Add($"Row {row}: Invalid or negative salary for HR Code {hrCode}. Value: '{salaryStr}'");
                                continue;
                            }

                            // --- 3. Parse Allowance (Nullable) ---
                            var allowanceCell = worksheet.Cells[row, 3].Value;
                            decimal? allowance = null; // Default to null

                            if (allowanceCell != null && !string.IsNullOrWhiteSpace(allowanceCell.ToString()))
                            {
                                if (decimal.TryParse(allowanceCell.ToString(), out decimal parsedAllowance) && parsedAllowance >= 0)
                                {
                                    allowance = parsedAllowance; // Set if valid
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Invalid or negative allowance format for HR Code {hrCode}. Value: '{allowanceCell}'");
                                    continue; // Skip this row
                                }
                            }

                            // --- 4. Check if salary record already exists (in DB or in this file) ---
                            if (existingSalaryHrCodes.Contains(hrCode))
                            {
                                errorMessages.Add($"Row {row}: A salary record already exists for HR Code {hrCode}. Use Bulk Update to modify.");
                                continue;
                            }

                            // --- 5. Add for INSERTION ---
                            salariesToInsert.Add(new SalaryUpload
                            {
                                HrCode = hrCode,
                                Salary = salary,
                                Allowance = allowance, // <-- ADDED
                                UploadDate = DateTime.Now
                            });

                            // --- 6. Add to set to prevent duplicates *within the same file* ---
                            existingSalaryHrCodes.Add(hrCode);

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

            int insertedCount = 0;

            if (salariesToInsert.Any())
            {
                await _context.SalaryUploads.AddRangeAsync(salariesToInsert);
                insertedCount = salariesToInsert.Count;
            }

            if (insertedCount > 0)
            {
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{insertedCount} records inserted successfully.";
            }
            else
            {
                TempData["SuccessMessage"] = "No new records were found in the file to process.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        //[Authorize] // <-- ADDED THIS
        public IActionResult BulkUpdate()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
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
            var salariesToUpdate = new List<SalaryUpload>();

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
                            // --- 1. Parse HR Code ---
                            var hrCodeStr = worksheet.Cells[row, 1].Value?.ToString();
                            if (!int.TryParse(hrCodeStr, out int hrCode))
                            {
                                errorMessages.Add($"Row {row}: HR Code is missing or invalid.");
                                continue;
                            }

                            // --- 2. Find existing record (latest one) ---
                            var existingSalary = await _context.SalaryUploads
                                .Where(s => s.HrCode == hrCode)
                                .OrderByDescending(s => s.UploadDate)
                                .FirstOrDefaultAsync();

                            if (existingSalary == null)
                            {
                                errorMessages.Add($"Row {row}: Salary record for HR Code {hrCode} not found. Use Bulk Insert to create new records.");
                                continue;
                            }

                            bool hasUpdate = false;

                            // --- 3. Parse Salary (if provided) ---
                            var salaryCell = worksheet.Cells[row, 2].Value;
                            if (salaryCell != null && !string.IsNullOrWhiteSpace(salaryCell.ToString()))
                            {
                                if (decimal.TryParse(salaryCell.ToString(), out decimal newSalary) && newSalary >= 0)
                                {
                                    existingSalary.Salary = newSalary;
                                    existingSalary.UploadDate = DateTime.Now; // Update date on change
                                    hasUpdate = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Invalid salary format for HR Code {hrCode}. Value: '{salaryCell}'");
                                    continue; // Skip this row
                                }
                            }

                            // --- 4. Parse Allowance (if provided) ---
                            var allowanceCell = worksheet.Cells[row, 3].Value;
                            if (allowanceCell != null && !string.IsNullOrWhiteSpace(allowanceCell.ToString()))
                            {
                                if (decimal.TryParse(allowanceCell.ToString(), out decimal newAllowance) && newAllowance >= 0)
                                {
                                    existingSalary.Allowance = newAllowance;
                                    existingSalary.UploadDate = DateTime.Now; // Update date on change
                                    hasUpdate = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Invalid allowance format for HR Code {hrCode}. Value: '{allowanceCell}'");
                                    continue; // Skip this row
                                }
                            }
                            // Note: An empty cell for Allowance will be skipped, preserving the existing value in the database.

                            if (hasUpdate)
                            {
                                // Check if this object is already in the list to avoid duplicates
                                if (!salariesToUpdate.Any(s => s.Id == existingSalary.Id))
                                {
                                    salariesToUpdate.Add(existingSalary);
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

            if (salariesToUpdate.Any())
            {
                _context.SalaryUploads.UpdateRange(salariesToUpdate); // Update all modified entities
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{salariesToUpdate.Count} records updated successfully.";
            }
            else
            {
                TempData["SuccessMessage"] = "No records required an update based on the provided file.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        //[Authorize] // <-- ADDED THIS
        public IActionResult BulkDelete()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        //[Authorize] // <-- ADDED THIS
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

            // --- WARNING ---
            // This logic, as requested ("like BioDatasController"), deletes *ALL* records
            // for the given HrCodes, not just the most recent one. This will delete the entire salary history.
            var salaryRecordsToDelete = await _context.SalaryUploads
                .Where(b => hrCodesToDelete.Contains(b.HrCode))
                .ToListAsync();

            var foundHrCodes = salaryRecordsToDelete.Select(b => b.HrCode).Distinct().ToList();
            var notFoundHrCodes = hrCodesToDelete.Except(foundHrCodes).ToList();

            if (notFoundHrCodes.Any())
            {
                foreach (var hrCode in notFoundHrCodes)
                {
                    errorMessages.Add($"No salary records found for HR Code {hrCode}.");
                }
                ViewBag.ErrorMessages = errorMessages;
            }

            if (salaryRecordsToDelete.Any())
            {
                _context.SalaryUploads.RemoveRange(salaryRecordsToDelete);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{salaryRecordsToDelete.Count} records (for {foundHrCodes.Count} employees) have been deleted successfully.";
            }
            else if (!errorMessages.Any())
            {
                TempData["SuccessMessage"] = "No matching records found to delete.";
            }

            return View();
        }

        [HttpGet]
        //[Authorize] // <-- ADDED THIS
        public IActionResult DownloadDeleteSampleSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("HR Codes for Deletion");
                worksheet.Cells["A1"].Value = "HR Code";
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Column(1).AutoFit();
                return File(package.GetAsByteArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Salary_Delete_Sample.xlsx");
            }
        }
    }
}

