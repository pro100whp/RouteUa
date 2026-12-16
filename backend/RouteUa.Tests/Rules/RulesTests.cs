using RouteUa.Domain.Rules;

namespace RouteUa.Tests.Rules;

public class RiverBankDetectorTests
{
    [Theory]
    [InlineData(50.449847, 30.523093, "Right")]
    [InlineData(50.396272, 30.508404, "Right")]
    [InlineData(50.510834, 30.505386, "Right")]
    [InlineData(50.461056, 30.357129, "Right")]
    [InlineData(50.407474, 30.634969, "Left")]
    [InlineData(50.507574, 30.617768, "Left")]
    [InlineData(50.439783, 30.592371, "Left")]
    [InlineData(50.429481, 30.664908, "Left")]
    public void Detect_ReturnsCorrectBank(double latitude, double longitude, string expected)
    {
        Assert.Equal(expected, RiverBankDetector.Detect(latitude, longitude));
    }

    [Fact]
    public void RiverLongitudeAt_BeyondBridges_UsesNearestBridge()
    {
        Assert.Equal(30.5470, RiverBankDetector.RiverLongitudeAt(50.60), 4);
        Assert.Equal(30.6070, RiverBankDetector.RiverLongitudeAt(50.30), 4);
    }
}

public class AddressNormalizerTests
{
    [Theory]
    [InlineData("вул. Хрещатик", "вулиця Хрещатик")]
    [InlineData("вул.Хрещатик", "вулиця Хрещатик")]
    [InlineData("  вулиця   Хрещатик ", "вулиця Хрещатик")]
    [InlineData("просп. Миколи Бажана", "проспект Миколи Бажана")]
    [InlineData("бул. Лесі Українки", "бульвар Лесі Українки")]
    [InlineData("вулиця Левка Лукʼяненка", "вулиця Левка Лук'яненка")]
    public void NormalizeStreet_ExpandsAbbreviationsAndSpaces(string input, string expected)
    {
        Assert.Equal(expected, AddressNormalizer.NormalizeStreet(input));
    }

    [Theory]
    [InlineData("12 а", "12А")]
    [InlineData(" 9-б ", "9-Б")]
    [InlineData("22", "22")]
    public void NormalizeHouse_RemovesSpacesAndUppercases(string input, string expected)
    {
        Assert.Equal(expected, AddressNormalizer.NormalizeHouse(input));
    }
}

public class PhoneNormalizerTests
{
    [Theory]
    [InlineData("0671234567", "+380671234567")]
    [InlineData("067 123 45 67", "+380671234567")]
    [InlineData("+38 (067) 123-45-67", "+380671234567")]
    [InlineData("380671234567", "+380671234567")]
    [InlineData("80671234567", "+380671234567")]
    public void Normalize_ValidUkrainianNumbers(string input, string expected)
    {
        Assert.Equal(expected, PhoneNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("+48601234567")]
    [InlineData(null)]
    public void Normalize_InvalidNumbers_ReturnsNull(string? input)
    {
        Assert.Null(PhoneNormalizer.Normalize(input));
    }
}
