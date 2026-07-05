using CarsharingWeb.Data;
using CarsharingWeb.Models;
using CarsharingWeb.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CarsharingWeb.Controllers
{
    public class AdminController : Controller
    {
        private readonly AppDbContext _db;
        public AdminController(AppDbContext db) => _db = db;

        // Приватная проверка: если в сессии нет роли 'admin' — доступ закрыт
        private bool IsAdmin() => HttpContext.Session.GetString("UserRole") == "admin";

        public IActionResult Index()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account"); // ВЫКИДЫВАЕМ НА ЛОГИН

            var model = new AdminDashboardViewModel
            {
                Cars = _db.Cars.ToList(),
                Users = _db.Users.ToList(),
                RecentSessions = _db.RentalSessions.Include(s => s.User).Include(s => s.Car).ToList(),
                TotalRevenue = _db.RentalSessions.AsEnumerable().Sum(s => s.TotalCost),
                PromoCodes = _db.PromoCodes.OrderByDescending(p => p.Id).ToList()
            };
            return View(model);
        }

        [HttpPost]
        public IActionResult ApproveUser(int userId)
        {
            if (!IsAdmin()) return Unauthorized(); // Если кто-то шлет POST запрос в обход интерфейса
            var user = _db.Users.Find(userId);
            if (user != null) { user.IsVerified = true; _db.SaveChanges(); }
            return RedirectToAction("Index");
        }
        [HttpPost]
        public IActionResult AddCar([FromForm] CarsharingWeb.Models.Car car)
        {
            if (HttpContext.Session.GetString("UserRole") != "admin") return Unauthorized();

            if (car != null)
            {
                // Принудительно устанавливаем статус и владельца
                car.Status = "free";
                car.CurrentUserId = null;
                car.FuelLevel = 100;

                // Если координаты пришли как 0, попробуем взять их из сырого запроса (на всякий случай)
                if (car.Lat == 0)
                {
                    double.TryParse(Request.Form["Lat"].ToString().Replace(",", "."),
                                    System.Globalization.CultureInfo.InvariantCulture, out double lat);
                    car.Lat = lat;
                }
                if (car.Lng == 0)
                {
                    double.TryParse(Request.Form["Lng"].ToString().Replace(",", "."),
                                    System.Globalization.CultureInfo.InvariantCulture, out double lng);
                    car.Lng = lng;
                }

                _db.Cars.Add(car);
                _db.SaveChanges();
            }
            return RedirectToAction("Index");
        }
        [HttpPost]
        public IActionResult DeletePromo(int id)
        {
            var promo = _db.PromoCodes.Find(id);
            if (promo != null)
            {
                _db.PromoCodes.Remove(promo);
                _db.SaveChanges();
            }
            return RedirectToAction("Index");
        }
        [HttpPost]
        public IActionResult CreatePromo(string code, decimal amount)
        {
            if (HttpContext.Session.GetString("UserRole") != "admin") return Unauthorized();

            _db.PromoCodes.Add(new PromoCode { Code = code.ToUpper(), BonusAmount = amount });
            _db.SaveChanges();
            return RedirectToAction("Index");
        }
        [HttpPost]
        public IActionResult RefuelCar(int carId)
        {
            // Проверка прав (как мы делали раньше)
            if (HttpContext.Session.GetString("UserRole") != "admin") return Unauthorized();

            var car = _db.Cars.Find(carId);
            if (car != null)
            {
                car.FuelLevel = 100; // Полный бак
                _db.SaveChanges();
            }
            return RedirectToAction("Index");
        }
        [HttpPost]
        public IActionResult ToggleVisibility(int carId)
        {
            if (!IsAdmin()) return Unauthorized();
            var car = _db.Cars.Find(carId);
            if (car != null)
            {
                car.Status = (car.Status == "service") ? "free" : "service";
                _db.SaveChanges();
            }
            return RedirectToAction("Index");
        }
        [HttpGet]
        public IActionResult ExportRidesToWord()
        {
            if (HttpContext.Session.GetString("UserRole") != "admin") return Unauthorized();

            // Загружаем сессии аренды вместе с привязанными пользователями и автомобилями
            var sessions = _db.RentalSessions.Include(s => s.User).Include(s => s.Car).ToList();

            var html = new StringBuilder();
            html.Append("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:w='urn:schemas-microsoft-com:office:word' xmlns='http://www.w3.org/TR/REC-html40'>");
            html.Append("<head><title>Отчет по поездкам</title><style>body { font-family: Arial; } table { border-collapse: collapse; width: 100%; } th, td { border: 1px solid black; padding: 8px; text-align: left; } th { background-color: #f2f2f2; }</style></head>");
            html.Append("<body>");
            html.Append("<h2>ОТЧЕТ ПО ПОЕЗДКАМ ПОЛЬЗОВАТЕЛЕЙ КАРШЕРИНГА «BY-DRIVE»</h2>");
            html.Append($"<p>Дата генерации отчета: {DateTime.Now:dd.MM.yyyy HH:mm}</p>");
            html.Append("<table>");
            html.Append("<tr><th>Пользователь</th><th>Автомобиль</th><th>Начало поездки</th><th>Конец поездки</th><th>Стоимость (BYN)</th></tr>");

            foreach (var s in sessions)
            {
                html.Append($"<tr><td>{s.User.FullName}</td><td>{s.Car.Model} ({s.Car.LicensePlate})</td><td>{s.StartTime:dd.MM.yyyy HH:mm}</td><td>{s.EndTime?.ToString("dd.MM.yyyy HH:mm") ?? "—"}</td><td>{s.TotalCost:N2}</td></tr>");
            }

            html.Append("</table>");
            html.Append("</body></html>");

            var bytes = Encoding.UTF8.GetBytes(html.ToString());
            return File(bytes, "application/vnd.ms-word", $"Rides_Report_{DateTime.Now:yyyyMMdd}.doc");
        }
        [HttpPost]
        public IActionResult UpdateTariff(int carId)
        {
            if (HttpContext.Session.GetString("UserRole") != "admin") return Unauthorized();

            var car = _db.Cars.Find(carId);
            if (car != null)
            {
                // 1. Получаем сырое строковое значение из формы
                string rawTariff = Request.Form["tariff"].ToString();

                // 2. Заменяем запятую на точку, чтобы разбор всегда проходил успешно
                rawTariff = rawTariff.Replace(",", ".");

                // 3. Безопасно парсим число с использованием независимого стандарта (InvariantCulture)
                if (decimal.TryParse(rawTariff,
                                     System.Globalization.NumberStyles.Any,
                                     System.Globalization.CultureInfo.InvariantCulture,
                                     out decimal tariff))
                {
                    if (tariff >= 0)
                    {
                        car.TariffPerMin = tariff;
                        _db.SaveChanges();
                    }
                }
            }
            return RedirectToAction("Index");
        }
    }
}