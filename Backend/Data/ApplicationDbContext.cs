using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;
using HoodLab.Api.Models;

namespace HoodLab.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Brand> Brands { get; set; }
    public DbSet<Color> Colors { get; set; }
    public DbSet<Size> Sizes { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductVariant> ProductVariants { get; set; }
    public DbSet<ProductVariantSize> ProductVariantSizes { get; set; }
    public DbSet<Cart> Carts { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderItem> OrderItems { get; set; }
    public DbSet<Review> Reviews { get; set; }
    public DbSet<Slider> Sliders { get; set; }
    public DbSet<News> News { get; set; }
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<ReturnRequest> ReturnRequests { get; set; }
    public DbSet<ReturnRequestItem> ReturnRequestItems { get; set; }
    public DbSet<ReturnRequestImage> ReturnRequestImages { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Value converter for List<string> to JSON string
        var listStringConverter = new ValueConverter<List<string>?, string?>(
            v => v == null ? null : JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => string.IsNullOrEmpty(v) ? null : JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null));

        // Configure Product.ImageUrls
        modelBuilder.Entity<Product>()
            .Property(e => e.ImageUrls)
            .HasConversion(listStringConverter)
            .HasColumnType("nvarchar(max)");

        // Configure Review.ImageUrls
        modelBuilder.Entity<Review>()
            .Property(e => e.ImageUrls)
            .HasConversion(listStringConverter)
            .HasColumnType("nvarchar(max)");

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<ProductVariant>(entity =>
        {
            entity.HasIndex(e => new { e.ProductId, e.ColorId }).IsUnique();
        });

        modelBuilder.Entity<ProductVariantSize>(entity =>
        {
            entity.HasIndex(e => new { e.ProductVariantId, e.SizeId }).IsUnique();
        });

        modelBuilder.Entity<Cart>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.ProductVariantId, e.SizeId }).IsUnique();
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasIndex(e => e.Token).IsUnique();
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Order)
                  .WithMany()
                  .HasForeignKey(e => e.OrderId)
                  .OnDelete(DeleteBehavior.SetNull);
            
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => new { e.UserId, e.IsRead });
        });

        modelBuilder.Entity<ReturnRequest>(entity =>
        {
            entity.HasOne(e => e.Order)
                  .WithMany()
                  .HasForeignKey(e => e.OrderId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.ReturnStatus);
        });

        modelBuilder.Entity<ReturnRequestItem>(entity =>
        {
            entity.HasOne(e => e.ReturnRequest)
                  .WithMany(r => r.Items)
                  .HasForeignKey(e => e.ReturnRequestId)
                  .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.OrderItem)
                  .WithMany()
                  .HasForeignKey(e => e.OrderItemId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReturnRequestImage>(entity =>
        {
            entity.HasOne(e => e.ReturnRequest)
                  .WithMany(r => r.Images)
                  .HasForeignKey(e => e.ReturnRequestId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}


