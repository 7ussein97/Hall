using System.ComponentModel.DataAnnotations;

namespace HallBooking.Models
{
    public class Hall
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }

        public string? Description { get; set; }

        [Required]
        public string Location { get; set; }

        public string? GoogleMapsUrl { get; set; }

        [Required]
        public decimal PricePerHour { get; set; }

        [Required]
        public int Capacity { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        public int OwnerId { get; set; }
        public User? Owner { get; set; }

        public ICollection<Booking>? Bookings { get; set; }
        public ICollection<HallImage>? HallImages { get; set; }
    }


}
