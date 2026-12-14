using RouteUa.Application.Dtos.Customers;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.Services;

// Клієнти: ізоляція бізнесів, нормалізація телефону, геокодер викликається лише для нових будинків.
public class CustomerServiceTests
{
    private readonly TestDbContext _db = TestData.CreateDb();
    private readonly CountingGeocoder _geocoder = new();

    private CustomerService ServiceFor(int businessId) =>
        new(_db, new FakeCurrentUser { BusinessId = businessId }, new AddressService(_db, _geocoder));

    [Fact]
    public async Task GetCustomers_ReturnsOnlyOwnBusiness()
    {
        var customers = await ServiceFor(TestData.BusinessA).GetCustomers(null, CancellationToken.None);

        Assert.Equal(["Клієнт А"], customers.Select(c => c.FullName));
    }

    [Fact]
    public async Task GetCustomer_OfAnotherBusiness_IsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ServiceFor(TestData.BusinessA).GetCustomer(TestData.CustomerB, CancellationToken.None));
    }

    [Fact]
    public async Task CreateCustomer_NormalizesPhone()
    {
        var customer = await ServiceFor(TestData.BusinessA).CreateCustomer(
            new CustomerSaveDto { FullName = " Нова ", Phone = "067 123 45 67" }, CancellationToken.None).Ok();

        Assert.Equal("+380671234567", customer.Phone);
        Assert.Equal("Нова", customer.FullName);
    }

    // Дублікат телефону — зрозуміла відмова, а не помилка бази даних.
    [Fact]
    public async Task CreateCustomer_WithTakenPhone_IsConflict()
    {
        var service = ServiceFor(TestData.BusinessA);
        await service.CreateCustomer(new CustomerSaveDto { FullName = "Перший", Phone = "0671234567" }, CancellationToken.None).Ok();

        var refusal = await service.CreateCustomer(new CustomerSaveDto { FullName = "Другий", Phone = "+380671234567" }, CancellationToken.None).Refused(409);

        Assert.Equal("Клієнт з таким телефоном уже є: Перший.", refusal.Message);
    }

    [Fact]
    public async Task AddAddress_ExistingBuilding_DoesNotCallGeocoder()
    {
        // «вул. Хрещатик, 22» уже є в БД як «вулиця Хрещатик, 22».
        var dto = new CustomerAddressSaveDto { Street = "вул. Хрещатик", House = "22", Floor = 2, Apartment = "1" };

        var customer = await ServiceFor(TestData.BusinessA).AddAddress(TestData.CustomerA, dto, CancellationToken.None).Ok();

        Assert.Equal(0, _geocoder.Calls);
        Assert.Equal(2, customer.Addresses.Count);
    }

    [Fact]
    public async Task AddAddress_NewBuilding_IsGeocodedAndBankDetected()
    {
        var dto = new CustomerAddressSaveDto { Street = "вулиця Ревуцького", House = "7", Floor = 9 };

        var customer = await ServiceFor(TestData.BusinessA).AddAddress(TestData.CustomerA, dto, CancellationToken.None).Ok();

        Assert.Equal(1, _geocoder.Calls);
        var added = customer.Addresses.Single(a => a.Street == "вулиця Ревуцького");
        Assert.Equal("Left", added.RiverBank);
        Assert.True(added.HasLift); // 16 поверхів з геокодера ≥ 6
    }

    [Fact]
    public async Task AddAddress_FloorAboveBuilding_IsRejected()
    {
        var dto = new CustomerAddressSaveDto { Street = "вулиця Хрещатик", House = "22", Floor = 12 };

        await ServiceFor(TestData.BusinessA).AddAddress(TestData.CustomerA, dto, CancellationToken.None).Refused(400);
    }

    [Fact]
    public async Task DeleteCustomer_WithOrders_IsConflict()
    {
        await ServiceFor(TestData.BusinessA).DeleteCustomer(TestData.CustomerA, CancellationToken.None).Refused(409);
    }

    // Підробка геокодера: рахує виклики й завжди «знаходить» будинок на лівому березі (Ревуцького, 7).
    private class CountingGeocoder : IGeocoder
    {
        public int Calls { get; private set; }

        public Task<GeocodeResult?> Geocode(string city, string street, string house, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<GeocodeResult?>(new GeocodeResult(50.420447m, 30.642454m, 16));
        }

        public Task<GeocodeResult?> GeocodePlace(string place, CancellationToken cancellationToken) => Task.FromResult<GeocodeResult?>(null);
    }
}
