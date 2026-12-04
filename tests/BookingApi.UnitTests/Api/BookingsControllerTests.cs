using System.Security.Claims;
using BookingApi.Api.Controllers;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using BookingApi.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BookingApi.UnitTests.Api;

public sealed class BookingsControllerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private readonly Mock<IBookingService> _bookings = new();
    private readonly BookingsController _sut;

    public BookingsControllerTests()
    {
        _sut = new BookingsController(_bookings.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(AppClaims.UserId, UserId.ToString()), new Claim(AppClaims.Role, "Client")],
                        authenticationType: "Test",
                        nameType: AppClaims.Name,
                        roleType: AppClaims.Role)),
                },
            },
            ProblemDetailsFactory = new SimpleProblemDetailsFactory(),
        };
    }

    [Fact]
    public async Task Create_PassesTheSignedInUserIdAndReturns201()
    {
        var dto = Dto();
        _bookings
            .Setup(b => b.CreateAsync(UserId, It.IsAny<CreateBookingRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<BookingDto>.Success(dto));

        var response = await _sut.Create(new CreateBookingRequest(), CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(response.Result);
        Assert.Equal(nameof(BookingsController.Get), created.ActionName);
        Assert.Same(dto, created.Value);
    }

    [Theory]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    public async Task Create_MapsEachErrorTypeToItsStatusCode(ErrorType type, int expectedStatus)
    {
        var error = new Error(type, "test.code", "Test message");
        _bookings
            .Setup(b => b.CreateAsync(UserId, It.IsAny<CreateBookingRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<BookingDto>.Failure(error));

        var response = await _sut.Create(new CreateBookingRequest(), CancellationToken.None);

        var result = Assert.IsType<ObjectResult>(response.Result);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(expectedStatus, result.StatusCode);
        Assert.Equal("Test message", problem.Title);
        Assert.Equal("test.code", problem.Extensions["code"]);
    }

    [Fact]
    public async Task Cancel_ForAClient_PassesIsAdminFalse()
    {
        var id = Guid.NewGuid();
        _bookings.Setup(b => b.CancelAsync(id, UserId, false, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

        var response = await _sut.Cancel(id, CancellationToken.None);

        Assert.IsType<NoContentResult>(response);
        _bookings.Verify(b => b.CancelAsync(id, UserId, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static BookingDto Dto() =>
        new(Guid.NewGuid(), 1, "CQC Inspections & Ratings", new DateOnly(2026, 12, 10), new TimeOnly(10, 0),
            new TimeOnly(11, 0), "Jane Doe", "07123456789", null, "Confirmed", TestData.UtcNow);

    private sealed class SimpleProblemDetailsFactory : ProblemDetailsFactory
    {
        public override ProblemDetails CreateProblemDetails(
            HttpContext httpContext,
            int? statusCode = null,
            string? title = null,
            string? type = null,
            string? detail = null,
            string? instance = null) =>
            new() { Status = statusCode, Title = title, Type = type, Detail = detail, Instance = instance };

        public override ValidationProblemDetails CreateValidationProblemDetails(
            HttpContext httpContext,
            ModelStateDictionary modelStateDictionary,
            int? statusCode = null,
            string? title = null,
            string? type = null,
            string? detail = null,
            string? instance = null) =>
            new(modelStateDictionary) { Status = statusCode, Title = title };
    }
}
