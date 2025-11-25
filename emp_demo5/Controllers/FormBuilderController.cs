// FormBuilderController.cs

using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace emp_demo5.Controllers
{
    [Authorize(Policy = "HasControllerAccess")]
    public class FormBuilderController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FormBuilderController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null)
            {
                return Forbid();
            }

            ViewBag.IsAdmin = currentUser.IsAdmin;
            ViewBag.CurrentUserHrCode = currentUserHrCode;

            return View();
        }

        // New UpdateForm action
        public async Task<IActionResult> UpdateForm()
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null)
            {
                return Forbid();
            }

            ViewBag.IsAdmin = currentUser.IsAdmin;
            ViewBag.CurrentUserHrCode = currentUserHrCode;

            return View();
        }

        #region Filter Data Endpoints

        [HttpGet]
        public async Task<JsonResult> GetDepartments()
        {
            var departments = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();
            return Json(departments);
        }

        [HttpGet]
        public async Task<JsonResult> GetTitles()
        {
            var titles = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Title))
                .Select(e => e.Title)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();
            return Json(titles);
        }

        [HttpGet]
        public async Task<JsonResult> GetLevels()
        {
            var levels = await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Level))
                .Select(e => e.Level)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();
            return Json(levels);
        }

        [HttpGet]
        public async Task<JsonResult> GetCompetencies()
        {
            var competencies = await _context.Questions
               .Where(q => !string.IsNullOrEmpty(q.Competency))
               .Select(q => q.Competency)
               .Distinct()
               .OrderBy(c => c)
               .ToListAsync();
            return Json(competencies);
        }

        [HttpGet]
        public async Task<JsonResult> GetTags(string contentType)
        {
            if (contentType == "competency")
            {
                var tags = await _context.Questions
                    .Where(q => !string.IsNullOrEmpty(q.Tag))
                    .Select(q => q.Tag)
                    .Distinct()
                    .OrderBy(t => t)
                    .ToListAsync();
                return Json(tags);
            }
            var kpiTags = await _context.Kpis
                .Where(k => !string.IsNullOrEmpty(k.Tag))
                .Select(k => k.Tag)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();
            return Json(kpiTags);
        }

        /// <summary>
        /// Gets filtered lists for dropdowns based on preceding selections.
        /// </summary>
        [HttpGet]
        public async Task<JsonResult> GetFilteredData(string? department, string? title, string? level)
        {
            // --- Base queries ---
            var employeeQuery = _context.Employees.AsQueryable();
            var questionQuery = _context.Questions.AsQueryable();

            // --- Apply filters based on input ---
            if (!string.IsNullOrEmpty(department))
            {
                employeeQuery = employeeQuery.Where(e => e.Department == department);
                questionQuery = questionQuery.Where(q => q.Department == department);
            }
            if (!string.IsNullOrEmpty(title))
            {
                employeeQuery = employeeQuery.Where(e => e.Title == title);
                questionQuery = questionQuery.Where(q => q.Title == title);
            }
            if (!string.IsNullOrEmpty(level))
            {
                // Level only applies to employees and questions for further filtering
                employeeQuery = employeeQuery.Where(e => e.Level == level);
                questionQuery = questionQuery.Where(q => q.Level == level);
            }

            // --- Fetch distinct values after filtering ---
            var titles = await employeeQuery
                .Where(e => !string.IsNullOrEmpty(e.Title))
                .Select(e => e.Title!)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            var levels = await employeeQuery
                .Where(e => !string.IsNullOrEmpty(e.Level))
                .Select(e => e.Level!)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();

            var competencies = await questionQuery
                .Where(q => !string.IsNullOrEmpty(q.Competency))
                .Select(q => q.Competency)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            return Json(new FilterDataResponse
            {
                Titles = titles,
                Levels = levels,
                Competencies = competencies
            });
        }

        #endregion

        #region Search Endpoints

        [HttpGet]
        public async Task<JsonResult> SearchEmployee(string term)
        {
            if (string.IsNullOrEmpty(term) || term.Length < 2) return Json(new List<object>());

            // Create an uppercase version of the search term
            string upperTerm = term.ToUpper();

            var employees = await _context.Employees
                // Compare the uppercase FullName to the uppercase search term
                .Where(e => e.FullName.ToUpper().Contains(upperTerm) || e.HrCode.ToString().Contains(term))
                .Select(e => new {
                    hrCode = e.HrCode,
                    name = e.FullName,
                    department = e.Department,
                    title = e.Title,
                    level = e.Level
                })
                .Take(10)
                .ToListAsync();

            return Json(employees);
        }

        [HttpPost]
        public async Task<JsonResult> GetTargetedEmployees([FromBody] EmployeeFilterRequest request)
        {
            var query = _context.Employees.AsQueryable();

            if (request.TargetType == "criteria")
            {
                if (!string.IsNullOrEmpty(request.Department)) query = query.Where(e => e.Department == request.Department);
                if (!string.IsNullOrEmpty(request.Title)) query = query.Where(e => e.Title == request.Title);
                if (!string.IsNullOrEmpty(request.Level)) query = query.Where(e => e.Level == request.Level);
            }
            else if (request.TargetType == "custom" && request.SelectedHrCodes != null && request.SelectedHrCodes.Any())
            {
                query = query.Where(e => request.SelectedHrCodes.Contains(e.HrCode));
            }
            else
            {
                return Json(new List<object>()); // Return empty if no valid criteria
            }

            var employees = await query
                .Select(e => new {
                    hrCode = e.HrCode,
                    name = e.FullName,
                    department = e.Department,
                    title = e.Title,
                    level = e.Level
                })
                .ToListAsync();

            return Json(employees);
        }

        [HttpGet]
        public async Task<JsonResult> SearchCompetencyQuestions(string? department, string? title, string? level, string? competency, string? tag, string? searchTerm)
        {
            var query = _context.Questions.AsQueryable();

            if (!string.IsNullOrEmpty(department)) query = query.Where(q => q.Department == department);
            if (!string.IsNullOrEmpty(title)) query = query.Where(q => q.Title == title);
            if (!string.IsNullOrEmpty(level)) query = query.Where(q => q.Level == level);
            if (!string.IsNullOrEmpty(competency)) query = query.Where(q => q.Competency == competency);
            if (!string.IsNullOrEmpty(tag)) query = query.Where(q => q.Tag == tag);
            if (!string.IsNullOrEmpty(searchTerm)) query = query.Where(q => q.Definition.Contains(searchTerm) || q.Competency.Contains(searchTerm));

            var questions = await query
                .Select(q => new {
                    id = q.Id,
                    definitionId = q.DefinitionId,
                    competency = q.Competency,
                    definition = q.Definition,
                    level = q.Level,
                    department = q.Department,
                    title = q.Title,
                    tag = q.Tag
                })
                .Take(50).ToListAsync();

            return Json(questions);
        }

        [HttpGet]
        public async Task<JsonResult> SearchKpiItems(string? department, string? title, string? tag, string? searchTerm)
        {
            var query = _context.Kpis.AsQueryable();

            if (!string.IsNullOrEmpty(department)) query = query.Where(k => k.Department == department);
            if (!string.IsNullOrEmpty(title)) query = query.Where(k => k.Title == title);
            if (!string.IsNullOrEmpty(tag)) query = query.Where(k => k.Tag == tag);
            if (!string.IsNullOrEmpty(searchTerm)) query = query.Where(k => k.Kbis.Contains(searchTerm));

            var kpis = await query
                .Select(k => new {
                    id = k.Id,
                    kpiId = k.KpiId,
                    kbis = k.Kbis,
                    department = k.Department,
                    title = k.Title,
                    tag = k.Tag,
                    minUnAcceptable = k.MinUnAcceptable,
                    maxUnAcceptable = k.MaxUnAcceptable,
                    minAcceptable = k.MinAcceptable,
                    maxAcceptable = k.MaxAcceptable,
                    minGood = k.MinGood,
                    maxGood = k.MaxGood,
                    minVGood = k.MinVGood,
                    maxVGood = k.MaxVGood,
                    minOutStanding = k.MinOutStanding,
                    maxOutStanding = k.MaxOutStanding
                })
                .Take(50).ToListAsync();

            return Json(kpis);
        }

        #endregion

        #region Update Form Endpoints

        [HttpGet]
        public async Task<JsonResult> GetEmployeeExistingForms(int hrCode)
        {
            if (hrCode <= 0) return Json(new { success = false, error = "Invalid HR Code" });

            try
            {
                var employee = await _context.Employees
                    .Where(e => e.HrCode == hrCode)
                    .Select(e => new {
                        hrCode = e.HrCode,
                        name = e.FullName,
                        department = e.Department,
                        title = e.Title,
                        level = e.Level
                    })
                    .FirstOrDefaultAsync();

                if (employee == null)
                {
                    return Json(new { success = false, error = "Employee not found" });
                }

                // --- Query 1: For 'Forms' table (Competencies) ---
                var competencyForms = await _context.Forms
                    .Where(f => f.EmployeeHrCode == hrCode)
                    .Include(f => f.Question)
                    .Select(f => new ExistingFormItem
                    {
                        Id = f.Id,
                        FormName = f.FormName ?? "N/A",
                        FormIdentifier = f.FormIdentifier ?? 0,
                        ItemType = "Competency",
                        Source = "Form",
                        Definition = f.Question != null ? f.Question.Definition : "Question not found",
                        Competency = f.Competency,
                        Score = f.Score,
                        Department = f.DepartmentName,
                        Title = f.Title,
                        Level = f.Level
                    })
                    .ToListAsync();

                // --- Query 2: For 'KpiForms' table (KPIs) ---
                var kpiForms = await _context.KpiForms
                    .Where(kf => kf.EmployeeHrCode == hrCode)
                    .Include(kf => kf.Kpi)
                    .Select(kf => new ExistingFormItem
                    {
                        Id = kf.Id,
                        FormName = kf.FormName ?? "N/A",
                        FormIdentifier = kf.KpiFormIdentifier ?? 0,
                        ItemType = "KPI",
                        Source = "KpiForm",
                        KpiText = kf.Kpi != null ? kf.Kpi.Kbis : "KPI not found",
                        Department = kf.DepartmentName,
                        Title = kf.Title,
                        // THIS IS THE CRITICAL FIX: Populate all score fields from the KpiForm entity
                        MinUnAcceptable = kf.MinUnAcceptable,
                        MaxUnAcceptable = kf.MaxUnAcceptable,
                        MinAcceptable = kf.MinAcceptable,
                        MaxAcceptable = kf.MaxAcceptable,
                        MinGood = kf.MinGood,
                        MaxGood = kf.MaxGood,
                        MinVGood = kf.MinVGood,
                        MaxVGood = kf.MaxVGood,
                        MinOutStanding = kf.MinOutStanding,
                        MaxOutStanding = kf.MaxOutStanding
                    })
                    .ToListAsync();

                // --- Query 3: For 'FormAssignments' table ---
                var assignments = await _context.FormAssignments
                    .Where(fa => fa.EmployeeHrCode == hrCode)
                    .Include(fa => fa.Question)
                    .Include(fa => fa.Kpi)
                    .Select(fa => new ExistingFormItem
                    {
                        Id = fa.Id,
                        FormName = "Assigned Form",
                        FormIdentifier = fa.FormIdentifier,
                        ItemType = fa.QuestionId.HasValue ? "Competency" : "KPI",
                        Source = "Assignment",
                        Definition = fa.QuestionId.HasValue ? fa.Question.Definition : (fa.KpiId.HasValue ? fa.Kpi.Kbis : "N/A"),
                        Score = fa.QuestionId.HasValue ? fa.MaxScore ?? 0 : 0, // Score for competencies
                        MaxOutStanding = fa.KpiId.HasValue ? fa.MaxScore : null, // MaxOutStanding for KPIs from MaxScore
                        Department = fa.Question != null ? fa.Question.Department : (fa.Kpi != null ? fa.Kpi.Department : ""),
                        Title = fa.Question != null ? fa.Question.Title : (fa.Kpi != null ? fa.Kpi.Title : ""),
                        Level = fa.Question != null ? fa.Question.Level : ""
                    })
                    .ToListAsync();

                // --- Combine all three lists ---
                var allForms = competencyForms
                    .Concat(kpiForms)
                    .Concat(assignments)
                    .GroupBy(f => new { f.FormName, f.FormIdentifier })
                    .Select(g => new
                    {
                        formName = g.Key.FormName,
                        formIdentifier = g.Key.FormIdentifier,
                        items = g.ToList()
                    })
                    .OrderBy(f => f.formName)
                    .ToList();

                return Json(new
                {
                    success = true,
                    employee = employee,
                    forms = allForms
                });
            }
            catch (Exception)
            {
                // In a real application, you should log the exception
                return Json(new { success = false, error = "An unexpected error occurred while fetching the forms." });
            }
        }


        /// <summary>
        /// Updates the score for a single, existing competency form item from any source.
        /// </summary>
        [HttpPost]
        public async Task<JsonResult> UpdateCompetencyScore([FromBody] UpdateScoreRequest request)
        {
            // Validate the incoming data
            if (request.FormId <= 0 || request.NewScore < 0 || string.IsNullOrEmpty(request.Source))
            {
                return Json(new { success = false, error = "Invalid data provided." });
            }

            try
            {
                // Check the source to determine which table to update
                if (request.Source == "Form")
                {
                    var formItem = await _context.Forms.FindAsync(request.FormId);
                    if (formItem == null)
                    {
                        return Json(new { success = false, error = "Form item not found in 'Forms'." });
                    }
                    formItem.Score = request.NewScore;
                }
                else if (request.Source == "Assignment")
                {
                    var assignmentItem = await _context.FormAssignments.FindAsync(request.FormId);
                    if (assignmentItem == null)
                    {
                        return Json(new { success = false, error = "Form item not found in 'Assignments'." });
                    }
                    // In the FormAssignment table, the score is stored in the 'MaxScore' column
                    assignmentItem.MaxScore = request.NewScore;
                }
                else
                {
                    // Handle an unknown source as an error
                    return Json(new { success = false, error = $"Unknown form item source: {request.Source}" });
                }

                // Save the changes to the database
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Score updated successfully." });
            }
            catch (Exception ex)
            {
                // Handle any unexpected database errors
                return Json(new { success = false, error = ex.Message });
            }
        }


        [HttpPost]
        public async Task<JsonResult> RemoveFormItems([FromBody] RemoveFormItemsRequest request)
        {
            if (request.ItemsToRemove == null || !request.ItemsToRemove.Any())
            {
                return Json(new { success = false, error = "No items to remove" });
            }

            try
            {
                var competencyIds = request.ItemsToRemove
                    .Where(item => item.ItemType == "Competency")
                    .Select(item => item.Id)
                    .ToList();

                var kpiIds = request.ItemsToRemove
                    .Where(item => item.ItemType == "KPI")
                    .Select(item => item.Id)
                    .ToList();

                if (competencyIds.Any())
                {
                    var competencyFormsToRemove = await _context.Forms
                        .Where(f => competencyIds.Contains(f.Id))
                        .ToListAsync();
                    _context.Forms.RemoveRange(competencyFormsToRemove);
                }

                if (kpiIds.Any())
                {
                    var kpiFormsToRemove = await _context.KpiForms
                        .Where(kf => kpiIds.Contains(kf.Id))
                        .ToListAsync();
                    _context.KpiForms.RemoveRange(kpiFormsToRemove);
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Successfully removed {request.ItemsToRemove.Count} item(s)" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        [HttpPost]
        public async Task<JsonResult> AddFormItems([FromBody] AddFormItemsRequest request)
        {
            if (request.HrCode <= 0)
            {
                return Json(new { success = false, error = "Invalid HR Code" });
            }

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return Json(new { success = false, error = "Unauthorized" });
            }

            try
            {
                int? competencyFormIdentifier = await _context.Forms
                    .Where(f => f.EmployeeHrCode == request.HrCode)
                    .MaxAsync(f => (int?)f.FormIdentifier);

                int? kpiFormIdentifier = await _context.KpiForms
                    .Where(kf => kf.EmployeeHrCode == request.HrCode)
                    .MaxAsync(kf => (int?)kf.KpiFormIdentifier);

                if (competencyFormIdentifier == null)
                    competencyFormIdentifier = (await _context.Forms.MaxAsync(f => (int?)f.FormIdentifier) ?? 0) + 1;

                if (kpiFormIdentifier == null)
                    kpiFormIdentifier = (await _context.KpiForms.MaxAsync(f => (int?)f.KpiFormIdentifier) ?? 0) + 1;

                foreach (var competency in request.CompetencyQuestions)
                {
                    var form = new Form
                    {
                        FormName = request.FormName,
                        EmployeeHrCode = request.HrCode,
                        DepartmentName = competency.Department,
                        Title = competency.Title,
                        Level = competency.Level,
                        DefinitionId = competency.DefinitionId,
                        EvaluationHrCode = currentUserHrCode,
                        Score = competency.Score,
                        FormIdentifier = competencyFormIdentifier,
                        Section = "Competency",
                        Competency = competency.Competency,
                        Tag = competency.Tag
                    };
                    _context.Forms.Add(form);
                }

                foreach (var kpi in request.KpiItems)
                {
                    var kpiForm = new KpiForm
                    {
                        FormName = request.FormName,
                        EmployeeHrCode = request.HrCode,
                        DepartmentName = kpi.Department,
                        Title = kpi.Title,
                        Section = "KPI",
                        KpiText = kpi.Kbis,
                        KpiId = kpi.KpiId,
                        Tag = kpi.Tag,
                        EvaluationHrCode = currentUserHrCode,
                        MinUnAcceptable = kpi.MinUnAcceptable,
                        MaxUnAcceptable = kpi.MaxUnAcceptable,
                        MinAcceptable = kpi.MinAcceptable,
                        MaxAcceptable = kpi.MaxAcceptable,
                        MinGood = kpi.MinGood,
                        MaxGood = kpi.MaxGood,
                        MinVGood = kpi.MinVGood,
                        MaxVGood = kpi.MaxVGood,
                        MinOutStanding = kpi.MinOutStanding,
                        MaxOutStanding = kpi.MaxOutStanding,
                        KpiFormIdentifier = kpiFormIdentifier
                    };
                    _context.KpiForms.Add(kpiForm);
                }

                await _context.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    message = $"Successfully added {request.CompetencyQuestions.Count + request.KpiItems.Count} item(s)"
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

        #endregion

        [HttpPost]
        public async Task<JsonResult> CreateForm([FromBody] FormCreationRequest request)
        {
            if (!ModelState.IsValid) return Json(new { success = false, error = "Invalid data." });

            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return Json(new { success = false, error = "Unauthorized" });
            }

            try
            {
                int? formIdentifier = (await _context.Forms.MaxAsync(f => (int?)f.FormIdentifier) ?? 0) + 1;
                int? kpiFormIdentifier = (await _context.KpiForms.MaxAsync(f => (int?)f.KpiFormIdentifier) ?? 0) + 1;

                foreach (var employee in request.TargetEmployees)
                {
                    foreach (var competency in request.CompetencyQuestions)
                    {
                        var form = new Form
                        {
                            FormName = request.FormName,
                            EmployeeHrCode = employee.HrCode,
                            DepartmentName = competency.Department,
                            Title = competency.Title,
                            Level = competency.Level,
                            DefinitionId = competency.DefinitionId,
                            EvaluationHrCode = currentUserHrCode,
                            Score = competency.Score,
                            FormIdentifier = formIdentifier,
                            Section = "Competency",
                            Competency = competency.Competency,
                            Tag = competency.Tag
                        };
                        _context.Forms.Add(form);
                    }

                    foreach (var kpi in request.KpiItems)
                    {
                        var kpiForm = new KpiForm
                        {
                            FormName = request.FormName,
                            EmployeeHrCode = employee.HrCode,
                            DepartmentName = kpi.Department,
                            Title = kpi.Title,
                            Section = "KPI",
                            KpiText = kpi.Kbis,
                            KpiId = kpi.KpiId,
                            Tag = kpi.Tag,
                            EvaluationHrCode = currentUserHrCode,
                            MinUnAcceptable = kpi.MinUnAcceptable,
                            MaxUnAcceptable = kpi.MaxUnAcceptable,
                            MinAcceptable = kpi.MinAcceptable,
                            MaxAcceptable = kpi.MaxAcceptable,
                            MinGood = kpi.MinGood,
                            MaxGood = kpi.MaxGood,
                            MinVGood = kpi.MinVGood,
                            MaxVGood = kpi.MaxVGood,
                            MinOutStanding = kpi.MinOutStanding,
                            MaxOutStanding = kpi.MaxOutStanding,
                            KpiFormIdentifier = kpiFormIdentifier
                        };
                        _context.KpiForms.Add(kpiForm);
                    }
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Successfully created forms for {request.TargetEmployees.Count} employee(s)." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }

            #region Update Form Endpoints

            
        public async Task<IActionResult> DeleteForm()
        {
            var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int currentUserHrCode))
            {
                return RedirectToAction("Login", "Account");
            }

            var currentUser = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.HRCode == currentUserHrCode);

            if (currentUser == null)
            {
                return Forbid();
            }

            ViewBag.IsAdmin = currentUser.IsAdmin;
            ViewBag.CurrentUserHrCode = currentUserHrCode;

            return View(); // This will look for DeleteForm.cshtml
        }

        // NEW ACTION: Handles the actual deletion of a form group
        [HttpPost]
        public async Task<JsonResult> DeleteFormGroup([FromBody] DeleteFormGroupRequest request)
        {
            if (request.HrCode <= 0 || request.FormIdentifier <= 0 || string.IsNullOrEmpty(request.FormName))
            {
                return Json(new { success = false, error = "Invalid request data." });
            }

            try
            {
                // 1. Delete from 'Forms' (Competencies)
                var formsToDelete = await _context.Forms
                    .Where(f => f.EmployeeHrCode == request.HrCode &&
                                f.FormIdentifier == request.FormIdentifier &&
                                f.FormName == request.FormName)
                    .ToListAsync();

                if (formsToDelete.Any())
                {
                    _context.Forms.RemoveRange(formsToDelete);
                }

                // 2. Delete from 'KpiForms'
                var kpiFormsToDelete = await _context.KpiForms
                    .Where(kf => kf.EmployeeHrCode == request.HrCode &&
                                 kf.KpiFormIdentifier == request.FormIdentifier &&
                                 kf.FormName == request.FormName)
                    .ToListAsync();

                if (kpiFormsToDelete.Any())
                {
                    _context.KpiForms.RemoveRange(kpiFormsToDelete);
                }

                // 3. Delete from 'FormAssignments'
                //    (FormName is not in this table, so we just use HrCode and Identifier)
                var assignmentsToDelete = await _context.FormAssignments
                    .Where(fa => fa.EmployeeHrCode == request.HrCode &&
                                 fa.FormIdentifier == request.FormIdentifier)
                    .ToListAsync();

                if (assignmentsToDelete.Any())
                {
                    _context.FormAssignments.RemoveRange(assignmentsToDelete);
                }

                int totalDeleted = formsToDelete.Count + kpiFormsToDelete.Count + assignmentsToDelete.Count;

                if (totalDeleted == 0)
                {
                    return Json(new { success = false, error = "No matching forms were found to delete." });
                }

                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Successfully deleted form '{request.FormName}' and all {totalDeleted} associated items." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = $"An error occurred: {ex.Message}" });
            }
        }

        #endregion
    }
}

    #region Request DTOs

    public class EmployeeFilterRequest
    {
        public string TargetType { get; set; } = "";
        public string? Department { get; set; }
        public string? Title { get; set; }
        public string? Level { get; set; }
        public List<int>? SelectedHrCodes { get; set; }
    }



    public class DeleteFormGroupRequest
    {
        public int HrCode { get; set; }
        public int FormIdentifier { get; set; }
        public string FormName { get; set; }
    }
    public class FormCreationRequest
    {
        public string FormName { get; set; } = "";
        public List<TargetEmployee> TargetEmployees { get; set; } = new();
        public List<CompetencyQuestion> CompetencyQuestions { get; set; } = new();
        public List<KpiItem> KpiItems { get; set; } = new();
    }

    public class TargetEmployee
    {
        public int HrCode { get; set; }
    }

    public class CompetencyQuestion
    {
        public int Id { get; set; }
        public int DefinitionId { get; set; }
        public string Competency { get; set; } = "";
        public string Definition { get; set; } = "";
        public string Level { get; set; } = "";
        public string Department { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Tag { get; set; }
        public int Score { get; set; }
    }

    public class KpiItem
    {
        public int Id { get; set; }
        public int KpiId { get; set; }
        public string Kbis { get; set; } = "";
        public string Department { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Tag { get; set; }
        public int MinUnAcceptable { get; set; }
        public int MaxUnAcceptable { get; set; }
        public int MinAcceptable { get; set; }
        public int MaxAcceptable { get; set; }
        public int MinGood { get; set; }
        public int MaxGood { get; set; }
        public int MinVGood { get; set; }
        public int MaxVGood { get; set; }
        public int MinOutStanding { get; set; }
        public int MaxOutStanding { get; set; }
    }

    public class ExistingFormItem
    {
        public int Id { get; set; }
        public string FormName { get; set; } = "";
        public int FormIdentifier { get; set; }
        public string ItemType { get; set; } = "";
        public string Source { get; set; } = "";
        public int? DefinitionId { get; set; }
        public string Competency { get; set; } = "";
        public string Definition { get; set; } = "";
        public int Score { get; set; }
        public int? KpiId { get; set; }
        public string KpiText { get; set; } = "";
        public int? MinUnAcceptable { get; set; }
        public int? MaxUnAcceptable { get; set; }
        public int? MinAcceptable { get; set; }
        public int? MaxAcceptable { get; set; }
        public int? MinGood { get; set; }
        public int? MaxGood { get; set; }
        public int? MinVGood { get; set; }
        public int? MaxVGood { get; set; }
        public int? MinOutStanding { get; set; }
        public int? MaxOutStanding { get; set; }
        public string Department { get; set; } = "";
        public string Title { get; set; } = "";
        public string Level { get; set; } = "";
        public string Tag { get; set; } = "";
        public string Section { get; set; } = "";
    }

    public class RemoveFormItemsRequest
    {
        public List<FormItemToRemove> ItemsToRemove { get; set; } = new();
    }

    public class UpdateScoreRequest
    {
        public int FormId { get; set; }
        public int NewScore { get; set; }
        public string Source { get; set; } = "";
    }

    public class FormItemToRemove
    {
        public int Id { get; set; }
        public string ItemType { get; set; } = "";
    }

    public class AddFormItemsRequest
    {
        public int HrCode { get; set; }
        public string FormName { get; set; } = "";
        public List<CompetencyQuestion> CompetencyQuestions { get; set; } = new();
        public List<KpiItem> KpiItems { get; set; } = new();
    }

    /// <summary>
    /// DTO to send filtered data back to the client for cascading dropdowns.
    /// </summary>
    public class FilterDataResponse
    {
        public List<string> Titles { get; set; } = new();
        public List<string> Levels { get; set; } = new();
        public List<string> Competencies { get; set; } = new();
    }

    #endregion

