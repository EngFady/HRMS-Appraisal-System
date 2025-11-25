using DocumentFormat.OpenXml.InkML;
using emp_demo5.Data;
using Microsoft.EntityFrameworkCore;

namespace emp_demo5.Services
{
    public class EmployeeService
    {


        private readonly ApplicationDbContext _context;
        public EmployeeService(ApplicationDbContext context)
        {
            _context = context;
        }   
        public async Task<List<string>> GetExistingDepartments()
        {
            return await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Department))
                .Select(e => e.Department)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

        }

        public async Task<List<string>> GetExistingTitles()
        {
            return await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Title))
                .Select(e => e.Title)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

        }


        public async Task<List<string>> GetExistingLevels()
        {
            return await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Level))
                .Select(e => e.Level)
                .Distinct()
                .OrderBy(l => l)
                .ToListAsync();

        }



        public async Task<List<string>> GetExistingUnits()
        {
            return await _context.Employees
                .Where(e => !string.IsNullOrEmpty(e.Unit))
                .Select(e => e.Unit)
                .Distinct()
                .OrderBy(u => u)
                .ToListAsync();

        }







    }
}
