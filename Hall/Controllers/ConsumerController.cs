using HallBooking.Context;
using HallBooking.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using HallBooking.Models;
using System.Text.RegularExpressions;

namespace HallBooking.Controllers
{
    [Authorize(Roles = "Consumer")]
    public class ConsumerController : Controller
    {
        private readonly HallContext _context;
        private readonly IWebHostEnvironment _hostEnvironment;

        public ConsumerController(HallContext context, IWebHostEnvironment hostEnvironment)
        {
            _context = context;
            _hostEnvironment = hostEnvironment;
        }

        // GET: Consumer/Bookings
        public async Task<IActionResult> Bookings(string status = "All", int page = 1, int pageSize = 10)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

            var query = _context.Bookings
                .Include(b => b.Hall)
                    .ThenInclude(h => h.Owner)
                .Include(b => b.Customer)
                .Where(b => b.Hall.OwnerId == userId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (Enum.TryParse<BookingStatus>(status, true, out var parsed))
                {
                    query = query.Where(b => b.Status == parsed);
                }
            }

            var totalCount = await query.CountAsync();
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            var bookings = await query
                .OrderByDescending(b => b.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Status = status;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.HasNext = (page * pageSize) < totalCount;
            ViewBag.HasPrevious = page > 1;
            ViewBag.TotalCount = totalCount;

            var bookingIds = bookings.Select(b => b.Id).ToList();
            var payments = await _context.Payments
                .Where(p => bookingIds.Contains(p.BookingId))
                .ToListAsync();
            ViewBag.PaymentsForPage = payments;

            return View(bookings);
        }

