using MultiSport.Api.Common;
using MultiSport.Api.Features.Tournaments.Models.Entities;
using MultiSport.Api.Features.Tournaments.Repositories;
using Xunit;

namespace MultiSport.Tests.Tournaments;

public sealed class MatchSchedulingValidationTests
{
    private static readonly Guid CourtId = Guid.NewGuid();
    private static readonly Guid SportId = Guid.NewGuid();

    // Jueves 2026-12-10 -> DayOfWeek = 4 (Thursday)
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    // Viernes 2026-12-11 -> DayOfWeek = 5 (Friday)
    private static readonly DateOnly Friday = new(2026, 12, 11);

    private static IReadOnlyList<CourtOperatingWindowRow> SplitShiftThursdayRules() =>
    [
        new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 4, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(13, 0), DurationMinutes = 60 },
        new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 4, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(23, 0), DurationMinutes = 60 },
    ];

    [Fact]
    public void ValidateSlot_InsideFirstOperatingWindow_Succeeds()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(10));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(11));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.Null(error);
    }

    [Fact]
    public void ValidateSlot_BeforeOpening_ReturnsOutsideOperatingHours()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(8));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(9));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }

    [Fact]
    public void ValidateSlot_AfterClosing_ReturnsOutsideOperatingHours()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(23));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(24));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }

    [Fact]
    public void ValidateSlot_ExtendingBeyondClosing_ReturnsOutsideOperatingHours()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, new TimeSpan(12, 30, 0));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, new TimeSpan(13, 30, 0));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }

    [Fact]
    public void ValidateSlot_CrossingIntermediateClosingGap_ReturnsOutsideOperatingHours()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, new TimeSpan(12, 30, 0));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, new TimeSpan(16, 30, 0));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }

    [Fact]
    public void ValidateSlot_InsideSecondOperatingWindow_Succeeds()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(16));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(17));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.Null(error);
    }

    [Fact]
    public void ValidateSlot_NoOperatingRulesConfigured_ReturnsOutsideOperatingHours()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(19));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(20));

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, Array.Empty<CourtOperatingWindowRow>(), Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }

    [Fact]
    public void ValidateSlot_ConflictsWithRecurringRule_ReturnsRecurringRuleConflict()
    {
        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(18));
        var endUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Thursday, TimeSpan.FromHours(19));

        IReadOnlyList<ActiveRecurringRuleRow> recurring =
        [
            new() { Id = Guid.NewGuid(), CourtId = CourtId, CustomerName = "Turno Fijo Jueves", DayOfWeek = 4, StartTime = new TimeOnly(18, 0), EndTime = new TimeOnly(19, 0) }
        ];

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, SplitShiftThursdayRules(), recurring);

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.RecurringRuleConflict, error.Status);
    }

    [Fact]
    public void ValidateSlot_OvernightWithSplitMidnightWindows_Succeeds()
    {
        IReadOnlyList<CourtOperatingWindowRow> rules =
        [
            new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 5, StartTime = new TimeOnly(22, 0), EndTime = new TimeOnly(0, 0), DurationMinutes = 60 },
            new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 6, StartTime = new TimeOnly(0, 0), EndTime = new TimeOnly(2, 0), DurationMinutes = 60 },
        ];

        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Friday, new TimeSpan(23, 30, 0));
        var endUtc = startUtc.AddMinutes(60); // Sábado 00:30 local

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, rules, Array.Empty<ActiveRecurringRuleRow>());

        Assert.Null(error);
    }

    [Fact]
    public void ValidateSlot_OvernightWithSingleCrossMidnightRule_Succeeds()
    {
        IReadOnlyList<CourtOperatingWindowRow> rules =
        [
            new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 5, StartTime = new TimeOnly(22, 0), EndTime = new TimeOnly(2, 0), DurationMinutes = 60 },
        ];

        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Friday, new TimeSpan(23, 30, 0));
        var endUtc = startUtc.AddMinutes(60); // Sábado 00:30 local

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, rules, Array.Empty<ActiveRecurringRuleRow>());

        Assert.Null(error);
    }

    [Fact]
    public void ValidateSlot_OvernightWithoutNextDayContinuation_ReturnsOutsideOperatingHours()
    {
        IReadOnlyList<CourtOperatingWindowRow> rules =
        [
            new() { CourtId = CourtId, SportId = SportId, DayOfWeek = 5, StartTime = new TimeOnly(22, 0), EndTime = new TimeOnly(0, 0), DurationMinutes = 60 },
        ];

        var startUtc = ComplexTimeHelper.CombineComplexLocalToUtc(Friday, new TimeSpan(23, 30, 0));
        var endUtc = startUtc.AddMinutes(60); // Sábado 00:30 local sin cobertura el sábado

        var error = TournamentRepository.ValidateSlotAgainstRules(
            startUtc, endUtc, rules, Array.Empty<ActiveRecurringRuleRow>());

        Assert.NotNull(error);
        Assert.Equal(MatchScheduleWriteStatus.OutsideOperatingHours, error.Status);
    }
}
