using Application.Settings;
using Infrastructure.Files;

namespace Api.Extensions
{
    internal static class ChatExtensions
    {
        /// <summary>The real-time chat between guests and hosts (SignalR) and the files sent in it.</summary>
        internal static IServiceCollection AddChat(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSignalR();

            services.Configure<ChatAttachmentSettings>(configuration.GetSection("ChatAttachments"));
            services.AddSingleton<IChatFileProcessor, ChatFileProcessor>();

            return services;
        }
    }
}
