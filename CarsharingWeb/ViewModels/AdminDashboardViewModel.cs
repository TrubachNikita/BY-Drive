using CarsharingWeb.Models;

namespace CarsharingWeb.ViewModels
{
    public class AdminDashboardViewModel
    {
        public decimal TotalRevenue { get; set; }
        public decimal TodayRevenue { get; set; }
        public int ActiveRentsCount { get; set; }
        public int LowFuelCount { get; set; }
        public double AvgTripDuration { get; set; }

        public List<Car> Cars { get; set; } = new();
        public List<User> Users { get; set; } = new();
        public List<RentalSession> RecentSessions { get; set; } = new();
        public List<CarsharingWeb.Models.PromoCode> PromoCodes { get; set; } = new();
    }
}