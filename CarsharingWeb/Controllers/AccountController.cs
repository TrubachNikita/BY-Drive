using CarsharingWeb.Data;
using CarsharingWeb.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;

namespace CarsharingWeb.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _db;
        public AccountController(AppDbContext db) => _db = db;

        [HttpGet] public IActionResult Login() => View();

        [HttpPost]
        public IActionResult Login(string email, string password)
        {
            var user = _db.Users.FirstOrDefault(u => u.Email == email && u.Password == password);

            if (user != null)
            {
                HttpContext.Session.SetInt32("UserId", user.Id);
                HttpContext.Session.SetString("UserName", user.FullName);
                HttpContext.Session.SetString("UserRole", user.Role);

                // ПЕРЕНАПРАВЛЕНИЕ ПО РОЛЯМ
                if (user.Role == "admin") return RedirectToAction("Index", "Admin");
                if (user.Role == "mechanic") return RedirectToAction("Index", "Mechanic");

                return RedirectToAction("Index", "Home");
            }

            ViewBag.Error = "Неверная почта или пароль";
            return View();
        }
        [HttpGet] public IActionResult Register() => View();


        // В файле AccountController.cs замените метод Register на следующий:

        [HttpPost]
        public IActionResult Register(User user)
        {
            // 1. Стандартная валидация полей (длина, формат и т.д.)
            if (!ModelState.IsValid) return View(user);

            // Дополнительная проверка на заполненность критических полей перед ToLower()
            if (string.IsNullOrWhiteSpace(user.FullName) || string.IsNullOrWhiteSpace(user.Email))
            {
                ModelState.AddModelError("", "ФИО и Email обязательны для заполнения");
                return View(user);
            }

            // 2. ПРОВЕРКА УНИКАЛЬНОСТИ ИМЕНИ (FullName)
            if (_db.Users.Any(u => u.FullName.ToLower() == user.FullName.ToLower().Trim()))
            {
                ModelState.AddModelError("FullName", "Пользователь с таким именем уже существует");
                return View(user);
            }

            // 3. ПРОВЕРКА УНИКАЛЬНОСТИ EMAIL
            if (_db.Users.Any(u => u.Email.ToLower() == user.Email.ToLower().Trim()))
            {
                ModelState.AddModelError("Email", "Этот Email уже занят");
                return View(user);
            }

            // Если проверки прошли — сохраняем
            user.FullName = user.FullName.Trim();
            user.Email = user.Email.ToLower().Trim();
            user.Role = "client";
            user.Balance = 50.00m;
            user.Status = "active";
            user.IsVerified = false;

            _db.Users.Add(user);
            _db.SaveChanges();

            return RedirectToAction("Login");
        }
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}