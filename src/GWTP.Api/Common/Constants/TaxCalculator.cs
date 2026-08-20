using GWTP.Api.Domain.Enums;

namespace GWTP.Api.Common.Constants;

public record TaxCalculationResult(
    decimal GrossWinnings,
    decimal DeductibleStake,
    decimal LossesIncurred,
    decimal NetWinnings,
    decimal TaxRate,
    decimal TaxAmount,
    decimal WinnerNetPayout,
    bool TaxApplied);

public static class TaxCalculator
{
    public static TaxCalculationResult Calculate(
        decimal grossWinnings,
        decimal deductibleStake,
        decimal lossesIncurred,
        ResidencyStatus residency)
    {
        var netWinnings = grossWinnings - deductibleStake - lossesIncurred;

        if (netWinnings <= 0)
            return new TaxCalculationResult(
                GrossWinnings: grossWinnings,
                DeductibleStake: deductibleStake,
                LossesIncurred: lossesIncurred,
                NetWinnings: netWinnings,
                TaxRate: 0m,
                TaxAmount: 0m,
                WinnerNetPayout: grossWinnings,
                TaxApplied: false);

        var rate = residency == ResidencyStatus.NonResident ? 0.15m : 0.05m;
        var taxAmount = Math.Round(netWinnings * rate, 2, MidpointRounding.AwayFromZero);
        var winnerPayout = grossWinnings - taxAmount;

        return new TaxCalculationResult(
            GrossWinnings: grossWinnings,
            DeductibleStake: deductibleStake,
            LossesIncurred: lossesIncurred,
            NetWinnings: netWinnings,
            TaxRate: rate,
            TaxAmount: taxAmount,
            WinnerNetPayout: winnerPayout,
            TaxApplied: true);
    }
}
