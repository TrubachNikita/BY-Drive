namespace CarsharingWeb.Models
{
    public class PromoCode
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty; // Текст кода (например, "START")
        public decimal BonusAmount { get; set; } // Сколько денег дает (например, 10.00 BYN)
        public bool IsActive { get; set; } = true;
    }
}