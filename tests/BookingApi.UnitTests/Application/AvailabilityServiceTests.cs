using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests.Application;

public sealed class AvailabilityServiceTests
{
    private readonly Mock<IAvailabilityRepository> _availability = new();
    private readonly Mock<ISlotAvailabilityQuery> _slots = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly AvailabilityService _sut;

    public AvailabilityServiceTests()
    {
        _slots
            .Setup(s => s.GetAvailableSlotsAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _sut = new AvailabilityService(_availability.Object, _slots.Object, _unitOfWork.Object, TestData.Clock().Object);
    }

    [Fact]
    public async Task GetAvailabilityAsync_WhenToIsBeforeFrom_ReturnsValidationError()
    {
        var result = await _sut.GetAvailabilityAsync(TestData.Today.AddDays(5), TestData.Today.AddDays(4), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _slots.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetAvailabilityAsync_WhenRangeIsEntirelyInThePast_ReturnsValidationError()
    {
        var result = await _sut.GetAvailabilityAsync(TestData.Today.AddDays(-10), TestData.Today.AddDays(-1), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task GetAvailabilityAsync_WhenRangeIsLongerThanTheLimit_ReturnsValidationError()
    {
        var from = TestData.Today;
        var to = from.AddDays(AvailabilityService.MaxRangeDays);

        var result = await _sut.GetAvailabilityAsync(from, to, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task GetAvailabilityAsync_StartsThePastPartOfTheRangeFromToday()
    {
        await _sut.GetAvailabilityAsync(TestData.Today.AddDays(-3), TestData.Today.AddDays(2), CancellationToken.None);

        _slots.Verify(s => s.GetAvailableSlotsAsync(
            TestData.Today,
            TestData.Today.AddDays(2),
            TestData.LocalNow,
            It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task GetAvailabilityAsync_ReturnsEveryDayIncludingDaysWithNoFreeSlots()
    {
        var day1 = TestData.Today.AddDays(1);
        var day3 = TestData.Today.AddDays(3);
        _slots
            .Setup(s => s.GetAvailableSlotsAsync(day1, day3, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new AvailableSlot(day1, new TimeOnly(10, 0), new TimeOnly(11, 0)),
                new AvailableSlot(day1, new TimeOnly(9, 0), new TimeOnly(10, 0)),
                new AvailableSlot(day3, new TimeOnly(9, 0), new TimeOnly(10, 0)),
            ]);

        var result = await _sut.GetAvailabilityAsync(day1, day3, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Collection(
            result.Value,
            d =>
            {
                Assert.Equal(day1, d.Date);
                Assert.Equal([new TimeOnly(9, 0), new TimeOnly(10, 0)], d.Slots.Select(s => s.StartTime));
            },
            d => Assert.Empty(d.Slots),
            d => Assert.Single(d.Slots));
    }

    [Fact]
    public async Task ReplaceRulesAsync_WhenTwoWindowsOverlap_ReturnsValidationErrorAndSavesNothing()
    {
        var request = Rules(
            Rule(DayOfWeek.Monday, 9, 13),
            Rule(DayOfWeek.Monday, 12, 17));

        var result = await _sut.ReplaceRulesAsync(request, CancellationToken.None);

        Assert.Equal(Errors.Availability.RulesOverlap, result.Error);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReplaceRulesAsync_WhenEndIsBeforeStart_ReturnsValidationError()
    {
        var result = await _sut.ReplaceRulesAsync(Rules(Rule(DayOfWeek.Monday, 17, 9)), CancellationToken.None);

        Assert.Equal("availability.invalid_rule", result.Error.Code);
    }

    [Fact]
    public async Task ReplaceRulesAsync_RemovesOldRulesAndAddsNewOnes()
    {
        var existing = new List<AvailabilityRule> { new(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(18, 0), 60) };
        _availability.Setup(a => a.GetRulesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _sut.ReplaceRulesAsync(
            Rules(Rule(DayOfWeek.Tuesday, 9, 12), Rule(DayOfWeek.Monday, 9, 17)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Tuesday], result.Value.Select(r => r.DayOfWeek));
        _availability.Verify(a => a.RemoveRules(existing), Times.Once);
        _availability.Verify(a => a.AddRules(It.Is<IEnumerable<AvailabilityRule>>(r => r.Count() == 2)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task BlockDateAsync_WhenDateIsInThePast_ReturnsValidationError()
    {
        var result = await _sut.BlockDateAsync(new CreateBlockedDateRequest { Date = TestData.Today.AddDays(-1) }, CancellationToken.None);

        Assert.Equal(Errors.Availability.DateInPast, result.Error);
    }

    [Fact]
    public async Task BlockDateAsync_WhenDateIsAlreadyBlocked_ReturnsConflict()
    {
        var date = TestData.Today.AddDays(7);
        _availability.Setup(a => a.IsDateBlockedAsync(date, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.BlockDateAsync(new CreateBlockedDateRequest { Date = date }, CancellationToken.None);

        Assert.Equal(Errors.Availability.DateAlreadyBlocked, result.Error);
    }

    [Fact]
    public async Task BlockDateAsync_AddsBlockedDateAndSaves()
    {
        var date = TestData.Today.AddDays(7);

        var result = await _sut.BlockDateAsync(new CreateBlockedDateRequest { Date = date, Reason = " Training day " }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Training day", result.Value.Reason);
        _availability.Verify(a => a.AddBlockedDate(It.Is<BlockedDate>(b => b.Date == date)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static ReplaceAvailabilityRulesRequest Rules(params AvailabilityRuleInput[] rules) => new() { Rules = [.. rules] };

    private static AvailabilityRuleInput Rule(DayOfWeek day, int startHour, int endHour) =>
        new()
        {
            DayOfWeek = day,
            StartTime = new TimeOnly(startHour, 0),
            EndTime = new TimeOnly(endHour, 0),
            SlotLengthMinutes = 60,
        };
}
