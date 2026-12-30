namespace Agilium.PDV.Application.Sale;

public static class SaleRules
{
    public const int ActiveSaleStatus = 1;
    public const int CancelledSaleStatus = 0;
    public const int CancelledEmissionStatus = 3;
    public const int ActiveItemStatus = 1;
    public const int DirectSaleOrigin = 1;
    public const int FiscalDocNfce = 1;
    public const int VoucherStatusActive = 1;
    public const int VoucherStatusUsed = 2;
    public const int CurrencyTypeCreditCard = 3;
    public const int CurrencyTypeDebitCard = 4;
    public const int CurrencyTypeVoucher = 10;
    public const int CurrencyTypeOther = 99;
    public const int ActiveCurrencyStatus = 1;
    public const int ActiveProductStatus = 1;
    public const int OpenCashStatus = 1;
    public const int StockHistoryExit = 2;
    public const string ProductTypeComposite = "2";
    public const string ProductTypeCombo = "3";
    public const int MinimumCancellationReasonLength = 15;
    public const int MaximumReasonLength = 500;
    public const int MaximumObservationLength = 500;
    public const int MaximumCustomerDocumentLength = 20;
    public const int MaximumNsuLength = 20;
    public const int MaximumUserNameLength = 50;
    public const int MaximumStockDescriptionLength = 250;
    public const int MaximumQuantityScale = 3;
    public const int SearchResultLimit = 20;
    public const int MaximumSearchQueryLength = 50;
    public const int MaximumVoucherCodeLength = 50;
    public const decimal MaximumQuantity = 999_999.999m;
    public const decimal MaximumAmount = 9_999_999_999.99m;
    public const string NegativeStockConfigKey = "ESTOQUE_PERMITENEGATIVO";
    public const string NoCouponConfigKey = "PDV_PREVENDA";
    public const string PreSaleConfigKey = "PREVENDA_ATIVO";
    public const string NegativeStockEnabledValue = "S";
    public const string PreSaleEnabledValue = "1";
    public const string CouponSkippedValue = "S";

    public static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal RoundQuantity(decimal value) =>
        Math.Round(value, 3, MidpointRounding.AwayFromZero);
}

public sealed record SaleItemCommand(long ProductId, decimal Quantity);

public sealed record SalePaymentCommand(
    long CurrencyId,
    decimal? Amount,
    string? Nsu,
    int? Installments,
    long? VoucherId);

public sealed record CompleteSaleCommand(
    long? CustomerId,
    string? CustomerDocument,
    string? Observations,
    decimal Increase,
    decimal Discount,
    string? Mirror,
    string? MachineName,
    IReadOnlyList<SaleItemCommand> Items,
    IReadOnlyList<SalePaymentCommand> Payments);

public enum SaleCompleteOutcome
{
    Success,
    CashNotOpen,
    MachineMismatch,
    StockNotAssociated,
    FiscalEmissionRequired,
    CustomerNotFound,
    ProductNotFound,
    ProductInactive,
    InvalidItemQuantity,
    InsufficientStock,
    DiscountExceedsSaleTotal,
    CurrencyNotFound,
    CurrencyInactive,
    InvalidPayment,
    VoucherNotFound,
    VoucherNotActive,
    InsufficientPayment,
    ChangeNotAllowed
}

public sealed record SaleCompleteResult(
    SaleCompleteOutcome Outcome,
    string? SaleId = null,
    int? Number = null,
    decimal? Total = null,
    decimal? Change = null,
    string? ProductId = null,
    string? ProductName = null,
    decimal? AvailableQuantity = null,
    string? OpenMachineName = null,
    string? CurrencyName = null);

public enum SaleCancelOutcome
{
    Success,
    NotFound,
    NotCancellable,
    HasFiscalDocument
}

public sealed record SaleCancelResult(
    SaleCancelOutcome Outcome,
    string? SaleId = null,
    int? Number = null,
    int? FiscalDocumentType = null);

public enum SaleNumberLookupOutcome
{
    Found,
    CashNotOpen,
    NotFound
}

public sealed record SaleNumberLookupResult(
    SaleNumberLookupOutcome Outcome,
    SaleDetail? Detail = null);

public sealed record SaleCurrencyOption(
    string CurrencyId,
    string Code,
    string Name,
    int Type,
    bool AllowsChange,
    string? Shortcut = null,
    string ButtonColor = "#f0f0f0",
    string FontColor = "#000000");

public sealed record SaleLookups(
    IReadOnlyList<SaleCurrencyOption> Currencies,
    bool NegativeStockAllowed,
    bool FiscalEmissionRequired);

public sealed record SaleDetailItem(
    string ItemId,
    string ProductId,
    string ProductCode,
    string ProductName,
    int Sequence,
    decimal UnitPrice,
    decimal Quantity,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    int Status);

public sealed record SaleDetailPayment(
    string PaymentId,
    string CurrencyId,
    string CurrencyName,
    int CurrencyType,
    long? VoucherId,
    decimal Amount,
    decimal Change,
    string? Nsu,
    int Installments);

public sealed record SaleDetail(
    string SaleId,
    int Number,
    string CashId,
    int CashNumber,
    string? SoldAt,
    string? CustomerId,
    string? CustomerName,
    string? CustomerDocument,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    int Status,
    int EmissionStatus,
    int FiscalDocType,
    string? Observations,
    IReadOnlyList<SaleDetailItem> Items,
    IReadOnlyList<SaleDetailPayment> Payments);

public sealed record SaleProductComponentOption(
    string ProductId,
    string Code,
    string Name,
    string ProductType,
    string Unit,
    decimal Quantity,
    decimal Price,
    decimal AverageCost,
    decimal PibptFederal,
    decimal PibptState,
    decimal PibptCity,
    decimal PibptImport);

public sealed record SaleProductOption(
    string ProductId,
    string Code,
    string Name,
    string ProductType,
    string TypeLabel,
    string Unit,
    decimal Price,
    decimal AverageCost,
    decimal StockQuantity,
    decimal PibptFederal,
    decimal PibptState,
    decimal PibptCity,
    decimal PibptImport,
    IReadOnlyList<SaleProductComponentOption> Components);

public sealed record SaleCustomerOption(
    string CustomerId,
    string Code,
    string Name,
    string? Document);

public sealed record SaleVoucherOption(
    string VoucherId,
    string Code,
    string Barcode,
    int Type,
    int Status,
    decimal Value);

public interface ISaleRepository
{
    Task<SaleLookups> GetLookupsAsync(long companyId, CancellationToken cancellationToken);

    Task<SaleDetail?> GetAsync(long companyId, long saleId, CancellationToken cancellationToken);

    Task<SaleNumberLookupResult> GetByNumberAsync(
        long companyId,
        long userId,
        int number,
        CancellationToken cancellationToken);

    Task<SaleCompleteResult> CompleteAsync(
        long companyId,
        long userId,
        string? userName,
        CompleteSaleCommand command,
        CancellationToken cancellationToken);

    Task<SaleCancelResult> CancelAsync(
        long companyId,
        long userId,
        long saleId,
        string reason,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleProductOption>> SearchProductsAsync(
        long companyId,
        long userId,
        string query,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SaleCustomerOption>> SearchCustomersAsync(
        string query,
        int limit,
        CancellationToken cancellationToken);

    Task<SaleVoucherOption?> FindVoucherAsync(
        long companyId,
        string code,
        CancellationToken cancellationToken);
}
