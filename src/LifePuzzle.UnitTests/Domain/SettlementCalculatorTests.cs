using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Settlements;

namespace LifePuzzle.UnitTests.Domain;

public class SettlementCalculatorTests
{
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = new("00000000-0000-0000-0000-00000000000c");

    [Fact]
    public void Calculate_TwoMembers_SingleTransferOfHalfTheDifference()
    {
        var settlement = SettlementCalculator.Calculate(8000m, [new(A, 30000m, 0m), new(B, 20000m, 0m)]);

        Assert.Equal(4000m, settlement.FoodSharePerMember);
        Assert.Equal(26000m, settlement.Members[0].LeftOver);
        Assert.Equal(16000m, settlement.Members[1].LeftOver);
        Assert.Equal(4000m, settlement.Members[0].FoodAccountTransfer);
        Assert.Equal([new Transfer(A, B, 5000m)], settlement.Transfers);
        Assert.All(settlement.Members, m => Assert.Equal(21000m, m.LeftOverAfterTransfers));
    }

    [Fact]
    public void Calculate_FoodBudgetDoesNotChangeTransfers()
    {
        var settlement = SettlementCalculator.Calculate(0m, [new(A, 30000m, 0m), new(B, 20000m, 0m)]);

        Assert.Equal([new Transfer(A, B, 5000m)], settlement.Transfers);
    }

    [Fact]
    public void Calculate_ThreeMembers_RoundsToCentsAndSettlesInTwoTransfers()
    {
        var settlement = SettlementCalculator.Calculate(0m, ThreeMemberLedgers());

        Assert.Equal([new Transfer(A, C, 12333.33m), new Transfer(B, C, 1333.33m)], settlement.Transfers);
        Assert.Equal(23666.67m, settlement.Members[0].LeftOverAfterTransfers);
        Assert.Equal(23666.67m, settlement.Members[1].LeftOverAfterTransfers);
        Assert.Equal(23666.66m, settlement.Members[2].LeftOverAfterTransfers);
    }

    [Fact]
    public void Calculate_NeverEmitsZeroTransfers()
    {
        var settlement = SettlementCalculator.Calculate(0m, ThreeMemberLedgers());

        Assert.All(settlement.Transfers, t => Assert.True(t.Amount > 0m));
    }

    [Fact]
    public void Calculate_FoodShareIsRoundedForThirds()
    {
        var settlement = SettlementCalculator.Calculate(1000m, [new(A, 0m, 0m), new(B, 0m, 0m), new(C, 0m, 0m)]);

        Assert.Equal(333.33m, settlement.FoodSharePerMember);
        Assert.Empty(settlement.Transfers);
    }

    [Fact]
    public void Calculate_AllEqual_NoTransfers()
    {
        var settlement = SettlementCalculator.Calculate(500m, [new(A, 100m, 50m), new(B, 100m, 50m)]);

        Assert.Empty(settlement.Transfers);
    }

    [Fact]
    public void Calculate_SingleMember_NoTransfers()
    {
        var settlement = SettlementCalculator.Calculate(300m, [new(A, 1000m, 200m)]);

        Assert.Equal(500m, settlement.Members[0].LeftOver);
        Assert.Empty(settlement.Transfers);
    }

    [Fact]
    public void Calculate_MemberWithNoEntries_ReceivesTransfer()
    {
        var settlement = SettlementCalculator.Calculate(0m, [new(A, 1000m, 0m), new(B, 0m, 0m)]);

        Assert.Equal([new Transfer(A, B, 500m)], settlement.Transfers);
    }

    [Fact]
    public void Calculate_KeepsInputOrderAndTotals()
    {
        var settlement = SettlementCalculator.Calculate(0m, [new(B, 10m, 3m), new(A, 20m, 4m)]);

        Assert.Equal(B, settlement.Members[0].MemberId);
        Assert.Equal(10m, settlement.Members[0].TotalIncome);
        Assert.Equal(3m, settlement.Members[0].TotalExpenses);
        Assert.Equal(A, settlement.Members[1].MemberId);
    }

    [Fact]
    public void Calculate_NoParticipants_Throws()
    {
        Assert.Throws<DomainException>(() => SettlementCalculator.Calculate(0m, []));
    }

    private static ParticipantLedger[] ThreeMemberLedgers() =>
        [new(A, 40000m, 4000m), new(B, 25000m, 0m), new(C, 10000m, 0m)];
}
