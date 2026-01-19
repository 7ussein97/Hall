namespace HallBooking.Models
{
    public class HallImage
    {
        public int Id { get; set; }
        public int HallId { get; set; }
        public Hall? Hall { get; set; }
        public string ImagePath { get; set; }
        public ICollection<HallImage>? HallImages { get; set; }

    }

}
