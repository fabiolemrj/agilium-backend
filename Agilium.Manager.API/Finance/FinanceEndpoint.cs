using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.API.Finance;

public sealed record FinanceEntryWriteRequest(
    string? PartyId,
    string? Description,
    decimal? BaseAmount,
    decimal? DiscountAmount,
    decimal? AdditionAmount,
    string? CategoryId,
    string? AccountPlanId,
    DateOnly? DueDate,
    string? Notes,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    string? Kind);

public sealed record FinanceInstallmentRequest(int? Installments);

public static class FinanceEndpoint
{
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumInstallments = 60;

    public const string CreatePayablePolicy = "FinanceCreatePayable";
    public const string UpdatePayablePolicy = "FinanceUpdatePayable";
    public const string DeletePayablePolicy = "FinanceDeletePayable";
    public const string ConsolidatePayablePolicy = "FinanceConsolidatePayable";
    public const string InstallmentsPayablePolicy = "FinanceInstallmentsPayable";
    public const string CreateReceivablePolicy = "FinanceCreateReceivable";
    public const string UpdateReceivablePolicy = "FinanceUpdateReceivable";
    public const string DeleteReceivablePolicy = "FinanceDeleteReceivable";
    public const string ConsolidateReceivablePolicy = "FinanceConsolidateReceivable";
    public const string InstallmentsReceivablePolicy = "FinanceInstallmentsReceivable";

    public const string CreatePayableTag = "TAG:2080";
    public const string UpdatePayableTag = "TAG:2083";
    public const string DeletePayableTag = "TAG:2081";
    public const string ConsolidatePayableTag = "TAG:2085";
    public const string InstallmentsPayableTag = "TAG:2086";
    public const string CreateReceivableTag = "TAG:2088";
    public const string UpdateReceivableTag = "TAG:2091";
    public const string DeleteReceivableTag = "TAG:2089";
    public const string ConsolidateReceivableTag = "TAG:2093";
    public const string InstallmentsReceivableTag = "TAG:2094";

    public static IEndpointRouteBuilder MapFinanceEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/payables", GetPayablesAsync)
            .WithName("GetPayables")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/payables/{id}", GetPayableDetailsAsync)
            .WithName("GetPayableDetails")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/payables", CreatePayableAsync)
            .WithName("CreatePayable")
            .RequireAuthorization(CreatePayablePolicy);
        endpoints.MapPut("/api/v1/payables/{id}", UpdatePayableAsync)
            .WithName("UpdatePayable")
            .RequireAuthorization(UpdatePayablePolicy);
        endpoints.MapDelete("/api/v1/payables/{id}", DeletePayableAsync)
            .WithName("DeletePayable")
            .RequireAuthorization(DeletePayablePolicy);
        endpoints.MapPost("/api/v1/payables/{id}/consolidate", ConsolidatePayableAsync)
            .WithName("ConsolidatePayable")
            .RequireAuthorization(ConsolidatePayablePolicy);
        endpoints.MapPost("/api/v1/payables/{id}/reopen", ReopenPayableAsync)
            .WithName("ReopenPayable")
            .RequireAuthorization(ConsolidatePayablePolicy);
        endpoints.MapPost("/api/v1/payables/{id}/installments", CreatePayableInstallmentsAsync)
            .WithName("CreatePayableInstallments")
            .RequireAuthorization(InstallmentsPayablePolicy);

