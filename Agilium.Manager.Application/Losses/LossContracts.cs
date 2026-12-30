namespace Agilium.Manager.Application.Losses;

public static class LossMovement
{
    public const int Loss = 1;
    public const int Surplus = 2;
}

public static class LossReasonType
{
    public const int Breakage = 1;
    public const int ClientReturn = 2;
    public const int Expired = 3;
    public const int BalanceAdjustment = 4;
    public const int OperationalFailure = 5;
    public const int Other = 6;
}

public static class LossRules
{
    public const int MaximumObservationLength = 200;
    public const int MaximumHistoryDescriptionLength = 250;
    public const int MaximumQuantityDecimals = 3;
    public const double MaximumQuantityValue = 9_999_999.999;
    public const int MaximumProductOptions = 200;

    public static string MovementLabel(int movement) => movement switch
    {
        LossMovement.Loss => "Perda",
        LossMovement.Surplus => "Sobra",
        _ => "Indefinido"
    };

    public static string ReasonLabel(int reason) => reason switch
    {
        LossReasonType.Breakage => "Quebra ou Inutilização",
        LossReasonType.ClientReturn => "Devolução de Cliente",
        LossReasonType.Expired => "Validade Vencida",
        LossReasonType.BalanceAdjustment => "Acerto de Saldo",
        LossReasonType.OperationalFailure => "Falha Operacional",
        LossReasonType.Other => "Outros",
        _ => "Indefinido"
    };

    public static bool IsBlockedProductType(string? productType) =>
        string.Equals(productType, "2", StringComparison.Ordinal)
        || string.Equals(productType, "3", StringComparison.Ordinal);

    public static string BuildHistoryDescription(
        int movement,
        int reason,
        string code,
        string? observation)
    {
        var prefix = movement == LossMovement.Loss ? "Baixa" : "Entrada";
        var description =
            $"{prefix} pelo lançamento de {MovementLabel(movement)} nº {code} " +
            $"| motivo: {ReasonLabel(reason)} | Obs: {observation ?? string.Empty}";
        return description.Length > MaximumHistoryDescriptionLength
            ? description[..MaximumHistoryDescriptionLength]
            : description;
    }
}

public sealed record LossListItem(
    string LossId,
    string Code,
    DateTime? OccurredAt,
    string? ProductId,
    string? ProductName,
    string? Unit,
    string? StockId,
    string? StockDescription,
    double Quantity,
    int Movement,
    int Reason,
    string? UserName,
    string? Observation);

public sealed record LossPage(
    IReadOnlyList<LossListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record LossQuery(
    string? Search,
    int? Movement,
    int? Reason,
    DateTime? DateFrom,
    DateTime? DateTo,
    int Page,
    int PageSize);

public sealed record LossDetail(
    string LossId,
    string Code,
    DateTime? OccurredAt,
    string? ProductId,
    string? ProductName,
    string? Unit,
    string? StockId,
    string? StockDescription,
    double Quantity,
    int Movement,
    int Reason,
    string? UserName,
    string? Observation,
    double? AverageCost,
    string? HistoryId);

public sealed record LossStockOption(
    string StockId,
    string Description);

public sealed record LossProductOption(
    string ProductId,
    string Code,
    string Name,
    string? Unit);

public sealed record LossLookups(
    IReadOnlyList<LossStockOption> Stocks);

public sealed record LossWriteInput(
    long StockId,
    long ProductId,
    int Movement,
    int Reason,
    double Quantity,
    string? Observation);

public enum LossWriteOutcome
{
    Success,
    NotFound,
    StockNotFound,
    ProductNotFound,
    BlockedProduct,
    NotEditable,
    Conflict,
    Unavailable
}

public sealed record LossWriteResult(
    LossWriteOutcome Outcome,
    string? LossId = null,
    string? Code = null);

public interface ILossRepository
{
    Task<LossPage> GetPageAsync(
        long companyId,
        LossQuery query,
        CancellationToken cancellationToken);

    Task<LossDetail?> GetByIdAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken);

    Task<LossLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<LossProductOption[]> SearchProductsAsync(
        long companyId,
        string? search,
        CancellationToken cancellationToken);

    Task<LossWriteResult> CreateAsync(
        long companyId,
        long userId,
        string userName,
        LossWriteInput input,
        CancellationToken cancellationToken);

    Task<LossWriteResult> UpdateAsync(
        long companyId,
        long lossId,
        LossWriteInput input,
        CancellationToken cancellationToken);

    Task<LossWriteResult> DeleteAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken);
}
