using HallBooking.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HallBooking.Controllers
{
    public class HallController : Controller
    {
        private readonly HallContext _context;

        public HallController(HallContext context)
        {
            _context = context;
        }

        // GET: Hall - Public access, anyone can browse
        public async Task<IActionResult> Index(string searchLocation = "", string searchName = "", int page = 1, int pageSize = 10)
        {
            var query = _context.Halls
                .Include(h => h.Owner)
                .Include(h => h.HallImages)
                .Where(h => h.IsActive);

            if (!string.IsNullOrEmpty(searchLocation))
            {
                query = query.Where(h => h.Location.Contains(searchLocation));
            }

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(h => h.Name.Contains(searchName));
            }

			var totalCount = await query.CountAsync();
			if (page < 1) page = 1;
			if (pageSize < 1) pageSize = 10;

			var halls = await query
				.OrderByDescending(h => h.CreatedAt)
				.Skip((page - 1) * pageSize)
				.Take(pageSize)
				.ToListAsync();
			ViewBag.SearchLocation = searchLocation;
			ViewBag.SearchName = searchName;
			ViewBag.CurrentPage = page;
			ViewBag.PageSize = pageSize;
			ViewBag.HasNext = (page * pageSize) < totalCount;
			ViewBag.HasPrevious = page > 1;
			ViewBag.TotalCount = totalCount;
			return View(halls);
        }

        // GET: Hall/Details/5 - Public access
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return RedirectToAction(nameof(Index));
            }

            var hall = await _context.Halls
                .Include(h => h.Owner)
                .Include(h => h.HallImages)
                .Include(h => h.Bookings)
                .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);

            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found.";
                return RedirectToAction(nameof(Index));
            }

            return View(hall);
        }
    }
}

