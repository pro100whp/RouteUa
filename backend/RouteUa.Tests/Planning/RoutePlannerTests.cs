using RouteUa.Application.Planning;
using static RouteUa.Tests.Planning.PlanningTestData;

namespace RouteUa.Tests.Planning;

// Порядок зупинок: «найближчий сусід» і 2-opt.
public class RouteOrderingTests
{
    [Fact]
    public void TwoOpt_IsNeverWorseThanInput()
    {
        var random = new Random(42);
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var stops = Enumerable.Range(1, 12)
                .Select(i => Stop(i, Order(i, location: new GeoPoint(50.38 + random.NextDouble() * 0.15, 30.40 + random.NextDouble() * 0.3))))
                .ToList();
            var matrix = StraightLine(stops);
            var shuffled = stops.OrderBy(_ => random.Next()).ToList();

            var improved = RouteOrdering.TwoOpt(shuffled, matrix);

            Assert.True(RouteOrdering.TourMinutes(improved, matrix) <= RouteOrdering.TourMinutes(shuffled, matrix) + 1e-9);
            Assert.Equal(shuffled.Select(s => s.Index).Order(), improved.Select(s => s.Index).Order());   // ті самі зупинки
        }
    }

    [Fact]
    public void TwoOpt_RemovesCrossing()
    {
        // Квадрат: склад — 1 — 3 — 2 — склад перетинає сам себе; правильно 1 — 2 — 3.
        var minutes = new double[,]
        {
            { 0, 10, 14, 10 },
            { 10, 0, 10, 14 },
            { 14, 10, 0, 10 },
            { 10, 14, 10, 0 },
        };
        var matrix = FromMinutes(minutes);
        var crossing = new[] { Stop(1, Order(1)), Stop(3, Order(3)), Stop(2, Order(2)) };

        var improved = RouteOrdering.TwoOpt(crossing, matrix);

        Assert.Equal(40, RouteOrdering.TourMinutes(improved, matrix));
    }

    [Fact]
    public void NearestNeighbour_StartsFromClosestToDepot()
    {
        var minutes = new double[,] { { 0, 30, 5 }, { 30, 0, 10 }, { 5, 10, 0 } };
        var order = RouteOrdering.NearestNeighbour([Stop(1, Order(1)), Stop(2, Order(2))], FromMinutes(minutes));
        Assert.Equal([2, 1], order.Select(s => s.Index));
    }
}

// Розподіл між кур'єрами: місткість і зміна.
public class CourierAssignerTests
{
    [Fact]
    public void Assign_NeverExceedsCapacity_ExtraStopIsUnplaced()
    {
        var stops = Enumerable.Range(1, 3).Select(i => Stop(i, Order(i, kg: 60, seats: 3))).ToList();
        var input = Input(stops, Courier(1, kg: 100), Courier(2, kg: 100));

        var result = CourierAssigner.Assign(input, Uniform(4, 10));

        Assert.All(result.Routes, r => Assert.True(r.LoadKg <= r.Courier.CapacityKg));
        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(ExplanationKinds.Capacity, unplaced.Kind);
        Assert.Contains("місткість", unplaced.Reason);
    }

    [Fact]
    public void Assign_SeatsAreCheckedToo()
    {
        var stops = Enumerable.Range(1, 2).Select(i => Stop(i, Order(i, kg: 20, seats: 2))).ToList();
        var result = CourierAssigner.Assign(Input(stops, Courier(1, kg: 1000, seats: 3)), Uniform(3, 10));

        Assert.Single(result.Unplaced);
    }

    [Fact]
    public void Assign_WindowOutsideShift_Postponed()
    {
        var stop = Stop(1, Order(1, from: new TimeOnly(19, 0), to: new TimeOnly(21, 0)));
        var result = CourierAssigner.Assign(Input([stop], Courier(1)), Uniform(2, 10));

        var unplaced = Assert.Single(result.Unplaced);
        Assert.Equal(ExplanationKinds.Postponed, unplaced.Kind);
        Assert.Contains("вікно клієнта", unplaced.Reason);
    }

