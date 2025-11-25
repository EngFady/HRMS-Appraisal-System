using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using emp_demo5.Data;
using emp_demo5.Models;

namespace emp_demo5.Controllers
{
    public class AdherencesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdherencesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Adherences
        public async Task<IActionResult> Index()
        {
            return View(await _context.Adherences.ToListAsync());
        }

        // GET: Adherences/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherence = await _context.Adherences
                .FirstOrDefaultAsync(m => m.Id == id);
            if (adherence == null)
            {
                return NotFound();
            }

            return View(adherence);
        }

        // GET: Adherences/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Adherences/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Section,QuestionText,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding")] Adherence adherence)
        {
            if (ModelState.IsValid)
            {
                _context.Add(adherence);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(adherence);
        }

        // GET: Adherences/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherence = await _context.Adherences.FindAsync(id);
            if (adherence == null)
            {
                return NotFound();
            }
            return View(adherence);
        }

        // POST: Adherences/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Section,QuestionText,MinUnAcceptable,MaxUnAcceptable,MinAcceptable,MaxAcceptable,MinGood,MaxGood,MinVGood,MaxVGood,MinOutStanding,MaxOutStanding")] Adherence adherence)
        {
            if (id != adherence.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(adherence);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!AdherenceExists(adherence.Id))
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
            return View(adherence);
        }

        // GET: Adherences/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var adherence = await _context.Adherences
                .FirstOrDefaultAsync(m => m.Id == id);
            if (adherence == null)
            {
                return NotFound();
            }

            return View(adherence);
        }

        // POST: Adherences/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var adherence = await _context.Adherences.FindAsync(id);
            if (adherence != null)
            {
                _context.Adherences.Remove(adherence);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool AdherenceExists(int id)
        {
            return _context.Adherences.Any(e => e.Id == id);
        }
    }
}
