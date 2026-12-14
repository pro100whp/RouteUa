using RouteUa.Application.Planning;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Склеювання замовлень на одну адресу (розділ 7, крок 1).
public class StopMergerTests
{
    [Fact]
    public void Merge_SameAddress_OneStopWithSummedWeight()
    {
        var stops = StopMerger.Merge([Order(1, addressId: 7, kg: 40, seats: 2), Order(2, addressId: 7, kg: 20, seats: 1), Order(3, addressId: 8)]);

        Assert.Equal(2, stops.Count);
        var merged = stops.Single(s => s.AddressId == 7);
        Assert.Equal([1, 2], merged.Orders.Select(o => o.OrderId));
        Assert.Equal(60, merged.WeightKg);
        Assert.Equal(3, merged.Seats);
        Assert.Equal([1, 2], stops.Select(s => s.Index));      // індекси з 1: нуль — склад
    }

    [Fact]
    public void Merge_NonOverlappingWindows_SeparateVisits()
    {
        var stops = StopMerger.Merge([
            Order(1, addressId: 7, from: new TimeOnly(9, 0), to: new TimeOnly(11, 0)),
            Order(2, addressId: 7, from: new TimeOnly(15, 0), to: new TimeOnly(17, 0)),
        ]);

        Assert.Equal(2, stops.Count);
    }

    [Fact]
    public void Merge_OverlappingWindows_CommonWindowIsIntersection()
    {
        var stop = StopMerger.Merge([
            Order(1, addressId: 7, from: new TimeOnly(9, 0), to: new TimeOnly(13, 0)),
            Order(2, addressId: 7, from: new TimeOnly(11, 0), to: new TimeOnly(17, 0)),
        ]).Single();

        Assert.Equal(new TimeOnly(11, 0), stop.WindowFrom);
        Assert.Equal(new TimeOnly(13, 0), stop.WindowTo);
    }
}

// Правило «потрібен ліфт» і час обслуговування.
public class ServiceTimeRulesTests
{
    [Theory]
    [InlineData(9, 40, true, true)]     // високо, важко, ліфт є
    [InlineData(4, 40, true, false)]    // нижче порогу поверху (5)
    [InlineData(9, 8, true, false)]     // легше порогу ваги (10 кг)
    [InlineData(9, 40, false, false)]   // ліфта в будинку немає — несуть пішки завжди, правило не діє
    [InlineData(5, 10, true, true)]     // рівно на порогах
    public void NeedsLift_UsesBusinessThresholds(int floor, int kg, bool hasLift, bool expected)
    {
        Assert.Equal(expected, ServiceTimeRules.NeedsLift(Order(1, floor: floor, kg: kg, hasLift: hasLift), Settings));
    }

    [Fact]
    public void ServiceMinutes_BaseFiveMinutesPlusFloorsOnFoot()
    {
        var noLift = Stop(1, Order(1, floor: 5, hasLift: false));
        var withLift = Stop(1, Order(1, floor: 5, hasLift: true));

        Assert.Equal(5 + 4, ServiceTimeRules.ServiceMinutes(noLift, liftWorks: true));   // 4 поверхи пішки
        Assert.Equal(5, ServiceTimeRules.ServiceMinutes(withLift, liftWorks: true));
        Assert.Equal(5 + 4, ServiceTimeRules.ServiceMinutes(withLift, liftWorks: false)); // світла немає — пішки
    }

    [Fact]
    public void ServiceMinutes_MergedOrder_AddsTwoMinutesEach()
    {
        var stop = Stop(1, Order(1, addressId: 7, floor: 1), Order(2, addressId: 7, floor: 1));
        Assert.Equal(5 + 2, ServiceTimeRules.ServiceMinutes(stop, liftWorks: true));
    }
}

// ETA: час у дорозі + обслуговування, вікна, світло.
public class RouteTimelineTests
{
    [Fact]
    public void Calculate_ArrivalIsTravelPlusPreviousService()
    {
        var stops = new[] { Stop(1, Order(1)), Stop(2, Order(2)) };
        var route = RouteTimeline.Calculate(Courier(1), stops, Uniform(3, 10), Settings);

        Assert.Equal(9 * 60 + 10, route.Stops[0].ArrivalMinute);            // 09:10
        Assert.Equal(9 * 60 + 10 + 5 + 10, route.Stops[1].ArrivalMinute);   // + 5 хв обслуговування + 10 хв дороги
        Assert.Equal(9 * 60 + 25 + 5 + 10, route.EndMinute);                // обслуговування + повернення на склад
        Assert.Equal(15, route.TotalKm);                                    // 3 переїзди × 5 км
    }

    [Fact]
    public void Calculate_EarlyArrival_WaitsForWindow()
    {
        var first = Stop(1, Order(1, to: new TimeOnly(9, 10)));   // виїхати пізніше не можна — першого клієнта треба встигнути до 09:10
        var windowed = Stop(2, Order(2, from: new TimeOnly(10, 0), to: new TimeOnly(12, 0)));
        var timing = RouteTimeline.Calculate(Courier(1), [first, windowed], Uniform(3, 10), Settings).Stops[1];

        Assert.Equal(10 * 60, timing.ArrivalMinute);
        Assert.Equal(10 * 60 - (9 * 60 + 10 + 5 + 10), timing.WaitMinutes);   // приїхали о 09:25 — чекаємо до 10:00
        Assert.False(timing.WindowViolated);
    }

    [Fact]
    public void Calculate_FirstStopWithLateWindow_DepartureIsDelayedInsteadOfWaiting()
    {
        var stop = Stop(1, Order(1, from: new TimeOnly(10, 0), to: new TimeOnly(12, 0)));
        var route = RouteTimeline.Calculate(Courier(1), [stop], Uniform(2, 10), Settings);

        Assert.Equal(10 * 60, route.Stops[0].ArrivalMinute);
        Assert.Equal(0, route.Stops[0].WaitMinutes);
        Assert.Equal(9 * 60 + 50, route.StartMinute);   // виїзд о 09:50, а не о 09:00
    }

    [Fact]
    public void Calculate_LateArrival_WindowViolated()
    {
        var stop = Stop(1, Order(1, to: new TimeOnly(9, 5)));
        Assert.True(RouteTimeline.Calculate(Courier(1), [stop], Uniform(2, 10), Settings).Stops[0].WindowViolated);
    }

    [Fact]
    public void Calculate_LiftNeededDuringOutage_BlockedAndWalkingTime()
    {
        // Відключення триває все вікно клієнта — дочекатися світла неможливо.
        var outage = new TimeRange(new TimeOnly(9, 0), new TimeOnly(10, 0));
        var stop = Stop(1, Order(1, floor: 9, kg: 40, hasLift: true, to: new TimeOnly(9, 45), outages: outage));
        var timing = RouteTimeline.Calculate(Courier(1), [stop], Uniform(2, 10), Settings).Stops[0];

        Assert.True(timing.NeedsLift);
        Assert.True(timing.LiftWithoutPower);   // жорстке правило — алгоритм таку зупинку не лишить
        Assert.False(timing.NoPowerWarning);    // інформаційне попередження — лише для зупинок без ліфта
        Assert.Equal(5 + 8, timing.ServiceMinutes);    // 8 поверхів пішки
    }
}
