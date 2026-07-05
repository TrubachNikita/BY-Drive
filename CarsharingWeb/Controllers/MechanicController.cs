using CarsharingWeb.Data;
using CarsharingWeb.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CarsharingWeb.Controllers
{
    public class MechanicController : Controller
    {
        private readonly AppDbContext _db;
        public MechanicController(AppDbContext db) => _db = db;

        private bool IsMechanic() => HttpContext.Session.GetString("UserRole") == "mechanic";

        public IActionResult Index()
        {
            if (!IsMechanic()) return RedirectToAction("Login", "Account");

            var carsInService = _db.Cars.Where(c => c.Status == "service").ToList();

            var myName = HttpContext.Session.GetString("UserName") ?? "Механик";
            var myHistory = _db.ServiceRecords.Include(r => r.Car)
                               .Where(r => r.MechanicName == myName)
                               .OrderByDescending(r => r.Date).ToList();

            // ФУНКЦИОНАЛ: Загружаем все записи для полной электронной сервисной книжки
            var allRecords = _db.ServiceRecords.Include(r => r.Car)
                                .OrderByDescending(r => r.Date).ToList();

            ViewBag.History = myHistory;
            ViewBag.TotalRepairs = myHistory.Count;
            ViewBag.AllRecords = allRecords; // Передаем все записи в представление

            return View(carsInService);
        }

        [HttpGet]
        public IActionResult FillRecord(int carId)
        {
            if (!IsMechanic()) return RedirectToAction("Login", "Account");
            var car = _db.Cars.Find(carId);
            if (car == null) return NotFound();

            ViewBag.Car = car;
            return View();
        }
        [HttpGet]
        public IActionResult ExportRepairsToWord()
        {
            if (HttpContext.Session.GetString("UserRole") != "mechanic") return Unauthorized();

            // Загружаем записи ремонтов и ТО вместе с привязанными автомобилями
            var records = _db.ServiceRecords.Include(r => r.Car).OrderByDescending(r => r.Date).ToList();

            var html = new StringBuilder();
            html.Append("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:w='urn:schemas-microsoft-com:office:word' xmlns='http://www.w3.org/TR/REC-html40'>");
            html.Append("<head><title>Отчет по ремонтам</title><style>body { font-family: Arial; } table { border-collapse: collapse; width: 100%; } th, td { border: 1px solid black; padding: 8px; text-align: left; } th { background-color: #f2f2f2; }</style></head>");
            html.Append("<body>");
            html.Append("<h2>ОТЧЕТ ПО ВЫПОЛНЕННЫМ РЕМОНТНЫМ РАБОТАМ И ТО</h2>");
            html.Append($"<p>Дата генерации отчета: {DateTime.Now:dd.MM.yyyy HH:mm}</p>");
            html.Append("<table>");
            html.Append("<tr><th>Дата</th><th>Автомобиль (Госномер)</th><th>Описание работ</th><th>Запчасти</th><th>Пробег (км)</th><th>Стоимость (BYN)</th><th>Механик</th></tr>");

            foreach (var r in records)
            {
                html.Append($"<tr><td>{r.Date:dd.MM.yyyy HH:mm}</td><td>{r.Car.Model} ({r.Car.LicensePlate})</td><td>{r.WorkDescription}</td><td>{r.ReplacedParts}</td><td>{r.Mileage:N0}</td><td>{r.Cost:N2}</td><td>{r.MechanicName}</td></tr>");
            }

            html.Append("</table>");
            html.Append("</body></html>");

            var bytes = Encoding.UTF8.GetBytes(html.ToString());
            return File(bytes, "application/vnd.ms-word", $"Repairs_Report_{DateTime.Now:yyyyMMdd}.doc");
        }
        [HttpPost]
        public IActionResult SaveRecord(ServiceRecord record, string recordType)
        {
            if (!IsMechanic()) return RedirectToAction("Login", "Account");

            // ПРОВЕРКА ВАЛИДАЦИИ: не сохраняем в базу, если стоимость или пробег отрицательные
            if (record.Cost < 0 || record.Mileage < 0)
            {
                return RedirectToAction("Index"); // Возвращаем в гараж без сохранения
            }

            var car = _db.Cars.Find(record.CarId);
            if (car != null)
            {
                // Сохраняем тип записи [Ремонт] или [Плановое ТО] внутри описания
                record.WorkDescription = $"[{recordType}] {record.WorkDescription}";
                record.MechanicName = HttpContext.Session.GetString("UserName") ?? "Механик";
                _db.ServiceRecords.Add(record);

                // Возвращаем машину на линию с полным баком
                car.Status = "free";
                car.FuelLevel = 100;

                _db.SaveChanges();
            }
            return RedirectToAction("Index");
        }

        public IActionResult Library()
        {
            if (!IsMechanic()) return RedirectToAction("Login", "Account");

            var docs = _db.Documentations.OrderByDescending(d => d.UploadDate).ToList();
            return View(docs);
        }

        [HttpPost]
        public async Task<IActionResult> UploadDoc(string title, string carModel, IFormFile file)
        {
            if (!IsMechanic()) return RedirectToAction("Login", "Account");

            if (file != null && file.Length > 0)
            {
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/docs", fileName);

                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var doc = new Documentation
                {
                    Title = title,
                    CarModel = carModel,
                    FilePath = "/docs/" + fileName
                };
                _db.Documentations.Add(doc);
                await _db.SaveChangesAsync();
            }
            return RedirectToAction("Library");
        }
    }
}