        endpoints.MapGet("/api/v1/receivables", GetReceivablesAsync)
            .WithName("GetReceivables")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/receivables/{id}", GetReceivableDetailsAsync)
            .WithName("GetReceivableDetails")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/receivables", CreateReceivableAsync)
            .WithName("CreateReceivable")
            .RequireAuthorization(CreateReceivablePolicy);
        endpoints.MapPut("/api/v1/receivables/{id}", UpdateReceivableAsync)
            .WithName("UpdateReceivable")
            .RequireAuthorization(UpdateReceivablePolicy);
        endpoints.MapDelete("/api/v1/receivables/{id}", DeleteReceivableAsync)
            .WithName("DeleteReceivable")
            .RequireAuthorization(DeleteReceivablePolicy);
        endpoints.MapPost("/api/v1/receivables/{id}/consolidate", ConsolidateReceivableAsync)
            .WithName("ConsolidateReceivable")
            .RequireAuthorization(ConsolidateReceivablePolicy);
        endpoints.MapPost("/api/v1/receivables/{id}/reopen", ReopenReceivableAsync)
            .WithName("ReopenReceivable")
            .RequireAuthorization(ConsolidateReceivablePolicy);
        endpoints.MapPost("/api/v1/receivables/{id}/installments", CreateReceivableInstallmentsAsync)
            .WithName("CreateReceivableInstallments")
            .RequireAuthorization(InstallmentsReceivablePolicy);

