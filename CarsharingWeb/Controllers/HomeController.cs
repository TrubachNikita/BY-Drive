using CarsharingWeb.Data;
using CarsharingWeb.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CarsharingWeb.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _db;

        public HomeController(AppDbContext db)
        {
            _db = db;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult History()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var history = _db.RentalSessions
                .Include(s => s.Car)
                .Where(s => s.UserId == userId && s.Status == "completed")
                .OrderByDescending(s => s.StartTime)
                .ToList();

            return View(history);
        }

        public IActionResult Wallet()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var user = _db.Users.Find(userId);
            return View(user);
        }

        [HttpPost]
        public IActionResult TopUp(decimal amount)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            // Защита от ввода отрицательного, нулевого или аномально большого платежа
            if (amount <= 0 || amount > 10000)
            {
                // Перенаправляем обратно в кошелек без изменений
                return RedirectToAction("Wallet");
            }

            var user = _db.Users.Find(userId);
            if (user != null)
            {
                user.Balance += amount;
                _db.SaveChanges();
            }
            return RedirectToAction("Wallet");
        }

        [HttpGet]
        public IActionResult GetCars()
        {
            var cars = _db.Cars.Where(c => c.Status != "service").ToList();
            return Json(cars);
        }
        [HttpPost]
        public IActionResult ApplyPromo(string code)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return Json(new { success = false, message = "Авторизуйтесь!" });

            // Ищем активный промокод в базе (без учета регистра букв)
            var promo = _db.PromoCodes.FirstOrDefault(p => p.Code.ToUpper() == code.ToUpper() && p.IsActive);

            if (promo == null) return Json(new { success = false, message = "Промокод не найден или недействителен" });

            var user = _db.Users.Find(userId);
            if (user != null)
            {
                user.Balance += promo.BonusAmount;
                // promo.IsActive = false; // Раскомментируй, если промокод одноразовый для всех
                _db.SaveChanges();
                return Json(new { success = true, message = $"Начислено {promo.BonusAmount} BYN!" });
            }

            return Json(new { success = false, message = "Ошибка профиля" });
        }
        [HttpGet]
        public IActionResult ExportMyRidesToWord()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Account");

            var user = _db.Users.Find(userId);
            if (user == null) return NotFound();

            // Выгружаем только завершенные поездки авторизованного пользователя
            var sessions = _db.RentalSessions
                .Include(s => s.Car)
                .Where(s => s.UserId == userId && s.Status == "completed")
                .OrderByDescending(s => s.StartTime)
                .ToList();

            var html = new StringBuilder();
            html.Append("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:w='urn:schemas-microsoft-com:office:word' xmlns='http://www.w3.org/TR/REC-html40'>");
            html.Append("<head><title>Моя история поездок</title><style>body { font-family: Arial; } table { border-collapse: collapse; width: 100%; } th, td { border: 1px solid black; padding: 8px; text-align: left; } th { background-color: #f2f2f2; }</style></head>");
            html.Append("<body>");
            html.Append($"<h2>ИСТОРИЯ ПОЕЗДОК ПОЛЬЗОВАТЕЛЯ: {user.FullName.ToUpper()}</h2>");
            html.Append($"<p>Дата выгрузки отчета: {DateTime.Now:dd.MM.yyyy HH:mm}</p>");
            html.Append("<table>");
            html.Append("<tr><th>Дата начала</th><th>Автомобиль</th><th>Государственный номер</th><th>Время в пути (мин)</th><th>Итоговая стоимость (BYN)</th></tr>");

            foreach (var s in sessions)
            {
                var mins = s.EndTime.HasValue ? (int)Math.Ceiling((s.EndTime.Value - s.StartTime).TotalMinutes) : 0;
                html.Append($"<tr><td>{s.StartTime:dd.MM.yyyy HH:mm}</td><td>{s.Car.Model}</td><td>{s.Car.LicensePlate}</td><td>{mins}</td><td>{s.TotalCost:N2}</td></tr>");
            }

            html.Append("</table>");
            html.Append("</body></html>");

            var bytes = Encoding.UTF8.GetBytes(html.ToString());
            return File(bytes, "application/vnd.ms-word", $"My_Rides_{DateTime.Now:yyyyMMdd}.doc");
        }
        [HttpPost]
        public async Task<IActionResult> CarAction([FromForm] int carId, [FromForm] string actionType, [FromForm] double? lat, [FromForm] double? lng, IFormFile? photo)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return Json(new { success = false, message = "Нужна авторизация" });

            var user = _db.Users.Find(userId);
            var car = _db.Cars.Find(carId);
            if (user == null || car == null) return Json(new { success = false, message = "Объект не найден" });
            if (!user.IsVerified && actionType != "check_status")
            {
                return Json(new
                {
                    success = false,
                    message = "Доступ запрещен! Ваши документы еще находятся на проверке у администратора."
                });
            }
            // Считаем прошедшее время для активной аренды (в секундах)
            int elapsed = 0;
            var activeSession = _db.RentalSessions.FirstOrDefault(s => s.CarId == car.Id && s.Status == "active");
            if (activeSession != null)
            {
                elapsed = (int)(DateTime.Now - activeSession.StartTime).TotalSeconds;
            }

            switch (actionType)
            {
                case "check_status": // Просто возвращаем текущее состояние
                    return Json(new { success = true, newStatus = car.Status, elapsed = elapsed });

                // В файле HomeController.cs замените секцию case "book" в методе CarAction:

                case "book":
                    if (car.Status != "free") return Json(new { success = false, message = "Уже занято" });

                    // ПРОВЕРКА БАЛАНСА: Минимальный баланс для бронирования (стоимость 5 минут поездки)
                    decimal minRequiredBalance = car.TariffPerMin * 5;
                    if (user.Balance < minRequiredBalance)
                    {
                        return Json(new
                        {
                            success = false,
                            message = $"Недостаточно средств для поездки. Минимальный баланс: {minRequiredBalance:F2} BYN."
                        });
                    }

                    var hasOther = _db.Cars.Any(c => c.CurrentUserId == userId);
                    if (hasOther) return Json(new { success = false, message = "У вас уже есть бронь!" });

                    car.Status = "booked";
                    car.CurrentUserId = userId;
                    break;
                case "cancel":
                    if (car.CurrentUserId != userId) return Json(new { success = false, message = "Это не ваше авто" });
                    car.Status = "free";
                    car.CurrentUserId = null;
                    break;

                case "start":
                    if (car.CurrentUserId != userId) return Json(new { success = false, message = "Доступ запрещен" });
                    car.Status = "in_rent";
                    _db.RentalSessions.Add(new RentalSession { UserId = user.Id, CarId = car.Id, StartTime = DateTime.Now });
                    break;

                case "finish":
                    if (car.CurrentUserId != userId) return Json(new { success = false, message = "Это не ваше авто" });
                    if (activeSession != null)
                    {
                        if (photo == null) return Json(new { success = false, message = "Сделайте фото!" });

                        // Сохранение фото
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(photo.FileName);
                        var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads", fileName);
                        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                        using (var stream = new FileStream(filePath, FileMode.Create)) { await photo.CopyToAsync(stream); }

                        activeSession.PhotoPath = "/uploads/" + fileName;
                        activeSession.EndTime = DateTime.Now;
                        activeSession.Status = "completed";

                        var mins = (int)Math.Ceiling((activeSession.EndTime.Value - activeSession.StartTime).TotalMinutes);
                        activeSession.TotalCost = (decimal)mins * car.TariffPerMin;
                        user.Balance -= activeSession.TotalCost;
                        car.FuelLevel -= mins;
                    }
                    car.Status = "free";
                    car.CurrentUserId = null;
                    if (lat.HasValue) car.Lat = lat.Value;
                    if (lng.HasValue) car.Lng = lng.Value;
                    break;
            }

            _db.SaveChanges();
            return Json(new { success = true, newStatus = car.Status, elapsed = elapsed });
        }
    }
}