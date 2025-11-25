using BCrypt.Net;
using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using OfficeOpenXml.Style; // For cell styling
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing; // For cell coloring
using System.Globalization;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Security.Cryptography; 
using System.Text;

namespace emp_demo5.Controllers
{
     //[Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ILogger<AdminController> _logger;
        private readonly ApplicationDbContext _context;

        public AdminController(ILogger<AdminController> logger, ApplicationDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var users = await _context.Users
                    .Include(u => u.Employee)
                    // Order by admin status first (true values come before false)
                    .OrderByDescending(u => u.IsAdmin)
                    // Then, sort by HR Code within each group (admins and non-admins)
                    .ThenBy(u => u.HRCode)
                    .ToListAsync();
                return View(users);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading users");
                TempData["ErrorMessage"] = "An error occurred while loading users.";
                return View(new List<User>());
            }
        }

        [HttpGet]
        public IActionResult CreateUser()
        {
            var model = new UserViewModel();
            PopulateControllerList(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(UserViewModel model)
        {
            PopulateControllerList(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                // --- ORACLE COMPATIBILITY FIX ---
                // Changed AnyAsync to FirstOrDefaultAsync to avoid using TRUE/FALSE in the generated SQL.
                var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == model.HRCode);
                if (employee == null)
                {
                    ModelState.AddModelError("HRCode", "This HR Code does not exist in the employee database.");
                }

                // --- ORACLE COMPATIBILITY FIX ---
                var userExists = await _context.Users.FirstOrDefaultAsync(u => u.HRCode == model.HRCode);
                if (userExists != null)
                {
                    ModelState.AddModelError("HRCode", "A user with this HR Code already exists.");
                }

                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                var user = new User
                {
                    HRCode = model.HRCode,
                    PasswordHash = HashPassword(model.Password),
                    CreatedDate = DateTime.Now,
                    LastPasswordChangeDate = DateTime.Now,
                    MustChangePassword = true,
                    IsActive = true,
                    IsAdmin = model.IsAdmin
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                if (model.SelectedControllers != null && model.SelectedControllers.Any())
                {
                    foreach (var controllerName in model.SelectedControllers)
                    {
                        _context.UserPermissions.Add(new UserPermission
                        {
                            UserId = user.Id,
                            ControllerName = controllerName
                        });
                    }
                    await _context.SaveChangesAsync();
                }

                TempData["SuccessMessage"] = $"User with HR Code {model.HRCode} created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An unexpected error occurred in CreateUser POST action.");
                ModelState.AddModelError("", "An unexpected error occurred while creating the user.");
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> EditUser(int id)
        {
            var user = await _context.Users
                .Include(u => u.Permissions)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
            {
                return NotFound();
            }

            var model = new EditUserViewModel
            {
                Id = user.Id,
                HRCode = user.HRCode,
                IsAdmin = user.IsAdmin,
                SelectedControllers = user.Permissions.Select(p => p.ControllerName).ToList()
            };

            PopulateControllerList(model);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(EditUserViewModel model)
        {
            PopulateControllerList(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userToUpdate = await _context.Users
                .Include(u => u.Permissions)
                .FirstOrDefaultAsync(u => u.Id == model.Id);

            if (userToUpdate == null)
            {
                return NotFound();
            }

            try
            {
                userToUpdate.IsAdmin = model.IsAdmin;

                var selectedControllers = model.SelectedControllers ?? new List<string>();
                var currentPermissions = userToUpdate.Permissions.Select(p => p.ControllerName).ToList();

                var permissionsToAdd = selectedControllers.Except(currentPermissions);
                foreach (var controllerName in permissionsToAdd)
                {
                    _context.UserPermissions.Add(new UserPermission
                    {
                        UserId = userToUpdate.Id,
                        ControllerName = controllerName
                    });
                }

                var permissionsToRemove = userToUpdate.Permissions
                    .Where(p => !selectedControllers.Contains(p.ControllerName))
                    .ToList();

                _context.UserPermissions.RemoveRange(permissionsToRemove);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Successfully updated user with HR Code {userToUpdate.HRCode}.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user permissions for user ID {UserId}", model.Id);
                ModelState.AddModelError("", "An unexpected error occurred while updating the user.");
                return View(model);
            }
        }

        private void PopulateControllerList(UserViewModel model)
        {
            model.AllControllers = GetControllerNames().Select(c => new SelectListItem { Text = c, Value = c });
        }

        private void PopulateControllerList(EditUserViewModel model)
        {
            model.AllControllers = GetControllerNames().Select(c => new SelectListItem { Text = c, Value = c });
        }

        private List<string> GetControllerNames()
        {
            var assembly = Assembly.GetExecutingAssembly();
            var controllerTypes = assembly.GetTypes()
                .Where(type => typeof(Controller).IsAssignableFrom(type) && !type.IsAbstract && type.IsPublic);
            var excludedControllers = new[] { "AdminController", "AccountController", "HomeController" };
            return controllerTypes
                .Select(type => type.Name.Replace("Controller", ""))
                .Where(name => !excludedControllers.Contains(name + "Controller"))
                .OrderBy(name => name)
                .ToList();
        }

        private string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound();
                user.IsActive = !user.IsActive;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "User status updated successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling user status");
                TempData["ErrorMessage"] = "An error occurred while updating user status.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound();
                user.PasswordHash = HashPassword("Amc@2025");
                user.MustChangePassword = true;
                user.LastPasswordChangeDate = DateTime.Now;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Password reset successfully for HR Code {user.HRCode}.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting password");
                TempData["ErrorMessage"] = "An error occurred while resetting the password.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAdmin(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound();
                user.IsAdmin = !user.IsAdmin;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Admin status updated successfully for HR Code {user.HRCode}.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling admin status");
                TempData["ErrorMessage"] = "An error occurred while updating admin status.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null) return NotFound();
                _context.Users.Remove(user);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"User with HR Code {user.HRCode} deleted successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting user");
                TempData["ErrorMessage"] = "An error occurred while deleting the user.";
            }
            return RedirectToAction(nameof(Index));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }


        [HttpGet]
        public async Task<IActionResult> Settings()
        {
            var setting = await _context.AppSettings
                                .FirstOrDefaultAsync(s => s.Key == "AppraisalDeadline");

            var model = new SettingsViewModel();
            if (setting != null && DateTime.TryParse(setting.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var deadline))
            {
                model.AppraisalDeadline = deadline;
            }
            else
            {
                // Default to 1 month from now if not set
                model.AppraisalDeadline = DateTime.Now.AddMonths(1);
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Settings(SettingsViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var setting = await _context.AppSettings
                                    .FirstOrDefaultAsync(s => s.Key == "AppraisalDeadline");

                if (setting == null)
                {
                    setting = new AppSetting { Key = "AppraisalDeadline" };
                    _context.AppSettings.Add(setting);
                }

                // Store in ISO 8601 format ("o") for universal compatibility
                var localDeadline = DateTime.SpecifyKind(model.AppraisalDeadline, DateTimeKind.Local);
                //setting.Value = model.AppraisalDeadline.ToString("o", CultureInfo.InvariantCulture);
                setting.Value = localDeadline.ToString("o", CultureInfo.InvariantCulture);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Appraisal deadline updated successfully.";
                return RedirectToAction(nameof(Settings));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating app settings");
                ModelState.AddModelError("", "An error occurred while saving the settings.");
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult TestTime()
        {
            var now = DateTime.Now;
            var utcNow = DateTime.UtcNow;
            return Content($"Server Local Time: {now:yyyy-MM-dd HH:mm:ss}\nServer UTC Time: {utcNow:yyyy-MM-dd HH:mm:ss}");
        }


        // [Authorize(Roles = "Admin")] // <-- Make sure to uncomment or add authorization!
        [HttpGet]
        public IActionResult BulkCreateUsers()
        {
            // This action simply shows the upload page.
            return View();
        }

        // [Authorize(Roles = "Admin")] // <-- Make sure to uncomment or add authorization!
        // Helper class to store data during pre-check
        // Helper class to store data during pre-check
        private class UserToCreate
        {
            public int Row { get; set; }
            public int HrCode { get; set; }
            public List<string> RequestedControllers { get; set; }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkCreateUsers(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["ErrorMessage"] = "Please select a valid .xlsx file to upload.";
                return RedirectToAction(nameof(BulkCreateUsers));
            }

            if (Path.GetExtension(file.FileName).ToLower() != ".xlsx")
            {
                TempData["ErrorMessage"] = "Only .xlsx files are allowed.";
                return RedirectToAction(nameof(BulkCreateUsers));
            }

            var createdUsersList = new List<(int HrCode, string Password)>();
            var errorMessages = new List<string>();
            var usersToCreate = new List<UserToCreate>();
            var allValidControllers = GetControllerNames().ToHashSet();

            // Set EPPlus license context
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream);
                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                    {
                        TempData["ErrorMessage"] = "The Excel file is empty or corrupt.";
                        return RedirectToAction(nameof(BulkCreateUsers));
                    }

                    int rowCount = worksheet.Dimension.Rows;

                    // --- PASS 1: VALIDATION ---
                    // (As suggested by your file: "If any row has an error... no data... will be saved")
                    for (int row = 2; row <= rowCount; row++)
                    {
                        string hrCodeString = worksheet.Cells[row, 1].Text.Trim();
                        string permissionsString = worksheet.Cells[row, 2].Text.Trim();

                        // 1. Validate HR Code
                        if (!int.TryParse(hrCodeString, out int hrCode))
                        {
                            errorMessages.Add($"Row {row}: Invalid HR Code '{hrCodeString}'. Must be a number.");
                            continue;
                        }

                        // 2. Validate Permissions
                        if (string.IsNullOrWhiteSpace(permissionsString))
                        {
                            errorMessages.Add($"Row {row} (HR Code {hrCode}): Permissions column (B) is empty.");
                            continue;
                        }

                        var requestedControllers = permissionsString.Split(',')
                            .Select(c => c.Trim())
                            .Where(c => !string.IsNullOrEmpty(c))
                            .ToList();

                        var invalidControllers = requestedControllers
                            .Where(c => !allValidControllers.Contains(c))
                            .ToList();

                        if (invalidControllers.Any())
                        {
                            errorMessages.Add($"Row {row} (HR Code {hrCode}): Invalid controller names: {string.Join(", ", invalidControllers)}.");
                        }

                        // 3. Check if Employee exists
                        var employee = await _context.Employees.FirstOrDefaultAsync(e => e.HrCode == hrCode);
                        if (employee == null)
                        {
                            errorMessages.Add($"Row {row}: HR Code {hrCode} does not exist in the employee database.");
                        }

                        // 4. Check if User already exists
                        var userExists = await _context.Users.FirstOrDefaultAsync(u => u.HRCode == hrCode);
                        if (userExists != null)
                        {
                            errorMessages.Add($"Row {row}: A user with HR Code {hrCode} already exists.");
                        }

                        if (!errorMessages.Any(e => e.StartsWith($"Row {row}")))
                        {
                            usersToCreate.Add(new UserToCreate
                            {
                                Row = row,
                                HrCode = hrCode,
                                RequestedControllers = requestedControllers
                            });
                        }
                    }

                    // --- ABORT if any errors were found ---
                    if (errorMessages.Any())
                    {
                        ViewBag.ErrorMessages = errorMessages;
                        return View(); // Return to the view to display the errors
                    }

                    // --- PASS 2: CREATION ---
                    // (Only run if PASS 1 had zero errors)
                    foreach (var userData in usersToCreate)
                    {
                        try
                        {
                            // 5. Create the User

                            // Generate a new, unique password for THIS user
                            string newPassword = "Amc@2025";

                            var user = new User
                            {
                                HRCode = userData.HrCode,
                                PasswordHash = HashPassword(newPassword), // This will now hash "Amc@2025"
                                CreatedDate = DateTime.Now,
                                LastPasswordChangeDate = DateTime.Now,
                                MustChangePassword = true,
                                IsActive = true,
                                IsAdmin = false
                            };

                            _context.Users.Add(user);
                            _context.Users.Add(user);
                            await _context.SaveChangesAsync(); // Save to get the new user.Id

                            // 6. Add Permissions
                            foreach (var controllerName in userData.RequestedControllers)
                            {
                                _context.UserPermissions.Add(new UserPermission
                                {
                                    UserId = user.Id,
                                    ControllerName = controllerName
                                });
                            }

                            createdUsersList.Add((userData.HrCode, newPassword));
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, $"Error processing valid row {userData.Row} (HR Code {userData.HrCode}).");
                            errorMessages.Add($"Row {userData.Row}: An unexpected error occurred during creation: {ex.Message}");

                            // Show error and stop processing
                            ViewBag.ErrorMessages = errorMessages;
                            return View();
                        }
                    }
                }
            }

            // Save all the permissions added in the loop
            await _context.SaveChangesAsync();

            // If no users were created (e.g., empty file), just redirect
            if (createdUsersList.Count == 0)
            {
                TempData["InfoMessage"] = "No new users were created (the file might have been empty).";
                return RedirectToAction(nameof(Index));
            }

            // 7. Generate and return the report Excel file
            TempData["SuccessMessage"] = $"Successfully created {createdUsersList.Count} new users.";
            byte[] reportFile = await GenerateUserReportExcel(createdUsersList);
            return File(reportFile, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"NewUserReport-{DateTime.Now:yyyyMMddHHmm}.xlsx");
        }

        /// <summary>
        /// A helper method to generate an Excel file with HR Codes and default passwords.
        /// </summary>
        private async Task<byte[]> GenerateUserReportExcel(List<(int HrCode, string Password)> createdUsers)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("New Users");

                // Add Headers
                worksheet.Cells[1, 1].Value = "HRCode";
                worksheet.Cells[1, 2].Value = "DefaultPassword";

                // Add Data
                for (int i = 0; i < createdUsers.Count; i++)
                {
                    worksheet.Cells[i + 2, 1].Value = createdUsers[i].HrCode;
                    worksheet.Cells[i + 2, 2].Value = createdUsers[i].Password;
                }

                // Auto-fit columns for readability
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                return await package.GetAsByteArrayAsync();
            }
        }

        [HttpGet]
        public async Task<IActionResult> DownloadSampleSheet()
        {
            // Set EPPlus license context
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("UserTemplate");

                // --- 1. Add Headers ---
                worksheet.Cells["A1"].Value = "HRCode";
                worksheet.Cells["B1"].Value = "Permissions";

                // Style Headers
                using (var range = worksheet.Cells["A1:B1"])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(221, 235, 247)); // Light blue
                }

                // --- 2. Add Sample Data ---
                // (I'm using sample data from your database example)
                worksheet.Cells["A2"].Value = 10012;
                worksheet.Cells["B2"].Value = "ManagersDashboard,Evaluations";

                worksheet.Cells["A3"].Value = 11087;
                worksheet.Cells["B3"].Value = "AdherenceScores,BioDatas,Employees,Evaluations";

                worksheet.Cells["A4"].Value = 10001;
                worksheet.Cells["B4"].Value = "Evaluations";

                // Set HRCode column to be treated as Text
                worksheet.Column(1).Style.Numberformat.Format = "@";

                // --- 3. Add Comments for Instructions ---
                worksheet.Cells["A1"].AddComment("The employee's unique HR Code.\nThis must exist in the Employees table.", "Admin");
                worksheet.Cells["B1"].AddComment("A comma-separated list of modules (Controller Names) the user can access.\ne.g., Evaluations,BioDatas", "Admin");

                // Auto-fit columns
                worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                // --- 4. Return the file ---
                var stream = new MemoryStream();
                await package.SaveAsAsync(stream);
                stream.Position = 0; // Rewind the stream

                return File(stream,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    "BulkUserTemplate.xlsx");
            }
        }

        /// <summary>
        /// Generates a cryptographically secure random password.
        /// </summary>
        /// <param name="length">The total length of the password (default is 12).</param>
        /// <returns>A random password string.</returns>
        private string GenerateRandomPassword(int length = 12)
        {
            // Define the character sets
            const string lower = "abcdefghijklmnopqrstuvwxyz";
            const string upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            const string number = "0123456789";
            const string symbols = "!@#$%^&*()_-+="; // A safe set of common symbols
            const string allChars = lower + upper + number + symbols;

            var password = new List<char>();

            // 1. Ensure at least one of each required type
            password.Add(lower[RandomNumberGenerator.GetInt32(lower.Length)]);
            password.Add(upper[RandomNumberGenerator.GetInt32(upper.Length)]);
            password.Add(number[RandomNumberGenerator.GetInt32(number.Length)]);
            password.Add(symbols[RandomNumberGenerator.GetInt32(symbols.Length)]);

            // 2. Fill the rest of the password length with random chars from the full set
            for (int i = password.Count; i < length; i++)
            {
                password.Add(allChars[RandomNumberGenerator.GetInt32(allChars.Length)]);
            }

            // 3. Shuffle the list to randomize the order of the characters
            var shuffledPassword = password.OrderBy(c => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray();

            return new string(shuffledPassword);
        }
    }
}