        endpoints.MapGet(
                "/api/v1/payables/lookups",
                (IFinanceRepository repository, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                    GetLookupsAsync(FinanceKind.Payable, repository, loggerFactory, cancellationToken))
            .WithName("GetPayableLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/receivables/lookups",
                (IFinanceRepository repository, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
                    GetLookupsAsync(FinanceKind.Receivable, repository, loggerFactory, cancellationToken))
            .WithName("GetReceivableLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    internal static FinanceQuery? TryBuildQuery(
        string? search,
        string? status,
        string? dueFrom,
        string? dueTo,
        string? paymentFrom,
        string? paymentTo,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        if (page < 1 || page > MaximumPage)
        {
            validation["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validation["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        int? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status, "pending", StringComparison.OrdinalIgnoreCase))
            {
                statusFilter = 1;
            }
            else if (string.Equals(status, "consolidated", StringComparison.OrdinalIgnoreCase))
            {
                statusFilter = 2;
            }
            else if (!string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            {
                validation["status"] = ["Status must be 'pending', 'consolidated' or 'all'."];
            }
        }

        var dueFromFilter = ParseFilterDate(dueFrom, "dueFrom", "Due date", validation);
        var dueToFilter = ParseFilterDate(dueTo, "dueTo", "Due date", validation);
        if (dueFromFilter is not null && dueToFilter is not null && dueFromFilter > dueToFilter)
        {
            validation["dueTo"] = ["Due date end must not be earlier than start."];
        }

        var paymentFromFilter = ParseFilterDate(paymentFrom, "paymentFrom", "Payment date", validation);
        var paymentToFilter = ParseFilterDate(paymentTo, "paymentTo", "Payment date", validation);
        if (paymentFromFilter is not null
            && paymentToFilter is not null
            && paymentFromFilter > paymentToFilter)
        {
            validation["paymentTo"] = ["Payment date end must not be earlier than start."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new FinanceQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            statusFilter,
            dueFromFilter,
            dueToFilter,
            paymentFromFilter,
            paymentToFilter,
            page,
            pageSize);
    }

    private static DateOnly? ParseFilterDate(
        string? value,
        string field,
        string label,
        Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        validation[field] = [$"{label} must use yyyy-MM-dd format."];
        return null;
    }

    internal static FinanceEntryInput? TryBuildInput(
        FinanceEntryWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        if (!TryParsePositiveId(request.PartyId, out var partyId))
        {
            validation["partyId"] = ["Party id must be a positive integer."];
        }

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            validation["description"] = ["Description is required."];
        }
        else if (description.Length > 100)
        {
            validation["description"] = ["Description must not exceed 100 characters."];
        }

        if (request.BaseAmount is null || request.BaseAmount < 0)
        {
            validation["baseAmount"] = ["Base amount is required and must be positive."];
        }

        var discount = request.DiscountAmount ?? 0m;
        var addition = request.AdditionAmount ?? 0m;
        if (discount < 0)
        {
            validation["discountAmount"] = ["Discount amount must not be negative."];
        }

        if (addition < 0)
        {
            validation["additionAmount"] = ["Addition amount must not be negative."];
        }

        if (!TryParsePositiveId(request.CategoryId, out var categoryId))
        {
            validation["categoryId"] = ["Category id must be a positive integer."];
        }

        long? accountPlanId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountPlanId))
        {
            if (TryParsePositiveId(request.AccountPlanId, out var parsedAccountPlan))
            {
                accountPlanId = parsedAccountPlan;
            }
            else
            {
                validation["accountPlanId"] = ["Account plan id must be a positive integer."];
            }
        }

        if (request.DueDate is null)
        {
            validation["dueDate"] = ["Due date is required."];
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > 255)
        {
            validation["notes"] = ["Notes must not exceed 255 characters."];
        }

        var invoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
            ? null
            : request.InvoiceNumber.Trim();
        if (invoiceNumber?.Length > 45)
        {
            validation["invoiceNumber"] = ["Invoice number must not exceed 45 characters."];
        }

        var kind = 1;
        if (!string.IsNullOrWhiteSpace(request.Kind))
        {
            if (string.Equals(request.Kind, "eventual", StringComparison.OrdinalIgnoreCase))
            {
                kind = 1;
            }
            else if (string.Equals(request.Kind, "fixed", StringComparison.OrdinalIgnoreCase))
            {
                kind = 2;
            }
            else
            {
                validation["kind"] = ["Kind must be 'eventual' or 'fixed'."];
            }
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new FinanceEntryInput(
            partyId,
            description,
            request.BaseAmount!.Value,
            discount,
            addition,
            categoryId,
            accountPlanId,
            request.DueDate!.Value,
            notes,
            invoiceNumber,
            request.InvoiceDate,
            kind);
    }

    private static Task<IResult> GetPayablesAsync(
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? dueFrom,
        string? dueTo,
        string? paymentFrom,
        string? paymentTo,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(
            httpContext,
            repository,
            loggerFactory,
            isPayable: true,
            search,
            status,
            dueFrom,
            dueTo,
            paymentFrom,
            paymentTo,
            page,
            pageSize,
            cancellationToken);

    private static Task<IResult> GetReceivablesAsync(
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? dueFrom,
        string? dueTo,
        string? paymentFrom,
        string? paymentTo,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(
            httpContext,
            repository,
            loggerFactory,
            isPayable: false,
            search,
            status,
            dueFrom,
            dueTo,
            paymentFrom,
            paymentTo,
            page,
            pageSize,
            cancellationToken);

    private static async Task<IResult> GetPageAsync(
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        bool isPayable,
        string? search,
        string? status,
        string? dueFrom,
        string? dueTo,
        string? paymentFrom,
        string? paymentTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var query = TryBuildQuery(
            search,
            status,
            dueFrom,
            dueTo,
            paymentFrom,
            paymentTo,
            page,
            pageSize,
            out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = isPayable
                ? await repository.GetPayablesAsync(companyId, query, cancellationToken)
                : await repository.GetReceivablesAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("Finance").LogError(
                "Read-only finance query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "FINANCE_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static Task<IResult> GetPayableDetailsAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        GetDetailsAsync(
            FinanceKind.Payable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static Task<IResult> GetReceivableDetailsAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        GetDetailsAsync(
            FinanceKind.Receivable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static async Task<IResult> GetDetailsAsync(
        FinanceKind kind,
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["Entry id must be a positive integer."]
            });
        }

        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var details = await repository.GetDetailsAsync(
                kind,
                companyId,
                parsedId,
                cancellationToken);
            return details is null
                ? Results.NotFound(new { error = "FINANCE_ENTRY_NOT_FOUND" })
                : Results.Ok(details);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("Finance").LogError(
                "Finance details query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "FINANCE_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetLookupsAsync(
        FinanceKind kind,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        try
        {
            var lookups = await repository.GetLookupsAsync(kind, cancellationToken);
            return Results.Ok(lookups);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("Finance").LogError(
                "Finance lookups query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "FINANCE_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static Task<IResult> CreatePayableAsync(
        FinanceEntryWriteRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            FinanceKind.Payable,
            "payables",
            request,
            repository,
            loggerFactory,
            httpContext,
            cancellationToken);

    private static Task<IResult> CreateReceivableAsync(
        FinanceEntryWriteRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken = default) =>
        CreateAsync(
            FinanceKind.Receivable,
            "receivables",
            request,
            repository,
            loggerFactory,
            httpContext,
            cancellationToken);

    private static async Task<IResult> CreateAsync(
        FinanceKind kind,
        string resource,
        FinanceEntryWriteRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        try
        {
            var result = await repository.CreateAsync(
                kind,
                input,
                companyId,
                userId,
                cancellationToken);
            if (result.Outcome != FinanceWriteOutcome.Success)
            {
                return MapWriteFailure(result);
            }

            var location = $"/api/v1/{resource}/{result.Id}";
            return Results.Created(location, new { id = result.Id });
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static Task<IResult> UpdatePayableAsync(
        string id,
        FinanceEntryWriteRequest request,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            FinanceKind.Payable,
            id,
            request,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static Task<IResult> UpdateReceivableAsync(
        string id,
        FinanceEntryWriteRequest request,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(
            FinanceKind.Receivable,
            id,
            request,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static async Task<IResult> UpdateAsync(
        FinanceKind kind,
        string id,
        FinanceEntryWriteRequest request,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["Entry id must be a positive integer."]
            });
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.UpdateAsync(
                kind,
                companyId,
                parsedId,
                input,
                cancellationToken);
            return result.Outcome == FinanceWriteOutcome.Success
                ? Results.Ok(new { id = result.Id })
                : MapWriteFailure(result);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static Task<IResult> DeletePayableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        DeleteAsync(
            FinanceKind.Payable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static Task<IResult> DeleteReceivableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        DeleteAsync(
            FinanceKind.Receivable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static async Task<IResult> DeleteAsync(
        FinanceKind kind,
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["Entry id must be a positive integer."]
            });
        }

        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.DeleteAsync(kind, companyId, parsedId, cancellationToken);
            return result.Outcome == FinanceWriteOutcome.Success
                ? Results.NoContent()
                : MapWriteFailure(result);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    private static Task<IResult> ConsolidatePayableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        ConsolidateAsync(
            FinanceKind.Payable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static Task<IResult> ConsolidateReceivableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        ConsolidateAsync(
            FinanceKind.Receivable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static async Task<IResult> ConsolidateAsync(
        FinanceKind kind,
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return InvalidIdResult();
        }

        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.ConsolidateAsync(
                kind,
                companyId,
                parsedId,
                cancellationToken);
            return result.Outcome == FinanceWriteOutcome.Success
                ? Results.Ok(new
                {
                    id = result.Id,
                    status = "consolidated",
                    paymentDate = result.PaymentDate,
                    accountingEntryId = result.AccountingEntryId
                })
                : MapWriteFailure(result);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "consolidate");
        }
    }

    private static Task<IResult> ReopenPayableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        ReopenAsync(
            FinanceKind.Payable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static Task<IResult> ReopenReceivableAsync(
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        ReopenAsync(
            FinanceKind.Receivable,
            id,
            httpContext,
            repository,
            loggerFactory,
            cancellationToken);

    private static async Task<IResult> ReopenAsync(
        FinanceKind kind,
        string id,
        HttpContext httpContext,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return InvalidIdResult();
        }

        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.ReopenAsync(kind, companyId, parsedId, cancellationToken);
            return result.Outcome == FinanceWriteOutcome.Success
                ? Results.Ok(new
                {
                    id = result.Id,
                    status = "pending",
                    paymentDate = (DateOnly?)null,
                    accountingEntryId = (string?)null
                })
                : MapWriteFailure(result);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "reopen");
        }
    }

    private static Task<IResult> CreatePayableInstallmentsAsync(
        string id,
        FinanceInstallmentRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken = default) =>
        CreateInstallmentsAsync(
            FinanceKind.Payable,
            "payables",
            id,
            request,
            repository,
            loggerFactory,
            httpContext,
            cancellationToken);

    private static Task<IResult> CreateReceivableInstallmentsAsync(
        string id,
        FinanceInstallmentRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken = default) =>
        CreateInstallmentsAsync(
            FinanceKind.Receivable,
            "receivables",
            id,
            request,
            repository,
            loggerFactory,
            httpContext,
            cancellationToken);

    private static async Task<IResult> CreateInstallmentsAsync(
        FinanceKind kind,
        string resource,
        string id,
        FinanceInstallmentRequest request,
        IFinanceRepository repository,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositiveId(id, out var parsedId))
        {
            return InvalidIdResult();
        }

        if (request.Installments is null
            || request.Installments < 1
            || request.Installments > MaximumInstallments)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["installments"] = [$"Installments must be between 1 and {MaximumInstallments}."]
            });
        }

        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        try
        {
            var result = await repository.CreateInstallmentsAsync(
                kind,
                companyId,
                parsedId,
                request.Installments.Value,
                userId,
                cancellationToken);
            if (result.Outcome != FinanceWriteOutcome.Success)
            {
                return MapInstallmentFailure(result);
            }

            return Results.Created(
                $"/api/v1/{resource}/{result.Id}",
                new
                {
                    parentId = result.Id,
                    created = result.Created,
                    totalInstallments = result.TotalInstallments
                });
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "installments");
        }
    }

    internal static IResult MapInstallmentFailure(FinanceInstallmentResult result) =>
        result.Outcome switch
        {
            FinanceWriteOutcome.NotFound => Results.NotFound(new { error = "FINANCE_ENTRY_NOT_FOUND" }),
            FinanceWriteOutcome.InstallmentNotRoot => Results.Conflict(
                new { error = "FINANCE_INSTALLMENT_NOT_ROOT" }),
            FinanceWriteOutcome.InstallmentLocked => Results.Conflict(
                new { error = "FINANCE_INSTALLMENT_LOCKED" }),
            _ => Results.Json(
                new { error = "FINANCE_WRITE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable)
        };

    private static IResult InvalidIdResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["id"] = ["Entry id must be a positive integer."]
        });

    internal static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Finance").LogError(
            "Finance {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "FINANCE_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (exception.Number == 1451)
        {
            return Results.Json(
                new { error = "FINANCE_ENTRY_IN_USE" },
                statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Json(
            new { error = "FINANCE_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    internal static IResult MapWriteFailure(FinanceWriteResult result) =>
        result.Outcome switch
        {
            FinanceWriteOutcome.NotFound => Results.NotFound(new { error = "FINANCE_ENTRY_NOT_FOUND" }),
            FinanceWriteOutcome.Consolidated => Results.Conflict(new { error = "FINANCE_ENTRY_CONSOLIDATED" }),
            FinanceWriteOutcome.AlreadyConsolidated => Results.Conflict(
                new { error = "FINANCE_ENTRY_ALREADY_CONSOLIDATED" }),
            FinanceWriteOutcome.NotConsolidated => Results.Conflict(
                new { error = "FINANCE_ENTRY_NOT_CONSOLIDATED" }),
            FinanceWriteOutcome.InvalidParty => Results.ValidationProblem(
                new Dictionary<string, string[]> { ["partyId"] = ["Party was not found."] }),
            FinanceWriteOutcome.InvalidCategory => Results.ValidationProblem(
                new Dictionary<string, string[]> { ["categoryId"] = ["Category was not found."] }),
            FinanceWriteOutcome.InvalidAccountPlan => Results.ValidationProblem(
                new Dictionary<string, string[]> { ["accountPlanId"] = ["Account plan was not found."] }),
            _ => Results.Json(
                new { error = "FINANCE_WRITE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable)
        };

    internal static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
    }

    private static bool TryReadActor(ClaimsPrincipal principal, out long userId, out long companyId)
    {
        userId = 0;
        companyId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParsePositiveId(userClaim?.Value, out userId)
            && TryParsePositiveId(companyClaim?.Value, out companyId);
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);
}