        // POST: Consumer/Approve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var booking = await _context.Bookings
                .Include(b => b.Hall)
                .FirstOrDefaultAsync(b => b.Id == id && b.Hall.OwnerId == userId);

            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(Bookings));
            }

            if (booking.Status != BookingStatus.Pending)
            {
                TempData["WarningMessage"] = "Only pending bookings can be approved.";
                return RedirectToAction(nameof(Bookings));
            }

            booking.Status = BookingStatus.Confirmed;
            booking.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Booking approved. Waiting for payment selection by customer.";
            return RedirectToAction(nameof(Bookings));
        }

        // POST: Consumer/Decline/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Decline(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var booking = await _context.Bookings
                .Include(b => b.Hall)
                .FirstOrDefaultAsync(b => b.Id == id && b.Hall.OwnerId == userId);

            if (booking == null)
            {
                TempData["ExceptionMessage"] = "Booking not found.";
                return RedirectToAction(nameof(Bookings));
            }

            if (booking.Status != BookingStatus.Pending)
            {
                TempData["WarningMessage"] = "Only pending bookings can be declined.";
                return RedirectToAction(nameof(Bookings));
            }

            booking.Status = BookingStatus.Cancelled;
            booking.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Booking declined.";
            return RedirectToAction(nameof(Bookings));
        }

        // POST: Consumer/MarkCashPaid/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkCashPaid(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var payment = await _context.Payments
                .Include(p => p.Booking)
                .ThenInclude(b => b.Hall)
                .FirstOrDefaultAsync(p => p.Id == id && p.Method == PaymentMethod.Cash && p.Booking.Hall.OwnerId == userId);

            if (payment == null)
            {
                TempData["ExceptionMessage"] = "Payment not found.";
                return RedirectToAction(nameof(Bookings));
            }

            payment.Status = PaymentStatus.Paid;
            payment.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Payment marked as paid.";
            return RedirectToAction(nameof(Bookings));
        }

        // GET: Consumer/MyHalls
        public async Task<IActionResult> MyHalls()
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var halls = await _context.Halls
                .Include(h => h.HallImages)
                .Include(h => h.Bookings)
                .Where(h => h.OwnerId == userId)
                .OrderByDescending(h => h.CreatedAt)
                .ToListAsync();

            return View(halls);
        }

        // GET: Consumer/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Consumer/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description,Location,GoogleMapsUrl,PricePerHour,Capacity")] Hall hall, List<IFormFile> images)
        {
            if (ModelState.IsValid)
            {
                // Convert Google Maps share link to embed URL if needed
                if (!string.IsNullOrEmpty(hall.GoogleMapsUrl))
                {
                    hall.GoogleMapsUrl = await ConvertToEmbedUrlAsync(hall.GoogleMapsUrl);
                }

                var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
                hall.OwnerId = userId;
                hall.CreatedAt = DateTime.Now;
                hall.IsActive = false; // New halls need admin approval

                _context.Halls.Add(hall);
                await _context.SaveChangesAsync();

                // Handle image uploads
                if (images != null && images.Count > 0)
                {
                    await UploadHallImages(hall.Id, images);
                }

                TempData["SuccessMessage"] = "Hall created successfully. Waiting for admin approval.";
                return RedirectToAction(nameof(MyHalls));
            }
            return View(hall);
        }

        // GET: Consumer/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return RedirectToAction(nameof(MyHalls));
            }

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var hall = await _context.Halls
                .Include(h => h.HallImages)
                .FirstOrDefaultAsync(h => h.Id == id && h.OwnerId == userId);

            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found or you don't have permission to edit it.";
                return RedirectToAction(nameof(MyHalls));
            }

            return View(hall);
        }

        // POST: Consumer/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,Location,GoogleMapsUrl,PricePerHour,Capacity,OwnerId,CreatedAt")] Hall hall, List<IFormFile> newImages)
        {
            if (id != hall.Id)
            {
                return RedirectToAction(nameof(MyHalls));
            }

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            if (hall.OwnerId != userId)
            {
                TempData["ExceptionMessage"] = "You don't have permission to edit this hall.";
                return RedirectToAction(nameof(MyHalls));
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingHall = await _context.Halls.FindAsync(id);
                    if (existingHall == null)
                    {
                        TempData["ExceptionMessage"] = "Hall not found.";
                        return RedirectToAction(nameof(MyHalls));
                    }

                    // Convert Google Maps share link to embed URL if needed
                    if (!string.IsNullOrEmpty(hall.GoogleMapsUrl))
                    {
                        existingHall.GoogleMapsUrl = await ConvertToEmbedUrlAsync(hall.GoogleMapsUrl);
                    }
                    else
                    {
                        existingHall.GoogleMapsUrl = null;
                    }

                    existingHall.Name = hall.Name;
                    existingHall.Description = hall.Description;
                    existingHall.Location = hall.Location;
                    existingHall.PricePerHour = hall.PricePerHour;
                    existingHall.Capacity = hall.Capacity;
                    existingHall.UpdatedAt = DateTime.Now;

                    // Handle new image uploads
                    if (newImages != null && newImages.Count > 0)
                    {
                        await UploadHallImages(hall.Id, newImages);
                    }

                    _context.Update(existingHall);
                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Hall updated successfully.";
                    return RedirectToAction(nameof(MyHalls));
                }
                catch (DbUpdateConcurrencyException)
                {
                    TempData["ExceptionMessage"] = "An error occurred while updating the hall.";
                    return RedirectToAction(nameof(MyHalls));
                }
            }
            return View(hall);
        }

        // POST: Consumer/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var hall = await _context.Halls
                .Include(h => h.HallImages)
                .Include(h => h.Bookings)
                .FirstOrDefaultAsync(h => h.Id == id && h.OwnerId == userId);

            if (hall == null)
            {
                TempData["ExceptionMessage"] = "Hall not found or you don't have permission to delete it.";
                return RedirectToAction(nameof(MyHalls));
            }

            // Block deletion (soft) if there are pending bookings or pending payments
            var hallBookingIds = hall.Bookings?.Select(b => b.Id).ToList() ?? new List<int>();
            var hasPendingBooking = hall.Bookings != null && hall.Bookings.Any(b => b.Status == BookingStatus.Pending);
            var hasPendingPayment = await _context.Payments.AnyAsync(p => hallBookingIds.Contains(p.BookingId) && p.Status == PaymentStatus.Pending);

            if (hasPendingBooking || hasPendingPayment)
            {
                TempData["WarningMessage"] = "Cannot delete hall with pending bookings or payments.";
                return RedirectToAction(nameof(MyHalls));
            }

            // Soft delete: mark inactive
            hall.IsActive = false;
            hall.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Hall deactivated successfully.";
            return RedirectToAction(nameof(MyHalls));
        }

        // POST: Consumer/DeleteImage/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteImage(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            var image = await _context.HallImages
                .Include(i => i.Hall)
                .FirstOrDefaultAsync(i => i.Id == id && i.Hall.OwnerId == userId);

            if (image == null)
            {
                TempData["ExceptionMessage"] = "Image not found or you don't have permission to delete it.";
                return RedirectToAction(nameof(MyHalls));
            }

            var hallId = image.HallId;

            // Delete image from server
            var imagePath = Path.Combine(_hostEnvironment.WebRootPath, image.ImagePath.TrimStart('~', '/'));
            if (System.IO.File.Exists(imagePath))
            {
                System.IO.File.Delete(imagePath);
            }

            _context.HallImages.Remove(image);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Image deleted successfully.";
            return RedirectToAction(nameof(Edit), new { id = hallId });
        }

        private async Task UploadHallImages(int hallId, List<IFormFile> images)
        {
            var uploadPath = Path.Combine(_hostEnvironment.WebRootPath, "Image", "halls");
            if (!Directory.Exists(uploadPath))
            {
                Directory.CreateDirectory(uploadPath);
            }

            foreach (var image in images)
            {
                if (image != null && image.Length > 0)
                {
                    var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };
                    var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
                    
                    if (!allowedExtensions.Contains(extension))
                    {
                        continue;
                    }

                    var uniqueFileName = $"{hallId}_{Guid.NewGuid()}{extension}";
                    var filePath = Path.Combine(uploadPath, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await image.CopyToAsync(fileStream);
                    }

                    var hallImage = new HallImage
                    {
                        HallId = hallId,
                        ImagePath = $"Image/halls/{uniqueFileName}"
                    };

                    _context.HallImages.Add(hallImage);
                }
            }

            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Converts various Google Maps URL formats to embed URL format
        /// Handles: maps.app.goo.gl, goo.gl/maps, maps.google.com links
        /// </summary>
        private async Task<string?> ConvertToEmbedUrlAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return null;

            url = url.Trim();

            // If it's already an embed URL, return as is
            if (url.Contains("maps/embed"))
                return url;

            // Extract URL from iframe src if provided as full iframe HTML
            if (url.Contains("src=\""))
            {
                var startIndex = url.IndexOf("src=\"") + 5;
                var endIndex = url.IndexOf("\"", startIndex);
                if (endIndex > startIndex)
                {
                    url = url.Substring(startIndex, endIndex - startIndex);
                }
            }

            // Resolve shortened URLs (maps.app.goo.gl, goo.gl/maps)
            if (url.Contains("maps.app.goo.gl") || url.Contains("goo.gl/maps"))
            {
                try
                {
                    // Don't follow redirects automatically, we want to see them
                    var handler = new System.Net.Http.HttpClientHandler()
                    {
                        AllowAutoRedirect = false,
                        MaxAutomaticRedirections = 0
                    };
                    using (var redirectClient = new System.Net.Http.HttpClient(handler))
                    {
                        redirectClient.Timeout = TimeSpan.FromSeconds(15);
                        redirectClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36");
                        redirectClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                        redirectClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
                        
                        var maxRedirects = 5;
                        var currentUrl = url;
                        var redirectCount = 0;
                        
                        while (redirectCount < maxRedirects)
                        {
                            var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, currentUrl);
                            var response = await redirectClient.SendAsync(request);
                            
                            // Check for redirect
                            if (response.StatusCode == System.Net.HttpStatusCode.Redirect || 
                                response.StatusCode == System.Net.HttpStatusCode.MovedPermanently ||
                                response.StatusCode == System.Net.HttpStatusCode.Found ||
                                response.StatusCode == System.Net.HttpStatusCode.TemporaryRedirect)
                            {
                                var location = response.Headers.Location?.ToString();
                                if (string.IsNullOrEmpty(location) && response.Headers.Contains("Location"))
                                {
                                    location = response.Headers.GetValues("Location").FirstOrDefault();
                                }
                                
                                if (!string.IsNullOrEmpty(location))
                                {
                                    // Make absolute URL if relative
                                    if (location.StartsWith("/"))
                                    {
                                        try
                                        {
                                            var uri = new Uri(currentUrl);
                                            location = $"{uri.Scheme}://{uri.Host}{location}";
                                        }
                                        catch { }
                                    }
                                    else if (!location.StartsWith("http://") && !location.StartsWith("https://"))
                                    {
                                        try
                                        {
                                            var uri = new Uri(currentUrl);
                                            location = $"{uri.Scheme}://{uri.GetLeftPart(UriPartial.Authority)}{location}";
                                        }
                                        catch { }
                                    }
                                    
                                    currentUrl = location;
                                    redirectCount++;
                                    continue;
                                }
                            }
                            
                            // If we get here, no redirect - check if we got a successful response
                            // Read the response to see if there's a final URL in it
                            if (response.IsSuccessStatusCode)
                            {
                                url = currentUrl;
                            }
                            break;
                        }
                        
                        // After following redirects, use the final URL
                        url = currentUrl;
                    }
                }
                catch (Exception ex)
                {
                    // Log or handle exception if needed, but continue with original URL
                    System.Diagnostics.Debug.WriteLine($"Error resolving URL: {ex.Message}");
                }
            }

            // Now convert the full URL to embed format
            string embedUrl = null;

            // Pattern 1: Extract coordinates from URLs like maps.google.com/@lat,lng,zoom
            var coordMatch = Regex.Match(url, @"@(-?\d+\.?\d*),(-?\d+\.?\d*),?(\d*)z?");
            if (coordMatch.Success)
            {
                var lat = coordMatch.Groups[1].Value;
                var lng = coordMatch.Groups[2].Value;
                var zoom = coordMatch.Groups[3].Success && !string.IsNullOrEmpty(coordMatch.Groups[3].Value) 
                    ? coordMatch.Groups[3].Value 
                    : "15";
                // Use simple query-based embed format
                embedUrl = $"https://www.google.com/maps/embed?pb=!1m14!1m12!1m3!1d30000!2d{lng}!3d{lat}!2m3!1f0!2f0!3f0!3m2!1i1024!2i768!4f13.1!3m3!1m2!1s0x0%3A0x0!2zM!5e0!3m2!1sen!2sus!4v{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            }

            // Pattern 2: Extract place name from URLs
            if (embedUrl == null)
            {
                var placeMatch = Regex.Match(url, @"/place/([^/?&]+)");
                if (placeMatch.Success)
                {
                    var placeName = System.Net.WebUtility.UrlDecode(placeMatch.Groups[1].Value);
                    // Replace + with spaces and clean up
                    placeName = placeName.Replace("+", " ").Trim();
                    // Use query parameter format which is simpler and more reliable
                    embedUrl = $"https://www.google.com/maps?q={System.Net.WebUtility.UrlEncode(placeName)}&output=embed";
                }
            }

            // Pattern 3: Extract search query parameter
            if (embedUrl == null)
            {
                var searchMatch = Regex.Match(url, @"[?&]q=([^&]+)");
                if (searchMatch.Success)
                {
                    var query = System.Net.WebUtility.UrlDecode(searchMatch.Groups[1].Value);
                    // Remove place_id: prefix if present
                    query = query.Replace("place_id:", "").Trim();
                    if (!string.IsNullOrEmpty(query))
                    {
                        embedUrl = $"https://www.google.com/maps?q={System.Net.WebUtility.UrlEncode(query)}&output=embed";
                    }
                }
            }

            // Pattern 4: If URL contains data parameter, try to extract it
            if (embedUrl == null && url.Contains("/maps?"))
            {
                // Try to extract data parameter which contains encoded location info
                var dataMatch = Regex.Match(url, @"[?&]data=([^&]+)");
                if (dataMatch.Success)
                {
                    // The data parameter often contains coordinates or place info
                    var dataParam = System.Net.WebUtility.UrlDecode(dataMatch.Groups[1].Value);
                    embedUrl = $"https://www.google.com/maps/embed?pb={System.Net.WebUtility.UrlEncode(dataParam)}";
                }
            }

            // Pattern 5: Try to extract location name/address from the URL if it contains place info
            if (embedUrl == null)
            {
                // Look for place name in URL segments
                var uriMatch = Regex.Match(url, @"https?://[^/]+(/[^?]+)");
                if (uriMatch.Success)
                {
                    var path = uriMatch.Groups[1].Value;
                    // Extract meaningful location info from path
                    var segments = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var segment in segments)
                    {
                        if (segment != "maps" && segment != "place" && segment != "search" && segment != "dir")
                        {
                            var decodedSegment = System.Net.WebUtility.UrlDecode(segment);
                            // Check if it looks like a place name (has letters/numbers, not just special chars)
                            if (Regex.IsMatch(decodedSegment, @"[a-zA-Z0-9\s]+"))
                            {
                                embedUrl = $"https://www.google.com/maps?q={System.Net.WebUtility.UrlEncode(decodedSegment)}&output=embed";
                                break;
                            }
                        }
                    }
                }
            }

            // Pattern 6: If we still have a Google Maps URL but couldn't convert, try using it as-is with output=embed
            if (embedUrl == null && url.Contains("google.com/maps"))
            {
                // Try to add output=embed parameter if not already present
                if (!url.Contains("output=embed") && !url.Contains("maps/embed"))
                {
                    try
                    {
                        var uri = new Uri(url);
                        var query = uri.Query;
                        if (string.IsNullOrEmpty(query) || string.IsNullOrWhiteSpace(query.Trim('?')))
                        {
                            embedUrl = url + (url.Contains("?") ? "&" : "?") + "output=embed";
                        }
                        else if (!query.Contains("output="))
                        {
                            embedUrl = url + (url.Contains("?") ? "&" : "?") + "output=embed";
                        }
                        else
                        {
                            embedUrl = url;
                        }
                    }
                    catch
                    {
                        embedUrl = url + (url.Contains("?") ? "&" : "?") + "output=embed";
                    }
                }
                else
                {
                    embedUrl = url;
                }
            }

            // Pattern 7: For shortened URLs that couldn't be resolved, try a different approach
            // Use the shortened URL directly with output=embed (Google might handle it)
            if (embedUrl == null && (url.Contains("maps.app.goo.gl") || url.Contains("goo.gl/maps")))
            {
                // Try to append /embed or use a search based approach
                // Actually, we should have resolved this already, but if not, let's try the original URL with output=embed
                embedUrl = url + (url.Contains("?") ? "&" : "?") + "output=embed";
            }

            // Final fallback: return what we have or original URL (will show error in view, but at least we tried)
            return embedUrl ?? url;
        }
    }
}

