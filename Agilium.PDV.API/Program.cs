using Agilium.Shared.Authentication;
using Agilium.PDV.API.Legacy;
using Agilium.PDV.API.Operator;
using Agilium.PDV.API.Sale;
using Agilium.PDV.API.Settings;
using Agilium.PDV.API.Shift;
using Agilium.PDV.Application.Operator;
using Agilium.PDV.Application.Shift;
using Agilium.PDV.Application.Sale;
using Agilium.PDV.Application.Settings;
using Agilium.PDV.Infrastructure.Legacy;
using Agilium.PDV.Infrastructure.Operator;
using Agilium.PDV.Infrastructure.Shift;
using Agilium.PDV.Infrastructure.Sale;
using Agilium.PDV.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.OpenApi.Models;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

string ResolveLegacyConnectionString(IServiceProvider serviceProvider)
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var connectionString =
        Environment.GetEnvironmentVariable("AGILIUM_LEGACY_MYSQL_CONNECTION_STRING")
        ?? configuration.GetConnectionString("LegacyMySql");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new PdvLegacyConnectionUnavailableException();
    }

    return connectionString;
}

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Agilium PDV API",
        Version = "v1"
    });
});
builder.Services.AddHealthChecks();
builder.Services.AddExceptionHandler<PdvLegacyConnectionUnavailableExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<IOperatorStatusRepository>(serviceProvider =>
    new MySqlOperatorStatusRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IShiftWriteRepository>(serviceProvider =>
    new MySqlShiftWriteRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ISaleRepository>(serviceProvider =>
    new MySqlSaleRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IPdvSettingsRepository>(serviceProvider =>
    new MySqlPdvSettingsRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IAuthenticationService>(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var connectionString =
        Environment.GetEnvironmentVariable("AGILIUM_LEGACY_MYSQL_CONNECTION_STRING")
        ?? configuration.GetConnectionString("LegacyMySql");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return new UnavailableAuthenticationService();
    }

    var licenseValidationEnabled =
        configuration.GetValue("LegacyAuthentication:LicenseValidationEnabled", false)
        || string.Equals(
            Environment.GetEnvironmentVariable(
                "AGILIUM_LEGACY_LICENSE_VALIDATION_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);
    try
    {
        var repository = new LegacyAuthenticationRepository(
            connectionString,
            licenseValidationEnabled);
        return new LegacyAuthenticationService(repository);
    }
    catch (ArgumentException)
    {
        return new UnavailableAuthenticationService(
            "DATABASE_CONNECTION_STRING_INVALID");
    }
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var signingKey = Environment.GetEnvironmentVariable("AGILIUM_JWT_SIGNING_KEY")
            ?? builder.Configuration["Jwt:SigningKey"];
        if (!string.IsNullOrWhiteSpace(signingKey))
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"],
                ValidAudience = builder.Configuration["Jwt:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(signingKey))
            };
        }
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        OperatorStatusEndpoint.PermissionPolicy,
        policy =>
        {
            policy.RequireClaim("application", "PDV");
            policy.RequireAssertion(context => OperatorStatusEndpoint.TurnAndCashTags.Any(
                tag => context.User.HasClaim("permission", tag)));
        });
    void AddPdvWritePolicy(string policyName, string tag)
    {
        options.AddPolicy(policyName, policy =>
        {
            policy.RequireClaim("application", "PDV");
            policy.RequireClaim("permission", tag);
        });
    }

    AddPdvWritePolicy(ShiftEndpoint.OpenTurnPolicy, ShiftEndpoint.OpenTurnTag);
    AddPdvWritePolicy(ShiftEndpoint.CloseTurnPolicy, ShiftEndpoint.CloseTurnTag);
    AddPdvWritePolicy(ShiftEndpoint.OpenCashPolicy, ShiftEndpoint.OpenCashTag);
    AddPdvWritePolicy(ShiftEndpoint.CloseCashPolicy, ShiftEndpoint.CloseCashTag);
    AddPdvWritePolicy(ShiftEndpoint.WithdrawalPolicy, ShiftEndpoint.WithdrawalTag);
    AddPdvWritePolicy(ShiftEndpoint.SupplyPolicy, ShiftEndpoint.SupplyTag);
    options.AddPolicy(SaleEndpoint.ViewPolicy, policy =>
    {
        policy.RequireClaim("application", "PDV");
        policy.RequireAssertion(context => SaleEndpoint.ViewTags.Any(
            tag => context.User.HasClaim("permission", tag)));
    });
    AddPdvWritePolicy(SaleEndpoint.CompleteSalePolicy, SaleEndpoint.CompleteSaleTag);
    AddPdvWritePolicy(SaleEndpoint.CancelSalePolicy, SaleEndpoint.CancelSaleTag);
    AddPdvWritePolicy(SettingsEndpoint.ViewPolicy, SettingsEndpoint.SettingsTag);
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("AgiliumOrigins", policy =>
    {
        policy.AllowAnyHeader()
            .AllowAnyMethod()
            .WithOrigins("http://localhost:4201");
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Agilium PDV API v1");
    });
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseCors("AgiliumOrigins");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapOperatorStatusEndpoint();
app.MapShiftEndpoint();
app.MapSaleEndpoint();
app.MapSettingsEndpoint();
app.MapHealthChecks("/health/live");
app.MapGet("/api/v1/info", () => new
{
    application = "Agilium.PDV.API",
    version = "0.1.0",
    framework = "net9.0",
    status = "operational"
});
app.MapGet("/api/v1/auth/companies", async (
    IAuthenticationService authenticationService,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    CompanyListResult result;
    try
    {
        result = await authenticationService.GetCompaniesAsync(cancellationToken);
    }
    catch (MySqlException exception)
    {
        logger.LogError(
            "Legacy company lookup failed with MySQL error {ErrorNumber}.",
            exception.Number);
        return Results.Json(
            new { error = "COMPANY_LIST_UNAVAILABLE" },
            statusCode: 503);
    }

    return result.Succeeded
        ? Results.Ok(result.Companies)
        : Results.Json(
            new { error = result.ErrorCode ?? "COMPANY_LIST_UNAVAILABLE" },
            statusCode: 503);
});
app.MapPost("/api/v1/auth/login", async (
    LoginRequest request,
    IAuthenticationService authenticationService,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var normalized = request with { Application = "PDV" };
    LoginResult result;
    try
    {
        result = await authenticationService.LoginAsync(normalized, cancellationToken);
    }
    catch (MySqlException exception)
    {
        logger.LogError(
            "Legacy authentication database operation failed with MySQL error {ErrorNumber}.",
            exception.Number);
        object errorResponse = app.Environment.IsDevelopment()
            ? new
            {
                error = "AUTHENTICATION_DATABASE_UNAVAILABLE",
                mysqlErrorNumber = exception.Number
            }
            : new { error = "AUTHENTICATION_DATABASE_UNAVAILABLE" };
        return Results.Json(
            errorResponse,
            statusCode: 503);
    }

    if (!result.Succeeded)
    {
        var isUnauthorizedError = result.ErrorCode is "INVALID_CREDENTIALS"
            or "USERNAME_REQUIRED"
            or "PASSWORD_REQUIRED"
            or "COMPANY_REQUIRED"
            or "USER_INACTIVE"
            or "USER_NOT_AUTHORIZED_FOR_COMPANY"
            or "LICENSE_NOT_FOUND"
            or "LICENSE_VALIDATION_PENDING"
            or "LICENSE_ONLINE_VALIDATION_REQUIRED"
            or "LICENSE_INVALID";

        if (isUnauthorizedError)
        {
            if (!app.Environment.IsDevelopment())
            {
                return Results.Unauthorized();
            }

            object unauthorizedResponse = result.ErrorCode == "LICENSE_INVALID"
                ? new
                {
                    error = result.ErrorCode,
                    licenseValidationResult = result.DiagnosticCode
                }
                : new { error = result.ErrorCode };
            return Results.Json(unauthorizedResponse, statusCode: 401);
        }

        return result.ErrorCode is "AUTHENTICATION_NOT_CONFIGURED"
            or "DATABASE_CONNECTION_STRING_INVALID"
            ? Results.Json(
                new { error = result.ErrorCode },
                statusCode: 503)
            : Results.BadRequest(result);
    }

    if (result.RequiresPasswordChange)
    {
        return Results.Json(
            new LoginResult(false, null, null, "PASSWORD_CHANGE_REQUIRED", true),
            statusCode: 403);
    }

    var signingKey = Environment.GetEnvironmentVariable("AGILIUM_JWT_SIGNING_KEY")
        ?? builder.Configuration["Jwt:SigningKey"];
    if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
    {
        return Results.Json(
            new { error = "JWT_SIGNING_KEY_NOT_CONFIGURED" },
            statusCode: 503);
    }

    var expiryMinutes = builder.Configuration.GetValue("Jwt:ExpiryMinutes", 15);
    var issuer = builder.Configuration["Jwt:Issuer"];
    var audience = builder.Configuration["Jwt:Audience"];
    var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);
    var claims = new List<Claim>
    {
        new(JwtRegisteredClaimNames.Sub, result.User!.Id.ToString()),
        new(JwtRegisteredClaimNames.UniqueName, result.User.UserName),
        new("company_id", result.User.CompanyId.ToString()),
        new("application", "PDV"),
        new("session_id", Guid.NewGuid().ToString("N"))
    };
    claims.AddRange(result.User.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
    claims.AddRange(result.User.Permissions.Select(permission =>
        new Claim("permission", permission)));

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    var token = new JwtSecurityToken(
        issuer,
        audience,
        claims,
        expires: expiresAt,
        signingCredentials: credentials);
    var accessToken = new JwtSecurityTokenHandler().WriteToken(token);

    return Results.Ok(new LoginResult(
        true,
        result.User,
        accessToken,
        null,
        false));
});

app.Run();

public partial class Program
{
}
