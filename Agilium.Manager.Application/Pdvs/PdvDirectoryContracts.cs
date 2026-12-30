namespace Agilium.Manager.Application.Pdvs;

public sealed record PdvListItem(
    string PdvId,
    string Code,
    string Name,
    int Status,
    string? MachineName,
    string? StockId,
    string? StockName,
    string? CertificatePath);

public sealed record PdvPage(
    PdvListItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record PdvQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record PdvStockReference(
    string Id,
    string Name);

public sealed record PdvLookups(
    PdvStockReference[] Stocks);

public sealed record PdvDetail(
    string PdvId,
    string Code,
    string Name,
    int Status,
    string? StockId,
    string? StockName,
    string? MachineName,
    string? CertificatePath,
    bool HasCertificatePassword,
    string? PrinterName,
    string? PrinterPort,
    int UsesDrawer,
    int ScaleModel,
    int ScaleHandshake,
    int ScaleParity,
    int ScaleStopBits,
    int ScaleDataBits,
    int ScaleBaudRate,
    string? ScalePort);

public sealed record PdvWriteInput(
    string? Code,
    string Name,
    int Status,
    long StockId,
    string? CertificatePath,
    string? CertificatePassword,
    string? PrinterName,
    string? PrinterPort,
    int UsesDrawer,
    int ScaleModel,
    int ScaleHandshake,
    int ScaleParity,
    int ScaleStopBits,
    int ScaleDataBits,
    int ScaleBaudRate,
    string? ScalePort);

public enum PdvOutcome
{
    Success,
    NotFound,
    InUse,
    CodeInUse,
    InvalidStock,
    MachineNotAssociated,
    Conflict
}

public sealed record PdvWriteResult(
    PdvOutcome Outcome,
    string? Id = null);

public interface IPdvRepository
{
    Task<PdvPage> GetPageAsync(
        long companyId,
        PdvQuery query,
        CancellationToken cancellationToken);

    Task<PdvDetail?> GetByIdAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken);

    Task<PdvLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<PdvWriteResult> CreateAsync(
        long companyId,
        PdvWriteInput input,
        CancellationToken cancellationToken);

    Task<PdvWriteResult> UpdateAsync(
        long companyId,
        long pdvId,
        PdvWriteInput input,
        CancellationToken cancellationToken);

    Task<PdvWriteResult> DeleteAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken);

    Task<PdvWriteResult> DetachMachineAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken);
}
