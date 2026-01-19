using HallBooking.Context;
using HallBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using HallBooking.Models;

namespace HallBooking.Controllers
{
    [Authorize(Roles = "Customer")]
    public class BookingController : Controller
    {
        private readonly HallContext _context;

        public BookingController(HallContext context)
        {
            _context = context;
        }

        // GET: Booking/Create
        public async Task<IActionResult> Create(int? hallId)
        {
            if (hallId == null)
            {
                TempData["ExceptionMessage"] = "Hall ID is required.";
                return RedirectToAction("Index", "Hall");
            }

            var hall = await _context.Halls
                .FirstOrDefaultAsync(h => h.Id == hallId && h.IsActive);

            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found.";
                return RedirectToAction("Index", "Hall");
            }

            // Get future bookings (only those that haven't ended yet and are confirmed or pending)
            var now = DateTime.Now;
            var futureBookings = await _context.Bookings
                .Where(b => b.HallId == hallId 
                    && b.EndDate > now 
                    && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending))
                .OrderBy(b => b.StartDate)
                .ToListAsync();

            ViewBag.Hall = hall;
            ViewBag.FutureBookings = futureBookings;
            return View();
        }

        // POST: Booking/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("HallId,StartDate,EndDate")] Booking booking)
        {
            if (ModelState.IsValid)
            {
                if (booking.StartDate >= booking.EndDate)
                {
                    TempData["ExceptionMessage"] = "End date must be after start date.";
                    return RedirectToAction("Create", new { hallId = booking.HallId });
                }

                if (booking.StartDate < DateTime.Now)
                {
                    TempData["ExceptionMessage"] = "Start date cannot be in the past.";
                    return RedirectToAction("Create", new { hallId = booking.HallId });
                }

                var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(idClaim, out var userId))
                {
                    return Challenge();
                }
                var hall = await _context.Halls
                    .FirstOrDefaultAsync(h => h.Id == booking.HallId && h.IsActive);

                if (hall == null)
                {
                    TempData["ExceptionMessage"] = "Hall not found.";
                    return RedirectToAction("Index", "Hall");
                }

                // Check for overlapping bookings (only confirmed or pending bookings)
                var existingBookings = await _context.Bookings
                    .Where(b => b.HallId == booking.HallId 
                        && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending))
                    .ToListAsync();

                var hasOverlap = existingBookings.Any(b =>
                    (booking.StartDate >= b.StartDate && booking.StartDate < b.EndDate) ||
                    (booking.EndDate > b.StartDate && booking.EndDate <= b.EndDate) ||
                    (booking.StartDate <= b.StartDate && booking.EndDate >= b.EndDate));

                if (hasOverlap)
                {
                    TempData["ExceptionMessage"] = "This hall is already booked for the selected time period.";
                    return RedirectToAction("Create", new { hallId = booking.HallId });
                }

                booking.CustomerId = userId;
                booking.Status = BookingStatus.Pending;
                booking.CreatedAt = DateTime.Now;

                _context.Bookings.Add(booking);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Booking request submitted successfully. Waiting for approval.";
                return RedirectToAction(nameof(MyBookings));
            }

            var hallForView = await _context.Halls.FindAsync(booking.HallId);
            ViewBag.Hall = hallForView;
            return View(booking);
        }

        // GET: Booking/MyBookings
        public async Task<IActionResult> MyBookings(int page = 1, int pageSize = 10)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                return Challenge();
            }
            var baseQuery = _context.Bookings
                .Include(b => b.Hall)
                    .ThenInclude(h => h.Owner)
                .Include(b => b.Hall)
                    .ThenInclude(h => h.HallImages)
                .Where(b => b.CustomerId == userId)
                .AsQueryable();

            var totalCount = await baseQuery.CountAsync();
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            var bookings = await baseQuery
                .OrderByDescending(b => b.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.HasNext = (page * pageSize) < totalCount;
            ViewBag.HasPrevious = page > 1;
            ViewBag.TotalCount = totalCount;

            // Map payments by booking id for display
            var bookingIds = bookings.Select(b => b.Id).ToList();
            var payments = await _context.Payments
                .Where(p => bookingIds.Contains(p.BookingId))
                .ToListAsync();
            ViewBag.PaymentsByBooking = payments
                .GroupBy(p => p.BookingId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.CreatedAt).First());

            return View(bookings);
        }

        // GET: Booking/Gateway/5 - Show dummy gateway UI
        [HttpGet]
        public async Task<IActionResult> Gateway(int id)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                return Challenge();
            }
            var booking = await _context.Bookings
                .Include(b => b.Hall)
                .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == userId);
            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(MyBookings));
            }
            if (booking.Status != BookingStatus.Confirmed)
            {
                TempData["WarningMessage"] = "Payment allowed only for confirmed bookings.";
                return RedirectToAction(nameof(MyBookings));
            }
            // Compute amount based on duration
            var hours = (decimal)(booking.EndDate - booking.StartDate).TotalHours;
            if (hours < 0) hours = 0;
            var rate = booking.Hall?.PricePerHour ?? 0;
            ViewBag.Amount = Math.Round(rate * hours, 2);
            ViewBag.Rate = rate;
            ViewBag.Hours = Math.Round(hours, 2);
            ViewBag.Booking = booking;
            return View();
        }

        // POST: Booking/GatewayPay/5 - Confirm dummy payment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GatewayPay(int id)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                return Challenge();
            }
            var booking = await _context.Bookings
                .Include(b => b.Hall)
                .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == userId);
            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(MyBookings));
            }
            if (booking.Status != BookingStatus.Confirmed)
            {
                TempData["WarningMessage"] = "Payment allowed only for confirmed bookings.";
                return RedirectToAction(nameof(MyBookings));
            }

            var hours = (decimal)(booking.EndDate - booking.StartDate).TotalHours;
            if (hours < 0) hours = 0;
            var rate = booking.Hall?.PricePerHour ?? 0;
            var amount = Math.Round(rate * hours, 2);

            var payment = new Payment
            {
                BookingId = booking.Id,
                Amount = amount,
                Method = PaymentMethod.Gateway,
                Status = PaymentStatus.Paid,
                Reference = $"GATEWAY-{Guid.NewGuid().ToString().Substring(0,8).ToUpper()}"
            };
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Payment successful (dummy).";
            return RedirectToAction(nameof(MyBookings));
        }

        // POST: Booking/ChooseCash/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChooseCash(int id)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                return Challenge();
            }
            var booking = await _context.Bookings
                .Include(b => b.Hall)
                .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == userId);
            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(MyBookings));
            }
            if (booking.Status != BookingStatus.Confirmed)
            {
                TempData["WarningMessage"] = "Payment selection allowed only for confirmed bookings.";
                return RedirectToAction(nameof(MyBookings));
            }

            var hours = (decimal)(booking.EndDate - booking.StartDate).TotalHours;
            if (hours < 0) hours = 0;
            var rate = booking.Hall?.PricePerHour ?? 0;
            var amount = Math.Round(rate * hours, 2);

            var payment = new Payment
            {
                BookingId = booking.Id,
                Amount = amount,
                Method = PaymentMethod.Cash,
                Status = PaymentStatus.Pending,
            };
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Cash on delivery selected. Please pay at venue.";
            return RedirectToAction(nameof(MyBookings));
        }

        // POST: Booking/Cancel/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                return Challenge();
            }
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == id && b.CustomerId == userId);

            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(MyBookings));
            }

            if (booking.Status == BookingStatus.Cancelled || booking.Status == BookingStatus.Completed)
            {
                TempData["WarningMessage"] = "This booking cannot be cancelled.";
                return RedirectToAction(nameof(MyBookings));
            }

            booking.Status = BookingStatus.Cancelled;
            booking.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Booking cancelled successfully.";
            return RedirectToAction(nameof(MyBookings));
        }
    }
}

