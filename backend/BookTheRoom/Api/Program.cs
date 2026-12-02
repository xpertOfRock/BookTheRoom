using Api.Chat.Hubs;
using Api.Exceptions.ExceptionHandler;
using Application.DependencyInjection;
using Application.Settings;
using Infrastructure;
using Infrastructure.DependencyInjection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Prometheus;
using System.Text;

// Numbers in forms and query strings (coordinates, prices) always use "." as the decimal separator,
// whatever the culture of the machine the API runs on.
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddApplication();

builder.Services.AddInfrastructure();

builder.Configuration.AddEnvironmentVariables();

builder.Services.Configure<HostOptions>(options =>
{
    options.ServicesStartConcurrently = true;
    options.ServicesStopConcurrently = true;
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Database"))
        .ConfigureWarnings(warnings =>
        {
            warnings.Ignore(RelationalEventId.CommandExecuting);
            warnings.Ignore(RelationalEventId.CommandExecuted);
        });
});

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis");
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(config =>
{
    config.Password.RequiredLength = 5;
    config.Password.RequireDigit = false;
    config.Password.RequireNonAlphanumeric = false;
    config.Password.RequireUppercase = false;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddHttpClient();



builder.Services.AddResponseCompressionServices();

builder.Services.AddRateLimiterServices();

builder.Services.AddAuthentication(options =>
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
            ValidIssuer = builder.Configuration["Jwt:Issuer"],       
            ValidAudience = builder.Configuration["Jwt:Audience"],       
            // Must use the same encoding as AuthService, which signs the tokens.
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];

                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/chat"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>

    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("https://localhost:3000", "https://localhost:5173");
        policy.AllowAnyHeader();
        policy.AllowAnyMethod();
        policy.AllowCredentials();
    })
);

builder.Services.Configure<CloudinarySettings>(builder.Configuration.GetSection("CloudinarySettings"));

builder.Services.Configure<BraintreeSettings>(builder.Configuration.GetSection("BraintreeGateway"));

builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

// Address <-> coordinates. Defaults to OpenStreetMap (free, no key); set Geocoding__Provider=Google
// and Geocoding__GoogleApiKey in .env to use Google Maps instead.
builder.Services.Configure<GeocodingSettings>(builder.Configuration.GetSection("Geocoding"));

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

builder.Services.AddExceptionHandler<CustomExceptionHandler>();

builder.Services.AddSignalR();

var app = builder.Build();

// Apply migrations before the app starts accepting requests.
app.UseMigration();

// Must be the first middleware so it catches exceptions from everything below it
// (rate limiter, authentication, controllers, ...). The empty options delegate is required
// by UseExceptionHandler when the handling is done by a registered IExceptionHandler.
app.UseExceptionHandler(_ => { });

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//using (var scope = app.Services.CreateScope())
//{
//    var services = scope.ServiceProvider;
//    try
//    {
//        await SeedData.Initialize(services);
//    }
//    catch (Exception ex)
//    {
//        var logger = services.GetRequiredService<ILogger<Program>>();
//        logger.LogError(ex, "An error occurred during seeding the database.");
//    }
//}

app.UseRouting();

app.UseHttpsRedirection();

app.UseHttpMetrics();
app.MapMetrics();

app.UseResponseCompression();
app.UseRateLimiter();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHub<ApartmentChatHub>("/chat");

app.Run();