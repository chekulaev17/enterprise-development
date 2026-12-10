using FoodDelivery.Domain.Data;
using FoodDelivery.Domain.Models;
using FoodDelivery.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace FoodDelivery.Infrastructure.EfCore;

/// <summary>
/// Контекст базы данных службы доставки еды
/// </summary>
/// <param name="options">Параметры подключения к MySQL</param>
public sealed class FoodDeliveryDbContext(DbContextOptions<FoodDeliveryDbContext> options)
    : DbContext(options)
{
    /// <summary>Категории блюд</summary>
    public DbSet<Category> Categories => Set<Category>();

    /// <summary>Клиенты</summary>
    public DbSet<Customer> Customers => Set<Customer>();

    /// <summary>Рестораны</summary>
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();

    /// <summary>Блюда</summary>
    public DbSet<Dish> Dishes => Set<Dish>();

    /// <summary>Заказы</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>Позиции заказов</summary>
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    /// <inheritdoc/>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException mysql && IsConflict(mysql))
        {
            throw Conflict(mysql, exception);
        }
    }

    internal static async Task DeleteAsync<TEntity>(IQueryable<TEntity> entities, CancellationToken cancellationToken)
        where TEntity : class
    {
        try
        {
            await entities.ExecuteDeleteAsync(cancellationToken);
        }
        catch (MySqlException exception) when (IsConflict(exception))
        {
            throw Conflict(exception, exception);
        }
    }

    private static bool IsConflict(MySqlException exception)
    {
        return exception.Number is 1205 or 1213 or 1451 or 1452;
    }

    private static StorageConflictException Conflict(MySqlException exception, Exception cause)
    {
        var message = exception.Number is 1205 or 1213
            ? "Данные изменяются другим запросом. Повторите операцию."
            : "Операция нарушает связь между сущностями.";

        return new StorageConflictException(message, cause);
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var data = new FoodDeliveryData();

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");
            entity.Property(category => category.Name).HasColumnName("name").HasMaxLength(100);
            entity.Property(category => category.Id).HasColumnName("id");
            entity.HasData(data.Categories);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("customers");
            entity.Property(customer => customer.LastName).HasColumnName("last_name").HasMaxLength(100);
            entity.Property(customer => customer.FirstName).HasColumnName("first_name").HasMaxLength(100);
            entity.Property(customer => customer.Patronymic).HasColumnName("patronymic").HasMaxLength(100);
            entity.Property(customer => customer.Phone).HasColumnName("phone").HasMaxLength(30);
            entity.Property(customer => customer.DeliveryAddress).HasColumnName("delivery_address").HasMaxLength(255);
            entity.Property(customer => customer.Id).HasColumnName("id");
            entity.HasData(data.Customers);
        });

        modelBuilder.Entity<Restaurant>(entity =>
        {
            entity.ToTable("restaurants");
            entity.Property(restaurant => restaurant.Name).HasColumnName("name").HasMaxLength(100);
            entity.Property(restaurant => restaurant.Address).HasColumnName("address").HasMaxLength(255);
            entity.Property(restaurant => restaurant.Rating).HasColumnName("rating").HasPrecision(3, 2);
            entity.Property(restaurant => restaurant.Id).HasColumnName("id");
            entity.Property(restaurant => restaurant.OpeningTime).HasColumnName("opening_time");
            entity.Property(restaurant => restaurant.ClosingTime).HasColumnName("closing_time");
            entity.HasData(data.Restaurants);
        });

        modelBuilder.Entity<Dish>(entity =>
        {
            entity.ToTable("dishes");
            entity.Property(dish => dish.Name).HasColumnName("name").HasMaxLength(100);
            entity.Property(dish => dish.Price).HasColumnName("price").HasPrecision(18, 2);
            entity.Property(dish => dish.Id).HasColumnName("id");
            entity.Property(dish => dish.Weight).HasColumnName("weight");
            entity.Property(dish => dish.CategoryId).HasColumnName("category_id");
            entity.Property(dish => dish.RestaurantId).HasColumnName("restaurant_id");

            entity.HasIndex(dish => new { dish.Id, dish.RestaurantId }).IsUnique();

            entity.HasOne(dish => dish.Category)
                .WithMany()
                .HasForeignKey(dish => dish.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(dish => dish.Restaurant)
                .WithMany()
                .HasForeignKey(dish => dish.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasData(data.Dishes.Select(dish => new
            {
                dish.Id,
                dish.Name,
                dish.Weight,
                dish.Price,
                CategoryId = dish.Category.Id,
                RestaurantId = dish.Restaurant.Id
            }));
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.Property(order => order.Id).HasColumnName("id");
            entity.Property(order => order.CreatedAt).HasColumnName("created_at");
            entity.Property(order => order.DeliveredAt).HasColumnName("delivered_at");
            entity.Property(order => order.CustomerId).HasColumnName("customer_id");
            entity.Property(order => order.RestaurantId).HasColumnName("restaurant_id");

            entity.HasIndex(order => new { order.Id, order.RestaurantId }).IsUnique();

            entity.HasOne(order => order.Customer)
                .WithMany()
                .HasForeignKey(order => order.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(order => order.Restaurant)
                .WithMany()
                .HasForeignKey(order => order.RestaurantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(order => order.Items)
                .WithOne()
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasData(data.Orders.Select(order => new
            {
                order.Id,
                order.CreatedAt,
                order.DeliveredAt,
                CustomerId = order.Customer.Id,
                RestaurantId = order.Restaurant.Id
            }));
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items");
            entity.Property(item => item.UnitPrice).HasColumnName("unit_price").HasPrecision(18, 2);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.OrderId).HasColumnName("order_id");
            entity.Property(item => item.DishId).HasColumnName("dish_id");
            entity.Property(item => item.RestaurantId).HasColumnName("restaurant_id");
            entity.Property(item => item.Quantity).HasColumnName("quantity");

            // Индексы нужны для составных внешних ключей из NormalizeMySqlSchema.
            entity.HasIndex(item => new { item.OrderId, item.RestaurantId });
            entity.HasIndex(item => new { item.DishId, item.RestaurantId });

            entity.HasOne(item => item.Dish)
                .WithMany()
                .HasForeignKey(item => item.DishId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasData(data.Orders.SelectMany(order => order.Items).Select(item => new
            {
                item.Id,
                item.OrderId,
                item.DishId,
                item.RestaurantId,
                item.Quantity,
                item.UnitPrice
            }));
        });
    }
}
