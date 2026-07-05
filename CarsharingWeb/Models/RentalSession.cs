using System;

namespace CarsharingWeb.Models
{
    public class RentalSession
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User User { get; set; } = default!; // Добавь = default!;

        public int CarId { get; set; }
        public Car Car { get; set; } = default!; // Добавь = default!;
        public string? PhotoPath { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }

        public string Status { get; set; } = "active";
        public decimal TotalCost { get; set; } = 0.00m;
    }
}