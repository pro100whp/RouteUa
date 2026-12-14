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

    public virtual DbSet<CourierShift> CourierShifts { get; set; }

    public virtual DbSet<Customer> Customers { get; set; }

    public virtual DbSet<CustomerAddress> CustomerAddresses { get; set; }

    public virtual DbSet<KeyLocation> KeyLocations { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderItem> OrderItems { get; set; }

    public virtual DbSet<OrderStatus> OrderStatuses { get; set; }

    public virtual DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

    public virtual DbSet<OutageCheck> OutageChecks { get; set; }

    public virtual DbSet<OutageSchedule> OutageSchedules { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<RecurringOrder> RecurringOrders { get; set; }

    public virtual DbSet<RecurringOrderItem> RecurringOrderItems { get; set; }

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
            entity.HasKey(e => e.Id).HasName("PK__Addresse__3214EC07845FAC9A");

            entity.HasIndex(e => new { e.City, e.Street, e.House }, "UQ_Addresses").IsUnique();

            entity.Property(e => e.City)
                .HasMaxLength(100)
                .HasDefaultValue("Київ");
            entity.Property(e => e.House).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.OutageGroup).HasMaxLength(10);
            entity.Property(e => e.RiverBank).HasMaxLength(10);
            entity.Property(e => e.Street).HasMaxLength(200);
        });

        modelBuilder.Entity<AddressNote>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__AddressN__3214EC07E55B3A11");

            entity.HasIndex(e => new { e.AddressId, e.BusinessId }, "IX_AddressNotes_Address");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Text).HasMaxLength(500);

            entity.HasOne(d => d.Address).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__AddressNo__Addre__06CD04F7");

            entity.HasOne(d => d.Business).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__AddressNo__Busin__07C12930");

            entity.HasOne(d => d.Courier).WithMany(p => p.AddressNotes)
                .HasForeignKey(d => d.CourierId)
                .HasConstraintName("FK__AddressNo__Couri__08B54D69");
        });

        modelBuilder.Entity<Business>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Business__3214EC07E72BCA6E");

            entity.Property(e => e.ApiKeyHash).HasMaxLength(200);
            entity.Property(e => e.AutoConfirmMinConfidence).HasDefaultValue(0.8m).HasSentinel(-1m).HasColumnType("decimal(3, 2)");
            entity.Property(e => e.BalancePriority).HasDefaultValue(75).HasSentinel(-1);   // 0 — допустиме значення, а не «не задано»
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DepotAddress).HasMaxLength(300);
            entity.Property(e => e.DepotLatitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.DepotLongitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LiftFloorThreshold).HasDefaultValue(4);
            entity.Property(e => e.LiftWeightThresholdKg)
                .HasDefaultValue(10m)
                .HasColumnType("decimal(8, 2)");
            entity.Property(e => e.Name).HasMaxLength(200);
            entity.Property(e => e.Phone).HasMaxLength(30);
            entity.Property(e => e.RatePerDelivery).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RatePerFloorOnFoot).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.RatePerHour).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.FuelPricePerLiter)
                .HasDefaultValue(60m)
                .HasColumnType("decimal(6, 2)");
            entity.Property(e => e.RatePerKm).HasColumnType("decimal(10, 2)");
        });

        modelBuilder.Entity<Courier>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Couriers__3214EC073F46820C");

            entity.HasIndex(e => e.BusinessId, "IX_Couriers_Business");

            entity.HasIndex(e => e.UserId, "UX_Couriers_UserId")
                .IsUnique()
                .HasFilter("([UserId] IS NOT NULL)");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.DefaultShiftEnd).HasDefaultValue(new TimeOnly(18, 0, 0));
            entity.Property(e => e.DefaultShiftStart).HasDefaultValue(new TimeOnly(9, 0, 0));
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Phone).HasMaxLength(30);

            entity.HasOne(d => d.Business).WithMany(p => p.Couriers)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Couriers__Busine__619B8048");

            entity.HasOne(d => d.DefaultVehicle).WithMany(p => p.Couriers)
                .HasForeignKey(d => d.DefaultVehicleId)
                .HasConstraintName("FK__Couriers__Defaul__656C112C");

            entity.HasOne(d => d.User).WithOne(p => p.Courier)
                .HasForeignKey<Courier>(d => d.UserId)
                .HasConstraintName("FK__Couriers__UserId__628FA481");
        });

        modelBuilder.Entity<CourierLocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__CourierL__3214EC073F3F68A2");

            entity.HasIndex(e => new { e.CourierId, e.RecordedAt }, "IX_CourierLocations_Courier");

            entity.Property(e => e.EventType).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.RecordedAt).HasDefaultValueSql("(sysutcdatetime())");

            entity.HasOne(d => d.Courier).WithMany(p => p.CourierLocations)
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourierLo__Couri__3D2915A8");
        });

        modelBuilder.Entity<CourierPayout>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__CourierP__3214EC07E03876CD");

            entity.HasIndex(e => e.RouteId, "UQ_CourierPayouts_Route").IsUnique();

            entity.Property(e => e.Amount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.Hours).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.Km).HasColumnType("decimal(9, 2)");

            entity.HasOne(d => d.Route).WithOne(p => p.CourierPayout)
                .HasForeignKey<CourierPayout>(d => d.RouteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourierPa__Route__395884C4");
        });

        modelBuilder.Entity<CourierShift>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__CourierS__3214EC07CF71975E");

            entity.HasIndex(e => e.ShiftDate, "IX_CourierShifts_Date");

            entity.HasIndex(e => new { e.CourierId, e.ShiftDate }, "UQ_CourierShifts").IsUnique();

            entity.Property(e => e.DropReason).HasMaxLength(200);

            entity.HasOne(d => d.Courier).WithMany(p => p.CourierShifts)
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CourierSh__Couri__6C190EBB");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.CourierShifts)
                .HasForeignKey(d => d.VehicleId)
                .HasConstraintName("FK__CourierSh__Vehic__6D0D32F4");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Customer__3214EC0734553D5D");

            entity.HasIndex(e => e.BusinessId, "IX_Customers_Business");

            entity.HasIndex(e => new { e.BusinessId, e.Phone }, "UQ_Customers_Business_Phone").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.Phone).HasMaxLength(30);
            entity.Property(e => e.TelegramLinkCode).HasMaxLength(20);

            entity.HasIndex(e => e.TelegramLinkCode, "UX_Customers_TelegramLinkCode").IsUnique().HasFilter("([TelegramLinkCode] IS NOT NULL)");

            entity.HasOne(d => d.Business).WithMany(p => p.Customers)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Customers__Busin__76969D2E");
        });

        modelBuilder.Entity<CustomerAddress>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Customer__3214EC07BB47151A");

            entity.HasIndex(e => e.AddressId, "IX_CustomerAddresses_Address");

            entity.HasIndex(e => new { e.CustomerId, e.AddressId, e.Apartment }, "UQ_CustomerAddresses").IsUnique();

            entity.Property(e => e.Apartment).HasMaxLength(20);
            entity.Property(e => e.Entrance).HasMaxLength(10);
            entity.Property(e => e.Floor).HasDefaultValue(1);
            entity.Property(e => e.Label).HasMaxLength(50);

            entity.HasOne(d => d.Address).WithMany(p => p.CustomerAddresses)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CustomerA__Addre__02084FDA");

            entity.HasOne(d => d.Customer).WithMany(p => p.CustomerAddresses)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__CustomerA__Custo__01142BA1");
        });

        modelBuilder.Entity<KeyLocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__KeyLocat__3214EC075501B0DD");

            entity.HasIndex(e => e.Name, "UQ__KeyLocat__737584F6098AAD3C").IsUnique();

            entity.Property(e => e.Aliases).HasMaxLength(500);
            entity.Property(e => e.Kind).HasMaxLength(20);
            entity.Property(e => e.Latitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Longitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.Name).HasMaxLength(150);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Orders__3214EC076C11A1AB");

            entity.HasIndex(e => new { e.BusinessId, e.DeliveryDate }, "IX_Orders_Business_Date");

            entity.HasIndex(e => e.CustomerAddressId, "IX_Orders_CustomerAddress");

            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.DispatcherNote).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Source)
                .HasMaxLength(20)
                .HasDefaultValue("Manual");
            entity.Property(e => e.TrackingToken)
                .HasMaxLength(40)
                .HasDefaultValueSql("(lower(replace(CONVERT([nvarchar](36),newid()),N'-',N'')))");

            entity.HasIndex(e => e.TrackingToken, "UX_Orders_TrackingToken").IsUnique();
            entity.HasIndex(e => e.RetryOfOrderId, "UX_Orders_RetryOf").IsUnique().HasFilter("([RetryOfOrderId] IS NOT NULL)");
            entity.HasIndex(e => new { e.RecurringOrderId, e.DeliveryDate }, "UX_Orders_Recurring_Date").IsUnique().HasFilter("([RecurringOrderId] IS NOT NULL)");

            entity.HasOne(d => d.ForcedCourier).WithMany().HasForeignKey(d => d.ForcedCourierId);

            entity.HasOne(d => d.RecurringOrder).WithMany(p => p.Orders)
                .HasForeignKey(d => d.RecurringOrderId);

            entity.HasOne(d => d.RetryOfOrder).WithMany(p => p.InverseRetryOfOrder)
                .HasForeignKey(d => d.RetryOfOrderId);

            entity.HasOne(d => d.Business).WithMany(p => p.Orders)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Business__0C85DE4D");

            entity.HasOne(d => d.CustomerAddress).WithMany(p => p.Orders)
                .HasForeignKey(d => d.CustomerAddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Orders__Customer__0D7A0286");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderIte__3214EC071A47BD66");

            entity.HasIndex(e => new { e.OrderId, e.ProductId }, "UQ_OrderItems").IsUnique();

            entity.Property(e => e.UnitPrice).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("FK__OrderItem__Order__151B244E");

            entity.HasOne(d => d.Product).WithMany(p => p.OrderItems)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderItem__Produ__160F4887");
        });

        modelBuilder.Entity<OrderStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderSta__3214EC07C0355EF9");

            entity.HasIndex(e => e.Code, "UQ__OrderSta__A25C5AA74E5660C2").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OrderSta__3214EC07C596839C");

            entity.ToTable("OrderStatusHistory");

            entity.HasIndex(e => new { e.OrderId, e.ChangedAt }, "IX_OrderStatusHistory_Order");

            entity.Property(e => e.ChangedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Reason).HasMaxLength(300);

            entity.HasOne(d => d.ChangedByUser).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.ChangedByUserId)
                .HasConstraintName("FK__OrderStat__Chang__1CBC4616");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__19DFD96B");

            entity.HasOne(d => d.OrderStatus).WithMany(p => p.OrderStatusHistories)
                .HasForeignKey(d => d.OrderStatusId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OrderStat__Order__1AD3FDA4");
        });

        modelBuilder.Entity<OutageCheck>(entity =>
        {
            entity.HasKey(e => new { e.AddressId, e.OutageDate });

            entity.Property(e => e.Error).HasMaxLength(300);
            entity.Property(e => e.Source).HasMaxLength(20);

            entity.HasOne(d => d.Address).WithMany(p => p.OutageChecks)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<OutageSchedule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OutageSc__3214EC07F40D0E71");

            entity.HasIndex(e => e.OutageDate, "IX_OutageSchedules_Date");

            entity.HasIndex(e => new { e.AddressId, e.OutageDate, e.OffFrom }, "UQ_OutageSchedules").IsUnique();

            entity.Property(e => e.FetchedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Source).HasMaxLength(20);

            entity.HasOne(d => d.Address).WithMany(p => p.OutageSchedules)
                .HasForeignKey(d => d.AddressId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__OutageSch__Addre__42E1EEFE");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Products__3214EC074DD5564F");

            entity.HasIndex(e => new { e.BusinessId, e.Name }, "UQ_Products_Business_Name").IsUnique();

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(200);
            entity.Property(e => e.Price).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.UnitWeightKg).HasColumnType("decimal(8, 2)");

            entity.HasOne(d => d.Business).WithMany(p => p.Products)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Products__Busine__71D1E811");
        });

        modelBuilder.Entity<RecurringOrder>(entity =>
        {
            entity.HasIndex(e => e.BusinessId, "IX_RecurringOrders_Business");

            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Frequency).HasMaxLength(20);
            entity.Property(e => e.WeekDays).HasMaxLength(20);

            entity.HasOne(d => d.Business).WithMany()
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.CustomerAddress).WithMany()
                .HasForeignKey(d => d.CustomerAddressId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<RecurringOrderItem>(entity =>
        {
            entity.HasIndex(e => new { e.RecurringOrderId, e.ProductId }, "UQ_RecurringOrderItems").IsUnique();

            entity.HasOne(d => d.Product).WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.RecurringOrder).WithMany(p => p.RecurringOrderItems)
                .HasForeignKey(d => d.RecurringOrderId);
        });

        modelBuilder.Entity<RoadEvent>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoadEven__3214EC0786A404E8");

            entity.HasIndex(e => new { e.Status, e.StartsAt }, "IX_RoadEvents_Status_Time");

            entity.Property(e => e.Advice).HasMaxLength(300);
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
                .HasConstraintName("FK__RoadEvent__KeyLo__4E53A1AA");

            entity.HasOne(d => d.ModeratedByUser).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.ModeratedByUserId)
                .HasConstraintName("FK__RoadEvent__Moder__531856C7");

            entity.HasOne(d => d.RoadEventType).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.RoadEventTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoadEvent__RoadE__4D5F7D71");

            entity.HasOne(d => d.TelegramPost).WithMany(p => p.RoadEvents)
                .HasForeignKey(d => d.TelegramPostId)
                .HasConstraintName("FK__RoadEvent__Teleg__5224328E");
        });

        modelBuilder.Entity<RoadEventType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoadEven__3214EC07BDA2F472");

            entity.HasIndex(e => e.Code, "UQ__RoadEven__A25C5AA789CF65D5").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Roles__3214EC07F0FA143E");

            entity.HasIndex(e => e.Code, "UQ__Roles__A25C5AA73D12226B").IsUnique();

            entity.Property(e => e.Code).HasMaxLength(30);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Routes__3214EC07C03D9179");

            entity.HasIndex(e => e.CourierId, "IX_Routes_Courier");

            entity.HasIndex(e => new { e.RoutePlanId, e.CourierId }, "UQ_Routes_Plan_Courier").IsUnique();

            entity.Property(e => e.ActualKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.PlannedKm).HasColumnType("decimal(9, 2)");

            entity.HasOne(d => d.Courier).WithMany(p => p.Routes)
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Routes__CourierI__282DF8C2");

            entity.HasOne(d => d.RoutePlan).WithMany(p => p.Routes)
                .HasForeignKey(d => d.RoutePlanId)
                .HasConstraintName("FK__Routes__RoutePla__2739D489");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.Routes)
                .HasForeignKey(d => d.VehicleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Routes__VehicleI__29221CFB");
        });

        modelBuilder.Entity<RouteExplanation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RouteExp__3214EC07182E7CEE");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Kind).HasMaxLength(30);
            entity.Property(e => e.Text).HasMaxLength(500);

            entity.HasOne(d => d.RoutePlan).WithMany(p => p.RouteExplanations)
                .HasForeignKey(d => d.RoutePlanId)
                .HasConstraintName("FK__RouteExpl__Route__339FAB6E");

            entity.HasOne(d => d.Courier).WithMany().HasForeignKey(d => d.CourierId);

            entity.HasOne(d => d.Order).WithMany(p => p.RouteExplanations)
                .HasForeignKey(d => d.OrderId);

            entity.HasOne(d => d.RouteStop).WithMany(p => p.RouteExplanations)
                .HasForeignKey(d => d.RouteStopId)
                .HasConstraintName("FK__RouteExpl__Route__3493CFA7");
        });

        modelBuilder.Entity<RoutePlan>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoutePla__3214EC07716C408E");

            entity.HasIndex(e => new { e.BusinessId, e.PlanDate }, "IX_RoutePlans_Business_Date");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EconomyKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.SpreadReason).HasMaxLength(300);
            entity.Property(e => e.ManualKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.NaiveKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.OptimizedKm).HasColumnType("decimal(9, 2)");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Draft");

            entity.HasOne(d => d.Business).WithMany(p => p.RoutePlans)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoutePlan__Busin__1F98B2C1");

            entity.HasOne(d => d.CreatedByUser).WithMany(p => p.RoutePlans)
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RoutePlan__Creat__22751F6C");
        });

        modelBuilder.Entity<RouteStop>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RouteSto__3214EC07AED07F55");

            entity.HasIndex(e => e.OrderId, "IX_RouteStops_Order");

            entity.HasIndex(e => new { e.RouteId, e.Sequence }, "UQ_RouteStops_Sequence").IsUnique();

            entity.Property(e => e.DeliveredLatitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.DeliveredLongitude).HasColumnType("decimal(9, 6)");
            entity.Property(e => e.ServiceMinutes).HasDefaultValue(5);
            entity.Property(e => e.ManualNote).HasMaxLength(300);

            entity.HasOne(d => d.Order).WithMany(p => p.RouteStops)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__RouteStop__Order__2DE6D218");

            entity.HasOne(d => d.Route).WithMany(p => p.RouteStops)
                .HasForeignKey(d => d.RouteId)
                .HasConstraintName("FK__RouteStop__Route__2CF2ADDF");
        });

        modelBuilder.Entity<TelegramChannel>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Telegram__3214EC07E305FE48");

            entity.HasIndex(e => e.Username, "UQ__Telegram__536C85E482035000").IsUnique();

            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LastError).HasMaxLength(300);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Username).HasMaxLength(100);
        });

        modelBuilder.Entity<TelegramPost>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Telegram__3214EC077FEE5AF5");

            entity.HasIndex(e => new { e.TelegramChannelId, e.MessageId }, "UQ_TelegramPosts").IsUnique();

            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("New");
            entity.Property(e => e.StatusNote).HasMaxLength(300);
            entity.Property(e => e.Url).HasMaxLength(300);

            entity.HasOne(d => d.TelegramChannel).WithMany(p => p.TelegramPosts)
                .HasForeignKey(d => d.TelegramChannelId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__TelegramP__Teleg__489AC854");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Users__3214EC0751D169E8");

            entity.HasIndex(e => e.BusinessId, "IX_Users_Business");

            entity.HasIndex(e => e.Login, "UQ__Users__5E55825BFBFCC8CA").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Login).HasMaxLength(100);
            entity.Property(e => e.PasswordHash).HasMaxLength(200);
            entity.Property(e => e.Phone).HasMaxLength(30);

            entity.HasOne(d => d.Business).WithMany(p => p.Users)
                .HasForeignKey(d => d.BusinessId)
                .HasConstraintName("FK__Users__BusinessI__571DF1D5");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Users__RoleId__5812160E");
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Vehicles__3214EC07E196243E");

            entity.HasIndex(e => e.BusinessId, "IX_Vehicles_Business");

            entity.Property(e => e.CapacityKg).HasColumnType("decimal(8, 2)");
            entity.Property(e => e.FuelPer100Km).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.PlateNumber).HasMaxLength(20);

            entity.HasOne(d => d.Business).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.BusinessId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Vehicles__Busine__5CD6CB2B");

            entity.HasOne(d => d.VehicleType).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.VehicleTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK__Vehicles__Vehicl__5DCAEF64");
        });

        modelBuilder.Entity<VehicleType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__VehicleT__3214EC077C5535FE");

            entity.HasIndex(e => e.Name, "UQ__VehicleT__737584F6B44EC978").IsUnique();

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
            entity.Property(e => e.Source).HasMaxLength(20);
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
