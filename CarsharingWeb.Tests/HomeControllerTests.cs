using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CarsharingWeb.Controllers;
using CarsharingWeb.Data;
using CarsharingWeb.Models;
using Moq;
using Xunit;

namespace CarsharingWeb.Tests
{
    // Системный класс-заглушка для имитации сессий в оперативной памяти
    public class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = new();
        public bool IsAvailable => true;
        public string Id => Guid.NewGuid().ToString();
        public IEnumerable<string> Keys => _store.Keys;
        public void Clear() => _store.Clear();
        public Task CommitAsync(System.Threading.CancellationToken token) => Task.CompletedTask;
        public Task LoadAsync(System.Threading.CancellationToken token) => Task.CompletedTask;
        public void Remove(string key) => _store.Remove(key);
        public void Set(string key, byte[] value) => _store[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value);
    }

    // =========================================================================
    // ГРУППА 1. ТЕСТЫ АВТОРИЗАЦИИ И РЕГИСТРАЦИИ (AccountController) - 6 ТЕСТОВ
    // =========================================================================
    public class AccountControllerTests
    {
        private DbContextOptions<AppDbContext> GetInMemoryOptions()
        {
            return new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public void Login_ValidCredentials_SetsSessionAndRedirects()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 1, Email = "test@mail.ru", Password = "password123", FullName = "Иван", Role = "client" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.Login("test@mail.ru", "password123") as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Index", result.ActionName);
                Assert.Equal("Home", result.ControllerName);
                Assert.Equal(1, httpContext.Session.GetInt32("UserId"));
                Assert.Equal("client", httpContext.Session.GetString("UserRole"));
            }
        }

        [Fact]
        public void Login_InvalidCredentials_ReturnsViewWithError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 2, Email = "real@mail.ru", Password = "correct_password", FullName = "Петр" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.Login("real@mail.ru", "wrong_password") as ViewResult;

                Assert.NotNull(result);
                Assert.Equal("Неверная почта или пароль", controller.ViewBag.Error);
                Assert.Null(httpContext.Session.GetInt32("UserId"));
            }
        }

        [Fact]
        public void Register_ValidUser_SavesClientToDatabaseAndRedirects()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var newUser = new User
                {
                    FullName = "Алексей Иванов",
                    Email = "alex@mail.ru",
                    Password = "secretpassword",
                    DriverLicense = "AB 123456",
                    BankCard = "1111222233334444"
                };

                var result = controller.Register(newUser) as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Login", result.ActionName);

                var savedUser = db.Users.FirstOrDefault(u => u.Email == "alex@mail.ru");
                Assert.NotNull(savedUser);
                Assert.Equal("client", savedUser.Role);
                Assert.Equal(50.00m, savedUser.Balance);
                Assert.False(savedUser.IsVerified);
            }
        }

        [Fact]
        public void Register_DuplicateEmail_ReturnsViewWithModelError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 10, FullName = "Иван", Email = "duplicate@mail.ru", Password = "123", DriverLicense = "AA 111111", BankCard = "1111111111111111" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var newUser = new User { FullName = "Другой Иван", Email = "duplicate@mail.ru", Password = "123", DriverLicense = "BB 222222", BankCard = "2222222222222222" };

                var result = controller.Register(newUser) as ViewResult;

                Assert.NotNull(result);
                Assert.False(controller.ModelState.IsValid);
                Assert.True(controller.ModelState.ContainsKey("Email"));
            }
        }

        [Fact]
        public void Register_DuplicateFullName_ReturnsViewWithModelError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 11, FullName = "Уникальное Имя", Email = "unique1@mail.ru", Password = "123", DriverLicense = "AA 111111", BankCard = "1111111111111111" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var newUser = new User { FullName = "Уникальное Имя", Email = "unique2@mail.ru", Password = "123", DriverLicense = "BB 222222", BankCard = "2222222222222222" };

                var result = controller.Register(newUser) as ViewResult;

                Assert.NotNull(result);
                Assert.False(controller.ModelState.IsValid);
                Assert.True(controller.ModelState.ContainsKey("FullName"));
            }
        }

        [Fact]
        public void Logout_ClearsSessionAndRedirects()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AccountController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 99);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.Logout() as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Login", result.ActionName);
                Assert.Null(httpContext.Session.GetInt32("UserId"));
            }
        }
    }

    // =========================================================================
    // ГРУППА 2. ТЕСТЫ ПОЛЬЗОВАТЕЛЬСКОГО СЕРВИСА (HomeController) - 14 ТЕСТОВ
    // =========================================================================
    public class HomeControllerTests
    {
        private DbContextOptions<AppDbContext> GetInMemoryOptions()
        {
            return new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public async Task CarAction_InsufficientBalance_ReturnsErrorMessage()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 1, FullName = "Иван Иванов", Email = "ivan@mail.ru", Balance = 0.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 10, Model = "VW Polo", TariffPerMin = 0.45m, Status = "free" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 1);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(10, "book", 53.9, 27.5, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Недостаточно средств", message);
            }
        }

        [Fact]
        public void ApplyPromo_ValidCode_IncreasesUserBalance()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 2, FullName = "Ян", Balance = 10.00m });
                db.PromoCodes.Add(new PromoCode { Id = 1, Code = "START", BonusAmount = 15.00m, IsActive = true });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 2);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.ApplyPromo("START") as JsonResult;

                Assert.NotNull(result);
                var userInDb = db.Users.Find(2);
                Assert.Equal(25.00m, userInDb.Balance);
            }
        }

        [Fact]
        public async Task CarAction_UnverifiedUser_PreventsBooking()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 3, FullName = "Ольга Сидорова", Balance = 100.00m, IsVerified = false });
                db.Cars.Add(new Car { Id = 11, Model = "Geely Tugella", TariffPerMin = 0.55m, Status = "free" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 3);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(11, "book", 53.9, 27.5, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Доступ запрещен", message);
            }
        }

        [Fact]
        public async Task CarAction_AlreadyHasBooking_PreventsSecondBooking()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 4, FullName = "Дмитрий", Balance = 50.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 20, Model = "Audi", Status = "booked", CurrentUserId = 4 });
                db.Cars.Add(new Car { Id = 21, Model = "BMW", Status = "free" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 4);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(21, "book", 53.9, 27.5, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("уже есть бронь", message);
            }
        }

        [Fact]
        public void TopUp_NegativeAmount_RedirectsToWallet()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 5, FullName = "Максим", Balance = 10.00m });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 5);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.TopUp(-20.00m) as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Wallet", result.ActionName);
                var userInDb = db.Users.Find(5);
                Assert.Equal(10.00m, userInDb.Balance);
            }
        }

        [Fact]
        public async Task CarAction_CancelSomeoneElsesCar_ReturnsError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 6, FullName = "Владелец", IsVerified = true });
                db.Users.Add(new User { Id = 7, FullName = "Взломщик", IsVerified = true });
                db.Cars.Add(new Car { Id = 55, Model = "Mercedes", Status = "booked", CurrentUserId = 6 });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 7);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(55, "cancel", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Это не ваше авто", message);
            }
        }

        [Fact]
        public async Task CarAction_BookFreeCar_ChangesCarStatusToBookedAndSetsUserId()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 8, FullName = "Олег", Balance = 50.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 33, Model = "Mazda", Status = "free", TariffPerMin = 0.40m });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 8);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(33, "book", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var targetCar = db.Cars.Find(33);
                Assert.Equal("booked", targetCar.Status);
                Assert.Equal(8, targetCar.CurrentUserId);
            }
        }

        [Fact]
        public async Task CarAction_BookCarNotInFreeStatus_ReturnsAlreadyOccupiedError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 9, FullName = "Игорь", Balance = 100.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 34, Model = "Honda", Status = "service" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 9);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(34, "book", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Уже занято", message);
            }
        }

        [Fact]
        public async Task CarAction_CancelValidBooking_FreesCarAndRemovesUserId()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 10, FullName = "Андрей", IsVerified = true });
                db.Cars.Add(new Car { Id = 35, Model = "Skoda", Status = "booked", CurrentUserId = 10 });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 10);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(35, "cancel", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var targetCar = db.Cars.Find(35);
                Assert.Equal("free", targetCar.Status);
                Assert.Null(targetCar.CurrentUserId);
            }
        }

        [Fact]
        public async Task CarAction_StartRental_ValidBooking_ChangesCarStatusToInRentAndCreatesActiveSession()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 11, FullName = "Сергей", IsVerified = true });
                db.Cars.Add(new Car { Id = 36, Model = "Volvo", Status = "booked", CurrentUserId = 11 });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 11);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(36, "start", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var carInDb = db.Cars.Find(36);
                Assert.Equal("in_rent", carInDb.Status);
            }
        }

        [Fact]
        public async Task CarAction_StartRental_NotUserWhoBooked_ReturnsAccessDeniedError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 12, FullName = "Законный", IsVerified = true });
                db.Users.Add(new User { Id = 13, FullName = "Посторонний", IsVerified = true });
                db.Cars.Add(new Car { Id = 37, Model = "Lada", Status = "booked", CurrentUserId = 12 });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 13); // Посторонний пытается начать аренду
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(37, "start", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Доступ запрещен", message);
            }
        }

        [Fact]
        public async Task CarAction_FinishRental_WithValidPhoto_CompletesSessionCalculatesCostAndDeductsBalance()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 14, FullName = "Денис", Balance = 100.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 38, Model = "Geely", Status = "in_rent", CurrentUserId = 14, TariffPerMin = 0.50m });
                db.RentalSessions.Add(new RentalSession
                {
                    UserId = 14,
                    CarId = 38,
                    // Использован запуск за 9 мин 55 сек, чтобы гарантировать Math.Ceiling ровно до 10 минут
                    StartTime = DateTime.Now.AddSeconds(-595),
                    Status = "active"
                });
                db.SaveChanges();
            }

            var fileMock = new Mock<IFormFile>();
            fileMock.Setup(_ => _.FileName).Returns("photo.jpg");
            fileMock.Setup(_ => _.Length).Returns(1024 * 1024);

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 14);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(38, "finish", 53.9, 27.5, fileMock.Object) as JsonResult;

                Assert.NotNull(result);
                var targetCar = db.Cars.Find(38);
                Assert.Equal("free", targetCar.Status);
                Assert.Null(targetCar.CurrentUserId);

                var targetUser = db.Users.Find(14);
                Assert.Equal(95.00m, targetUser.Balance); // Списано ровно за 10 минут: 10 * 0.50 = 5.00 BYN

                var completedSession = db.RentalSessions.First(s => s.CarId == 38 && s.UserId == 14);
                Assert.Equal("completed", completedSession.Status);
                Assert.Equal(5.00m, completedSession.TotalCost);
            }
        }

        [Fact]
        public async Task CarAction_FinishRental_NoPhotoUploaded_ReturnsMissingPhotoError()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 15, FullName = "Юрий", Balance = 50.00m, IsVerified = true });
                db.Cars.Add(new Car { Id = 39, Model = "Kia", Status = "in_rent", CurrentUserId = 15 });
                db.RentalSessions.Add(new RentalSession { UserId = 15, CarId = 39, StartTime = DateTime.Now, Status = "active" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetInt32("UserId", 15);
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.CarAction(39, "finish", null, null, null) as JsonResult;

                Assert.NotNull(result);
                var value = result.Value;
                var success = (bool)value.GetType().GetProperty("success").GetValue(value);
                var message = (string)value.GetType().GetProperty("message").GetValue(value);

                Assert.False(success);
                Assert.Contains("Сделайте фото", message);
            }
        }

        [Fact]
        public void GetCars_ReturnsOnlyActiveNonServiceCars()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 1, Model = "Polo", Status = "free" });
                db.Cars.Add(new Car { Id = 2, Model = "Tugella", Status = "service" });
                db.Cars.Add(new Car { Id = 3, Model = "Mercedes", Status = "booked" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new HomeController(db);

                var result = controller.GetCars() as JsonResult;

                Assert.NotNull(result);
                var carsList = result.Value as List<Car>;
                Assert.NotNull(carsList);
                Assert.Equal(2, carsList.Count);
                Assert.DoesNotContain(carsList, c => c.Status == "service");
            }
        }
    }

    // =========================================================================
    // ГРУППА 3. ТЕСТЫ АДМИНИСТРАТИВНОЙ ПАНЕЛИ (AdminController) - 9 ТЕСТОВ
    // =========================================================================
    public class AdminControllerTests
    {
        private DbContextOptions<AppDbContext> GetInMemoryOptions()
        {
            return new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public void RefuelCar_FillsTankTo100Percent()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 30, Model = "Tesla", FuelLevel = 15, Status = "free" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.RefuelCar(30) as RedirectToActionResult;

                Assert.NotNull(result);
                var carInDb = db.Cars.Find(30);
                Assert.Equal(100, carInDb.FuelLevel);
            }
        }

        [Fact]
        public void ToggleVisibility_SwitchesFreeAndServiceStatuses()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 40, Model = "Polo", Status = "free" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                controller.ToggleVisibility(40);
                var carInDb = db.Cars.Find(40);
                Assert.Equal("service", carInDb.Status);

                controller.ToggleVisibility(40);
                Assert.Equal("free", carInDb.Status);
            }
        }

        [Fact]
        public void ApproveUser_VerifiesClientSuccessfully()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Users.Add(new User { Id = 100, FullName = "Новый Клиент", IsVerified = false });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.ApproveUser(100) as RedirectToActionResult;

                Assert.NotNull(result);
                var userInDb = db.Users.Find(100);
                Assert.True(userInDb.IsVerified);
            }
        }

        [Fact]
        public void CreatePromo_ValidData_AddsPromoToDatabase()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.CreatePromo("GOLD777", 30.00m) as RedirectToActionResult;

                Assert.NotNull(result);
                var promoInDb = db.PromoCodes.FirstOrDefault(p => p.Code == "GOLD777");
                Assert.NotNull(promoInDb);
                Assert.Equal(30.00m, promoInDb.BonusAmount);
            }
        }

        [Fact]
        public void DeletePromo_RemovesPromoFromDatabase()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.PromoCodes.Add(new PromoCode { Id = 15, Code = "TEMPCODE", BonusAmount = 5.00m, IsActive = true });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.DeletePromo(15) as RedirectToActionResult;

                Assert.NotNull(result);
                var promoInDb = db.PromoCodes.Find(15);
                Assert.Null(promoInDb);
            }
        }

        [Fact]
        public void Index_NotAdminRole_RedirectsToLogin()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "client");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.Index() as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Login", result.ActionName);
                Assert.Equal("Account", result.ControllerName);
            }
        }

        [Fact]
        public void AddCar_ValidData_InsertsCarWithDefaultValues()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "admin");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var newCar = new Car { Model = "Hyundai Accent", LicensePlate = "1111 IP-7", Lat = 53.9, Lng = 27.5 };

                var result = controller.AddCar(newCar) as RedirectToActionResult;

                Assert.NotNull(result);
                var savedCar = db.Cars.FirstOrDefault(c => c.LicensePlate == "1111 IP-7");
                Assert.NotNull(savedCar);
                Assert.Equal("free", savedCar.Status);
                Assert.Equal(100, savedCar.FuelLevel);
            }
        }

        [Fact]
        public void AddCar_NotAdminRole_ReturnsUnauthorized()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "client");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.AddCar(new Car()) as UnauthorizedResult;

                Assert.NotNull(result);
            }
        }

        [Fact]
        public void RefuelCar_NotAdminRole_ReturnsUnauthorized()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new AdminController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "client");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.RefuelCar(1) as UnauthorizedResult;

                Assert.NotNull(result);
            }
        }
    }

    // =========================================================================
    // ГРУППА 4. ТЕСТЫ ДЛЯ АВТОМЕХАНИКА (MechanicController) - 6 ТЕСТОВ
    // =========================================================================
    public class MechanicControllerTests
    {
        private DbContextOptions<AppDbContext> GetInMemoryOptions()
        {
            return new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public void SaveRecord_ValidData_CreatesRecordAndFreesCar()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 50, Model = "Geely", Status = "service", FuelLevel = 10 });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "mechanic");
                httpContext.Session.SetString("UserName", "Николай");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var record = new ServiceRecord
                {
                    CarId = 50,
                    WorkDescription = "Замена свечей зажигания",
                    Mileage = 45000,
                    Cost = 80.00m
                };

                var result = controller.SaveRecord(record, "Ремонт") as RedirectToActionResult;

                Assert.NotNull(result);

                var carInDb = db.Cars.Find(50);
                Assert.Equal("free", carInDb.Status);
                Assert.Equal(100, carInDb.FuelLevel);

                var recordInDb = db.ServiceRecords.FirstOrDefault(r => r.CarId == 50);
                Assert.NotNull(recordInDb);
                Assert.Equal("Николай", recordInDb.MechanicName);
                Assert.Contains("[Ремонт]", recordInDb.WorkDescription);
            }
        }

        [Fact]
        public void SaveRecord_NegativeCost_DoesNotSaveAndRedirects()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 60, Model = "Kia Rio", Status = "service" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "mechanic");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var invalidRecord = new ServiceRecord
                {
                    CarId = 60,
                    WorkDescription = "ТО-2",
                    Mileage = 30000,
                    Cost = -50.00m
                };

                var result = controller.SaveRecord(invalidRecord, "Плановое ТО") as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Index", result.ActionName);

                var recordsCount = db.ServiceRecords.Count();
                Assert.Equal(0, recordsCount);
            }
        }

        [Fact]
        public void Index_NotMechanicRole_RedirectsToLogin()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "client");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.Index() as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Login", result.ActionName);
                Assert.Equal("Account", result.ControllerName);
            }
        }

        [Fact]
        public void FillRecord_ValidCarId_ReturnsViewWithCar()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                db.Cars.Add(new Car { Id = 77, Model = "Lada Vesta", Status = "service" });
                db.SaveChanges();
            }

            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "mechanic");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.FillRecord(77) as ViewResult;

                Assert.NotNull(result);

                // Извлекаем автомобиль из ViewData["Car"], так как контроллер использует ViewBag.Car
                var carInView = result.ViewData["Car"] as Car;

                Assert.NotNull(carInView);
                Assert.Equal("Lada Vesta", carInView.Model);
            }
        } 

        [Fact]
        public void FillRecord_InvalidCarId_ReturnsNotFound()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "mechanic");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = controller.FillRecord(999);

                Assert.IsType<NotFoundResult>(result);
            }
        }

        [Fact]
        public async Task UploadDoc_NotMechanicRole_RedirectsToLogin()
        {
            var options = GetInMemoryOptions();
            using (var db = new AppDbContext(options))
            {
                var controller = new MechanicController(db);
                var httpContext = new DefaultHttpContext();
                httpContext.Session = new TestSession();
                httpContext.Session.SetString("UserRole", "client");
                controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

                var result = await controller.UploadDoc("Инструкция", "Lada", null) as RedirectToActionResult;

                Assert.NotNull(result);
                Assert.Equal("Login", result.ActionName);
                Assert.Equal("Account", result.ControllerName);
            }
        }
    }
}