using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using BlazorShared.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.eShopWeb;
using Microsoft.eShopWeb.Infrastructure.Identity;
using Microsoft.eShopWeb.PublicApi.UserManagementEndpoints;
using Microsoft.eShopWeb.PublicApi.UserManagementEndpoints.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PublicApiIntegrationTests.Helpers;

namespace PublicApiIntegrationTests.UserManagementEndpoints;

[TestClass]
public class SaveRolesForUserEndpointTest
{
    [TestMethod]
    public async Task ReturnsUnauthorizedGivenNoToken()
    {
        var client = ProgramTest.NewClient;

        var response = await client.PutAsync(RolesRoute("0"), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsForbiddenGivenNormalUserToken()
    {
        var client = HttpClientHelper.GetNormalUserClient();

        var response = await client.PutAsync(RolesRoute("0"), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsForbiddenGivenProductManagerUserToken()
    {
        var client = HttpClientHelper.GetProductManagerClient();

        var response = await client.PutAsync(RolesRoute("0"), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsNotFoundGivenNonExistentUserIdAndAdminUserToken()
    {
        var client = HttpClientHelper.GetAdminClient();

        var response = await client.PutAsync(RolesRoute(Guid.NewGuid().ToString()), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsBadRequestGivenDefaultAdminUser()
    {
        var client = HttpClientHelper.GetAdminClient();
        var adminId = await GetUserIdByNameAsync(client, "admin@eshop.test");
        var request = new SaveRolesForUserRequest { RolesToRemove = [Constants.Roles.ADMINISTRATORS] };

        var response = await client.PutAsync(RolesRoute(adminId), JsonContent.Create(request));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        CollectionAssert.Contains(await GetRolesAsync(client, adminId), Constants.Roles.ADMINISTRATORS);
    }

    [TestMethod]
    public async Task AddsAndRemovesRolesGivenValidUserAndAdminUserToken()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);

        var addResponse = await client.PutAsync(RolesRoute(userId), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.OK, addResponse.StatusCode);
        CollectionAssert.AreEquivalent(new[] { Constants.Roles.PRODUCT_MANAGERS }, await GetRolesAsync(client, userId));

        var removeRequest = new SaveRolesForUserRequest { RolesToRemove = [Constants.Roles.PRODUCT_MANAGERS] };
        var removeResponse = await client.PutAsync(RolesRoute(userId), JsonContent.Create(removeRequest));

        Assert.AreEqual(HttpStatusCode.OK, removeResponse.StatusCode);
        Assert.AreEqual(0, (await GetRolesAsync(client, userId)).Count);
    }

    [TestMethod]
    public async Task ReturnsBadRequestGivenUnknownRoleAndLeavesRolesUnchanged()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        var request = new SaveRolesForUserRequest { RolesToAdd = [Constants.Roles.PRODUCT_MANAGERS, "NoSuchRole"] };

        var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(request));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "NoSuchRole");
        Assert.AreEqual(0, (await GetRolesAsync(client, userId)).Count);
    }

    [TestMethod]
    public async Task ReturnsBadRequestGivenRoleAlreadyAssigned()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        (await client.PutAsync(RolesRoute(userId), JsonContent.Create(AddProductManagerRequest()))).EnsureSuccessStatusCode();

        var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(AddProductManagerRequest()));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        CollectionAssert.AreEquivalent(new[] { Constants.Roles.PRODUCT_MANAGERS }, await GetRolesAsync(client, userId));
    }

    [TestMethod]
    public async Task ReturnsBadRequestGivenRemovingUnassignedRoleAndDoesNotApplyAdd()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        var request = new SaveRolesForUserRequest
        {
            RolesToAdd = [Constants.Roles.PRODUCT_MANAGERS],
            RolesToRemove = [Constants.Roles.ADMINISTRATORS]
        };

        var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(request));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual(0, (await GetRolesAsync(client, userId)).Count);
    }

    [TestMethod]
    public async Task ReturnsBadRequestGivenSameRoleToAddAndRemove()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        var request = new SaveRolesForUserRequest
        {
            RolesToAdd = [Constants.Roles.PRODUCT_MANAGERS],
            RolesToRemove = [Constants.Roles.PRODUCT_MANAGERS]
        };

        var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(request));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual(0, (await GetRolesAsync(client, userId)).Count);
    }

    // The endpoint checks role existence and membership itself, so Identity only rejects the role
    // change when it rejects the user it saves along with it. These two tests store a user name that
    // Identity's user name rules reject (spaces are not allowed), as a user created under looser
    // rules would have, so AddToRolesAsync / RemoveFromRolesAsync fail after the endpoint's checks.
    [TestMethod]
    public async Task ReturnsBadRequestAndLeavesRolesUnchangedGivenAddRejectedByIdentity()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        try
        {
            await StoreUserNameIdentityRejectsAsync(userId);
            var request = new SaveRolesForUserRequest { RolesToAdd = [Constants.Roles.PRODUCT_MANAGERS] };

            var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(request));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.AreEqual(0, (await GetRolesAsync(client, userId)).Count);
        }
        finally
        {
            await DeleteUserAsync(userId);
        }
    }

    [TestMethod]
    public async Task ReturnsBadRequestAndKeepsRoleGivenRemoveRejectedByIdentity()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userId = await CreateUserAsync(client);
        try
        {
            (await client.PutAsync(RolesRoute(userId), JsonContent.Create(AddProductManagerRequest()))).EnsureSuccessStatusCode();
            await StoreUserNameIdentityRejectsAsync(userId);
            var removeRequest = new SaveRolesForUserRequest { RolesToRemove = [Constants.Roles.PRODUCT_MANAGERS] };

            var response = await client.PutAsync(RolesRoute(userId), JsonContent.Create(removeRequest));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            CollectionAssert.AreEquivalent(new[] { Constants.Roles.PRODUCT_MANAGERS }, await GetRolesAsync(client, userId));
        }
        finally
        {
            await DeleteUserAsync(userId);
        }
    }

    private static string RolesRoute(string userId) => $"api/users/{userId}/roles";

    private static SaveRolesForUserRequest AddProductManagerRequest() =>
        new() { RolesToAdd = [Constants.Roles.PRODUCT_MANAGERS] };

    private static async Task<List<string>> GetRolesAsync(HttpClient client, string userId)
    {
        var response = await client.GetAsync(RolesRoute(userId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsStringAsync()).FromJson<GetUserRolesResponse>()!.Roles;
    }

    private static async Task<string> GetUserIdByNameAsync(HttpClient client, string userName)
    {
        var response = await client.GetAsync($"api/users/name/{userName}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsStringAsync()).FromJson<GetUserResponse>()!.User.Id;
    }

    // Creates a dedicated user so role changes don't affect the seeded users other tests rely on.
    private static async Task<string> CreateUserAsync(HttpClient client)
    {
        var createRequest = new CreateUserRequest { User = new UserDto { UserName = $"{Guid.NewGuid()}@example.com" } };
        var response = await client.PostAsync("api/users", JsonContent.Create(createRequest));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsStringAsync()).FromJson<CreateUserResponse>()!.UserId;
    }

    // Writes through the store, which saves without running Identity's user validation.
    private static async Task StoreUserNameIdentityRejectsAsync(string userId)
    {
        using var scope = ProgramTest.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IUserStore<ApplicationUser>>();
        var user = await store.FindByIdAsync(userId, CancellationToken.None);
        Assert.IsNotNull(user);
        var userName = $"invalid name {Guid.NewGuid()}";
        user.UserName = userName;
        user.NormalizedUserName = userName.ToUpperInvariant();
        var result = await store.UpdateAsync(user, CancellationToken.None);
        Assert.IsTrue(result.Succeeded);
    }

    private static async Task DeleteUserAsync(string userId)
    {
        using var scope = ProgramTest.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        if (user is not null)
        {
            await userManager.DeleteAsync(user);
        }
    }
}
