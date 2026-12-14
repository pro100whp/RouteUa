using RouteUa.Application.Planning;

namespace RouteUa.Tests.Planning;

// Реальний день 14.12 з демо-бази: 23 замовлення, 4 кур'єри, графіки YASNO, закритий міст Метро і ДТП на Дарницькому.
// Відстані — по прямій ×1,3 (OSRM у тестах не потрібен). До етапу 12 алгоритм лишав 6 замовлень нерозміщеними.
internal static class Dec14Scenario
{
    // Реально неможливі цього дня: №9 (вікно 18–21, зміни до 18:00), №15 (вікно 14–18, а світла немає з 14:00 до 20:00),
    // №21 (вікно з 17:00, а світла немає до 19:30).
    public static readonly int[] Impossible = [9, 15, 21];

    public static PlanningCourier[] Couriers() =>
    [
        PlanningTestData.Courier(1, kg: 300, seats: 12, name: "Олег Сидоренко"),
        PlanningTestData.Courier(2, kg: 350, seats: 15, name: "Тарас Мазур"),
        PlanningTestData.Courier(3, kg: 60, seats: 3, name: "Микола Остапенко") with { VehicleName = "Вантажний велосипед", TravelFactor = PlanningCourier.BicycleTravelFactor },
        PlanningTestData.Courier(4, kg: 1200, seats: 60, name: "Денис Яковенко", start: new TimeOnly(12, 0)),
    ];

    public static PlanningResult Plan(PlanningSettings? settings = null, Func<PlanningOrder, PlanningOrder>? change = null, PlanningCourier[]? couriers = null)
    {
        var stops = StopMerger.Merge(Orders().Select(o => change?.Invoke(o) ?? o));
        var bridges = PlanningTestData.Bridges(closed: "міст Метро", slow: "Дарницький міст");
        var matrix = PlanningTestData.StraightLine(stops);
        RiverCrossingRules.Apply(matrix, [PlanningTestData.Depot, .. stops.Select(s => s.Location)], ["Left", .. stops.Select(s => s.RiverBank)], bridges);
        return RoutePlanner.BuildRoutes(PlanningTestData.Input(settings ?? Settings, stops, couriers ?? Couriers()), matrix, bridges);
    }

    public static readonly PlanningSettings Settings = new(LiftFloorThreshold: 4, LiftWeightThresholdKg: 10);

    private static List<PlanningOrder> Orders() =>
    [
        Order(1, 13, "Анни Ахматової, 13", 50.407474, 30.634969, "Left", 22, true, 60, 3, "", "04:30-09:00 14:00-20:00"),
        Order(2, 13, "Анни Ахматової, 13", 50.407474, 30.634969, "Left", 5, true, 32.6m, 1, "", "04:30-09:00 14:00-20:00"),
        Order(3, 76, "Голосіївський, 76", 50.396272, 30.508404, "Right", 15, true, 40, 2, "09:00-12:00", "06:30-11:00 15:00-21:30"),
        Order(4, 26, "Лесі Українки, 26", 50.426884, 30.538649, "Right", 8, true, 120.4m, 6, "10:00-17:00", "00:00-01:00 08:00-13:00 16:30-23:00"),
        Order(5, 20, "Палладіна, 20", 50.461056, 30.357129, "Right", 18, true, 40, 2, "", "04:30-09:00 14:00-20:00"),
        Order(6, 20, "Палладіна, 20", 50.461056, 30.357129, "Right", 3, true, 25.2m, 0, "", "04:30-09:00 14:00-20:00"),
        Order(7, 39, "Ярославська, 39", 50.470299, 30.514838, "Right", 1, false, 80, 4, "08:00-10:00", "07:00-11:30 15:30-22:00"),
        Order(8, 28, "Межигірська, 28", 50.468938, 30.513027, "Right", 6, true, 20, 1, "", "07:00-11:30 15:30-22:00"),
        Order(9, 8, "Івасюка, 8", 50.497415, 30.520470, "Right", 11, true, 40, 2, "18:00-21:00", "03:00-07:00 12:30-18:30"),
        Order(10, 72, "Велика Васильківська, 72", 50.432338, 30.515660, "Right", 6, true, 20.4m, 1, "", "00:00-04:00 10:00-16:00 19:30-23:59"),
        Order(11, 32, "Хмельницького, 32", 50.446836, 30.510857, "Right", 2, false, 60, 3, "09:00-18:00", "01:00-04:30 11:00-16:30 21:30-23:59"),
        Order(12, 75, "Жилянська, 75", 50.439005, 30.498697, "Right", 10, true, 40, 2, "", "06:30-11:00 15:00-21:30"),
        Order(13, 52, "Повітряних Сил, 52", 50.424493, 30.458034, "Right", 7, true, 40, 2, "", "08:00-12:30 16:00-22:00"),
        Order(14, 56, "Харківське шосе, 56", 50.424144, 30.643857, "Left", 16, true, 60, 3, "", "06:30-11:00 15:00-21:30"),
        Order(15, 12, "Срібнокільська, 12", 50.399421, 30.624764, "Left", 20, true, 40, 2, "14:00-18:00", "04:30-09:00 14:00-20:00"),
        Order(16, 80, "Бажана, 8", 50.393510, 30.611602, "Left", 2, false, 160, 8, "09:00-13:00", "06:30-11:00 15:00-21:30"),
        Order(17, 47, "Закревського, 47", 50.507574, 30.617768, "Left", 3, false, 18.9m, 0, "", "06:30-11:00 15:00-21:30"),
        Order(18, 5, "Лифаря, 5", 50.510800, 30.614890, "Left", 8, true, 40, 2, "", "06:30-11:00 15:00-21:30"),
        Order(19, 10, "Русанівська набережна, 10", 50.439783, 30.592371, "Left", 9, true, 32.6m, 1, "", "06:30-11:00 15:00-21:30"),
        Order(20, 30, "Березняківська, 30", 50.425095, 30.612147, "Left", 14, true, 60, 3, "", "07:00-11:30 15:30-22:00"),
        Order(21, 7, "Ревуцького, 7", 50.420447, 30.642454, "Left", 12, true, 40, 2, "17:00-20:00", "04:00-08:30 13:00-19:30"),
        Order(22, 77, "Кловський узвіз, 7", 50.440494, 30.538968, "Right", 8, true, 20, 1, "", "08:00-12:30 16:00-22:00"),
        Order(128, 7, "Ревуцького, 7", 50.420447, 30.642454, "Left", 12, true, 20, 1, "", "04:00-08:30 13:00-19:30"),
    ];

    // window — «09:00-12:00» або порожньо; outages — проміжки через пробіл.
    private static PlanningOrder Order(int id, int addressId, string address, double lat, double lon, string bank, int floor, bool hasLift,
        decimal kg, int seats, string window, string outages)
    {
        var range = window == "" ? null : Range(window);
        return new PlanningOrder(id, addressId, address, new GeoPoint(lat, lon), bank, floor, hasLift, kg, seats,
            range?.From, range?.To, outages.Split(' ').Select(Range).ToList());
    }

    private static TimeRange Range(string text)
    {
        var parts = text.Split('-');
        return new TimeRange(TimeOnly.Parse(parts[0]), TimeOnly.Parse(parts[1]));
    }
}
