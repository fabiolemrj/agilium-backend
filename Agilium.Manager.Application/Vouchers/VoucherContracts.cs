namespace Agilium.Manager.Application.Vouchers;

public static class VoucherType
{
    public const int Exchange = 1;
    public const int Gift = 2;
    public const int Promotional = 3;
}

public static class VoucherStatus
{
    public const int Cancelled = 0;
    public const int Active = 1;
    public const int Used = 2;
}

public static class VoucherRules
{
    public const int MaximumCodeLength = 6;
    public const int MaximumBarcodeLength = 10;
    public const int MaximumBarcodeAttempts = 100;
    public const int MaximumClientOptions = 200;
    public const int DefaultType = VoucherType.Promotional;
    public const double MaximumValue = 99_999_999.99;

    public static string TypeLabel(int type) => type switch
    {
        VoucherType.Exchange => "Vale Troca",
        VoucherType.Gift => "Vale Presente",
        VoucherType.Promotional => "Vale Promocional",
        _ => "Indefinido"
    };

    public static string StatusLabel(int status) => status switch
    {
        VoucherStatus.Active => "Ativo",
        VoucherStatus.Used => "Utilizado",
        VoucherStatus.Cancelled => "Cancelado",
        _ => "Indefinido"
    };

    public static string FormatCode(long value) =>
        value.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    public static string BuildBarcode(DateTime timestamp, int random) =>
        timestamp.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture)
        + random.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);

    public static string? NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var trimmed = code.Trim();
        return trimmed.All(char.IsAsciiDigit) && trimmed.Length <= MaximumCodeLength
            ? trimmed.PadLeft(MaximumCodeLength, '0')
            : string.Empty;
    }
}

public sealed record VoucherListItem(
    string VoucherId,
    string Code,
    DateTime? OccurredAt,
    string? ClientId,
    string? ClientName,
    int Type,
    double Value,
    int Status,
    string? Barcode);

public sealed record VoucherPage(
    IReadOnlyList<VoucherListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record VoucherQuery(
    string? Search,
    int? Status,
    DateTime? DateFrom,
    DateTime? DateTo,
    int Page,
    int PageSize);

public sealed record VoucherDetail(
    string VoucherId,
    string Code,
    DateTime? OccurredAt,
    string? ClientId,
    string? ClientName,
    int Type,
    double Value,
    int Status,
    string? Barcode);

public sealed record VoucherClientOption(
    string ClientId,
    string Name);

public sealed record VoucherCoupon(
    string VoucherId,
    string Code,
    int Type,
    int Status,
    double Value,
    string? Barcode,
    DateTime? OccurredAt,
    string? ClientName,
    string? ClientDocument,
    string? CompanyName,
    string? CompanyDocument);

public sealed record VoucherWriteInput(
    long? ClientId,
    string? Code,
    int? Type,
    double Value);

public enum VoucherWriteOutcome
{
    Success,
    NotFound,
    NotActive,
    ExchangeVoucher,
    AlreadyUsed,
    CodeInUse,
    TypeNotEditable,
    ClientNotFound,
    Conflict,
    Unavailable
}

public sealed record VoucherWriteResult(
    VoucherWriteOutcome Outcome,
    string? VoucherId = null,
    string? Code = null,
    string? Barcode = null);

public interface IVoucherRepository
{
    Task<VoucherPage> GetPageAsync(
        long companyId,
        VoucherQuery query,
        CancellationToken cancellationToken);

    Task<VoucherDetail?> GetByIdAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken);

    Task<VoucherClientOption[]> SearchClientsAsync(
        string? search,
        CancellationToken cancellationToken);

    Task<VoucherCoupon?> GetCouponAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken);

    Task<VoucherWriteResult> CreateAsync(
        long companyId,
        VoucherWriteInput input,
        CancellationToken cancellationToken);

    Task<VoucherWriteResult> UpdateAsync(
        long companyId,
        long voucherId,
        VoucherWriteInput input,
        CancellationToken cancellationToken);

    Task<VoucherWriteResult> CancelAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken);
}
