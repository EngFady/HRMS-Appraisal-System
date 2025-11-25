using emp_demo5.Data;
using emp_demo5.Models;
//using emp_demo5.Data;
//using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ValueGeneration.Internal;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;
using OfficeOpenXml.ThreadedComments;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using emp_demo5.Services;


namespace emp_demo5.Controllers
{

    //[Authorize]
    //[Authorize(Policy = "HasControllerAccess")]
    public class EmployeesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<EmployeesController> _logger;
        private readonly EmployeeService _employeeService;

        public EmployeesController(
            ApplicationDbContext context,
            ILogger<EmployeesController> logger,
            EmployeeService employeeService
            )
        {
            _context = context;
            _logger = logger;
            _employeeService = employeeService;
        }

        // GET: Employees
        // GET: Employees
        public async Task<IActionResult> Index(string filterBy, string filterValue, string searchString)
        {
            _logger.LogInformation("Index action called");
            // This line helps keep the search term in the search box after the form is submitted.
            ViewData["CurrentSearchString"] = searchString;
            ViewData["CurrentFilterBy"] = filterBy;
            ViewData["CurrentFilterValue"] = filterValue;

            var employeesQuery = _context.Employees
                .Include(e => e.DepartmentManager)
                .Include(e => e.UnitManager)
                .Include(e => e.SubUnitManager)
                .Include(e => e.TopLevelManager)
                .Include(e => e.SecondTopLevelManager)
                .Include(e => e.SecondAdjustmentPromotionManager) 
                .AsNoTracking();

            // apply the filter looks like the Apex System HAHAHAHA

            // Inside Index action...

            if (!string.IsNullOrEmpty(filterBy) && !string.IsNullOrEmpty(filterValue) && filterBy != "All Columns")
            {

                string upperFilterValue = filterValue.ToUpper().Trim(); // Added .Trim() to remove accidental spaces

                switch (filterBy)
                {
                    case "Department":
                        employeesQuery = employeesQuery.Where(e => e.Department != null && e.Department.ToUpper() == upperFilterValue);
                        break;
                    case "Title":
                        employeesQuery = employeesQuery.Where(e => e.Title != null && e.Title.ToUpper().Contains(upperFilterValue));
                        break;
                    case "Level":
                        employeesQuery = employeesQuery.Where(e => e.Level != null && e.Level.ToUpper().Contains(upperFilterValue));
                        break;
                }
            }


            if (!string.IsNullOrEmpty(searchString))
            {
                // Store an uppercase version of the search string
                string upperSearchString = searchString.ToUpper();

                employeesQuery = employeesQuery.Where(e =>

                    // Convert the FullName column to uppercase for comparison
                    e.FullName.ToUpper().Contains(upperSearchString) ||

                    // The HrCode search can remain as-is, comparing against the original input
                    e.HrCode.ToString().Contains(searchString)
                );
            }

            var employees = await employeesQuery.ToListAsync();
            return View(employees);
        }




        // Here Hn3ml search autocomplete 

        // ADD this new action anywhere inside your EmployeesController class
        [HttpGet]
        public async Task<IActionResult> GetFilterSuggestions(string filterBy, string term)
        {
            // Ensure term and filterBy are provided
            if (string.IsNullOrEmpty(term) || string.IsNullOrEmpty(filterBy) || filterBy == "All Columns")
            {
                return Json(new List<string>());
            }

            // 1. Convert the user's search term to Uppercase
            string upperTerm = term.ToUpper();

            IQueryable<string> suggestionsQuery;

            switch (filterBy)
            {
                case "Department":
                    suggestionsQuery = _context.Employees
                        // 2. Convert database value to Upper() before checking Contains()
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
                default:
                    return Json(new List<string>());
            }

            var suggestions = await suggestionsQuery
                .Distinct()
                .Take(10)
                .ToListAsync();

            return Json(suggestions);
        }

        // GET: Employees/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees
                .Include(e => e.DepartmentManager)
                .Include(e => e.UnitManager)
                .Include(e => e.SubUnitManager)
                .Include(e => e.TopLevelManager)
                .Include(e => e.AdjustmentPromotionManager)
                .Include(e => e.SecondTopLevelManager)
                .Include(e => e.SecondAdjustmentPromotionManager)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (employee == null)
            {
                return NotFound();
            }

