using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.eShopWeb;
using Microsoft.eShopWeb.PublicApi.UserManagementEndpoints;
using Microsoft.eShopWeb.PublicApi.UserManagementEndpoints.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PublicApiIntegrationTests.Helpers;

namespace PublicApiIntegrationTests.UserManagementEndpoints;

[TestClass]
public class DeleteUserEndpointTest
{
    [TestMethod]
    public async Task ReturnsNotFoundGivenInvalidIdAndAdminUserToken()
    {
        var client = HttpClientHelper.GetAdminClient();
        var response = await client.DeleteAsync("api/users/0");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsForbiddenGivenProductManagerToken()
    {
        var client = HttpClientHelper.GetProductManagerClient();

        var response = await client.DeleteAsync("api/users/0");

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsForbiddenGivenNormalUserToken()
    {
        var client = HttpClientHelper.GetNormalUserClient();

        var response = await client.DeleteAsync("api/users/0");

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [TestMethod]
    public async Task ReturnsBadRequestTryingToDeleteAdminUser()
    {
        var client = HttpClientHelper.GetAdminClient();
        var userName = "admin@eshop.test";
        var response = await client.GetAsync($"api/users/name/{userName}");

        var adminUserResponse = await response.Content.ReadAsStringAsync();
        var adminUser = adminUserResponse.FromJson<GetUserResponse>();
        var deleteResponse = await client.DeleteAsync($"api/users/{adminUser!.User!.Id}");

        Assert.AreEqual(HttpStatusCode.BadRequest, deleteResponse.StatusCode);

    }

    [TestMethod]
    public async Task ReturnsNoContentAndDeletesUserGivenThrowawayUserAndAdminUserToken()
    {
        var client = HttpClientHelper.GetAdminClient();
        // A dedicated user, so the seeded users other tests sign in as stay untouched.
        var createRequest = new CreateUserRequest { User = new UserDto { UserName = $"{Guid.NewGuid()}@example.com" } };
        var createResponse = await client.PostAsync("api/users", JsonContent.Create(createRequest));
        createResponse.EnsureSuccessStatusCode();
        var userId = (await createResponse.Content.ReadAsStringAsync()).FromJson<CreateUserResponse>()!.UserId;

        var response = await client.DeleteAsync($"api/users/{userId}");

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await client.GetAsync($"api/users/{userId}");
        Assert.AreEqual(HttpStatusCode.NotFound, getResponse.StatusCode);
    }
}
