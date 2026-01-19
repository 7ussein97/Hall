using HallBooking.Context;
using HallBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HallBooking.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly HallContext _context;
        private readonly IWebHostEnvironment _hostEnvironment;

        public AdminController(HallContext context, IWebHostEnvironment hostEnvironment)
        {
            _context = context;
            _hostEnvironment = hostEnvironment;
        }

        // GET: Admin/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var totalHalls = await _context.Halls.CountAsync();
            var activeHalls = await _context.Halls.CountAsync(h => h.IsActive);
            var totalUsers = await _context.Users.CountAsync();
            var totalBookings = await _context.Bookings.CountAsync();
            var pendingBookings = await _context.Bookings.CountAsync(b => b.Status == BookingStatus.Pending);

            ViewBag.TotalHalls = totalHalls;
            ViewBag.ActiveHalls = activeHalls;
            ViewBag.TotalUsers = totalUsers;
            ViewBag.TotalBookings = totalBookings;
            ViewBag.PendingBookings = pendingBookings;

            return View();
        }

        // GET: Admin/ManageHalls
        public async Task<IActionResult> ManageHalls(string searchName = "", string searchLocation = "")
        {
            var query = _context.Halls
                .Include(h => h.Owner)
                .Include(h => h.HallImages)
                .Include(h => h.Bookings)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(h => h.Name.Contains(searchName));
            }

            if (!string.IsNullOrEmpty(searchLocation))
            {
                query = query.Where(h => h.Location.Contains(searchLocation));
            }

            var halls = await query.OrderByDescending(h => h.CreatedAt).ToListAsync();
            ViewBag.SearchName = searchName;
            ViewBag.SearchLocation = searchLocation;
            return View(halls);
        }

        // POST: Admin/ApproveHall/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveHall(int id)
        {
            var hall = await _context.Halls.FindAsync(id);
            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found.";
                return RedirectToAction(nameof(ManageHalls));
            }

            hall.IsActive = true;
            hall.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Hall approved and activated successfully.";
            return RedirectToAction(nameof(ManageHalls));
        }

        // POST: Admin/RejectHall/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectHall(int id)
        {
            var hall = await _context.Halls
                .Include(h => h.HallImages)
                .Include(h => h.Bookings)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found.";
                return RedirectToAction(nameof(ManageHalls));
            }

            // Block if pending bookings or pending payments
            var hallBookingIds = hall.Bookings?.Select(b => b.Id).ToList() ?? new List<int>();
            var hasPendingBooking = hall.Bookings != null && hall.Bookings.Any(b => b.Status == BookingStatus.Pending);
            var hasPendingPayment = await _context.Payments.AnyAsync(p => hallBookingIds.Contains(p.BookingId) && p.Status == PaymentStatus.Pending);

            if (hasPendingBooking || hasPendingPayment)
            {
                TempData["WarningMessage"] = "Cannot delete hall with pending bookings or payments.";
                return RedirectToAction(nameof(ManageHalls));
            }

            // Soft delete: mark inactive and keep assets
            hall.IsActive = false;
            hall.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Hall rejected and deactivated successfully.";
            return RedirectToAction(nameof(ManageHalls));
        }

        // POST: Admin/ToggleHallStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleHallStatus(int id)
        {
            var hall = await _context.Halls.FindAsync(id);
            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found.";
                return RedirectToAction(nameof(ManageHalls));
            }

            hall.IsActive = !hall.IsActive;
            hall.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Hall {(hall.IsActive ? "activated" : "deactivated")} successfully.";
            return RedirectToAction(nameof(ManageHalls));
        }

        // GET: Admin/ManageUsers
        public async Task<IActionResult> ManageUsers(string searchName = "", string searchEmail = "", int page = 1, int pageSize = 10)
        {
            var query = _context.Users
                .Where(u => u.IsActive)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(u => u.Name.Contains(searchName));
            }

            if (!string.IsNullOrEmpty(searchEmail))
            {
                query = query.Where(u => u.Email.Contains(searchEmail));
            }

            var totalCount = await query.CountAsync();
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            var users = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.SearchName = searchName;
            ViewBag.SearchEmail = searchEmail;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.HasNext = (page * pageSize) < totalCount;
            ViewBag.HasPrevious = page > 1;
            ViewBag.TotalCount = totalCount;
            return View(users);
        }

        // POST: Admin/ToggleUserStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                TempData["ExceptionMessage"] = "User not found.";
                return RedirectToAction(nameof(ManageUsers));
            }

            user.IsActive = !user.IsActive;
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"User {(user.IsActive ? "activated" : "deactivated")} successfully.";
            return RedirectToAction(nameof(ManageUsers));
        }

        // POST: Admin/ChangeUserRole/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeUserRole(int id, string newRole)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                TempData["ExceptionMessage"] = "User not found.";
                return RedirectToAction(nameof(ManageUsers));
            }

            var validRoles = new[] { "Customer", "Consumer", "Admin" };
            if (!validRoles.Contains(newRole))
            {
                TempData["ExceptionMessage"] = "Invalid role selected.";
                return RedirectToAction(nameof(ManageUsers));
            }

            user.Role = newRole;
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"User role changed to {newRole} successfully.";
            return RedirectToAction(nameof(ManageUsers));
        }

        // POST: Admin/DeleteUser/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users
                .Include(u => u.Halls)
                .Include(u => u.Bookings)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
            {
                TempData["ExceptionMessage"] = "User not found.";
                return RedirectToAction(nameof(ManageUsers));
            }

            if (string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["WarningMessage"] = "Admin users cannot be deleted.";
                return RedirectToAction(nameof(ManageUsers));
            }

            // Prevent hard delete if user has related data
            if ((user.Halls != null && user.Halls.Any()) || (user.Bookings != null && user.Bookings.Any()))
            {
                TempData["WarningMessage"] = "Cannot delete user with related halls or bookings. Deactivate instead.";
                return RedirectToAction(nameof(ManageUsers));
            }

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "User deleted successfully.";
            return RedirectToAction(nameof(ManageUsers));
        }

        // GET: Admin/AllBookings
        public async Task<IActionResult> AllBookings()
        {
            var bookings = await _context.Bookings
                .Include(b => b.Hall)
                    .ThenInclude(h => h.Owner)
                .Include(b => b.Customer)
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();

            return View(bookings);
        }

        // POST: Admin/UpdateBookingStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBookingStatus(int id, BookingStatus status)
        {
            var booking = await _context.Bookings.FindAsync(id);
            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(AllBookings));
            }

            booking.Status = status;
            booking.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Booking status updated successfully.";
            return RedirectToAction(nameof(AllBookings));
        }
    }
}

