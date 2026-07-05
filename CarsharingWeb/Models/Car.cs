namespace CarsharingWeb.Models
{
    public class Car
    {
        public int Id { get; set; }
        public string LicensePlate { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = "https://cdn-icons-png.flaticon.com/512/743/743941.png";
        public string CarClass { get; set; } = "Эконом";
        public string Status { get; set; } = "free";
        public int FuelLevel { get; set; } = 100;
        public decimal TariffPerMin { get; set; } = 0.45m;
        public double Lat { get; set; }
        public double Lng { get; set; }
        public int? CurrentUserId { get; set; }
    }
}