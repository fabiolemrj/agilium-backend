using Agilium.Shared.Authentication;

namespace Agilium.Authentication.Tests;

public sealed class LegacyAuthenticationRepositoryTests
{
    [Fact]
    public void MalformedConnectionStringIsRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new LegacyAuthenticationRepository(
                "not-a-connection-string",
                licenseValidationEnabled: false));
    }

    [Fact]
    public void ConnectionStringMustSpecifyDatabase()
    {
        Assert.Throws<ArgumentException>(() =>
            new LegacyAuthenticationRepository(
                "Server=localhost;User ID=test;Password=test",
                licenseValidationEnabled: false));
    }
}
