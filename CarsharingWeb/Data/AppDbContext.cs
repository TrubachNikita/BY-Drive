using CarsharingWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CarsharingWeb.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<User> Users { get; set; }
        public DbSet<Car> Cars { get; set; }
        public DbSet<RentalSession> RentalSessions { get; set; }
        public DbSet<PromoCode> PromoCodes { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Создает уникальный индекс на колонку FullName
            modelBuilder.Entity<User>()
                .HasIndex(u => u.FullName)
                .IsUnique();

            base.OnModelCreating(modelBuilder);
        }
        public DbSet<ServiceRecord> ServiceRecords { get; set; }
        public DbSet<Documentation> Documentations { get; set; }
    }
}