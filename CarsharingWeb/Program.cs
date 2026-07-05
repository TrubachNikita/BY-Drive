using CarsharingWeb.Data;
using CarsharingWeb.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. СЕРВИСЫ
builder.Services.AddControllersWithViews();
builder.Services.AddSession(); // Сессии для авторизации
builder.Services.AddHttpContextAccessor();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

// 2. MIDDLEWARE (ПОРЯДОК ВАЖЕН)
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// ВАЖНО: UseSession должен быть строго ПОСЛЕ UseRouting, но ПЕРЕД MapControllerRoute
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 3. ИНИЦИАЛИЗАЦИЯ ДАННЫХ (Блок Seeding)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated(); // Создаем БД если нет

    // 1. Создаем Админа (если нет)
    if (!db.Users.Any(u => u.Email == "admin@carsharing.by"))
    {
        db.Users.Add(new CarsharingWeb.Models.User
        {
            FullName = "Администратор",
            Email = "admin@carsharing.by",
            Password = "123",
            Role = "admin",
            IsVerified = true,
            Status = "active"
        });
    }
    if (!db.PromoCodes.Any())
    {
        db.PromoCodes.Add(new CarsharingWeb.Models.PromoCode
        {
            Code = "START",
            BonusAmount = 15.00m, // Даст 15 рублей
            IsActive = true
        });
        db.SaveChanges();
    }
    // 2. Создаем Яна (если нет)
    if (!db.Users.Any(u => u.FullName == "Ян Каліноўскі"))
    {
        db.Users.Add(new CarsharingWeb.Models.User
        {
            FullName = "Ян Каліноўскі",
            Email = "jan@mail.ru", // Добавили почту для входа
            Password = "123",
            DriverLicense = "ВУ 1234567",
            Balance = 50.00m,
            IsVerified = true,
            Status = "active",
            Role = "client"
        });
    }
    // В Program.cs в блоке Seeding
    if (!db.Users.Any(u => u.Email == "tech@mail.by"))
    {
        db.Users.Add(new User
        {
            FullName = "Николай Механик",
            Email = "tech@mail.by",
            Password = "123",
            Role = "mechanic",
            IsVerified = true
        });
    }
    // 3. Создаем Автомобили (если нет)
    if (!db.Cars.Any())
    {
        db.Cars.AddRange(
            new CarsharingWeb.Models.Car
            {
                LicensePlate = "7777 AB-7",
                Model = "VW Polo",
                CarClass = "Эконом",
                Status = "free",
                FuelLevel = 85,
                TariffPerMin = 0.35m,
                Lat = 53.9006,
                Lng = 27.5590,
                ImageUrl = "https://yastatic.net/s3/vertis-frontend/auto/cars/polo_white.png"
            },
            new CarsharingWeb.Models.Car
            {
                LicensePlate = "0001 MI-7",
                Model = "Geely Tugella",
                CarClass = "Комфорт",
                Status = "free",
                FuelLevel = 60,
                TariffPerMin = 0.55m,
                Lat = 53.9150,
                Lng = 27.5400,
                ImageUrl = "https://geely-belarus.by/upload/iblock/88b/88b1f7b0f69a19c6e6e8e8e8e8e8e8e8.png"
            },
            new CarsharingWeb.Models.Car
            {
                LicensePlate = "BOSS 007",
                Model = "Mercedes E-Class",
                CarClass = "Бизнес",
                Status = "free",
                FuelLevel = 100,
                TariffPerMin = 0.95m,
                Lat = 53.8950,
                Lng = 27.5850,
                ImageUrl = "https://mbsm.by/upload/iblock/c3a/c3a1b2b3b4b5b6b7b8b9b0b1b2b3b4b5.png"
            }
        );
    }

    db.SaveChanges();
}

app.Run();