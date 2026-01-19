using System.ComponentModel.DataAnnotations;

namespace HallBooking.Models
{
    public enum BookingStatus
    {
        Pending,
        Confirmed,
        Cancelled,
        Completed
    }

    public class Booking
    {
        public int Id { get; set; }

        [Required]
        public int HallId { get; set; }
        public Hall? Hall { get; set; }

        [Required]
        public int CustomerId { get; set; } // User Id of customer
        public User? Customer { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        public BookingStatus Status { get; set; } = BookingStatus.Pending;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }

}