            return View(employee);
        }

        // GET: Employees/Create
        public async Task<IActionResult> Create()
        {

            ViewBag.Departments = await GetExistingDepartments();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Units = await _employeeService.GetExistingUnits();
            ViewBag.CompanyOptions = new SelectList(Enum.GetValues(typeof(Employee.Company)));

            return View();
        }

        // POST: Employees/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("HrCode,FullName,Email,StartingDate,CompanyName,Sector,Department,Unit,Title,Level,DepartmentManagerHrCode,UnitManagerHrCode,SubUnitManagerHrCode,TopLevelManagerHrCode,AdjustmentPromotionManagerHrCode,SecondTopLevelManagerHrCode, SecondAdjustmentPromotionManagerHrCode")] Employee employee)
        {
            if (ModelState.IsValid)
            {
                employee.FullName ??= string.Empty;
                employee.Email ??= string.Empty;
                employee.Sector ??= string.Empty;
                employee.Department ??= string.Empty;
                employee.Unit ??= string.Empty;
                employee.Title ??= string.Empty;
                employee.Level ??= string.Empty;

                _context.Add(employee);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            return View(employee);
        }

        // GET: Employees/Edit/5
        // GET: Employees/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees
                .Include(e => e.DepartmentManager)
                .Include(e => e.UnitManager)
                .Include(e => e.SubUnitManager)
                .Include(e => e.TopLevelManager)
                .Include(e => e.AdjustmentPromotionManager)
                .Include(e => e.SecondTopLevelManager) 
                .Include(e => e.SecondAdjustmentPromotionManager)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (employee == null)
            {
                return NotFound();
            }


            ViewBag.Departments = await GetExistingDepartments();
            ViewBag.Levels = await _employeeService.GetExistingLevels();
            ViewBag.Titles = await _employeeService.GetExistingTitles();
            ViewBag.Units = await _employeeService.GetExistingUnits();
            ViewBag.CompanyOptions = new SelectList(Enum.GetValues(typeof(Employee.Company)), employee.CompanyName);
            return View(employee);
        }


        [HttpGet]
        public async Task<IActionResult> SearchManagers(string term)
        {
            if (string.IsNullOrEmpty(term))
            {
                return Json(new List<object>());
            }

            // Create an uppercase version of the search term
            string upperTerm = term.ToUpper();

            var managers = await _context.Employees
                // Compare the uppercase FullName to the uppercase search term
                .Where(e => e.FullName.ToUpper().Contains(upperTerm) || e.HrCode.ToString().Contains(term))
                .Select(e => new
                {
                    label = e.FullName + " (" + e.HrCode + ")",
                    value = e.HrCode
                })
                .Take(10)
                .ToListAsync();

            return Json(managers);
        }

        // POST: Employees/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,HrCode,FullName,Email,StartingDate,CompanyName,Sector,Department,Unit,Title,Level,DepartmentManagerHrCode,UnitManagerHrCode,SubUnitManagerHrCode,TopLevelManagerHrCode,AdjustmentPromotionManagerHrCode,SecondTopLevelManagerHrCode, SecondAdjustmentPromotionManagerHrCode")] Employee employee)
        {
            if (id != employee.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(employee);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!EmployeeExists(employee.Id))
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

            ViewData["DepartmentManagerHrCode"] = new SelectList(
                _context.Employees, "HrCode", "FullName", employee.DepartmentManagerHrCode);

            ViewData["UnitManagerHrCode"] = new SelectList(
                _context.Employees, "HrCode", "FullName", employee.UnitManagerHrCode);

            ViewData["SubUnitManagerHrCode"] = new SelectList(
                _context.Employees, "HrCode", "FullName", employee.SubUnitManagerHrCode);

            ViewData["TopLevelManagerHrCode"] = new SelectList(
                _context.Employees, "HrCode", "FullName", employee.TopLevelManagerHrCode);

            return View(employee);
        }

        // GET: Employees/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees
                .Include(e => e.DepartmentManager)
                .Include(e => e.UnitManager)
                .Include(e => e.SubUnitManager)
                .Include(e => e.TopLevelManager)
                .Include(e=> e.AdjustmentPromotionManager)
                .Include(e => e.SecondTopLevelManager)
                .Include(e => e.SecondAdjustmentPromotionManager)
                .FirstOrDefaultAsync(m => m.Id == id);


            if (employee == null)
            {
                return NotFound();
            }

            return View(employee);
        }

        // POST: Employees/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee != null)
            {
                _context.Employees.Remove(employee);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        private bool EmployeeExists(int id)
        {
            return _context.Employees.Any(e => e.Id == id);
        }


        public IActionResult DownloadEmployeeSampeSheet()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Employees");

                worksheet.Cells[1, 1].Value = "HR Code";
                worksheet.Cells[1, 2].Value = "Full Name";
                worksheet.Cells[1, 3].Value = "Email";
                worksheet.Cells[1, 4].Value = "Starting Date";
                worksheet.Cells[1, 5].Value = "Company";
                worksheet.Cells[1, 6].Value = "Sector";
                worksheet.Cells[1, 7].Value = "Department";
                worksheet.Cells[1, 8].Value = "Unit";
                worksheet.Cells[1, 9].Value = "Title";
                worksheet.Cells[1, 10].Value = "Level";

                // --- Updated Manager Column Order ---
                worksheet.Cells[1, 11].Value = "Sub Department Hr Code";
                worksheet.Cells[1, 12].Value = "Unit Manager Hr Code";
                worksheet.Cells[1, 13].Value = "Department-Manager Hr Code";
                worksheet.Cells[1, 14].Value = "Top Level Manager Hr Code";
                worksheet.Cells[1, 15].Value = "Second Top Level Manager Hr Code";
                worksheet.Cells[1, 16].Value = "Adjustment & Promotion Manager Hr Code";
                worksheet.Cells[1, 17].Value = "Second Adjustment & Promotion Manager Hr Code";
                // --- End of Updated Order ---

                // Fixed style range to cover all 16 columns
                using (var range = worksheet.Cells[1, 1, 1, 17])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                    range.Style.Font.Color.SetColor(System.Drawing.Color.Black);
                }
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();
                var fileBytes = package.GetAsByteArray();
                var fileName = "Master_Employee_sheet.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }

            // the end of the download sample sheet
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

            // --- Start: File Validation from your new code ---
            if (file == null)
            {
                ModelState.AddModelError("file", "Sorry, but the file you are trying to insert is null or an unrecognized file type.");
                return View();
            }
            if (file.Length == 0)
            {
                ModelState.AddModelError("file", "Sorry, but the file is empty.");
                return View();
            }
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("file", "Sorry, but you have entered a file that is not in the specified extension (.xlsx).");
                return View();
            }
            // --- End: File Validation ---

            var employeeToInsert = new List<Employee>();
            var errorMessage = new List<string>();

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                stream.Position = 0; // Reset stream position
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                    {
                        ModelState.AddModelError("file", "The first sheet page within the Excel file is empty.");
                        return View();
                    }

                    int startRow = 2;
                    for (int row = startRow; row <= worksheet.Dimension.End.Row; row++)
                    {
                        try
                        {
                            bool hasError = false;

                            var employee = new Employee
                            {
                                HrCode = Convert.ToInt32(worksheet.Cells[row, 1].Value),
                                FullName = worksheet.Cells[row, 2].GetValue<string>()?.Trim() ?? string.Empty,
                                Email = worksheet.Cells[row, 3].GetValue<string>()?.Trim() ?? string.Empty,

                                // === SHIFTED COLUMNS (start at 6) ===
                                Sector = worksheet.Cells[row, 6].GetValue<string>()?.Trim() ?? string.Empty,
                                Department = worksheet.Cells[row, 7].GetValue<string>()?.Trim() ?? string.Empty,
                                Unit = worksheet.Cells[row, 8].GetValue<string>()?.Trim() ?? string.Empty,
                                Title = worksheet.Cells[row, 9].GetValue<string>()?.Trim() ?? string.Empty,
                                Level = worksheet.Cells[row, 10].GetValue<string>()?.Trim() ?? string.Empty
                            };

                            // --- Robust Date Handling (Column 4) ---
                            var startingDateValue = worksheet.Cells[row, 4].Value;
                            DateTime parsedDate = DateTime.MinValue; // Initialize

                            if (startingDateValue is double oaDate)
                            {
                                parsedDate = DateTime.FromOADate(oaDate);
                            }
                            else if (startingDateValue is DateTime dt)
                            {
                                parsedDate = dt;
                            }
                            else if (!DateTime.TryParse(startingDateValue?.ToString(), out parsedDate))
                            {
                                errorMessage.Add($"Row {row}: Starting Date is missing or has an invalid format. Found value: '{worksheet.Cells[row, 4].Text}'.");
                                hasError = true;
                            }
                            // --- End: Robust Date Handling ---

                            // === START: NEW COMPANY LOGIC (Column 5) ===
                            string companyString = worksheet.Cells[row, 5].GetValue<string>()?.Trim();
                            if (!string.IsNullOrWhiteSpace(companyString))
                            {
                                // Use Employee.Company as it's defined inside the Employee class
                                if (Enum.TryParse(typeof(Employee.Company), companyString, true, out object companyValue)) // true for case-insensitive
                                {
                                    employee.CompanyName = (Employee.Company)companyValue;
                                }
                                else
                                {
                                    errorMessage.Add($"Row {row}: Invalid Company value '{companyString}'. Must be 'AMC' or 'SAM'.");
                                    hasError = true;
                                }
                            }
                            else
                            {
                                employee.CompanyName = null; // It's nullable
                            }
                            // === END: NEW COMPANY LOGIC ===


                            // --- Start: Your new validation logic ---
                            if (employee.HrCode == 0)
                            {
                                errorMessage.Add($"Row {row}: The Hr Code cannot be 0 or missing.");
                                hasError = true;
                            }
                            if (string.IsNullOrWhiteSpace(employee.FullName))
                            {
                                errorMessage.Add($"Row {row}: The Full name cannot be null or a white cell.");
                                hasError = true;
                            }
                            if (string.IsNullOrWhiteSpace(employee.Email))
                            {
                                errorMessage.Add($"Row {row}: The email cannot be empty.");
                                hasError = true;
                            }

                            if (!hasError)
                            {
                                employee.StartingDate = parsedDate;
                            }
                            // --- End: Your new validation logic ---


                            // --- Start: Updated Manager Lookup Logic (COLUMNS SHIFTED) ---

                            // 1. Sub Department Hr Code (Column 11)
                            string subUnitManagerHrCodeFromExcel = worksheet.Cells[row, 11].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(subUnitManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(subUnitManagerHrCodeFromExcel);
                                var subUnitManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (subUnitManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Sub-Unit Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.SubUnitManagerHrCode = subUnitManager.HrCode;
                                }
                            }

                            // 2. Unit Manager Hr Code (Column 12)
                            string unitManagerHrCodeFromExcel = worksheet.Cells[row, 12].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(unitManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(unitManagerHrCodeFromExcel);
                                var unitManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (unitManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Unit Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.UnitManagerHrCode = unitManager.HrCode;
                                }
                            }

                            // 3. Department-Manager Hr Code (Column 13)
                            string departmentManagerHrCodeFromExcel = worksheet.Cells[row, 13].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(departmentManagerHrCodeFromExcel))
                            {
                                int managerHrCode = Convert.ToInt32(departmentManagerHrCodeFromExcel);
                                var departmentManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerHrCode);
                                if (departmentManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Department Manager with HR code {managerHrCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.DepartmentManagerHrCode = departmentManager.HrCode;
                                }
                            }

                            // 4. Top Level Manager Hr Code (Column 14)
                            string topLevelManagerHrCodeFromExcel = worksheet.Cells[row, 14].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(topLevelManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(topLevelManagerHrCodeFromExcel);
                                var topLevelManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (topLevelManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Top Level Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.TopLevelManagerHrCode = topLevelManager.HrCode;
                                }
                            }

                            // 5. Second Top Level Manager Hr Code (Column 15)
                            string secondTopManagerHrCodeFromExcel = worksheet.Cells[row, 15].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(secondTopManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(secondTopManagerHrCodeFromExcel);
                                var secondTopManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (secondTopManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Second Top Level Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.SecondTopLevelManagerHrCode = secondTopManager.HrCode;
                                }
                            }

                            // 6. Adjustment & Promotion Manager Hr Code (Column 16)
                            string adjManagerHrCodeFromExcel = worksheet.Cells[row, 16].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(adjManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(adjManagerHrCodeFromExcel);
                                var adjManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (adjManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Adjustment Promotion Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.AdjustmentPromotionManagerHrCode = adjManager.HrCode;
                                }
                            }

                            // 7. Second Adjustment & Promotion Manager Hr Code (Column 17)
                            string secondAdjManagerHrCodeFromExcel = worksheet.Cells[row, 17].GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(secondAdjManagerHrCodeFromExcel))
                            {
                                int managerCode = Convert.ToInt32(secondAdjManagerHrCodeFromExcel);
                                var secondAdjManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == managerCode);
                                if (secondAdjManager == null)
                                {
                                    errorMessage.Add($"Row {row}: Second Adjustment Promotion Manager with HR code {managerCode} not found in the database.");
                                    hasError = true;
                                }
                                else
                                {
                                    employee.SecondAdjustmentPromotionManagerHrCode = secondAdjManager.HrCode;
                                }
                            }

                            // --- End: Updated Manager Lookup Logic ---

                            if (hasError)
                            {
                                continue; // Skip to the next row if any error was found
                            }

                            employeeToInsert.Add(employee);
                        }
                        catch (Exception ex)
                        {
                            errorMessage.Add($"Row {row}: An exception occurred during processing: {ex.Message}");
                            continue;
                        }
                    }
                }
            }

            if (errorMessage.Any())
            {
                ViewBag.ErrorMessage = errorMessage;
                ModelState.AddModelError("file", "Cannot complete the task due to the errors shown below.");
                return View();
            }

            if (employeeToInsert.Any())
            {
                _context.Employees.AddRange(employeeToInsert);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"{employeeToInsert.Count} rows have been inserted successfully.";
                return RedirectToAction(nameof(Index));
            }
            else
            {
                ModelState.AddModelError("File", "No valid employee data was found in the uploaded file to insert.");
                return View();
            }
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
            int updatedCount = 0;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                using var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                using var package = new ExcelPackage(stream);
                var worksheet = package.Workbook.Worksheets.FirstOrDefault();

                if (worksheet == null)
                {
                    ModelState.AddModelError("file", "Excel file contains no worksheets.");
                    return View();
                }

                for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                {
                    try
                    {
                        // Get HR Code (required field)
                        var hrCodeValue = worksheet.Cells[row, 1].Value?.ToString();
                        if (string.IsNullOrWhiteSpace(hrCodeValue))
                        {
                            errorMessages.Add($"Row {row}: HR Code is required");
                            continue;
                        }

                        if (!int.TryParse(hrCodeValue, out int hrCode))
                        {
                            errorMessages.Add($"Row {row}: Invalid HR Code format");
                            continue;
                        }

                        var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);
                        if (employee == null)
                        {
                            errorMessages.Add($"Row {row}: Employee with HR Code {hrCode} not found");
                            continue;
                        }

                        bool hasUpdates = false;


                        var fullName = worksheet.Cells[row, 2].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(fullName))
                        {
                            employee.FullName = fullName;
                            hasUpdates = true;
                        }


                        var email = worksheet.Cells[row, 3].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(email))
                        {
                            if (new EmailAddressAttribute().IsValid(email))
                            {
                                employee.Email = email;
                                hasUpdates = true;
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Invalid email format");
                            }
                        }

                        // Starting Date (Column 4)
                        var startingDateValue = worksheet.Cells[row, 4].Value?.ToString();
                        if (!string.IsNullOrWhiteSpace(startingDateValue))
                        {
                            if (DateTime.TryParse(startingDateValue, out DateTime startingDate))
                            {
                                employee.StartingDate = startingDate;
                                hasUpdates = true;
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Invalid Starting Date format");
                            }
                        }

                        // === START: NEW COMPANY LOGIC (Column 5) ===
                        var companyString = worksheet.Cells[row, 5].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(companyString))
                        {
                            // Use Employee.Company as it's defined inside the Employee class
                            if (Enum.TryParse(typeof(Employee.Company), companyString, true, out object companyValue)) // true for case-insensitive
                            {
                                employee.CompanyName = (Employee.Company)companyValue;
                                hasUpdates = true;
                            }
                            else
                            {
                                errorMessages.Add($"Row {row}: Invalid Company value '{companyString}'. Must be 'AMC' or 'SAM'.");
                            }
                        }
                        // === END: NEW COMPANY LOGIC ===


                        // === COLUMNS SHIFTED FROM HERE DOWN (start at 6) ===

                        // Sector (Column 6)
                        var sector = worksheet.Cells[row, 6].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(sector))
                        {
                            employee.Sector = sector;
                            hasUpdates = true;
                        }

                        // Department (Column 7)
                        var department = worksheet.Cells[row, 7].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(department))
                        {
                            employee.Department = department;
                            hasUpdates = true;
                        }

                        // Unit (Column 8)
                        var unit = worksheet.Cells[row, 8].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(unit))
                        {
                            employee.Unit = unit;
                            hasUpdates = true;
                        }

                        // Title (Column 9)
                        var title = worksheet.Cells[row, 9].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(title))
                        {
                            employee.Title = title;
                            hasUpdates = true;
                        }

                        // Level (Column 10)
                        var level = worksheet.Cells[row, 10].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(level))
                        {
                            employee.Level = level;
                            hasUpdates = true;
                        }

                        // --- Start: Updated Manager Column Order (COLUMNS SHIFTED) ---

                        // 1. Sub-Unit Manager (Column 11)
                        var subUnitManagerValue = worksheet.Cells[row, 11].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(subUnitManagerValue) && int.TryParse(subUnitManagerValue, out int subUnitManagerCode))
                        {
                            try
                            {
                                var subUnitManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == subUnitManagerCode);
                                if (subUnitManager != null)
                                {
                                    employee.SubUnitManagerHrCode = subUnitManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Sub-Unit Manager with HR Code {subUnitManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Sub-Unit Manager - {ex.Message}");
                            }
                        }

                        // 2. Unit Manager (Column 12)
                        var unitManagerValue = worksheet.Cells[row, 12].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(unitManagerValue) && int.TryParse(unitManagerValue, out int unitManagerCode))
                        {
                            try
                            {
                                var unitManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == unitManagerCode);
                                if (unitManager != null)
                                {
                                    employee.UnitManagerHrCode = unitManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Unit Manager with HR Code {unitManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Unit Manager - {ex.Message}");
                            }
                        }

                        // 3. Department Manager (Column 13)
                        var deptManagerValue = worksheet.Cells[row, 13].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(deptManagerValue) && int.TryParse(deptManagerValue, out int deptManagerCode))
                        {
                            try
                            {
                                var deptManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == deptManagerCode);
                                if (deptManager != null)
                                {
                                    employee.DepartmentManagerHrCode = deptManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Department Manager with HR Code {deptManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Department Manager - {ex.Message}");
                            }
                        }

                        // 4. Top Level Manager (Column 14)
                        var topLevelManagerValue = worksheet.Cells[row, 14].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(topLevelManagerValue) && int.TryParse(topLevelManagerValue, out int topLevelManagerCode))
                        {
                            try
                            {
                                var topLevelManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == topLevelManagerCode);
                                if (topLevelManager != null)
                                {
                                    employee.TopLevelManagerHrCode = topLevelManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Top Level Manager with HR Code {topLevelManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Top Level Manager - {ex.Message}");
                            }
                        }

                        // 5. Second Top Level Manager (Column 15)
                        var secondTopManagerValue = worksheet.Cells[row, 15].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(secondTopManagerValue) && int.TryParse(secondTopManagerValue, out int secondTopManagerCode))
                        {
                            try
                            {
                                var secondTopManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == secondTopManagerCode);
                                if (secondTopManager != null)
                                {
                                    employee.SecondTopLevelManagerHrCode = secondTopManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Second Top Level Manager with HR Code {secondTopManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Second Top Level Manager - {ex.Message}");
                            }
                        }

                        // 6. Adjustment & Promotion Manager (Column 16)
                        var adjManagerValue = worksheet.Cells[row, 16].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(adjManagerValue) && int.TryParse(adjManagerValue, out int adjManagerCode))
                        {
                            try
                            {
                                var adjManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == adjManagerCode);
                                if (adjManager != null)
                                {
                                    employee.AdjustmentPromotionManagerHrCode = adjManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Adjustment Promotion Manager with HR Code {adjManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Adjustment Promotion Manager - {ex.Message}");
                            }
                        }

                        // 7. Second Adjustment & Promotion Manager (Column 17)
                        var secondAdjManagerValue = worksheet.Cells[row, 17].Value?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(secondAdjManagerValue) && int.TryParse(secondAdjManagerValue, out int secondAdjManagerCode))
                        {
                            try
                            {
                                var secondAdjManager = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == secondAdjManagerCode);
                                if (secondAdjManager != null)
                                {
                                    employee.SecondAdjustmentPromotionManagerHrCode = secondAdjManagerCode;
                                    hasUpdates = true;
                                }
                                else
                                {
                                    errorMessages.Add($"Row {row}: Second Adjustment Promotion Manager with HR Code {secondAdjManagerCode} not found");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"Row {row}: Error validating Second Adjustment Promotion Manager - {ex.Message}");
                            }
                        }
                        // --- End: Updated Manager Column Order ---

                        if (hasUpdates)
                        {
                            _context.Update(employee);
                            updatedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        errorMessages.Add($"Row {row}: Error processing row - {ex.Message}");
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                if (updatedCount > 0)
                {
                    TempData["SuccessMessage"] = $"Successfully updated {updatedCount} employees.";
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                errorMessages.Add($"Transaction failed: {ex.Message}");
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            return RedirectToAction(nameof(Index));
        }

        // Remove the old TryUpdateManagerField method as it's no longer needed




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
            int deletedCount = 0;
            var hrCodesToDelete = new List<int>();
            var failedDeletes = new List<string>();

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                using var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                using var package = new ExcelPackage(stream);
                var worksheet = package.Workbook.Worksheets.FirstOrDefault();

                if (worksheet == null)
                {
                    ModelState.AddModelError("file", "Excel file contains no worksheets.");
                    return View();
                }

                for (int row = 2; row <= worksheet.Dimension.End.Row; row++)
                {
                    try
                    {
                        // Get HR Code (required field)
                        var hrCodeValue = worksheet.Cells[row, 1].Value?.ToString();
                        if (string.IsNullOrWhiteSpace(hrCodeValue))
                        {
                            errorMessages.Add($"Row {row}: HR Code is required");
                            continue;
                        }

                        if (!int.TryParse(hrCodeValue, out int hrCode))
                        {
                            errorMessages.Add($"Row {row}: Invalid HR Code format");
                            continue;
                        }

                        hrCodesToDelete.Add(hrCode);
                    }
                    catch (Exception ex)
                    {
                        errorMessages.Add($"Row {row}: Error processing row - {ex.Message}");
                    }
                }

                // Delete employees in bulk
                var employeesToDelete = await _context.Employees
                    .Where(e => hrCodesToDelete.Contains(e.HrCode))
                    .ToListAsync();

                // Check for missing HR codes
                var foundHrCodes = employeesToDelete.Select(e => e.HrCode).ToList();
                var missingHrCodes = hrCodesToDelete.Except(foundHrCodes).ToList();

                if (missingHrCodes.Any())
                {
                    foreach (var missingCode in missingHrCodes)
                    {
                        errorMessages.Add($"HR Code {missingCode} not found in database");
                    }
                }

                if (employeesToDelete.Any())
                {
                    _context.Employees.RemoveRange(employeesToDelete);
                    deletedCount = await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                if (deletedCount > 0)
                {
                    TempData["SuccessMessage"] = $"Successfully deleted {deletedCount} employees.";
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                errorMessages.Add($"Transaction failed: {ex.Message}");
            }

            if (errorMessages.Any())
            {
                ViewBag.ErrorMessages = errorMessages;
                return View();
            }

            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public IActionResult DownloadDeleteSampleSheet()
        {
            // Set the license context for EPPlus
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            // Create a new Excel package in memory
            using (var package = new ExcelPackage())
            {
                // Add a worksheet to the workbook
                var worksheet = package.Workbook.Worksheets.Add("HR Codes For Deletion");

                // --- 1. Add the single required header ---
                worksheet.Cells["A1"].Value = "HR Code";

                // --- 2. Style the header for clarity ---
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                worksheet.Cells["A1"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.Black);

                // --- 3. (Optional) Add a couple of examples to show the format ---
                worksheet.Cells["A2"].Value = 101;
                worksheet.Cells["A3"].Value = 102;

                // --- 4. Auto-fit the column width ---
                worksheet.Column(1).AutoFit();

                // --- 5. Prepare and return the file for download ---
                var fileContents = package.GetAsByteArray();
                string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                string fileName = "DeleteEmployeesSample.xlsx";

                return File(fileContents, contentType, fileName);
            }
        }


        [HttpGet]
        public async Task<IActionResult> EmployeesReport()
        {
            ViewBag.Managers = await _context.Employees
                                             .OrderBy(e => e.FullName)
                                             .Select(e => new { e.HrCode, e.FullName })
                                             .ToListAsync();
            ViewBag.Departments = await _employeeService.GetExistingDepartments();
            ViewBag.Levels = await _employeeService.GetExistingLevels();

            // === ADD THIS LINE ===
            // This provides the "AMC", "SAM" options to your report's filter dropdown
            ViewBag.CompanyOptions = new SelectList(Enum.GetValues(typeof(Employee.Company)));

            return View();
        }

        // GET: /Employees/DownloadReport
        // This action handles the form submission to GENERATE and DOWNLOAD the Excel file.
        // It is called by the form in EmployeesReport.cshtml.
        // GET: /Employees/DownloadReport
        // This action handles the form submission to GENERATE and DOWNLOAD the Excel file.
        // It is called by the form in EmployeesReport.cshtml.
        [HttpGet]
        public async Task<IActionResult> DownloadReport(string department, string level, DateTime? startingDate, int? managerId, string company)
        {
            var employeesQuery = _context.Employees.AsQueryable();

            if (!string.IsNullOrEmpty(department))
            {
                employeesQuery = employeesQuery.Where(e => e.Department == department);
            }

            if (!string.IsNullOrEmpty(level))
            {
                employeesQuery = employeesQuery.Where(e => e.Level == level);
            }

            if (startingDate.HasValue)
            {
                employeesQuery = employeesQuery.Where(e => e.StartingDate.Date == startingDate.Value.Date);
            }

            if (managerId.HasValue)
            {
                employeesQuery = employeesQuery.Where(e => e.DepartmentManagerHrCode == managerId || e.UnitManagerHrCode == managerId || e.SubUnitManagerHrCode == managerId || e.TopLevelManagerHrCode == managerId || e.AdjustmentPromotionManagerHrCode == managerId || e.SecondTopLevelManagerHrCode == managerId || e.SecondAdjustmentPromotionManagerHrCode == managerId);
            }

            // === ADD THIS BLOCK TO FILTER BY COMPANY ===
            if (!string.IsNullOrEmpty(company))
            {
                // Parse the string back to an enum
                if (Enum.TryParse(typeof(Employee.Company), company, true, out object companyEnum))
                {
                    employeesQuery = employeesQuery.Where(e => e.CompanyName == (Employee.Company)companyEnum);
                }
            }
            // === END OF NEW BLOCK ===

            var employees = await employeesQuery
                .Include(e => e.DepartmentManager)
                .Include(e => e.UnitManager)
                .Include(e => e.SubUnitManager)
                .Include(e => e.TopLevelManager)
                .Include(e => e.AdjustmentPromotionManager)
                .Include(e => e.SecondTopLevelManager)
                .Include(e => e.SecondAdjustmentPromotionManager)
                .ToListAsync();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Employees Report");

                // === UPDATED HEADER SECTION (17 Columns) ===
                worksheet.Cells[1, 1].Value = "HR Code";
                worksheet.Cells[1, 2].Value = "Full Name";
                worksheet.Cells[1, 3].Value = "Email";
                worksheet.Cells[1, 4].Value = "Starting Date";
                worksheet.Cells[1, 5].Value = "Company"; // <-- NEW HEADER
                worksheet.Cells[1, 6].Value = "Sector";
                worksheet.Cells[1, 7].Value = "Department";
                worksheet.Cells[1, 8].Value = "Unit";
                worksheet.Cells[1, 9].Value = "Title";
                worksheet.Cells[1, 10].Value = "Level";
                worksheet.Cells[1, 11].Value = "Department Manager";
                worksheet.Cells[1, 12].Value = "Unit Manager";
                worksheet.Cells[1, 13].Value = "Sub-Unit Manager";
                worksheet.Cells[1, 14].Value = "Top Level Manager";
                worksheet.Cells[1, 15].Value = "Adjustment Promotion Manager";
                worksheet.Cells[1, 16].Value = "Second Top Level Manager";
                worksheet.Cells[1, 17].Value = "Second Adjustment Promotion Manager";
                // === END OF UPDATED HEADERS ===

                // === UPDATED DATA SECTION ===
                for (int i = 0; i < employees.Count; i++)
                {
                    var employee = employees[i];
                    int row = i + 2;
                    worksheet.Cells[row, 1].Value = employee.HrCode;
                    worksheet.Cells[row, 2].Value = employee.FullName;
                    worksheet.Cells[row, 3].Value = employee.Email;
                    worksheet.Cells[row, 4].Value = employee.StartingDate.ToString("yyyy-MM-dd");
                    worksheet.Cells[row, 5].Value = employee.CompanyName?.ToString(); // <-- NEW DATA
                    worksheet.Cells[row, 6].Value = employee.Sector;
                    worksheet.Cells[row, 7].Value = employee.Department;
                    worksheet.Cells[row, 8].Value = employee.Unit;
                    worksheet.Cells[row, 9].Value = employee.Title;
                    worksheet.Cells[row, 10].Value = employee.Level;
                    worksheet.Cells[row, 11].Value = employee.DepartmentManager?.FullName;
                    worksheet.Cells[row, 12].Value = employee.UnitManager?.FullName;
                    worksheet.Cells[row, 13].Value = employee.SubUnitManager?.FullName;
                    worksheet.Cells[row, 14].Value = employee.TopLevelManager?.FullName;
                    worksheet.Cells[row, 15].Value = employee.AdjustmentPromotionManager?.FullName;
                    worksheet.Cells[row, 16].Value = employee.SecondTopLevelManager?.FullName;
                    worksheet.Cells[row, 17].Value = employee.SecondAdjustmentPromotionManager?.FullName;
                }
                // === END OF UPDATED DATA ===

                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                var fileBytes = package.GetAsByteArray();
                var fileName = "Employees_Report.xlsx";
                var contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

                return File(fileBytes, contentType, fileName);
            }
        }



        private async Task<List<string>> GetExistingDepartments()
        {
            return await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();
        } 
        // search for the manager 



        //[HttpGet]
        //public async Task<IActionResult> SearchManagers(string term)
        //{
        //    if (string.IsNullOrEmpty(term))
        //    {
        //        return Json(new List<object>());
        //    }

        //    var managers = await _context.Employees
        //        .Where(e => e.FullName.Contains(term))
        //        .Select(e => new {
        //            label = e.FullName + " (" + e.HrCode + ")",
        //            value = e.HrCode 
        //        })
        //        .Take(10) 
        //        .ToListAsync();

        //    return Json(managers);
        //}

    }
}