    [Fact]
    public void Assign_SpreadsWorkBetweenCouriers()
    {
        // 12 однакових зупинок по 30 хв дороги: одному кур'єру це понад 7 год — мають працювати обидва.
        var stops = Enumerable.Range(1, 12).Select(i => Stop(i, Order(i))).ToList();
        var result = CourierAssigner.Assign(Input(stops, Courier(1), Courier(2)), Uniform(13, 15));

        Assert.All(result.Routes, r => Assert.NotEmpty(r.Stops));
    }
}

// Вікна і світло: перестановка після впорядкування (крок 4).
public class ScheduleFixerTests
{
    [Fact]
    public void Fix_MovesStopIntoItsWindow()
    {
        var late = Stop(2, Order(2, to: new TimeOnly(9, 15)));
        var route = new CourierRoute(Courier(1)) { Stops = [Stop(1, Order(1)), late] };

        var fixes = ScheduleFixer.Fix([route], Uniform(3, 10), Settings);

        Assert.Equal(late, route.Stops[0]);
        Assert.Equal(ExplanationKinds.Window, Assert.Single(fixes).Kind);
    }

    [Fact]
    public void Fix_LiftStopMovedOutOfOutage()
    {
        // Ліфт у будинку №2 не працює 09:00–09:20: першим — прибуття 09:10 (без світла), другим — 09:25 (світло є).
        var outage = new TimeRange(new TimeOnly(9, 0), new TimeOnly(9, 20));
        var heavy = Stop(2, Order(2, floor: 12, kg: 40, hasLift: true, outages: outage));
        var route = new CourierRoute(Courier(1)) { Stops = [heavy, Stop(1, Order(1))] };

        var fixes = ScheduleFixer.Fix([route], Uniform(3, 10), Settings);

        Assert.Equal(heavy, route.Stops[1]);
        Assert.Equal(ExplanationKinds.Outage, Assert.Single(fixes).Kind);
        Assert.False(RouteTimeline.Calculate(route.Courier, route.Stops, Uniform(3, 10), Settings).Stops[1].LiftWithoutPower);
    }

    [Fact]
    public void Fix_NoGoodPosition_LeavesForRemoval()
    {
        var allDay = new TimeRange(new TimeOnly(8, 0), new TimeOnly(20, 0));
        var heavy = Stop(1, Order(1, floor: 12, kg: 40, hasLift: true, outages: allDay));
        var route = new CourierRoute(Courier(1)) { Stops = [heavy] };

        Assert.Empty(ScheduleFixer.Fix([route], Uniform(2, 10), Settings));
        Assert.True(RouteTimeline.Calculate(route.Courier, route.Stops, Uniform(2, 10), Settings).Stops[0].LiftWithoutPower);   // далі RoutePlanner перенесе її в «Не розміщено»
    }
}

// Мости: базовий штраф за переїзд, закритий міст, повільний міст.
public class RiverCrossingRulesTests
{
    private static readonly GeoPoint Podil = new(50.4700, 30.5150);        // правий берег
    private static readonly GeoPoint Livoberezhna = new(50.4500, 30.5950); // лівий берег
    private static readonly GeoPoint Troieshchyna = new(50.5070, 30.6170); // лівий берег

    private static TravelMatrix Apply(List<BridgeStatus> bridges)
    {
        List<GeoPoint> points = [Podil, Livoberezhna, Troieshchyna];
        var matrix = StraightLineDistances.Build(points);
        RiverCrossingRules.Apply(matrix, points, ["Right", "Left", "Left"], bridges);
        return matrix;
    }

    [Fact]
    public void Apply_CrossingHasBasePenalty_SameBankUntouched()
    {
        var plain = StraightLineDistances.Build([Podil, Livoberezhna, Troieshchyna]);
        var matrix = Apply(Bridges());

        Assert.Equal(plain.Minutes[0, 1] + RiverCrossingRules.CrossingPenaltyMinutes, matrix.Minutes[0, 1], 6);
        Assert.Equal(plain.Minutes[1, 2], matrix.Minutes[1, 2], 6);
        Assert.Null(matrix.Notes[0, 1]);
    }

