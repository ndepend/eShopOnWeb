using System;
using Microsoft.eShopWeb.Infrastructure.Identity;
using Microsoft.eShopWeb.PublicApi.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PublicApiIntegrationTests.Extensions;

[TestClass]
public class ApplicationUserExtensionsTests
{
    [TestMethod]
    public void ToUserDtoMapsEveryFieldGivenFullyPopulatedUser()
    {
        // Every value differs from its default, so a field left unmapped shows up as a mismatch.
        var lockoutEnd = new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "mapped@example.com",
            Email = "mapped.email@example.com",
            PhoneNumber = "555-0100",
            EmailConfirmed = true,
            PhoneNumberConfirmed = true,
            TwoFactorEnabled = true,
            LockoutEnd = lockoutEnd,
        };

        var dto = user.ToUserDto();

        Assert.AreEqual(user.Id, dto.Id);
        Assert.AreEqual(user.UserName, dto.UserName);
        Assert.AreEqual(user.Email, dto.Email);
        Assert.AreEqual(user.PhoneNumber, dto.PhoneNumber);
        Assert.IsTrue(dto.EmailConfirmed);
        Assert.IsTrue(dto.PhoneNumberConfirmed);
        Assert.IsTrue(dto.TwoFactorEnabled);
        Assert.AreEqual(lockoutEnd, dto.LockoutEnd);
    }
}
