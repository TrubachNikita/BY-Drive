using System.ComponentModel.DataAnnotations;

namespace CarsharingWeb.Models
{
    public class Documentation
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Введите название мануала")]
        public string Title { get; set; } = string.Empty; // Напр: "Схема предохранителей VW Polo"

        public string CarModel { get; set; } = "Общее"; // К какой модели относится

        public string FilePath { get; set; } = string.Empty; // Путь к файлу на сервере

        public DateTime UploadDate { get; set; } = DateTime.Now;
    }
}