using Infrastructure.Ai;
using Infrastructure.Caching;
using Infrastructure.ExternalServices.Geocoding;
using Infrastructure.Identity;
using Application.Ai;
using Application.Assistant;
using Application.Consistency;
using Application.Messaging;
using Infrastructure.Consistency;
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

            services.AddSingleton<ICacheService, DistributedCacheService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IOtpService, OtpService>();

            services.AddScoped<IAddressService, AddressService>();

            services.AddScoped<IOrderStatusUpdaterService, OrderStatusUpdaterService>();
            services.AddHostedService<OrderStatusUpdaterBackgroundService>();

            // Answers the partners' questions about free rooms (RabbitMQ itself is set up by the API).
            services.AddScoped<IInventoryReader, InventoryReader>();

            // Compares this system with the partners and the payments.
            services.AddScoped<DiscrepancyRepair>();
            services.AddScoped<IConsistencyAuditor, ConsistencyAuditor>();
            services.AddScoped<IConsistencyService, ConsistencyService>();
            services.AddScoped<FaultInjector>();
            services.AddHostedService<ConsistencyMonitorBackgroundService>();

            // The assistant for guests and the AI analysis of discrepancies (the Claude client is set up by the API).
            services.AddSingleton<IAiUsageStore, AiUsageStore>();
            services.AddScoped<IAssistantData, AssistantData>();
            services.AddScoped<IAssistantService, AssistantService>();
            services.AddScoped<EvidenceCollector>();
            services.AddScoped<DiscrepancyAnalyst>();

            return services;
        }
    }
}
