using Microsoft.eShopWeb.ApplicationCore.Entities;
using Microsoft.eShopWeb.ApplicationCore.Interfaces;
using Microsoft.eShopWeb.ApplicationCore.Specifications;
using Microsoft.eShopWeb.Web.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Microsoft.eShopWeb.UnitTests.Web.Services;

public sealed class CachedCatalogViewModelServiceGetCatalogItems : IDisposable
{
    private const int TotalItems = 12;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly CachedCatalogViewModelService _service;

    public CachedCatalogViewModelServiceGetCatalogItems()
    {
        var itemRepository = Substitute.For<IRepository<CatalogItem>>();
        itemRepository.ListAsync(Arg.Any<CatalogFilterPaginatedSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<CatalogItem>());
        itemRepository.CountAsync(Arg.Any<CatalogFilterSpecification>(), Arg.Any<CancellationToken>())
            .Returns(TotalItems);
        var brandRepository = Substitute.For<IRepository<CatalogBrand>>();
        brandRepository.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<CatalogBrand>());
        var typeRepository = Substitute.For<IRepository<CatalogType>>();
        typeRepository.ListAsync(Arg.Any<CancellationToken>()).Returns(new List<CatalogType>());

        var inner = new CatalogViewModelService(NullLoggerFactory.Instance, itemRepository, brandRepository,
            typeRepository, Substitute.For<IUriComposer>());
        _service = new CachedCatalogViewModelService(_cache, inner);
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task DoesNotServeAPageCachedForAnotherPageSize()
    {
        var fivePerPage = await _service.GetCatalogItems(0, 5, null, null);
        var tenPerPage = await _service.GetCatalogItems(0, 10, null, null);

        Assert.Equal(3, fivePerPage.PaginationInfo!.TotalPages);
        Assert.Equal(2, tenPerPage.PaginationInfo!.TotalPages);
    }
}