    [Fact]
    public void Apply_ClosedBridge_DetourIsLongerAndExplained()
    {
        var usual = RiverCrossingRules.NearestBridge(Podil, Livoberezhna, Bridges());
        var open = Apply(Bridges());
        var closed = Apply(Bridges(closed: usual.Name));

        Assert.True(closed.Km[0, 1] > open.Km[0, 1]);
        Assert.True(closed.Minutes[0, 1] > open.Minutes[0, 1]);
        Assert.Contains($"{usual.Name} перекрито", closed.Notes[0, 1]);
        Assert.Contains("об'їзд через", closed.Notes[0, 1]);
    }

    [Fact]
    public void Apply_AllBridgesClosed_NoCrossing()
    {
        var all = Bridges().Select(b => b with { Severity = "High", EventDescription = "ремонт" }).ToList();
        var matrix = Apply(all);

        Assert.False(matrix.IsReachable(0, 1));
        Assert.True(matrix.IsReachable(1, 2));   // на своєму березі їздити можна
    }

    [Fact]
    public void Apply_MediumEvent_SlowerButSameDistance()
    {
        var usual = RiverCrossingRules.NearestBridge(Podil, Livoberezhna, Bridges());
        var open = Apply(Bridges());
        var slow = Apply(Bridges(slow: usual.Name));

        Assert.Equal(open.Km[0, 1], slow.Km[0, 1], 6);
        Assert.Equal(open.Minutes[0, 1] * RiverCrossingRules.MediumSeverityMultiplier, slow.Minutes[0, 1], 6);
    }
}

// Увесь алгоритм: пояснення і метрики.
public class RoutePlannerTests
{
    [Fact]
    public void BuildRoutes_ExplainsEveryDecision()
    {
        var outage = new TimeRange(new TimeOnly(15, 0), new TimeOnly(18, 0));
        var stops = new List<PlanningStop>
        {
            Stop(1, Order(1, floor: 9, kg: 40, hasLift: true, outages: outage)),
            Stop(2, Order(2)),
            Stop(3, Order(3, kg: 500)),                                       // не влізе
        };

        var result = RoutePlanner.BuildRoutes(Input(stops, Courier(1, kg: 200)), Uniform(4, 10), Bridges());

        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.Summary && e.Text.Contains("економія"));
        Assert.Equal(2, result.Explanations.Count(e => e.Kind == ExplanationKinds.Assignment));
        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.Outage && e.OrderId == 1 && e.Text.Contains("ліфт працюватиме"));
        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.Capacity && e.OrderId == 3 && e.Text.Contains("на завтра"));
    }

    [Fact]
    public void BuildRoutes_ClosedBridge_ExplainedForAffectedStop()
    {
        var podil = Stop(1, Order(1, location: new GeoPoint(50.4700, 30.5150), bank: "Right"));
        var stops = new List<PlanningStop> { podil };
        var matrix = StraightLine(stops);
        var bridges = Bridges(closed: RiverCrossingRules.NearestBridge(Depot, podil.Location, Bridges()).Name);
        RiverCrossingRules.Apply(matrix, [Depot, podil.Location], ["Left", "Right"], bridges);

        var result = RoutePlanner.BuildRoutes(Input(stops, Courier(1)), matrix, bridges);

        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.RoadEvent && e.OrderId == null && e.Text.Contains("закритим"));
        Assert.Contains(result.Explanations, e => e.Kind == ExplanationKinds.RoadEvent && e.OrderId == 1 && e.Text.Contains("об'їзд"));
    }

    [Fact]
    public void BuildRoutes_OptimizedNotWorseThanNaive()
    {
        // Номери замовлень «перемішані» відносно географії — наївний план їздить туди-сюди.
        var random = new Random(7);
        var stops = Enumerable.Range(1, 16)
            .Select(i => Stop(i, Order(i, location: new GeoPoint(50.38 + random.NextDouble() * 0.15, 30.55 + random.NextDouble() * 0.15))))
            .ToList();

        var result = RoutePlanner.BuildRoutes(Input(stops, Courier(1), Courier(2)), StraightLine(stops), []);

        Assert.Empty(result.Unplaced);
        Assert.True(result.Metrics.OptimizedKm <= result.Metrics.NaiveKm);
    }
}
