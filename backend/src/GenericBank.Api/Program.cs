using System.Text;
using System.Threading.RateLimiting;
using GenericBank.Api.Configuration;
using GenericBank.Api.Middleware;
using GenericBank.Api.Repositories;
using GenericBank.Api.Repositories.Interfaces;
using GenericBank.Api.Services;
using GenericBank.Api.Services.BicValidation;
using GenericBank.Api.Services.ChargeCalculation;
using GenericBank.Api.Services.BulkPayment;
using GenericBank.Api.Services.CoreBanking;
using GenericBank.Api.Services.DocumentStorage;
using GenericBank.Api.Services.Email;
using GenericBank.Api.Services.FxRate;
using GenericBank.Api.Services.Interfaces;
using GenericBank.Api.Services.Llm;
using GenericBank.Api.Workers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

// Lets Dapper map snake_case columns (e.g. value_date) onto PascalCase properties (ValueDate).
Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 30 * 1024 * 1024; // 30MB
});

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.Configure<BankConfig>(builder.Configuration.GetSection("Bank"));
builder.Services.Configure<JwtConfig>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<SmtpConfig>(builder.Configuration.GetSection("Smtp"));
builder.Services.Configure<OpenAiConfig>(builder.Configuration.GetSection("OpenAI"));

var jwtConfig = builder.Configuration.GetSection("Jwt").Get<JwtConfig>()
    ?? throw new Exception("Jwt configuration missing.");
var bankConfig = builder.Configuration.GetSection("Bank").Get<BankConfig>() ?? new BankConfig();

builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();

builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();

var smtpProvider = builder.Configuration.GetValue<string>("Smtp:Provider") ?? "Console";
if (string.Equals(smtpProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender, ConsoleEmailSender>();
}

builder.Services.AddSingleton<ICoreBankingProvider, MockCoreBankingProvider>();
builder.Services.AddHttpClient<IFxRateProvider, LiveFxRateProvider>();
builder.Services.AddScoped<IFxRateService, FxRateService>();
builder.Services.AddScoped<GenericBank.Api.Repositories.Interfaces.IComplianceRepository, GenericBank.Api.Repositories.ComplianceRepository>();
builder.Services.AddScoped<GenericBank.Api.Repositories.Interfaces.IComplianceAdminRepository, GenericBank.Api.Repositories.ComplianceAdminRepository>();
builder.Services.AddScoped<GenericBank.Api.Services.Compliance.IComplianceScreeningService, GenericBank.Api.Services.Compliance.ComplianceScreeningService>();
builder.Services.AddScoped<IBicValidationService, BicValidationService>();
builder.Services.AddScoped<IChargeRepository, ChargeRepository>();
builder.Services.AddScoped<IChargeCalculationService, ChargeCalculationService>();
builder.Services.AddScoped<IBulkPaymentJobRepository, BulkPaymentJobRepository>();
builder.Services.AddScoped<IBulkPaymentDraftRepository, BulkPaymentDraftRepository>();
builder.Services.AddScoped<IBulkPaymentService, BulkPaymentService>();
builder.Services.AddScoped<BulkPaymentJobProcessor>();
builder.Services.AddScoped<IPaymentApprovalRepository, PaymentApprovalRepository>();
builder.Services.AddScoped<IPaymentApprovalService, PaymentApprovalService>();
builder.Services.AddScoped<IBulkPaymentDocumentRepository, BulkPaymentDocumentRepository>();
builder.Services.AddSingleton<IDocumentStore, LocalDiskDocumentStore>();
builder.Services.AddScoped<IPaymentTeamNotificationResolver, PaymentTeamNotificationResolver>();
builder.Services.AddHttpClient<ISwiftMessageGenerator, OpenAiSwiftMessageGenerator>();
builder.Services.AddHttpClient<IDocumentVerificationService, OpenAiDocumentVerificationService>();

builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<IInwardRepository, InwardRepository>();
builder.Services.AddSingleton<GenericBank.Api.Services.Inward.INameMatcher, GenericBank.Api.Services.Inward.NameMatcher>();
builder.Services.AddScoped<GenericBank.Api.Services.Inward.IInwardService, GenericBank.Api.Services.Inward.InwardService>();
builder.Services.AddScoped<ISystemConfigRepository, SystemConfigRepository>();
builder.Services.AddScoped<ISecurityLogRepository, SecurityLogRepository>();
builder.Services.AddScoped<ITransactionSecurityLogRepository, TransactionSecurityLogRepository>();
builder.Services.AddSingleton<GenericBank.Api.Services.Security.IIpGeolocationProvider, GenericBank.Api.Services.Security.NoopIpGeolocationProvider>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<GenericBank.Api.Services.Security.ICaptchaService, GenericBank.Api.Services.Security.CaptchaService>();

builder.Services.AddHostedService<AutoRejectBackgroundService>();
builder.Services.AddHostedService<BulkPaymentRecoveryWorker>();
builder.Services.AddHostedService<HealthTrackerWorker>();

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("auth_sensitive", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("bulk_payment", opt =>
    {
        opt.PermitLimit = 3;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 2;
    });
    options.RejectionStatusCode = 429;
});

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtConfig.Issuer,
            ValidAudience = jwtConfig.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtConfig.Secret)),
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var cookie = context.Request.Cookies["auth_token"];
                if (!string.IsNullOrEmpty(cookie))
                {
                    context.Token = cookie;
                }
                return Task.CompletedTask;
            },
            OnAuthenticationFailed = context =>
            {
                context.Response.StatusCode = 401;
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsync("{\"success\":false,\"message\":\"Unauthorized access.\"}");
            }
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (allowedOrigins.Length == 0)
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = $"{bankConfig.DisplayName} Bulk Payment API",
        Version = "v1",
        Description = $"{bankConfig.DisplayName} Bulk Payment API — generic white-label reference implementation"
    });
});

var app = builder.Build();

var connectionString = app.Configuration.GetConnectionString("Postgres")
    ?? throw new Exception("ConnectionStrings:Postgres is missing.");
DbMigrator.MigrateDatabase(connectionString);

using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
    var seedLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DevDataSeeder");
    await DevDataSeeder.SeedAsync(factory, seedLogger);
}

app.UseExceptionMiddleware();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", $"{bankConfig.DisplayName} API v1");
    options.RoutePrefix = string.Empty;
});

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["X-XSS-Protection"] = "1; mode=block";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    await next();
});

app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseForcePasswordChange();
app.UseAuthorization();
app.MapControllers();

app.Run();
