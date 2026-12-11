using Application.Ai;
using Application.ExternalServices;
using Application.Messaging;
using Application.Settings;
using Infrastructure;
using Infrastructure.Ai;
using Application.Translation;
using Infrastructure.ExternalServices.Geocoding;
using Infrastructure.ExternalServices.Translation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shared.Messaging.RabbitMq;

namespace Api.Extensions
{
    /// <summary>
    /// Connects the API to everything that runs outside it: PostgreSQL, Redis, RabbitMQ
    /// and the third-party services (Cloudinary, Braintree, SMTP, OpenStreetMap, Claude, LibreTranslate).
    /// </summary>
    internal static class ExternalDependenciesExtensions
    {
        internal static IServiceCollection AddExternalDependencies(this IServiceCollection services, IConfiguration configuration) =>
            services
                .AddDatabase(configuration)
                .AddRedisCache(configuration)
                .AddRabbitMq()
                .AddThirdPartyServices(configuration);

        internal static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseNpgsql(configuration.GetConnectionString("Database"))
                    .ConfigureWarnings(warnings =>
                    {
                        warnings.Ignore(RelationalEventId.CommandExecuting);
                        warnings.Ignore(RelationalEventId.CommandExecuted);
                    });
            });

            return services;
        }

        internal static IServiceCollection AddRedisCache(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = configuration.GetConnectionString("Redis");
            });

            return services;
        }

        /// <summary>Events: outbox table -> RabbitMQ -> consumers with an inbox.</summary>
        internal static IServiceCollection AddRabbitMq(this IServiceCollection services)
        {
            services.AddMessaging<ApplicationDbContext>();
            services.AddMessageConsumer<ApplicationDbContext, OrderNotificationHandler>(RabbitMqTopology.Notifications);
            services.AddMessageConsumer<ApplicationDbContext, ChannelRequestHandler>(RabbitMqTopology.ChannelRequests);
            services.AddSingleton<QueueInspector>();

            return services;
        }

        internal static IServiceCollection AddThirdPartyServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Photos.
            services.Configure<CloudinarySettings>(configuration.GetSection("CloudinarySettings"));
            services.AddScoped<IPhotoService, PhotoService>();

            // Payments.
            services.Configure<BraintreeSettings>(configuration.GetSection("BraintreeGateway"));
            services.AddScoped<IPaymentService, PaymentService>();

            // E-mail.
            services.Configure<EmailSettings>(configuration.GetSection("EmailSettings"));
            services.AddScoped<IEmailService, EmailService>();

            // Address <-> coordinates via OpenStreetMap: free, no key.
            services.Configure<GeocodingSettings>(configuration.GetSection("Geocoding"));
            services.AddHttpClient<IGeocodingProvider, NominatimGeocodingProvider>(c => c.Timeout = TimeSpan.FromSeconds(10));

            // The language model: explains discrepancies to the administrator and talks to guests.
            services.Configure<ClaudeSettings>(configuration.GetSection("Claude"));
            services.AddHttpClient<IAiClient, ClaudeClient>(c => c.Timeout = TimeSpan.FromMinutes(2));
            services.AddSingleton<Application.Assistant.IAssistantSecurity, AssistantSecurity>();

            // Descriptions of hotels, rooms and apartments in the site's language: our own LibreTranslate container.
            services.Configure<TranslationSettings>(configuration.GetSection("Translation"));
            services.AddHttpClient<ITextTranslator, LibreTranslateClient>(c =>
                c.Timeout = TimeSpan.FromSeconds(configuration.GetValue("Translation:TimeoutSeconds", 60)));

            services.AddHttpClient();

            return services;
        }
    }
}
