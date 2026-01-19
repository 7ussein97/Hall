using System.ComponentModel.DataAnnotations;

namespace HallBooking.Models
{
    public enum PaymentMethod
    {
        Cash,
        Gateway
    }

    public enum PaymentStatus
    {
        Pending,
        Paid
    }

    public class Payment
    {
        public int Id { get; set; }

        [Required]
        public int BookingId { get; set; }
        public Booking? Booking { get; set; }

        [Required]
        public decimal Amount { get; set; }

        [Required]
        public PaymentMethod Method { get; set; }

        [Required]
        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        public string? Reference { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }
}


