using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.eShopWeb.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Xunit;

namespace Microsoft.eShopWeb.UnitTests.Infrastructure.Identity;

public class IdentityTokenClaimServiceTests
{
    private const string UserName = BlazorShared.Authorization.Constants.DemoUsers.DEMO_USER;
    private const string SigningKey = "unit-test-signing-key-of-at-least-32-bytes";
    private const string Issuer = "unit-test-issuer";
    private const string Audience = "unit-test-audience";
    private const int TokenLifetimeMinutes = 15;

    private readonly UserManager<ApplicationUser> _userManager =
        Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
    private readonly ApplicationUser _user = new() { Id = "user-id", UserName = UserName };
    private readonly IdentityTokenClaimService _service;

    public IdentityTokenClaimServiceTests()
    {
        _userManager.FindByNameAsync(UserName).Returns(_user);
        _userManager.GetRolesAsync(_user).Returns(new List<string>());
        var settings = new JwtSettings
        {
            SigningKey = SigningKey,
            Issuer = Issuer,
            Audience = Audience,
            TokenLifetimeMinutes = TokenLifetimeMinutes
        };
        _service = new IdentityTokenClaimService(_userManager, Options.Create(settings));
    }

    [Fact]
    public async Task ThrowsUserNotFoundExceptionGivenUnknownUserName()
    {
        _userManager.FindByNameAsync("unknown").Returns((ApplicationUser?)null);

        await Assert.ThrowsAsync<UserNotFoundException>(() => _service.GetTokenAsync("unknown"));
    }

    [Fact]
    public async Task ReturnsTokenWithNameClaimGivenExistingUser()
    {
        var token = await _service.GetTokenAsync(UserName);

        var principal = Validate(token, SigningKey, out _);
        Assert.Equal(UserName, principal.FindFirst(ClaimTypes.Name)?.Value);
    }

    [Fact]
    public async Task ReturnsTokenWithOneRoleClaimPerRoleGivenUserInRoles()
    {
        _userManager.GetRolesAsync(_user).Returns(new List<string> { "Administrators", "Product Managers" });

        var token = await _service.GetTokenAsync(UserName);

        var principal = Validate(token, SigningKey, out _);
        var roles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).OrderBy(r => r).ToList();
        Assert.Equal(new[] { "Administrators", "Product Managers" }, roles);
    }

    [Fact]
    public async Task ReturnsTokenWithoutRoleClaimsGivenUserWithNoRoles()
    {
        var token = await _service.GetTokenAsync(UserName);

        var principal = Validate(token, SigningKey, out _);
        Assert.Empty(principal.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task ReturnsTokenWithConfiguredIssuerAudienceAndExpiry()
    {
        var before = DateTime.UtcNow;

        var token = await _service.GetTokenAsync(UserName);

        var after = DateTime.UtcNow;
        Validate(token, SigningKey, out var validatedToken);
        var jwt = Assert.IsType<JwtSecurityToken>(validatedToken);
        Assert.Equal(Issuer, jwt.Issuer);
        Assert.Equal(new[] { Audience }, jwt.Audiences);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        // The exp claim has a one-second precision.
        Assert.InRange(jwt.ValidTo,
            before.AddMinutes(TokenLifetimeMinutes).AddSeconds(-1),
            after.AddMinutes(TokenLifetimeMinutes).AddSeconds(1));
    }

    [Fact]
    public async Task ReturnsTokenRejectedGivenDifferentSigningKey()
    {
        var token = await _service.GetTokenAsync(UserName);

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(token, "another-signing-key-of-at-least-32-bytes", out _));
    }

    private static ClaimsPrincipal Validate(string token, string signingKey, out SecurityToken validatedToken)
    {
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,
            ValidateAudience = true,
            ValidAudience = Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }
        };
        return new JwtSecurityTokenHandler().ValidateToken(token, parameters, out validatedToken);
    }
}
