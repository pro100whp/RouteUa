using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using RouteUa.Domain.Entities;

namespace RouteUa.Infrastructure.Persistence;

public partial class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Address> Addresses { get; set; }

    public virtual DbSet<AddressNote> AddressNotes { get; set; }

    public virtual DbSet<Business> Businesses { get; set; }

    public virtual DbSet<Courier> Couriers { get; set; }

    public virtual DbSet<CourierLocation> CourierLocations { get; set; }

    public virtual DbSet<CourierPayout> CourierPayouts { get; set; }

    public virtual DbSet<Customer> Customers { get; set; }

    public virtual DbSet<CustomerAddress> CustomerAddresses { get; set; }

    public virtual DbSet<KeyLocation> KeyLocations { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderItem> OrderItems { get; set; }

    public virtual DbSet<OrderStatus> OrderStatuses { get; set; }

    public virtual DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

    public virtual DbSet<OutageSchedule> OutageSchedules { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<RoadEvent> RoadEvents { get; set; }

    public virtual DbSet<RoadEventType> RoadEventTypes { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Route> Routes { get; set; }

    public virtual DbSet<RouteExplanation> RouteExplanations { get; set; }

    public virtual DbSet<RoutePlan> RoutePlans { get; set; }

    public virtual DbSet<RouteStop> RouteStops { get; set; }

    public virtual DbSet<TelegramChannel> TelegramChannels { get; set; }

    public virtual DbSet<TelegramPost> TelegramPosts { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Vehicle> Vehicles { get; set; }

    public virtual DbSet<VehicleType> VehicleTypes { get; set; }

    public virtual DbSet<VwCourierPayout> VwCourierPayouts { get; set; }

    public virtual DbSet<VwOrderCurrentStatus> VwOrderCurrentStatuses { get; set; }

    public virtual DbSet<VwOrderDetail> VwOrderDetails { get; set; }

    public virtual DbSet<VwPlanSaving> VwPlanSavings { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Address>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Addresse__3214EC078BABCCF2");

            entity.HasIndex(e => new { e.City, e.Street, e.House }, "UQ_Addresses").IsUnique();

            entity.Property(e => e.City)
                .HasMaxLength(100)
                .HasDefaultValue("Київ");
            entity.Property(e => e.House).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.RiverBank).HasMaxLength(10);
            entity.Property(e => e.Street).HasMaxLength(200);
        });

        modelBuilder.Entity<AddressNote>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AddressN__3214EC071C873B8F");

            entity.HasIndex(e => new { e.AddressId, e.BusinessId }, "IX_AddressNotes_Address");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Text).HasMaxLength(500);

            entity.HasOne(d => d.Address).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__AddressNo__Addre__7B5B524B");

            entity.HasOne(d => d.Business).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__AddressNo__Busin__7C4F7684");

            entity.HasOne(d => d.Courier).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.CourierId)
                .HasConstraintName("FK__AddressNo__Couri__7D439ABD");
        });

        modelBuilder.Entity<Business>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Business__3214EC07C704CBCD");

            entity.Property(e => e.ApiKeyHash).HasMaxLength(200);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DepotAddress).HasMaxLength(300);
            entity.Property(e => e.DepotLatitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.DepotLongitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LiftFloorThreshold).HasDefaultValue(5);
            entity.Property(e => e.LiftWeightThresholdKg)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(8, 2)");
            entity.Property(e => e.Name).HasMaxLength(200);
            entity.Property(e => e.Phone).HasMaxLength(30);
            entity.Property(e => e.RatePerDelivery).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RatePerHour).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RatePerKm).HasColumnType("decimal(10, 2)");
        });

        modelBuilder.Entity<Courier>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Couriers__3214EC070263D83C");

            entity.HasIndex(e => e.BusinessId, "IX_Couriers_Business");

            entity.HasIndex(e => e.UserId, "UX_Couriers_UserId")
                .IsUnique()
                .HasFilter("([UserId] IS NOT NULL)");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Phone).HasMaxLength(30);

            entity.HasOne(d => d.Business).WithMany(p => p.Couriers)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Couriers__Busine__5AEE82B9");

            entity.HasOne(d => d.User).WithOne(p => p.Courier)
                .HasForeignKey<Courier>(d => d.UserId)
                .HasConstraintName("FK__Couriers__UserId__5BE2A6F2");
        });

        modelBuilder.Entity<CourierLocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__CourierL__3214EC07DCFBCADE");

            entity.HasIndex(e => new { e.CourierId, e.RecordedAt }, "IX_CourierLocations_Courier");

            entity.Property(e => e.EventType).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.RecordedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Courier).WithMany(p => p.CourierLocations)
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourierLo__Couri__31B762FC");
        });

        modelBuilder.Entity<CourierPayout>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__CourierP__3214EC0791AC41A6");

            entity.HasIndex(e => e.RouteId, "UQ_CourierPayouts_Route").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.Hours).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Km).HasColumnType("decimal(9, 2)");

            entity.HasOne(d => d.Route).WithOne(p => p.CourierPayout)
                .HasForeignKey<CourierPayout>(d => d.RouteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourierPa__Route__2DE6D218");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Customer__3214EC073C274951");

            entity.HasIndex(e => e.BusinessId, "IX_Customers_Business");

            entity.HasIndex(e => new { e.BusinessId, e.Phone }, "UQ_Customers_Business_Phone").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.Phone).HasMaxLength(30);

            entity.HasOne(d => d.Business).WithMany(p => p.Customers)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Customers__Busin__6B24EA82");
        });

        modelBuilder.Entity<CustomerAddress>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Customer__3214EC07FDC58F1D");

            entity.HasIndex(e => e.AddressId, "IX_CustomerAddresses_Address");

            entity.HasIndex(e => new { e.CustomerId, e.AddressId, e.Apartment }, "UQ_CustomerAddresses").IsUnique();

            entity.Property(e => e.Apartment).HasMaxLength(20);
            entity.Property(e => e.Entrance).HasMaxLength(10);
            entity.Property(e => e.Floor).HasDefaultValue(1);
            entity.Property(e => e.Label).HasMaxLength(50);

            entity.HasOne(d => d.Address).WithMany(p => p.CustomerAddresses)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CustomerA__Addre__76969D2E");

            entity.HasOne(d => d.Customer).WithMany(p => p.CustomerAddresses)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CustomerA__Custo__75A278F5");
        });

        modelBuilder.Entity<KeyLocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__KeyLocat__3214EC0794974F96");

            entity.HasIndex(e => e.Name, "UQ__KeyLocat__737584F6EB626D22").IsUnique();

            entity.Property(e => e.Aliases).HasMaxLength(500);
            entity.Property(e => e.Kind).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Name).HasMaxLength(150);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Orders__3214EC07DCB0D7D7");

            entity.HasIndex(e => new { e.BusinessId, e.DeliveryDate }, "IX_Orders_Business_Date");

            entity.HasIndex(e => e.CustomerAddressId, "IX_Orders_CustomerAddress");

            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Source)
                .HasMaxLength(20)
                .HasDefaultValue("Manual");

            entity.HasOne(d => d.Business).WithMany(p => p.Orders)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Business__01142BA1");

            entity.HasOne(d => d.CustomerAddress).WithMany(p => p.Orders)
                .HasForeignKey(d => d.CustomerAddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Customer__02084FDA");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderIte__3214EC07E09D924C");

            entity.HasIndex(e => new { e.OrderId, e.ProductId }, "UQ_OrderItems").IsUnique();

            entity.Property(e => e.UnitPrice).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__OrderItem__Order__09A971A2");

            entity.HasOne(d => d.Product).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderItem__Produ__0A9D95DB");
        });

        modelBuilder.Entity<OrderStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderSta__3214EC07A7FD0DF6");

            entity.HasIndex(e => e.Code, "UQ__OrderSta__A25C5AA7D627BAFA").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderSta__3214EC0702995541");

            entity.ToTable("OrderStatusHistory");

            entity.HasIndex(e => new { e.OrderId, e.ChangedAt }, "IX_OrderStatusHistory_Order");

            entity.Property(e => e.ChangedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Reason).HasMaxLength(300);

            entity.HasOne(d => d.ChangedByUser).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.ChangedByUserId)
                .HasConstraintName("FK__OrderStat__Chang__114A936A");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__0E6E26BF");

            entity.HasOne(d => d.OrderStatus).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderStatusId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__0F624AF8");
        });

        modelBuilder.Entity<OutageSchedule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OutageSc__3214EC0767BAF6EB");

            entity.HasIndex(e => e.OutageDate, "IX_OutageSchedules_Date");

            entity.HasIndex(e => new { e.AddressId, e.OutageDate, e.OffFrom }, "UQ_OutageSchedules").IsUnique();

            entity.Property(e => e.FetchedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Source).HasMaxLength(20);

            entity.HasOne(d => d.Address).WithMany(p => p.OutageSchedules)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OutageSch__Addre__37703C52");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Products__3214EC077FBA0CA2");

            entity.HasIndex(e => new { e.BusinessId, e.Name }, "UQ_Products_Business_Name").IsUnique();

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(200);
            entity.Property(e => e.Price).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.UnitWeightKg).HasColumnType("decimal(8, 2)");

            entity.HasOne(d => d.Business).WithMany(p => p.Products)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Products__Busine__66603565");
        });

        modelBuilder.Entity<RoadEvent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoadEven__3214EC072BF5208D");

            entity.HasIndex(e => new { e.Status, e.StartsAt }, "IX_RoadEvents_Status_Time");

            entity.Property(e => e.AiConfidence).HasColumnType("decimal(3, 2)");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Direction).HasMaxLength(100);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.LocationText).HasMaxLength(300);
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Severity).HasMaxLength(10);
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("New");

            entity.HasOne(d => d.KeyLocation).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.KeyLocationId)
                .HasConstraintName("FK__RoadEvent__KeyLo__40F9A68C");

            entity.HasOne(d => d.ModeratedByUser).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.ModeratedByUserId)
                .HasConstraintName("FK__RoadEvent__Moder__45BE5BA9");

            entity.HasOne(d => d.RoadEventType).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.RoadEventTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoadEvent__RoadE__40058253");

            entity.HasOne(d => d.TelegramPost).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.TelegramPostId)
                .HasConstraintName("FK__RoadEvent__Teleg__44CA3770");
        });

        modelBuilder.Entity<RoadEventType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoadEven__3214EC0709F129FE");

            entity.HasIndex(e => e.Code, "UQ__RoadEven__A25C5AA73B21E3A8").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Roles__3214EC0793D9445D");

            entity.HasIndex(e => e.Code, "UQ__Roles__A25C5AA724078A46").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Routes__3214EC072325F379");

            entity.HasIndex(e => e.CourierId, "IX_Routes_Courier");

            entity.HasIndex(e => new { e.RoutePlanId, e.CourierId }, "UQ_Routes_Plan_Courier").IsUnique();

            entity.Property(e => e.ActualKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.PlannedKm).HasColumnType("decimal(9, 2)");

            entity.HasOne(d => d.Courier).WithMany(p => p.Routes)
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Routes__CourierI__1CBC4616");

            entity.HasOne(d => d.RoutePlan).WithMany(p => p.Routes)
                .HasForeignKey(d => d.RoutePlanId)
                .HasConstraintName("FK__Routes__RoutePla__1BC821DD");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.Routes)
                .HasForeignKey(d => d.VehicleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Routes__VehicleI__1DB06A4F");
        });

        modelBuilder.Entity<RouteExplanation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RouteExp__3214EC07F6432744");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kind).HasMaxLength(30);
            entity.Property(e => e.Text).HasMaxLength(500);

            entity.HasOne(d => d.RoutePlan).WithMany(p => p.RouteExplanations)
                .HasForeignKey(d => d.RoutePlanId)
                .HasConstraintName("FK__RouteExpl__Route__282DF8C2");

            entity.HasOne(d => d.RouteStop).WithMany(p => p.RouteExplanations)
                .HasForeignKey(d => d.RouteStopId)
                .HasConstraintName("FK__RouteExpl__Route__29221CFB");
        });

        modelBuilder.Entity<RoutePlan>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoutePla__3214EC07AF332F39");

            entity.HasIndex(e => new { e.BusinessId, e.PlanDate }, "IX_RoutePlans_Business_Date");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.NaiveKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.OptimizedKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Draft");

            entity.HasOne(d => d.Business).WithMany(p => p.RoutePlans)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoutePlan__Busin__14270015");

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.RoutePlans)
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoutePlan__Creat__17036CC0");
        });

        modelBuilder.Entity<RouteStop>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RouteSto__3214EC07450A91A4");

            entity.HasIndex(e => e.OrderId, "IX_RouteStops_Order");

            entity.HasIndex(e => new { e.RouteId, e.Sequence }, "UQ_RouteStops_Sequence").IsUnique();

            entity.Property(e => e.DeliveredLatitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.DeliveredLongitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.ServiceMinutes).HasDefaultValue(5);

            entity.HasOne(d => d.Order).WithMany(p => p.RouteStops)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RouteStop__Order__22751F6C");

            entity.HasOne(d => d.Route).WithMany(p => p.RouteStops)
                .HasForeignKey(d => d.RouteId)
                .HasConstraintName("FK__RouteStop__Route__2180FB33");
        });

        modelBuilder.Entity<TelegramChannel>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Telegram__3214EC07B0DD2EB5");

            entity.HasIndex(e => e.Username, "UQ__Telegram__536C85E465F187A6").IsUnique();

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Username).HasMaxLength(100);
        });

        modelBuilder.Entity<TelegramPost>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Telegram__3214EC07C0C70557");

            entity.HasIndex(e => new { e.TelegramChannelId, e.MessageId }, "UQ_TelegramPosts").IsUnique();

            entity.Property(e => e.Url).HasMaxLength(300);

            entity.HasOne(d => d.TelegramChannel).WithMany(p => p.TelegramPosts)
                .HasForeignKey(d => d.TelegramChannelId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__TelegramP__Teleg__3D2915A8");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Users__3214EC07E3583257");

            entity.HasIndex(e => e.BusinessId, "IX_Users_Business");

            entity.HasIndex(e => e.Login, "UQ__Users__5E55825BDF693B7C").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Login).HasMaxLength(100);
            entity.Property(e => e.PasswordHash).HasMaxLength(200);
            entity.Property(e => e.Phone).HasMaxLength(30);

            entity.HasOne(d => d.Business).WithMany(p => p.Users)
                .HasForeignKey(d => d.BusinessId)
                .HasConstraintName("FK__Users__BusinessI__5535A963");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Users__RoleId__5629CD9C");
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Vehicles__3214EC076E5100BC");

            entity.HasIndex(e => e.BusinessId, "IX_Vehicles_Business");

            entity.Property(e => e.CapacityKg).HasColumnType("decimal(8, 2)");
            entity.Property(e => e.FuelPer100Km).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.PlateNumber).HasMaxLength(20);

            entity.HasOne(d => d.Business).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Vehicles__Busine__60A75C0F");

            entity.HasOne(d => d.VehicleType).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.VehicleTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Vehicles__Vehicl__619B8048");
        });

        modelBuilder.Entity<VehicleType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__VehicleT__3214EC07587497A0");

            entity.HasIndex(e => e.Name, "UQ__VehicleT__737584F60477690E").IsUnique();

            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<VwCourierPayout>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_CourierPayouts");

            entity.Property(e => e.Amount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.CourierName).HasMaxLength(200);
            entity.Property(e => e.Hours).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Km).HasColumnType("decimal(9, 2)");
        });

        modelBuilder.Entity<VwOrderCurrentStatus>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_OrderCurrentStatus");

            entity.Property(e => e.StatusCode).HasMaxLength(30);
            entity.Property(e => e.StatusName).HasMaxLength(100);
        });

        modelBuilder.Entity<VwOrderDetail>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_OrderDetails");

            entity.Property(e => e.Apartment).HasMaxLength(20);
            entity.Property(e => e.CustomerName).HasMaxLength(200);
            entity.Property(e => e.CustomerPhone).HasMaxLength(30);
            entity.Property(e => e.House).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.RiverBank).HasMaxLength(10);
            entity.Property(e => e.StatusCode).HasMaxLength(30);
            entity.Property(e => e.StatusName).HasMaxLength(100);
            entity.Property(e => e.Street).HasMaxLength(200);
            entity.Property(e => e.TotalPrice).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.TotalWeightKg).HasColumnType("decimal(38, 2)");
        });

        modelBuilder.Entity<VwPlanSaving>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("vw_PlanSavings");

            entity.Property(e => e.NaiveKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.OptimizedKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.RoutePlanId).ValueGeneratedOnAdd();
            entity.Property(e => e.SavedKm).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.SavedPercent).HasColumnType("decimal(5, 1)");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
