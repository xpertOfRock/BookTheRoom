using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Shared.Messaging.RabbitMq
{
    public static class MessagingServiceExtensions
    {
        /// <summary>Outbox tables of TContext -> RabbitMQ.</summary>
        public static IServiceCollection AddMessaging<TContext>(this IServiceCollection services) where TContext : DbContext
        {
            services.AddOptions<RabbitMqSettings>().Configure<IConfiguration>((settings, configuration) =>
                configuration.GetSection("RabbitMq").Bind(settings));

            services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
            services.AddScoped<OutboxProcessor<TContext>>();
            services.AddScoped<InboxProcessor<TContext>>();
            services.AddHostedService<OutboxPublisherBackgroundService<TContext>>();

            return services;
        }

        /// <summary>RabbitMQ queue -> THandler, deduplicated by the inbox table of TContext.</summary>
        public static IServiceCollection AddMessageConsumer<TContext, THandler>(this IServiceCollection services, QueueDefinition queue)
            where TContext : DbContext
            where THandler : class, IMessageHandler
        {
            services.AddScoped<THandler>();
            services.AddSingleton<IHostedService>(provider =>
                ActivatorUtilities.CreateInstance<RabbitMqConsumer<TContext, THandler>>(provider, queue));

            return services;
        }
    }
}
