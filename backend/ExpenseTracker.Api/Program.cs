using System.Text;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Services;
using ExpenseTracker.Api.Services.Ai;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
Console.WriteLine("ENVIRONMENT: " + builder.Environment.EnvironmentName);
Console.WriteLine("CONTENT ROOT: " + builder.Environment.ContentRootPath);
Console.WriteLine("DEV FILE EXISTS: " +
    File.Exists(Path.Combine(builder.Environment.ContentRootPath, "appsettings.Development.json")));
Console.WriteLine("CONNECTION STRING LENGTH: " +
    (builder.Configuration.GetConnectionString("Default")?.Length ?? 0));
var config = builder.Configuration;

// ---------- Services ----------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Smart Expense Tracker API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT token returned by /api/auth/login"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

// PostgreSQL (Neon). The connection string can be pasted as the Neon URL or in "Host=...;" form.
// EnableRetryOnFailure helps when Neon's free database has gone to sleep and needs a moment to wake up.
var rawConnectionString = config.GetConnectionString("Default") ?? "";

Console.WriteLine("CONFIG CHECK: " +
    (rawConnectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ||
     rawConnectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        ? "PostgreSQL URL detected"
        : rawConnectionString.StartsWith("Host=", StringComparison.OrdinalIgnoreCase)
            ? "Host format detected"
            : "Unexpected value loaded"));

var connectionString = ConnectionStringHelper.Normalize(rawConnectionString);
Console.WriteLine("DATABASE CONFIG: " +
    (connectionString.StartsWith("Host=") ? "Connection string loaded correctly" : "Unexpected connection string format"));
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure(3)));

builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
builder.Services.Configure<GeminiOptions>(config.GetSection("Gemini"));
builder.Services.AddScoped<ITokenService, TokenService>();

// AI: Gemini (typed HttpClient) + offline demo parser, combined by a resilient wrapper.
builder.Services.AddHttpClient<GeminiAiService>(c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddSingleton<MockAiService>();
builder.Services.AddScoped<IAiService, ResilientAiService>();

// JWT authentication
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters long.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// CORS: let the Angular dev server call this API
var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:4200"];
builder.Services.AddCors(o => o.AddPolicy("Frontend", p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// ---------- Database ----------
// Creates the tables in your Neon database on the first run. (A production app would use EF Core migrations.)
using (var scope = app.Services.CreateScope())
{
    try
    {
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex,
            "Could not connect to the database. Check ConnectionStrings:Default (your Neon connection string), " +
            "your internet connection, and that the Neon project is not paused.");
        throw;
    }
}

// ---------- Pipeline (order matters!) ----------
// Global error handler: unexpected exceptions become a clean JSON 500 instead of leaking a stack trace.
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await ctx.Response.WriteAsJsonAsync(new ProblemDetails
    {
        Status = 500,
        Title = "Something went wrong on the server. Please try again."
    });
}));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
