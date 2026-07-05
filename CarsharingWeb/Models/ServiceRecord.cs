using System.ComponentModel.DataAnnotations;

namespace CarsharingWeb.Models
{
    public class ServiceRecord
    {
        public int Id { get; set; }
        public int CarId { get; set; }
        public Car Car { get; set; } = default!;

        [Required(ErrorMessage = "Укажите вид работ")]
        public string WorkDescription { get; set; } = string.Empty; // Описание работ

        public string ReplacedParts { get; set; } = string.Empty; // Замененные запчасти

        [Required]
        public int Mileage { get; set; } // Пробег на момент ремонта

        [Required]
        public decimal Cost { get; set; } // Стоимость запчастей и работы

        public DateTime Date { get; set; } = DateTime.Now;

        public string MechanicName { get; set; } = string.Empty; // Кто чинил
    }
}