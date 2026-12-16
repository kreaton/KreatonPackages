using KreatonPackages;

namespace KreatonPackages.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("v1.0.10", "1.0.9", 1)]
    [InlineData("1.2.0", "v1.2.0", 0)]
    [InlineData("1.0.0-beta.2", "1.0.0", -1)]
    [InlineData("2.0", "1.9.9", 1)]
    public void Compare_orders_release_tags(string a, string b, int expected) =>
        Assert.Equal(expected, Math.Sign(VersionUtil.Compare(a, b)));
}
