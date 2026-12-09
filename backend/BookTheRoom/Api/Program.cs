using Api.Chat.Hubs;
using Api.Exceptions.ExceptionHandler;
using Application.DependencyInjection;
using Infrastructure.DependencyInjection;
using Prometheus;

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

// PostgreSQL, Redis, RabbitMQ and the third-party services.
builder.Services.AddExternalDependencies(builder.Configuration);

builder.Services.AddAuthenticationServices(builder.Configuration);

builder.Services.AddResponseCompressionServices();

builder.Services.AddRateLimiterServices();

builder.Services.AddCors(options =>

    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("https://localhost:3000", "https://localhost:5173");
        policy.AllowAnyHeader();
        policy.AllowAnyMethod();
        policy.AllowCredentials();
    })
);

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

builder.Services.AddExceptionHandler<CustomExceptionHandler>();

builder.Services.AddChat(builder.Configuration);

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

// Accept-Language from the site: messages and the assistant answer in its language.
app.UseRequestLanguages();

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