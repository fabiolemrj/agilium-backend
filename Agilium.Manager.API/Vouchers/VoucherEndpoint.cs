using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Vouchers;
using MySqlConnector;

namespace Agilium.Manager.API.Vouchers;

public sealed record VoucherWriteRequest(
    string? ClientId,
    string? Code,
    int? Type,
    double? Value);

public static class VoucherEndpoint
{
    public const string CreateVoucherPolicy = "CanCreateVouchers";
    public const string CreateVoucherTag = "TAG:2199";
    public const string CancelVoucherPolicy = "CanCancelVouchers";
    public const string CancelVoucherTag = "TAG:2200";
    public const string UpdateVoucherPolicy = "CanUpdateVouchers";
    public const string UpdateVoucherTag = "TAG:2202";
    public const string PrintCouponPolicy = "CanPrintVoucherCoupons";
    public const string PrintCouponTag = "TAG:2204";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;

    public static IEndpointRouteBuilder MapVoucherEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/vouchers", GetVouchersAsync)
            .WithName("GetVouchers")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/vouchers/client-options", GetClientOptionsAsync)
            .WithName("GetVoucherClientOptions")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/vouchers/{voucherId}", GetVoucherAsync)
            .WithName("GetVoucher")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/vouchers/{voucherId}/coupon", GetCouponAsync)
            .WithName("GetVoucherCoupon")
            .RequireAuthorization(PrintCouponPolicy);
        endpoints.MapPost("/api/v1/vouchers", CreateVoucherAsync)
            .WithName("CreateVoucher")
            .RequireAuthorization(CreateVoucherPolicy);
        endpoints.MapPut("/api/v1/vouchers/{voucherId}", UpdateVoucherAsync)
            .WithName("UpdateVoucher")
            .RequireAuthorization(UpdateVoucherPolicy);
        endpoints.MapPost("/api/v1/vouchers/{voucherId}/cancel", CancelVoucherAsync)
            .WithName("CancelVoucher")
            .RequireAuthorization(CancelVoucherPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetVouchersAsync(
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? dateFrom,
        string? dateTo,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var validationErrors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            validationErrors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validationErrors["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        int? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (int.TryParse(
                    status.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedStatus)
                && parsedStatus is VoucherStatus.Cancelled
                    or VoucherStatus.Active
                    or VoucherStatus.Used)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 0, 1 or 2."];
            }
        }

        DateTime? from = null;
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            if (TryParseDate(dateFrom, out var parsedFrom))
            {
                from = parsedFrom;
            }
            else
            {
                validationErrors["dateFrom"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        DateTime? to = null;
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            if (TryParseDate(dateTo, out var parsedTo))
            {
                to = parsedTo;
            }
            else
            {
                validationErrors["dateTo"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        if (from is not null && to is not null && from > to)
        {
            validationErrors["dateTo"] = ["Data final deve ser maior ou igual à data inicial."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new VoucherQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                from,
                to,
                page,
                pageSize);
            var result = await repository.GetPageAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetClientOptionsAsync(
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["search"] = [$"Search must not exceed {MaximumSearchLength} characters."]
            });
        }

        try
        {
            var options = await repository.SearchClientsAsync(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                cancellationToken);
            return Results.Ok(options);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "client options");
        }
    }

    private static async Task<IResult> GetVoucherAsync(
        string voucherId,
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(voucherId, out var parsedVoucherId))
        {
            return InvalidIdentifier("voucherId", "Voucher id must be a positive integer.");
        }

        try
        {
            var detail = await repository.GetByIdAsync(
                companyId,
                parsedVoucherId,
                cancellationToken);
            return detail is null ? VoucherNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetCouponAsync(
        string voucherId,
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(voucherId, out var parsedVoucherId))
        {
            return InvalidIdentifier("voucherId", "Voucher id must be a positive integer.");
        }

        try
        {
            var coupon = await repository.GetCouponAsync(
                companyId,
                parsedVoucherId,
                cancellationToken);
            if (coupon is null)
            {
                return VoucherNotFound();
            }

            return coupon.Status == VoucherStatus.Active
                ? Results.Ok(coupon)
                : Results.Conflict(new { error = "VOUCHER_NOT_ACTIVE" });
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "coupon");
        }
    }

    private static async Task<IResult> CreateVoucherAsync(
        VoucherWriteRequest request,
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateAsync(companyId, input, cancellationToken);
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateVoucherAsync(
        string voucherId,
        VoucherWriteRequest request,
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(voucherId, out var parsedVoucherId))
        {
            return InvalidIdentifier("voucherId", "Voucher id must be a positive integer.");
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(
                companyId,
                parsedVoucherId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> CancelVoucherAsync(
        string voucherId,
        HttpContext httpContext,
        IVoucherRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(voucherId, out var parsedVoucherId))
        {
            return InvalidIdentifier("voucherId", "Voucher id must be a positive integer.");
        }

        try
        {
            var result = await repository.CancelAsync(
                companyId,
                parsedVoucherId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "cancel");
        }
    }

    internal static VoucherWriteInput? TryBuildInput(
        VoucherWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        long? clientId = null;
        if (!string.IsNullOrWhiteSpace(request.ClientId))
        {
            if (TryParsePositiveId(request.ClientId, out var parsedClientId))
            {
                clientId = parsedClientId;
            }
            else
            {
                validation["clientId"] = ["Client id must be a positive integer."];
            }
        }

        var code = VoucherRules.NormalizeCode(request.Code);
        if (code is not null && code.Length == 0)
        {
            validation["code"] =
                [$"Código do vale deve conter de 1 a {VoucherRules.MaximumCodeLength} dígitos."];
        }

        if (request.Type is not (null or VoucherType.Exchange or VoucherType.Gift
            or VoucherType.Promotional))
        {
            validation["type"] = ["Type must be 1, 2 or 3."];
        }

        var value = 0d;
        if (request.Value is double requestedValue)
        {
            if (!double.IsFinite(requestedValue) || requestedValue < 0)
            {
                validation["value"] = ["Valor do vale deve ser maior ou igual a zero."];
            }
            else if (requestedValue > VoucherRules.MaximumValue)
            {
                validation["value"] = ["Valor do vale deve ser no máximo 99.999.999,99."];
            }
            else
            {
                value = Math.Round(requestedValue, 2, MidpointRounding.AwayFromZero);
            }
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new VoucherWriteInput(clientId, code, request.Type, value);
    }

    private static IResult MapWriteResult(VoucherWriteResult result, bool created) =>
        result.Outcome switch
        {
            VoucherWriteOutcome.Success => created
                ? Results.Json(
                    new { id = result.VoucherId, code = result.Code, barcode = result.Barcode },
                    statusCode: StatusCodes.Status201Created)
                : Results.Ok(new
                {
                    id = result.VoucherId,
                    code = result.Code,
                    barcode = result.Barcode
                }),
            VoucherWriteOutcome.NotFound => VoucherNotFound(),
            VoucherWriteOutcome.NotActive => Results.Conflict(
                new { error = "VOUCHER_NOT_ACTIVE" }),
            VoucherWriteOutcome.ExchangeVoucher => Results.Conflict(
                new { error = "VOUCHER_EXCHANGE_LOCKED" }),
            VoucherWriteOutcome.AlreadyUsed => Results.Conflict(
                new { error = "VOUCHER_ALREADY_USED" }),
            VoucherWriteOutcome.CodeInUse => Results.Conflict(
                new { error = "VOUCHER_CODE_IN_USE" }),
            VoucherWriteOutcome.TypeNotEditable => Results.Conflict(
                new { error = "VOUCHER_TYPE_NOT_EDITABLE" }),
            VoucherWriteOutcome.ClientNotFound => Results.Json(
                new { error = "VOUCHER_CLIENT_NOT_FOUND" },
                statusCode: StatusCodes.Status400BadRequest),
            VoucherWriteOutcome.Conflict => Results.Conflict(
                new { error = "VOUCHER_WRITE_CONFLICT" }),
            _ => Unavailable()
        };

    private static bool TryParseDate(string? value, out DateTime parsed) =>
        DateTime.TryParseExact(
            value?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out id)
            && id > 0;
    }

    private static bool TryReadActor(
        ClaimsPrincipal principal,
        out long userId,
        out long companyId)
    {
        userId = 0;
        companyId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParsePositiveId(userClaim?.Value, out userId)
            && TryParsePositiveId(companyClaim?.Value, out companyId);
    }

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("VoucherDirectory").LogError(
            "Voucher {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "VOUCHER_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult VoucherNotFound() =>
        Results.NotFound(new { error = "VOUCHER_NOT_FOUND" });

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidIdentifier(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "VOUCHER_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("VoucherDirectory").LogError(
            "Voucher {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "VOUCHER_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["value"] = ["Value is too long."]
            });
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "VOUCHER_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "VOUCHER_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
