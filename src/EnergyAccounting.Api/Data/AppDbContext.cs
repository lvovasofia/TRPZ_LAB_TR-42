using EnergyAccounting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("Users");
            user.HasKey(u => u.Id);
            user.Property(u => u.Email).IsRequired().HasMaxLength(256);
            user.Property(u => u.PasswordHash).IsRequired();
            user.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Recipe>(recipe =>
        {
            recipe.ToTable("Recipes");
            recipe.HasKey(r => r.Id);
            recipe.Property(r => r.Name).IsRequired().HasMaxLength(200);
            recipe.HasIndex(r => new { r.OwnerId, r.Name }).IsUnique();

            recipe.HasOne<User>()
                .WithMany()
                .HasForeignKey(r => r.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);

            recipe.HasMany(r => r.Ingredients)
                .WithOne()
                .HasForeignKey(i => i.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Ingredient>(ingredient =>
        {
            ingredient.ToTable("Ingredients");
            ingredient.HasKey(i => i.Id);
            ingredient.Property(i => i.Name).IsRequired().HasMaxLength(200);
            ingredient.Property(i => i.Unit).IsRequired().HasMaxLength(50);
            ingredient.Property(i => i.Quantity).IsRequired();
        });

        modelBuilder.Entity<ScheduleEntry>(entry =>
        {
            entry.ToTable("ScheduleEntries");
            entry.HasKey(e => e.Id);
            entry.HasIndex(e => new { e.UserId, e.Day, e.Meal }).IsUnique();

            entry.HasOne<User>()
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entry.HasOne(e => e.Recipe)
                .WithMany()
                .HasForeignKey(e => e.RecipeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}