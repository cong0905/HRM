using System.Text.Json;
using HRM.Next.Application.Payroll;
using HRM.Next.Domain.Payroll;

namespace HRM.Next.Infrastructure.Payroll;

internal static class PayrollSnapshotReader
{
    private const string LegacyPolicy = "LEGACY_PRE_MIGRATION";

    internal static PayrollCalculationOutput ReadOutput(PayrollCalculationSnapshot snapshot, string periodCode) =>
        snapshot.SourceJson == PayrollCalculationSnapshot.LegacySource
            ? Read(snapshot, periodCode).Output
            : JsonSerializer.Deserialize<PayrollCalculationOutput>(snapshot.OutputJson)!;

    internal static PayrollSnapshotResponse Read(PayrollCalculationSnapshot snapshot, string periodCode)
    {
        if (snapshot.SourceJson != PayrollCalculationSnapshot.LegacySource)
        {
            return new(snapshot.Id, snapshot.EmployeeId,
                JsonSerializer.Deserialize<PayrollCalculationInput>(snapshot.InputJson)!,
                JsonSerializer.Deserialize<PayrollCalculationOutput>(snapshot.OutputJson)!, snapshot.InputHash);
        }

        using var storedInput = JsonDocument.Parse(snapshot.InputJson);
        using var storedOutput = JsonDocument.Parse(snapshot.OutputJson);
        var input = storedInput.RootElement;
        var output = storedOutput.RootElement;
        decimal Input(string name) => input.GetProperty(name).GetDecimal();
        decimal Output(string name) => output.GetProperty(name).GetDecimal();
        var month = DateOnly.ParseExact(periodCode + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var standard = Output("StandardPay");
        var overtime = Output("OvertimePay");
        var allowance = Output("Allowance");
        var bonus = Output("Bonus");
        var gross = Output("Gross");
        var net = Output("Net");
        var deductions = Output("TotalDeductions");
        var insurance = Input("BHXH") + Input("BHYT") + Input("BHTN");
        var tax = Input("ThueTNCN");
        var other = deductions - insurance - tax;
        var netAdjustment = net - (gross - deductions);
        var policy = new PayrollPolicy(LegacyPolicy);
        PayrollLine[] lines =
        [
            new("StandardPay", standard), new("OvertimePay", overtime), new("Allowance", allowance), new("Bonus", bonus),
            new("LegacyGrossAdjustment", gross - standard - overtime - allowance - bonus),
            new("OtherDeduction", -other), new("DemoInsurance", -insurance), new("DemoTax", -tax),
            new("LegacyNetAdjustment", netAdjustment)
        ];
        var projectedInput = new PayrollCalculationInput(month.Year, month.Month, month, null, [], [], [],
            new(allowance, bonus, other, insurance, tax), policy);
        var projectedOutput = new PayrollCalculationOutput(LegacyPolicy, 0, 0, 0, standard, overtime, gross, net,
            standard, overtime, gross, net, 0, lines, [], snapshot.CanPublish);
        return new(snapshot.Id, snapshot.EmployeeId, projectedInput, projectedOutput, snapshot.InputHash);
    }
}
