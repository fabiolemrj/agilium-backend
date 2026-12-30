namespace Agilium.PDV.Application.Operator;

public sealed record OpenTurnStatus(
    string TurnId,
    int Number,
    string TurnDate,
    string OpenedAt,
    string OpenedByUserId);

public sealed record OpenCashStatus(
    string CashId,
    string TurnId,
    string PdvId,
    string FuncId,
    int Number,
    int Status,
    string OpenedAt,
    decimal OpeningAmount,
    decimal SalesTotal,
    decimal SuppliesTotal,
    decimal WithdrawalsTotal,
    decimal Balance);

public sealed record OperatorStatus(
    string CompanyId,
    string UserId,
    string? FuncId,
    OpenTurnStatus? Turn,
    OpenCashStatus? Cash);

public interface IOperatorStatusRepository
{
    Task<OperatorStatus> GetAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken);
}
