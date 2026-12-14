using RouteUa.Application.Planning;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Алгоритм використовує всю зміну: очікування вікна і світла, кілька рейсів, довставлення нерозміщених (етап 12, розділ К).
public class WaitingAndTripsTests
{
    [Fact]
    public void Dec14_OnlyReallyImpossibleOrdersStayUnplaced()
    {
        var result = Dec14Scenario.Plan();

        Assert.Equal(Dec14Scenario.Impossible, result.Unplaced.SelectMany(u => u.Stop.Orders).Select(o => o.OrderId).Order());
        var placed = result.Routes.SelectMany(r => r.Stops).ToDictionary(s => s.Stop.First.OrderId);
        Assert.InRange(placed[3].ArrivalMinute, 11 * 60, 12 * 60);                 // світло лише 11:00–12:00 у межах вікна
        Assert.InRange(placed[4].ArrivalMinute, 13 * 60, 16 * 60 + 15);            // світло 13:00–16:15
        Assert.All(result.Routes, r => Assert.Equal(0, r.Violations));
    }

    [Fact]
    public void UnplacedOrder_ExplainsWhatFailedForEveryCourier()
    {
        var result = Dec14Scenario.Plan();

        var late = result.Unplaced.Single(u => u.Stop.First.OrderId == 9);
        Assert.Equal(4, late.Checks!.Count);
        Assert.Contains(late.Checks, c => c.Courier.CourierName == "Тарас Мазур" && c.Reason == "працює 09:00–18:00, а вікно клієнта 18:00–21:00");
        Assert.Equal(4, result.Explanations.Count(e => e.Kind == ExplanationKinds.CourierCheck && e.OrderId == 9));
    }

    [Fact]
    public void Timeline_LiftStop_WaitsForPower()
    {
        var first = Stop(1, Order(1));
        var heavy = Stop(2, Order(2, floor: 9, kg: 40, hasLift: true, outages: new TimeRange(new TimeOnly(9, 0), new TimeOnly(11, 0))));

        var route = RouteTimeline.Calculate(Courier(1), [first, heavy], Uniform(3, 10), Settings);

        Assert.Equal(11 * 60, route.Stops[1].ArrivalMinute);
        Assert.True(route.Stops[1].WaitsForLight || route.StartMinute > 9 * 60);   // чекає на місці або просто виїжджає пізніше
        Assert.Equal(0, route.Violations);
    }

    [Fact]
    public void Waiting_NeverGoesBeyondShift()
    {
        // Вікно відкривається о 17:55 — після доставки й дороги назад зміна (до 18:00) вже закінчиться.
        var stop = Stop(1, Order(1, from: new TimeOnly(17, 55), to: new TimeOnly(20, 0)));

        var result = RoutePlanner.BuildRoutes(Input([stop], Courier(1)), Uniform(2, 10), []);

        Assert.Single(result.Unplaced);
        Assert.Empty(result.Routes);
    }

    [Fact]
    public void Bicycle_MakesSeveralTrips_WhenLoadDoesNotFit()
    {
        var stops = Enumerable.Range(1, 5).Select(i => Stop(i, Order(i, kg: 40, seats: 2))).ToList();
        var bike = Courier(1, kg: 60, seats: 3);

        var route = Assert.Single(RoutePlanner.BuildRoutes(Input(stops, bike), Uniform(6, 10), []).Routes);

        Assert.Equal(5, route.Stops.Count);
        Assert.Equal(5, route.Trips);                          // по 40 кг — лише одне замовлення за рейс
        Assert.False(route.Stops[0].ReloadBefore);
        Assert.All(route.Stops.Skip(1), s => Assert.True(s.ReloadBefore));
        Assert.Equal(5 * 20 + 5 * 5 + 4 * TripSplitter.ReloadMinutes, route.TotalMinutes, 6);
    }

    [Fact]
    public void TripSplitter_ChoosesShortestDetour()
    {
        // Зупинки 1 і 2 — поруч, 3 — біля складу. Три по 20 кг при місткості 40: заїзд на склад вигідніше зробити перед 3.
        var minutes = new double[,]
        {
            { 0, 30, 30, 2 },
            { 30, 0, 1, 30 },
            { 30, 1, 0, 30 },
            { 2, 30, 30, 0 },
        };
        var stops = new[] { Stop(1, Order(1)), Stop(2, Order(2)), Stop(3, Order(3)) };

        Assert.Equal([false, false, true], TripSplitter.Reloads(Courier(1, kg: 40), stops, FromMinutes(minutes))!);
        Assert.Null(TripSplitter.Reloads(Courier(1, kg: 60), stops, FromMinutes(minutes)));
    }
}
