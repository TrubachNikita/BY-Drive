using System.ComponentModel.DataAnnotations;

namespace CarsharingWeb.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Введите полное имя")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Имя слишком короткое")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введите Email")]
        // Регулярное выражение для строгой проверки почты
        [RegularExpression(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
        ErrorMessage = "Неверный формат почты (например: user@mail.by)")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Придумайте пароль")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Пароль должен быть не менее 6 символов")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введите номер ВУ")]
        // Регулярное выражение: 2 буквы, пробел, 6 цифр
        [RegularExpression(@"^[A-ZА-Я]{2}\s\d{6}$", ErrorMessage = "Формат: Две буквы, пробел и 6 цифр (напр. AB 123456)")]
        public string DriverLicense { get; set; } = string.Empty;
        [Required(ErrorMessage = "Привяжите карту")]
        [RegularExpression(@"^\d{16}$", ErrorMessage = "Номер карты должен состоять из 16 цифр")]
        public string BankCard { get; set; } = string.Empty;

        public bool IsVerified { get; set; } = false;
        public decimal Balance { get; set; } = 0.00m;
        public string Role { get; set; } = "client";
        public string Status { get; set; } = "active";
    }
}