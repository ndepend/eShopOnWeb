using Microsoft.eShopWeb.Infrastructure.Identity;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Xunit;

namespace Microsoft.eShopWeb.UnitTests.Infrastructure.Identity;

public class JwtSettingsValidatorTests
{
    private const string ProductionSigningKey = "a-cryptographically-random-production-signing-key";

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ReturnsFailureGivenMissingSigningKey(string signingKey)
    {
        var result = CreateValidator("Development").Validate(null, new JwtSettings { SigningKey = signingKey });

        Assert.True(result.Failed);
    }

    [Fact]
    public void ReturnsFailureGivenSigningKeyShorterThanMinimumBytes()
    {
        var settings = new JwtSettings { SigningKey = new string('k', JwtSettings.MINIMUM_KEY_BYTES - 1) };

        var result = CreateValidator("Production").Validate(null, settings);

        Assert.True(result.Failed);
    }

    [Fact]
    public void ReturnsSuccessGivenSigningKeyOfMinimumBytesWithFewerCharacters()
    {
        // 'é' is 2 bytes in UTF-8: the minimum is measured in bytes, not characters.
        var settings = new JwtSettings { SigningKey = new string('é', JwtSettings.MINIMUM_KEY_BYTES / 2) };

        var result = CreateValidator("Production").Validate(null, settings);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ReturnsFailureGivenDevelopmentKeyOutsideLocalDevelopment(string environmentName)
    {
        var settings = new JwtSettings { SigningKey = JwtSettings.DEVELOPMENT_SIGNING_KEY };

        var result = CreateValidator(environmentName).Validate(null, settings);

        Assert.True(result.Failed);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Docker")]
    [InlineData("Testing")]
    public void ReturnsSuccessGivenDevelopmentKeyInLocalDevelopment(string environmentName)
    {
        var settings = new JwtSettings { SigningKey = JwtSettings.DEVELOPMENT_SIGNING_KEY };

        var result = CreateValidator(environmentName).Validate(null, settings);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ReturnsFailureGivenNonPositiveTokenLifetime(int tokenLifetimeMinutes)
    {
        var settings = new JwtSettings
        {
            SigningKey = ProductionSigningKey,
            TokenLifetimeMinutes = tokenLifetimeMinutes
        };

        var result = CreateValidator("Production").Validate(null, settings);

        Assert.True(result.Failed);
    }

    [Fact]
    public void ReturnsSuccessGivenRandomKeyAndPositiveLifetimeInProduction()
    {
        var settings = new JwtSettings
        {
            SigningKey = ProductionSigningKey,
            TokenLifetimeMinutes = 1
        };

        var result = CreateValidator("Production").Validate(null, settings);

        Assert.True(result.Succeeded);
    }

    private static JwtSettingsValidator CreateValidator(string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        return new JwtSettingsValidator(environment);
    }
}
