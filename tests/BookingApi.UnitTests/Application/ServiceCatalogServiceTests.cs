using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests.Application;

public sealed class ServiceCatalogServiceTests
{
    private readonly Mock<IServiceOfferingRepository> _services = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly ServiceCatalogService _sut;

    public ServiceCatalogServiceTests() => _sut = new ServiceCatalogService(_services.Object, _unitOfWork.Object);

    [Fact]
    public async Task CreateAsync_WhenNameIsTaken_ReturnsConflict()
    {
        _services.Setup(s => s.NameExistsAsync("Safeguarding Reviews", null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.CreateAsync(Request(" Safeguarding Reviews "), CancellationToken.None);

        Assert.Equal(Errors.Services.NameTaken, result.Error);
        _services.Verify(s => s.Add(It.IsAny<ServiceOffering>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_AddsActiveServiceAndSaves()
    {
        var result = await _sut.CreateAsync(Request("Mock Inspection"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsActive);
        _services.Verify(s => s.Add(It.Is<ServiceOffering>(x => x.Name == "Mock Inspection" && x.Price == 150m)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeactivateAsync_WhenServiceDoesNotExist_ReturnsNotFound()
    {
        var result = await _sut.DeactivateAsync(42, CancellationToken.None);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task DeactivateAsync_SoftDeletesTheService()
    {
        var service = TestData.Service(id: 3);
        _services.Setup(s => s.GetByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(service);

        var result = await _sut.DeactivateAsync(3, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(service.IsActive);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static SaveServiceRequest Request(string name) =>
        new() { Name = name, DurationMinutes = 60, Price = 150m };
}
