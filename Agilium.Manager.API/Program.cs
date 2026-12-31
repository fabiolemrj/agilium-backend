using Agilium.Shared.Authentication;
using Agilium.Manager.API.About;
using Agilium.Manager.API.Audit;
using Agilium.Manager.API.Cash;
using Agilium.Manager.API.Clients;
using Agilium.Manager.API.Companies;
using Agilium.Manager.API.Currencies;
using Agilium.Manager.API.Employees;
using Agilium.Manager.API.Finance;
using Agilium.Manager.API.Help;
using Agilium.Manager.API.Inventory;
using Agilium.Manager.API.InventoryCounts;
using Agilium.Manager.API.Legacy;
using Agilium.Manager.API.Losses;
using Agilium.Manager.API.Pdvs;
using Agilium.Manager.API.Products;
using Agilium.Manager.API.Profiles;
using Agilium.Manager.API.Purchases;
using Agilium.Manager.API.Reports;
using Agilium.Manager.API.Returns;
using Agilium.Manager.API.Sales;
using Agilium.Manager.API.Settings;
using Agilium.Manager.API.Suppliers;
using Agilium.Manager.API.Units;
using Agilium.Manager.API.Users;
using Agilium.Manager.API.Vouchers;
using Agilium.Manager.Application.About;
using Agilium.Manager.Application.Audit;
using Agilium.Manager.Application.Cash;
using Agilium.Manager.Application.Clients;
using Agilium.Manager.Application.Help;
using Agilium.Manager.Application.Companies;
using Agilium.Manager.Application.Currencies;
using Agilium.Manager.Application.Employees;
using Agilium.Manager.Application.Products;
using Agilium.Manager.Application.Finance;
using Agilium.Manager.Application.Inventory;
using Agilium.Manager.Application.InventoryCounts;
using Agilium.Manager.Application.Losses;
using Agilium.Manager.Application.Pdvs;
using Agilium.Manager.Application.Profiles;
using Agilium.Manager.Application.Purchases;
using Agilium.Manager.Application.Reports;
using Agilium.Manager.Application.Returns;
using Agilium.Manager.Application.Sales;
using Agilium.Manager.Application.Settings;
using Agilium.Manager.Application.Suppliers;
using Agilium.Manager.Application.Units;
using Agilium.Manager.Application.Users;
using Agilium.Manager.Application.Vouchers;
using Agilium.Manager.Infrastructure.About;
using Agilium.Manager.Infrastructure.Audit;
using Agilium.Manager.Infrastructure.Cash;
using Agilium.Manager.Infrastructure.Clients;
using Agilium.Manager.Infrastructure.Help;
using Agilium.Manager.Infrastructure.Companies;
using Agilium.Manager.Infrastructure.Currencies;
using Agilium.Manager.Infrastructure.Employees;
using Agilium.Manager.Infrastructure.Finance;
using Agilium.Manager.Infrastructure.Inventory;
using Agilium.Manager.Infrastructure.InventoryCounts;
using Agilium.Manager.Infrastructure.Legacy;
using Agilium.Manager.Infrastructure.Losses;
using Agilium.Manager.Infrastructure.Pdvs;
using Agilium.Manager.Infrastructure.Products;
using Agilium.Manager.Infrastructure.Profiles;
using Agilium.Manager.Infrastructure.Purchases;
using Agilium.Manager.Infrastructure.Reports;
using Agilium.Manager.Infrastructure.Returns;
using Agilium.Manager.Infrastructure.Sales;
using Agilium.Manager.Infrastructure.Settings;
using Agilium.Manager.Infrastructure.Suppliers;
using Agilium.Manager.Infrastructure.Units;
using Agilium.Manager.Infrastructure.Users;
using Agilium.Manager.Infrastructure.Vouchers;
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
        throw new LegacyConnectionUnavailableException();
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
        Title = "Agilium Manager API",
        Version = "v1"
    });
});
builder.Services.AddHealthChecks();
builder.Services.AddExceptionHandler<LegacyConnectionUnavailableExceptionHandler>();
builder.Services.AddProblemDetails();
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
        UserDirectoryEndpoint.PermissionPolicy,
        policy => policy.RequireClaim("permission", "TAG:1011"));
    options.AddPolicy(
        UserDirectoryEndpoint.UpdateUserPolicy,
        policy => policy.RequireClaim("permission", UserDirectoryEndpoint.UpdateUserTag));
    options.AddPolicy(
        UserDirectoryEndpoint.SetUserActivePolicy,
        policy => policy.RequireClaim("permission", UserDirectoryEndpoint.SetUserActiveTag));
    options.AddPolicy(
        UserCompanyAccessEndpoint.AuthorizeCompaniesPolicy,
        policy => policy.RequireClaim("permission", UserCompanyAccessEndpoint.AuthorizeCompaniesTag));
    options.AddPolicy(
        CompanyEndpoint.CreateCompanyPolicy,
        policy => policy.RequireClaim("permission", CompanyEndpoint.CreateCompanyTag));
    options.AddPolicy(
        CompanyEndpoint.UpdateCompanyPolicy,
        policy => policy.RequireClaim("permission", CompanyEndpoint.UpdateCompanyTag));
    options.AddPolicy(
        CompanyEndpoint.DeleteCompanyPolicy,
        policy => policy.RequireClaim("permission", CompanyEndpoint.DeleteCompanyTag));
    options.AddPolicy(
        ProfileDirectoryEndpoint.CreateProfilePolicy,
        policy => policy.RequireClaim("permission", ProfileDirectoryEndpoint.CreateProfileTag));
    options.AddPolicy(
        ProfileDirectoryEndpoint.RenameProfilePolicy,
        policy => policy.RequireClaim("permission", ProfileDirectoryEndpoint.RenameProfileTag));
    options.AddPolicy(
        ProfileDirectoryEndpoint.DeleteProfilePolicy,
        policy => policy.RequireClaim("permission", ProfileDirectoryEndpoint.DeleteProfileTag));
    options.AddPolicy(
        ProfileDirectoryEndpoint.EditPermissionsPolicy,
        policy => policy.RequireClaim("permission", ProfileDirectoryEndpoint.EditPermissionsTag));
    options.AddPolicy(
        ProductEndpoint.CreateProductPolicy,
        policy => policy.RequireClaim("permission", ProductEndpoint.CreateProductTag));
    options.AddPolicy(
        ProductEndpoint.UpdateProductPolicy,
        policy => policy.RequireClaim("permission", ProductEndpoint.UpdateProductTag));
    options.AddPolicy(
        ProductEndpoint.DeleteProductPolicy,
        policy => policy.RequireClaim("permission", ProductEndpoint.DeleteProductTag));
    options.AddPolicy(
        ClientEndpoint.CreateClientPolicy,
        policy => policy.RequireClaim("permission", ClientEndpoint.CreateClientTag));
    options.AddPolicy(
        ClientEndpoint.UpdateClientPolicy,
        policy => policy.RequireClaim("permission", ClientEndpoint.UpdateClientTag));
    options.AddPolicy(
        ClientEndpoint.DeleteClientPolicy,
        policy => policy.RequireClaim("permission", ClientEndpoint.DeleteClientTag));
    options.AddPolicy(
        SupplierEndpoint.CreateSupplierPolicy,
        policy => policy.RequireClaim("permission", SupplierEndpoint.CreateSupplierTag));
    options.AddPolicy(
        SupplierEndpoint.UpdateSupplierPolicy,
        policy => policy.RequireClaim("permission", SupplierEndpoint.UpdateSupplierTag));
    options.AddPolicy(
        SupplierEndpoint.DeleteSupplierPolicy,
        policy => policy.RequireClaim("permission", SupplierEndpoint.DeleteSupplierTag));
    options.AddPolicy(
        UnitEndpoint.CreateUnitPolicy,
        policy => policy.RequireClaim("permission", UnitEndpoint.CreateUnitTag));
    options.AddPolicy(
        UnitEndpoint.UpdateUnitPolicy,
        policy => policy.RequireClaim("permission", UnitEndpoint.UpdateUnitTag));
    options.AddPolicy(
        UnitEndpoint.DeleteUnitPolicy,
        policy => policy.RequireClaim("permission", UnitEndpoint.DeleteUnitTag));
    options.AddPolicy(
        InventoryEndpoint.CreateStockPolicy,
        policy => policy.RequireClaim("permission", InventoryEndpoint.CreateStockTag));
    options.AddPolicy(
        InventoryEndpoint.UpdateStockPolicy,
        policy => policy.RequireClaim("permission", InventoryEndpoint.UpdateStockTag));
    options.AddPolicy(
        InventoryEndpoint.DeleteStockPolicy,
        policy => policy.RequireClaim("permission", InventoryEndpoint.DeleteStockTag));
    options.AddPolicy(
        ReturnEndpoint.CreateReturnPolicy,
        policy => policy.RequireClaim("permission", ReturnEndpoint.CreateReturnTag));
    options.AddPolicy(
        ReturnEndpoint.UpdateReturnPolicy,
        policy => policy.RequireClaim("permission", ReturnEndpoint.UpdateReturnTag));
    options.AddPolicy(
        ReturnEndpoint.CancelReturnPolicy,
        policy => policy.RequireClaim("permission", ReturnEndpoint.CancelReturnTag));
    options.AddPolicy(
        ReturnEndpoint.RealizeReturnPolicy,
        policy => policy.RequireClaim("permission", ReturnEndpoint.RealizeReturnTag));
    options.AddPolicy(
        ReturnEndpoint.VoucherReturnPolicy,
        policy => policy.RequireClaim("permission", ReturnEndpoint.VoucherReturnTag));
    options.AddPolicy(
        ProductClassificationEndpoint.CreateGroupPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.CreateGroupTag));
    options.AddPolicy(
        ProductClassificationEndpoint.UpdateGroupPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.UpdateGroupTag));
    options.AddPolicy(
        ProductClassificationEndpoint.DeleteGroupPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.DeleteGroupTag));
    options.AddPolicy(
        ProductClassificationEndpoint.CreateDepartmentPolicy,
        policy => policy.RequireClaim(
            "permission",
            ProductClassificationEndpoint.CreateDepartmentTag));
    options.AddPolicy(
        ProductClassificationEndpoint.UpdateDepartmentPolicy,
        policy => policy.RequireClaim(
            "permission",
            ProductClassificationEndpoint.UpdateDepartmentTag));
    options.AddPolicy(
        ProductClassificationEndpoint.DeleteDepartmentPolicy,
        policy => policy.RequireClaim(
            "permission",
            ProductClassificationEndpoint.DeleteDepartmentTag));
    options.AddPolicy(
        ProductClassificationEndpoint.CreateBrandPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.CreateBrandTag));
    options.AddPolicy(
        ProductClassificationEndpoint.UpdateBrandPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.UpdateBrandTag));
    options.AddPolicy(
        ProductClassificationEndpoint.DeleteBrandPolicy,
        policy => policy.RequireClaim("permission", ProductClassificationEndpoint.DeleteBrandTag));
    options.AddPolicy(
        EmployeeEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", EmployeeEndpoint.CreateTag));
    options.AddPolicy(
        EmployeeEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", EmployeeEndpoint.UpdateTag));
    options.AddPolicy(
        EmployeeEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", EmployeeEndpoint.DeleteTag));
    options.AddPolicy(
        CurrencyEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", CurrencyEndpoint.CreateTag));
    options.AddPolicy(
        CurrencyEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", CurrencyEndpoint.UpdateTag));
    options.AddPolicy(
        CurrencyEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", CurrencyEndpoint.DeleteTag));
    options.AddPolicy(
        PdvEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", PdvEndpoint.CreateTag));
    options.AddPolicy(
        PdvEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", PdvEndpoint.UpdateTag));
    options.AddPolicy(
        PdvEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", PdvEndpoint.DeleteTag));
    options.AddPolicy(
        PdvEndpoint.DetachMachinePolicy,
        policy => policy.RequireClaim("permission", PdvEndpoint.DetachMachineTag));
    options.AddPolicy(
        ReturnReasonEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", ReturnReasonEndpoint.CreateTag));
    options.AddPolicy(
        ReturnReasonEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", ReturnReasonEndpoint.UpdateTag));
    options.AddPolicy(
        ReturnReasonEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", ReturnReasonEndpoint.DeleteTag));
    options.AddPolicy(
        PurchaseEndpoint.CreatePurchasePolicy,
        policy => policy.RequireClaim("permission", PurchaseEndpoint.CreatePurchaseTag));
    options.AddPolicy(
        PurchaseEndpoint.UpdatePurchasePolicy,
        policy => policy.RequireClaim("permission", PurchaseEndpoint.UpdatePurchaseTag));
    options.AddPolicy(
        PurchaseEndpoint.CancelPurchasePolicy,
        policy => policy.RequireClaim("permission", PurchaseEndpoint.CancelPurchaseTag));
    options.AddPolicy(
        PurchaseEndpoint.RealizePurchasePolicy,
        policy => policy.RequireClaim("permission", PurchaseEndpoint.RealizePurchaseTag));
    options.AddPolicy(
        FinanceEndpoint.CreatePayablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.CreatePayableTag));
    options.AddPolicy(
        FinanceEndpoint.UpdatePayablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.UpdatePayableTag));
    options.AddPolicy(
        FinanceEndpoint.DeletePayablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.DeletePayableTag));
    options.AddPolicy(
        FinanceEndpoint.ConsolidatePayablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.ConsolidatePayableTag));
    options.AddPolicy(
        FinanceEndpoint.InstallmentsPayablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.InstallmentsPayableTag));
    options.AddPolicy(
        FinanceEndpoint.CreateReceivablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.CreateReceivableTag));
    options.AddPolicy(
        FinanceEndpoint.UpdateReceivablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.UpdateReceivableTag));
    options.AddPolicy(
        FinanceEndpoint.DeleteReceivablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.DeleteReceivableTag));
    options.AddPolicy(
        FinanceEndpoint.ConsolidateReceivablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.ConsolidateReceivableTag));
    options.AddPolicy(
        FinanceEndpoint.InstallmentsReceivablePolicy,
        policy => policy.RequireClaim("permission", FinanceEndpoint.InstallmentsReceivableTag));
    options.AddPolicy(
        FinancialCategoryEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", FinancialCategoryEndpoint.CreateTag));
    options.AddPolicy(
        FinancialCategoryEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", FinancialCategoryEndpoint.UpdateTag));
    options.AddPolicy(
        FinancialCategoryEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", FinancialCategoryEndpoint.DeleteTag));
    options.AddPolicy(
        PlanAccountEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", PlanAccountEndpoint.CreateTag));
    options.AddPolicy(
        PlanAccountEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", PlanAccountEndpoint.UpdateTag));
    options.AddPolicy(
        PlanAccountEndpoint.DeletePolicy,
        policy => policy.RequireClaim("permission", PlanAccountEndpoint.DeleteTag));
    options.AddPolicy(
        PlanAccountEndpoint.RefreshBalancePolicy,
        policy => policy.RequireClaim("permission", PlanAccountEndpoint.RefreshBalanceTag));
    options.AddPolicy(
        CashEndpoint.OpenShiftPolicy,
        policy => policy.RequireClaim("permission", CashEndpoint.OpenShiftTag));
    options.AddPolicy(
        CashEndpoint.CloseShiftPolicy,
        policy => policy.RequireClaim("permission", CashEndpoint.CloseShiftTag));
    options.AddPolicy(
        CashEndpoint.CorrectCoinsPolicy,
        policy => policy.RequireClaim("permission", CashEndpoint.CorrectCoinsTag));
    options.AddPolicy(
        InventoryCountEndpoint.CreatePolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.CreateTag));
    options.AddPolicy(
        InventoryCountEndpoint.UpdatePolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.UpdateTag));
    options.AddPolicy(
        InventoryCountEndpoint.CancelPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.CancelTag));
    options.AddPolicy(
        InventoryCountEndpoint.StartPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.StartTag));
    options.AddPolicy(
        InventoryCountEndpoint.FinishPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.FinishTag));
    options.AddPolicy(
        InventoryCountEndpoint.AddItemsPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.AddItemsTag));
    options.AddPolicy(
        InventoryCountEndpoint.RemoveItemsPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.RemoveItemsTag));
    options.AddPolicy(
        InventoryCountEndpoint.AddStockItemsPolicy,
        policy => policy.RequireClaim("permission", InventoryCountEndpoint.AddStockItemsTag));
    options.AddPolicy(
        LossEndpoint.CreateLossPolicy,
        policy => policy.RequireClaim("permission", LossEndpoint.CreateLossTag));
    options.AddPolicy(
        LossEndpoint.UpdateLossPolicy,
        policy => policy.RequireClaim("permission", LossEndpoint.UpdateLossTag));
    options.AddPolicy(
        LossEndpoint.DeleteLossPolicy,
        policy => policy.RequireClaim("permission", LossEndpoint.DeleteLossTag));
    options.AddPolicy(
        VoucherEndpoint.CreateVoucherPolicy,
        policy => policy.RequireClaim("permission", VoucherEndpoint.CreateVoucherTag));
    options.AddPolicy(
        VoucherEndpoint.CancelVoucherPolicy,
        policy => policy.RequireClaim("permission", VoucherEndpoint.CancelVoucherTag));
    options.AddPolicy(
        VoucherEndpoint.UpdateVoucherPolicy,
        policy => policy.RequireClaim("permission", VoucherEndpoint.UpdateVoucherTag));
    options.AddPolicy(
        VoucherEndpoint.PrintCouponPolicy,
        policy => policy.RequireClaim("permission", VoucherEndpoint.PrintCouponTag));
    options.AddPolicy(
        SalesReportEndpoint.DetailedPolicy,
        policy => policy.RequireClaim("permission", SalesReportEndpoint.DetailedTag));
    options.AddPolicy(
        SalesReportEndpoint.SimplifiedPolicy,
        policy => policy.RequireClaim("permission", SalesReportEndpoint.SimplifiedTag));
    options.AddPolicy(
        StockPositionEndpoint.ViewPolicy,
        policy => policy.RequireClaim("permission", StockPositionEndpoint.ViewTag));
    options.AddPolicy(
        CashDifferenceEndpoint.ViewPolicy,
        policy => policy.RequireClaim("permission", CashDifferenceEndpoint.ViewTag));
    options.AddPolicy(
        SaleEndpoint.CancelSalePolicy,
        policy => policy.RequireClaim("permission", SaleEndpoint.CancelSaleTag));
    options.AddPolicy(
        SettingsEndpoint.ViewPolicy,
        policy => policy.RequireClaim("permission", SettingsEndpoint.SettingsTag));
    options.AddPolicy(
        AuditLogEndpoint.ClearPolicy,
        policy => policy.RequireClaim("permission", AuditLogEndpoint.ClearTag));
    options.AddPolicy(
        AuditLogEndpoint.ExportPolicy,
        policy => policy.RequireClaim("permission", AuditLogEndpoint.ExportTag));
});
builder.Services.AddScoped<IUserDirectoryRepository>(serviceProvider =>
    new MySqlUserDirectoryRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IProfileDirectoryRepository>(serviceProvider =>
    new MySqlProfileDirectoryRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IUserCompanyAccessRepository>(serviceProvider =>
    new MySqlUserCompanyAccessRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ICompanyDirectoryRepository>(serviceProvider =>
    new MySqlCompanyDirectoryRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ICompanyRepository>(serviceProvider =>
    new MySqlCompanyRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IFinanceRepository>(serviceProvider =>
    new MySqlFinanceRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IFinancialCategoryRepository>(serviceProvider =>
    new MySqlFinancialCategoryRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IPlanAccountRepository>(serviceProvider =>
    new MySqlPlanAccountRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ICashRepository>(serviceProvider =>
    new MySqlCashRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IProductRepository>(serviceProvider =>
    new MySqlProductRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IClientRepository>(serviceProvider =>
    new MySqlClientRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ISupplierRepository>(serviceProvider =>
    new MySqlSupplierRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IUnitRepository>(serviceProvider =>
    new MySqlUnitRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IInventoryRepository>(serviceProvider =>
    new MySqlInventoryRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IInventoryCountRepository>(serviceProvider =>
    new MySqlInventoryCountRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ILossRepository>(serviceProvider =>
    new MySqlLossRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IVoucherRepository>(serviceProvider =>
    new MySqlVoucherRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ISalesReportRepository>(serviceProvider =>
    new MySqlSalesReportRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IStockPositionRepository>(serviceProvider =>
    new MySqlStockPositionRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ICashDifferenceRepository>(serviceProvider =>
    new MySqlCashDifferenceRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ISaleRepository>(serviceProvider =>
    new MySqlSaleRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IReturnRepository>(serviceProvider =>
    new MySqlReturnRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IReturnReasonRepository>(serviceProvider =>
    new MySqlReturnReasonRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IPurchaseRepository>(serviceProvider =>
    new MySqlPurchaseRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IProductClassificationRepository>(serviceProvider =>
    new MySqlProductClassificationRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IPdvRepository>(serviceProvider =>
    new MySqlPdvRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IManagerSettingsRepository>(serviceProvider =>
    new MySqlManagerSettingsRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<ICurrencyRepository>(serviceProvider =>
    new MySqlCurrencyRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IEmployeeRepository>(serviceProvider =>
    new MySqlEmployeeRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IAuditLogRepository>(serviceProvider =>
    new MySqlAuditLogRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IAuditLogWriter>(serviceProvider =>
    new MySqlAuditLogWriter(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IHelpRepository>(serviceProvider =>
    new MySqlHelpRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddScoped<IAboutRepository>(serviceProvider =>
    new MySqlAboutRepository(ResolveLegacyConnectionString(serviceProvider)));
builder.Services.AddCors(options =>
{
    options.AddPolicy("AgiliumOrigins", policy =>
    {
        policy.AllowAnyHeader()
            .AllowAnyMethod()
            .WithOrigins("http://localhost:4200");
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Agilium Manager API v1");
    });
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseCors("AgiliumOrigins");
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditLogMiddleware>();

app.MapControllers();
app.MapUserDirectoryEndpoint();
app.MapProfileDirectoryEndpoint();
app.MapUserCompanyAccessEndpoint();
app.MapCompanyDirectoryEndpoint();
app.MapCompanyEndpoint();
app.MapProductEndpoint();
app.MapProductClassificationEndpoint();
app.MapClientEndpoint();
app.MapSupplierEndpoint();
app.MapUnitEndpoint();
app.MapInventoryEndpoint();
app.MapInventoryCountEndpoint();
app.MapLossEndpoint();
app.MapVoucherEndpoint();
app.MapSalesReportEndpoint();
app.MapStockPositionEndpoint();
app.MapCashDifferenceEndpoint();
app.MapSaleEndpoint();
app.MapReturnEndpoint();
app.MapReturnReasonEndpoint();
app.MapPdvEndpoint();
app.MapCurrencyEndpoint();
app.MapEmployeeEndpoint();
app.MapPurchaseEndpoint();
app.MapFinanceEndpoint();
app.MapFinancialCategoryEndpoint();
app.MapPlanAccountEndpoint();
app.MapCashEndpoint();
app.MapSettingsEndpoint();
app.MapAuditLogEndpoint();
app.MapHelpEndpoint();
app.MapAboutEndpoint();
app.MapHealthChecks("/health/live");
app.MapGet("/api/v1/info", () => new
{
    application = "Agilium.Manager.API",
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
    HttpContext httpContext,
    LoginRequest request,
    IAuthenticationService authenticationService,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var normalized = request with { Application = "MANAGER" };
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
        if (app.Environment.IsDevelopment()
            && result.ErrorCode == "LICENSE_INVALID")
        {
            return Results.Json(
                new
                {
                    error = result.ErrorCode,
                    licenseValidationResult = result.DiagnosticCode
                },
                statusCode: 401);
        }

        return result.ErrorCode is "INVALID_CREDENTIALS"
            or "USERNAME_REQUIRED"
            or "PASSWORD_REQUIRED"
            or "COMPANY_REQUIRED"
            or "USER_INACTIVE"
            or "USER_NOT_AUTHORIZED_FOR_COMPANY"
            or "LICENSE_NOT_FOUND"
            or "LICENSE_VALIDATION_PENDING"
            or "LICENSE_ONLINE_VALIDATION_REQUIRED"
            or "LICENSE_INVALID"
            ? Results.Unauthorized()
            : result.ErrorCode is "AUTHENTICATION_NOT_CONFIGURED"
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
        new("application", "MANAGER"),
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

    await AuditTrail.TryWriteAsync(
        httpContext,
        result.User!.DisplayName,
        "Usuário efetuou logon no sistema Agilium Manager.",
        "login",
        "login");

    return Results.Ok(new LoginResult(
        true,
        result.User,
        accessToken,
        null,
        false));
});
app.MapPost("/api/v1/auth/logout", async (
    HttpContext httpContext,
    CancellationToken cancellationToken) =>
{
    await AuditTrail.TryWriteAsync(
        httpContext,
        AuditTrail.ResolveUserName(httpContext.User),
        "Usuário efetuou logoff no sistema Agilium Manager.",
        "login",
        "login");

    return Results.NoContent();
}).RequireAuthorization();

app.Run();

public partial class Program
{
}
