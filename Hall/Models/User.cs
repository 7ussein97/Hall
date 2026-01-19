using System.ComponentModel.DataAnnotations;

namespace HallBooking.Models
{
   

    public class User
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Civil is required.")]
        public long? CivilNumber { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        public string? Name { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email format.")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[\W_]).{8,}$",
            ErrorMessage = "Must contain uppercase, lowercase, number, and special character")]
        public string? Password { get; set; }

        public string Role { get; set; } 

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<Hall>? Halls { get; set; } 
        public ICollection<Booking>? Bookings { get; set; } 
    }

}
