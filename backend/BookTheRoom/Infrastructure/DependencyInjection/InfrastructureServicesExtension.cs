using Application.ExternalServices;
using Infrastructure.Ai;
using Infrastructure.Caching;
using Infrastructure.ExternalServices.Geocoding;
using Infrastructure.Identity;
using Application.Ai;
using Application.Assistant;
using Application.Consistency;
using Application.Messaging;
using Infrastructure.Consistency;
using Shared.Messaging.RabbitMq;
using Infrastructure.Services;
using Infrastructure.Data.BackgroundServices;
using Infrastructure.Data.BackgroundServices.Services;
using Infrastructure.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.DependencyInjection
{
    public static class InfrastructureServicesExtension
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services)
        {
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IApartmentRepository, ApartmentRepository>();
            services.AddScoped<ICommentRepository, CommentRepository>();
            services.AddScoped<IHotelRepository, HotelRepository>();
            services.AddScoped<IRoomRepository, RoomRepository>();
            services.AddScoped<IOrderRepository, OrderRepository>();
            services.AddScoped<IChatRepository, ChatRepository>();

            services.AddScoped<IPhotoService, PhotoService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<IEmailService, EmailService>();

            services.AddSingleton<ICacheService, DistributedCacheService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IOtpService, OtpService>();

            services.AddHttpClient<IGeocodingProvider, NominatimGeocodingProvider>(c => c.Timeout = TimeSpan.FromSeconds(10));
            services.AddScoped<IAddressService, AddressService>();

            services.AddScoped<IOrderStatusUpdaterService, OrderStatusUpdaterService>();
            services.AddHostedService<OrderStatusUpdaterBackgroundService>();

            // Events: outbox table -> RabbitMQ -> consumers with an inbox.
            services.AddMessaging<ApplicationDbContext>();
            services.AddMessageConsumer<ApplicationDbContext, OrderNotificationHandler>(RabbitMqTopology.Notifications);
            services.AddMessageConsumer<ApplicationDbContext, ChannelRequestHandler>(RabbitMqTopology.ChannelRequests);
            services.AddScoped<IInventoryReader, InventoryReader>();
            services.AddSingleton<QueueInspector>();

            // Compares this system with the partners and the payments.
            services.AddScoped<DiscrepancyRepair>();
            services.AddScoped<IConsistencyAuditor, ConsistencyAuditor>();
            services.AddScoped<IConsistencyService, ConsistencyService>();
            services.AddScoped<FaultInjector>();
            services.AddHostedService<ConsistencyMonitorBackgroundService>();

            // The language model: explains discrepancies to the administrator and talks to guests.
            services.AddSingleton<IAiUsageStore, AiUsageStore>();
            services.AddHttpClient<IAiClient, ClaudeClient>(c => c.Timeout = TimeSpan.FromMinutes(2));
            services.AddScoped<IAssistantData, AssistantData>();
            services.AddScoped<IAssistantService, AssistantService>();
            services.AddScoped<EvidenceCollector>();
            services.AddScoped<DiscrepancyAnalyst>();

            return services;
        }
    }
}
