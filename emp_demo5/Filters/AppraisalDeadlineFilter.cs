// Filters/AppraisalDeadlineFilter.cs
using emp_demo5.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System;
using System.Globalization;
using System.Threading.Tasks;

public class AppraisalDeadlineFilter : IAsyncResourceFilter
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<AppraisalDeadlineFilter> _logger;

    // Simple cache to avoid hitting the DB on every single request
    private static DateTime? _cachedDeadline;
    private static DateTime _cacheLastChecked = DateTime.MinValue;
    private static readonly object _cacheLock = new object();

    public AppraisalDeadlineFilter(ApplicationDbContext context, ILogger<AppraisalDeadlineFilter> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var controllerName = context.RouteData.Values["controller"]?.ToString();

        // These controllers are always accessible
        var excludedControllers = new[] { "Account", "Home", "Admin" };
        if (controllerName == null || Array.IndexOf(excludedControllers, controllerName) > -1)
        {
            await next();
            return;
        }

        // Admins are always exempt from the deadline
        if (context.HttpContext.User.IsInRole("Admin"))
        {
            await next();
            return;
        }

        // Get the deadline (with simple caching for 5 mins)
        DateTime deadline;
        DateTime now = DateTime.Now;

        lock (_cacheLock)
        {
            if (_cachedDeadline.HasValue && _cacheLastChecked.AddMinutes(5) > now)
            {
                deadline = _cachedDeadline.Value;
            }
            else
            {
                // Need to fetch from database
                deadline = DateTime.MinValue; // Temporary value
            }
        }

        // Fetch from database if cache is invalid
        if (deadline == DateTime.MinValue)
        {
            var setting = await _context.AppSettings
                                .AsNoTracking()
                                .FirstOrDefaultAsync(s => s.Key == "AppraisalDeadline");

            if (setting != null && DateTime.TryParse(setting.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedDate))
            {
                // Convert to local time for consistent comparison
                deadline = parsedDate.ToLocalTime();

                lock (_cacheLock)
                {
                    _cachedDeadline = deadline;
                    _cacheLastChecked = now;
                }

                _logger.LogInformation($"Appraisal deadline loaded from DB: {deadline:yyyy-MM-dd HH:mm:ss}");
            }
            else
            {
                // No deadline set. Default to "open" (a date far in the future).
                deadline = DateTime.MaxValue;

                lock (_cacheLock)
                {
                    _cachedDeadline = deadline;
                    _cacheLastChecked = now;
                }

                _logger.LogWarning("No appraisal deadline found in database. Defaulting to open access.");
            }
        }

        // The actual check - compare current local time with deadline
        _logger.LogDebug($"Checking deadline: Now={now:yyyy-MM-dd HH:mm:ss}, Deadline={deadline:yyyy-MM-dd HH:mm:ss}");

        if (now > deadline)
        {
            _logger.LogInformation($"Access blocked - Deadline passed. User: {context.HttpContext.User.Identity?.Name}, Controller: {controllerName}");
            // Deadline has passed. Redirect to a specific "Appraisal Closed" page.
            context.Result = new RedirectToActionResult("AppraisalClosed", "Home", null);
        }
        else
        {
            // Deadline has not passed. Proceed as normal.
            await next();
        }
    }
}